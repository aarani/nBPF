using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Helpers;
using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Optimization;

/// <summary>
/// What may change the bytes of a packet, or move it: the question a value read from the packet earlier has to ask before it is read again later instead.
/// <para>A pointer may be into the packet unless where it comes from says otherwise (<see cref="MayPointIntoPacket"/>): its <see cref="PtrKind"/> alone does
/// not say, since a checked pointer is a "map value" whatever gave it, and a function's pointer parameter is "mixed". So a pointer is followed back to what
/// made it, and a parameter is into the packet if some call passes one that may be.</para>
/// <para>An instruction changes the packet (<see cref="Changes"/>) if it writes through such a pointer, is a helper the kernel says changes packet data
/// (<see cref="HelperTable.ChangesPacket"/>) or one that writes into it where it is (<see cref="WritesInPlace"/>), hands a helper or a kernel function a
/// pointer that may be into it, is a call of a kernel function at all (nothing in the kernel's BTF says what one writes), or calls a function that does any
/// of these.</para>
/// </summary>
internal sealed class PacketWrites
{
    /// <summary>
    /// Helpers that write into the packet without moving it, so that the verifier keeps the pointers into it and the kernel's list of helpers that change
    /// packet data does not have them. Nothing generated says which these are: they are the helpers whose kernel source writes through the buffer's data.
    /// </summary>
    private static readonly HashSet<string> WritesInPlace = ["bpf_xdp_store_bytes", "bpf_skb_ecn_set_ce", "bpf_dynptr_write"];

    private readonly HashSet<(IrFunction Function, int Parameter)> _packetParameters = [];
    private readonly HashSet<IrFunction> _changing = [];

    /// <summary>The functions that hand a helper a callback which changes the packet: any helper they call may run it.</summary>
    private readonly HashSet<IrFunction> _changingCallbacks = [];

    internal PacketWrites(IReadOnlyList<IrFunction> callersFirst)
    {
        // A function the kernel calls back is given its arguments by the kernel: nothing is known of them.
        foreach (var callback in callersFirst.SelectMany(f => f.Instructions).Where(i => i.Op == Op.FuncAddr).Select(i => (IrFunction)i.Aux!).Distinct())
        {
            foreach (var parameter in callback.Instructions.Where(i => i.Op == Op.Param && i.Shape == IrShape.Ptr))
                _packetParameters.Add((callback, (int)parameter.Imm));
        }

        // Callers first: what a function is given is known before what it passes on is asked.
        foreach (var function in callersFirst)
        {
            foreach (var call in function.Instructions.Where(i => i.Op == Op.Call))
            {
                for (var i = 0; i < call.Operands.Count; i++)
                {
                    if (call.Operands[i].Shape == IrShape.Ptr && MayPointIntoPacket(function, call.Operands[i]))
                        _packetParameters.Add(((IrFunction)call.Aux!, i));
                }
            }
        }

        // Then what each function does, the called before their callers.
        foreach (var function in callersFirst.Reverse())
        {
            if (function.Instructions.Any(i => i is { Op: Op.FuncAddr, Aux: IrFunction callback } && _changing.Contains(callback)))
                _changingCallbacks.Add(function);
            if (function.Instructions.Any(i => Changes(function, i)))
                _changing.Add(function);
        }
    }

    /// <summary>Whether a pointer may be into a packet: false only where everything it can be made from is known to be something else.</summary>
    internal bool MayPointIntoPacket(IrFunction function, IrInst pointer)
    {
        var seen = new HashSet<IrInst>();
        var work = new Stack<IrInst>([pointer]);
        while (work.Count > 0)
        {
            var value = work.Pop();
            if (!seen.Add(value))
                continue;

            switch (value.Op)
            {
                case Op.Refine or Op.MapValueRef or Op.InnerMap:
                    work.Push(value.Operands[0]);
                    break;
                case Op.Phi:
                    foreach (var operand in value.Operands)
                        work.Push(operand);
                    break;
                case Op.Binary when value.Shape == IrShape.Ptr && value.Operands.Any(o => o.Shape == IrShape.Ptr):
                    foreach (var operand in value.Operands.Where(o => o.Shape == IrShape.Ptr))
                        work.Push(operand);
                    break;

                // Memory of the program's own, of a map or of the kernel: never the packet. No helper returns a pointer into a packet.
                case Op.StackAddr or Op.GlobalAddr or Op.KsymAddr or Op.FuncAddr or Op.MapLookup or Op.RingbufReserve or Op.ArenaCast or Op.KernelFieldAddr
                    or Op.KernelLoad or Op.CallHelper or Op.Const or Op.Undef:
                    break;
                case Op.Load when value.Aux is ContextPointer or KptrLoad or IteratorBuffer or TracepointBuffer or BtfPointerArgument:
                    break;

                // A program's parameter is its context, which is not the packet; a function's is what its callers pass.
                case Op.Param when function.Program is not null:
                    break;
                case Op.Param when !_packetParameters.Contains((function, (int)value.Imm)):
                    break;

                // ctx.Data, RefAt, what a kernel function returned, a pointer read back from memory, a number made into a pointer.
                default:
                    return true;
            }
        }

        return false;
    }

    /// <summary>Whether running <paramref name="inst"/> may change the bytes of a packet, or move it.</summary>
    internal bool Changes(IrFunction function, IrInst inst)
    {
        switch (inst.Op)
        {
            case Op.Store or Op.AtomicAdd or Op.MemZero:
                return MayPointIntoPacket(function, inst.Operands[0]);
            case Op.PacketTryRead:
                return MayPointIntoPacket(function, inst.Operands[2]); // a copy from the packet into the packet
            case Op.CallHelper:
                return inst.Aux is string helper && (HelperTable.ChangesPacket.Contains(helper) || WritesInPlace.Contains(helper))
                    || _changingCallbacks.Contains(function)
                    || inst.Operands.Any(o => o.Shape == IrShape.Ptr && MayPointIntoPacket(function, o));
            case Op.CallKfunc:
                return true;
            case Op.Call:
                return _changing.Contains((IrFunction)inst.Aux!);
            default:
                return false;
        }
    }
}
