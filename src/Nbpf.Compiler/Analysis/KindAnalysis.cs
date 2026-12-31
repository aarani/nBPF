using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Analysis;

/// <summary>
/// Works out what every pointer in a function points into (<see cref="PtrKind"/>), and
/// reports the errors that follow from it. The one that matters in M2 is the null check:
/// <c>MapValue.Value</c> on a pointer that a lookup returned and nothing has checked is a
/// compile error here, at the C# line, instead of a verifier rejection later.
/// </summary>
public static class KindAnalysis
{
    /// <summary>Fills <see cref="IrInst.Kind"/> for every pointer value and reports misuse to <paramref name="diagnostics"/>.</summary>
    /// <param name="parameters">The kinds of the arguments every caller of this function passes, where they are all known.</param>
    public static void Run(IrFunction function, DiagnosticBag diagnostics, IReadOnlyDictionary<int, PtrKind>? parameters = null)
    {
        foreach (var inst in function.Instructions)
            inst.Kind = PtrKind.None;

        // Kinds only move up the lattice (None, then a kind, then Mixed), so this reaches a fixed point.
        bool changed;
        do
        {
            changed = false;
            foreach (var inst in function.Instructions)
            {
                if (inst.Shape != IrShape.Ptr)
                    continue;

                var kind = Transfer(function, inst, parameters);
                if (kind != inst.Kind)
                {
                    inst.Kind = kind;
                    changed = true;
                }
            }
        }
        while (changed);

        foreach (var inst in function.Instructions)
            Check(function, inst, diagnostics);
    }

    private static PtrKind Transfer(IrFunction function, IrInst inst, IReadOnlyDictionary<int, PtrKind>? parameters)
    {
        switch (inst.Op)
        {
            // What these helpers return is null when there is nothing there, as a map lookup's result is.
            case Op.CallKfunc when inst.Aux is KfuncCall { Nullable: true }:
                return PtrKind.MapValueOrNull;
            case Op.CallHelper when inst.Aux is "bpf_map_lookup_percpu_elem" or "bpf_dynptr_data" or "bpf_sk_lookup_tcp" or "bpf_sk_lookup_udp" or "bpf_skc_lookup_tcp"
                or "bpf_sk_fullsock" or "bpf_tcp_sock" or "bpf_get_listener_sock":
                return PtrKind.MapValueOrNull;
            // A map's storage: null when there is none for the thing and none was asked for, or it could not be made.
            case Op.CallHelper when inst.Aux is "bpf_sk_storage_get" or "bpf_inode_storage_get" or "bpf_task_storage_get" or "bpf_cgrp_storage_get":
                return PtrKind.MapValueOrNull;
            // The running task, of a type the verifier knows.
            case Op.CallHelper when inst.Aux is "bpf_get_current_task_btf":
                return PtrKind.KernelBtf;
            // These two give a value of the program's (checked for null here) or a kernel structure (checked by the verifier).
            case Op.CallHelper when inst.Aux is "bpf_per_cpu_ptr" or "bpf_kptr_xchg" && inst.Sub != HelperResults.KernelPointer:
                return PtrKind.MapValueOrNull;
            case Op.Const:
                return inst.Imm == 0 ? PtrKind.Null : PtrKind.Mixed;
            case Op.Param:
                if (parameters is not null && parameters.TryGetValue((int)inst.Imm, out var passed))
                    return passed;
                return function.Program is not null ? PtrKind.Ctx : PtrKind.Mixed;
            case Op.Load when inst.Aux is ContextPointer { Nullable: true }: // ctx->sk may be null
                return PtrKind.MapValueOrNull;
            case Op.Load when inst.Aux is KptrLoad: // a kptr field may be empty
                return PtrKind.MapValueOrNull;
            case Op.Load when inst.Aux is IteratorBuffer: // there is no key or value in the last call
                return PtrKind.MapValueOrNull;
            case Op.Load when inst.Aux is TracepointBuffer: // never null, and written as what a program owns is
                return PtrKind.MapValue;
            case Op.Load when inst.Aux is BtfPointerArgument:
                return PtrKind.KernelBtf;
            case Op.KernelLoad:
                // A pointer read from a structure the verifier knows the type of is one it knows too, where the kernel's type says it is a pointer to a structure.
                if (Of(inst.Operands[0]) is var read && read != PtrKind.KernelBtf)
                    return read == PtrKind.None ? read : PtrKind.Mixed;
                return KernelLoads.Walk(inst) == Walked.StructPointer ? PtrKind.KernelBtf : PtrKind.Mixed;
            case Op.KernelFieldAddr:
                // An address inside such a structure is in it still.
                return Of(inst.Operands[0]) is var from && from is PtrKind.KernelBtf or PtrKind.None ? from : PtrKind.Mixed;
            case Op.StackAddr:
                return PtrKind.Stack;
            case Op.GlobalAddr:
                return PtrKind.Global;
            case Op.KsymAddr:
                return PtrKind.KernelBtf;
            case Op.PacketRefAt or Op.PacketData:
                return PtrKind.Packet;
            case Op.PacketDataEnd:
                return PtrKind.PacketEnd;
            case Op.MapLookup or Op.RingbufReserve:
                return PtrKind.MapValueOrNull;
            case Op.MapValueRef or Op.InnerMap:
                return PtrKind.MapValue;
            case Op.ArenaCast:
                return PtrKind.Arena;
            case Op.Refine:
                // A checked pointer is a map value, whether or not the checked one was known to be.
                // A kernel pointer stays one, with the type the verifier knows.
                return Of(inst.Operands[0]) switch { PtrKind.None => PtrKind.None, PtrKind.KernelBtf => PtrKind.KernelBtf, _ => PtrKind.MapValue };
            case Op.Phi:
                return inst.Operands.Select(Of).Aggregate(PtrKind.None, Join);
            case Op.Binary:
                // Pointer plus an offset stays in what it pointed into. The pointer is on the left, except where C# writes `offset + pointer`.
                if (inst.BinOp is not (BinOp.Add or BinOp.Sub))
                    return PtrKind.Mixed;
                var (pointer, offset) = inst.Operands[0].Shape == IrShape.Ptr ? (inst.Operands[0], inst.Operands[1]) : (inst.Operands[1], inst.Operands[0]);
                if (pointer.Shape != IrShape.Ptr || (inst.BinOp == BinOp.Sub && pointer != inst.Operands[0]))
                    return PtrKind.Mixed;
                // The verifier follows a kernel pointer through a constant offset only.
                return Of(pointer) == PtrKind.KernelBtf && offset.Op != Op.Const ? PtrKind.Mixed : Of(pointer);
            default:
                return PtrKind.Mixed;
        }
    }

