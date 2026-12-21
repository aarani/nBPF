using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Analysis;

/// <summary>
/// Decides how each read of a kernel field is made (COMPILER.md, "Kernel pointers"), once the kinds of the pointers are known. Where the address is one the verifier knows
/// the type of (<see cref="PtrKind.KernelBtf"/>) it is a plain load, which the verifier checks against that type and which gives 0 for a bad address. Any other address is
/// read with <c>bpf_probe_read_kernel</c> into a stack slot, which fails to zero too.
/// </summary>
internal static class KernelLoads
{
    internal static void Lower(IrFunction function)
    {
        var lowered = false;
        foreach (var block in function.Blocks)
        {
            for (var i = 0; i < block.Insts.Count; i++)
            {
                var read = block.Insts[i];
                if (read.Op != Op.KernelLoad)
                    continue;

                var address = read.Operands[0];
                var info = (KernelFieldRead)read.Aux!;
                var direct = address.Kind == PtrKind.KernelBtf && Walk(read) != Walked.Refused;
                read.Aux = null;
                lowered = true;
                if (direct)
                {
                    read.Op = Op.Load;
                    continue;
                }

                var slot = new IrSlot(function.Slots.Count, $"{info.Field.Struct}.{info.Field.Member}", 8, 8, false, null);
                function.Slots.Add(slot);
                var buffer = New(Op.StackAddr, IrShape.Ptr, read);
                buffer.Aux = slot;
                buffer.Kind = PtrKind.Stack;
                var size = New(Op.Const, IrShape.I32, read);
                size.Imm = info.Size;
                var probe = New(Op.CallHelper, IrShape.Void, read, buffer, size, address);
                probe.Aux = "bpf_probe_read_kernel";
                var result = New(Op.StackAddr, IrShape.Ptr, read);
                result.Aux = slot;
                result.Kind = PtrKind.Stack;
                block.Insts.InsertRange(i, [buffer, size, probe, result]);
                i += 4;
                read.Op = Op.Load;
                read.Operands[0] = result;
            }
        }

        if (!lowered)
            return;

        var id = 0;
        foreach (var inst in function.Instructions)
            inst.Id = id++;
    }

    /// <summary>What the verifier finds at the address of a kernel read: the structure it walks is the one the chain of field addresses starts from.</summary>
    internal static Walked Walk(IrInst read)
    {
        var info = (KernelFieldRead)read.Aux!;
        var (address, structure, offset) = (read.Operands[0], info.Field.Struct, 0L);
        while (true)
        {
            if (address.Op == Op.KernelFieldAddr)
                (address, structure, offset) = (address.Operands[0], ((KernelFieldRead)address.Aux!).Field.Struct, offset + address.Imm);
            else if (address is { Op: Op.Binary, BinOp: BinOp.Add, Operands: [var from, { Op: Op.Const } by] })
                (address, offset) = (from, offset + by.Imm);
            else
                return KernelPrototypes.Walk(structure, (int)offset, info.Size);
        }
    }

    private static IrInst New(Op op, IrShape shape, IrInst at, params IrInst[] operands)
    {
        var inst = new IrInst(op, shape) { Block = at.Block, Loc = at.Loc };
        inst.Operands.AddRange(operands);
        return inst;
    }
}