    private static PtrKind Of(IrInst value) => value.Shape == IrShape.Ptr ? value.Kind : PtrKind.None;

    /// <summary>The least kind covering both paths.</summary>
    private static PtrKind Join(PtrKind a, PtrKind b)
    {
        if (a == b || b == PtrKind.None)
            return a;
        if (a == PtrKind.None)
            return b;

        var maybeNull = (PtrKind k) => k is PtrKind.Null or PtrKind.MapValue or PtrKind.MapValueOrNull;
        if (maybeNull(a) && maybeNull(b))
            return PtrKind.MapValueOrNull;
        return PtrKind.Mixed;
    }

    private static void Check(IrFunction function, IrInst inst, DiagnosticBag diagnostics)
    {
        switch (inst.Op)
        {
            case Op.MapValueRef:
                RequireChecked(inst.Operands[0], inst, diagnostics, "reading Value");
                break;
            case Op.InnerMap:
                RequireChecked(inst.Operands[0], inst, diagnostics, "reading Map");
                break;
            case Op.Load or Op.AtomicAdd or Op.MemZero:
                RequireChecked(inst.Operands[0], inst, diagnostics, "dereferencing it");
                break;
            case Op.Store:
                RequireChecked(inst.Operands[0], inst, diagnostics, "writing through it");
                break;
            // Submit and discard of a ring buffer record have a message of their own (ReferenceAnalysis).
            case Op.CallHelper or Op.CallKfunc when inst.Aux is not ("bpf_ringbuf_submit" or "bpf_ringbuf_discard" or "bpf_kptr_xchg"):
                foreach (var argument in inst.Operands.Where((o, position) => o.Shape == IrShape.Ptr && !(o.Kind == PtrKind.Null && inst.TakesNull?.Contains(position) == true)))
                    RequireChecked(argument, inst, diagnostics, "passing it to a helper");
                break;
        }
    }

    private static void RequireChecked(IrInst pointer, IrInst use, DiagnosticBag diagnostics, string what)
    {
        if (pointer.Kind is not (PtrKind.MapValueOrNull or PtrKind.Null))
            return;

        diagnostics.Error(
            DiagnosticCodes.PossibleNullDereference,
            $"possible null dereference: {what} of {Describe(pointer)} on a path where it may be null; add a null check after the lookup (if (!value.IsNull) ...).",
            use.Loc);
    }

    /// <summary>"the result of drops.Lookup(...)" for a pointer that came from a lookup, found by following phis and refinements.</summary>
    private static string Describe(IrInst pointer)
    {
        var seen = new HashSet<IrInst>();
        var work = new Stack<IrInst>([pointer]);
        while (work.Count > 0)
        {
            var next = work.Pop();
            if (!seen.Add(next))
                continue;
            if (next.Op == Op.MapLookup)
                return next.Aux is MapInfo map ? $"the result of {map.Name}.Lookup()" : "the result of a map lookup";
            if (next.Op == Op.RingbufReserve)
                return next.Aux is MapInfo ring ? $"the result of {ring.Name}.Reserve()" : "the result of a ring buffer reservation";
            if (next.Op is Op.Phi or Op.Refine)
            {
                foreach (var operand in next.Operands)
                    work.Push(operand);
            }
        }

        return "a pointer";
    }
}
