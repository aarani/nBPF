using Nbpf.Compiler.Ir;

namespace Nbpf.Compiler.Frontend;

// What the contexts of iterator and perf event programs read.
internal sealed partial class FunctionBuilder
{
    /// <summary>
    /// A member of the iterator's <c>struct bpf_iter_meta</c>, which the context's first slot points to: a pointer the verifier knows the type of, so the member is
    /// read with a plain load, at the offset a CO-RE relocation gives it.
    /// </summary>
    private IrInst ReadIteratorMeta(IrInst context, string property)
    {
        var meta = Load(context, MemType.U64, IrShape.Ptr, 0);
        meta.Aux = BtfPointerArgument.Instance;

        var member = property switch { "Seq" => "seq", "SessionId" => "session_id", _ => "seq_num" };
        var structure = KernelPrototypes.Structure("bpf_iter_meta");
        // struct seq_file *seq is in an unnamed union, at the start.
        var offset = member == "seq" ? 0 : (int)structure.Members.First(m => m.Name == member).BitOffset / 8;
        var field = member == "seq"
            ? new KernelFieldInfo("bpf_iter_meta", member, offset, KernelFieldKind.Pointer, "seq_file")
            : new KernelFieldInfo("bpf_iter_meta", member, offset);
        return ReadRegister(meta, field, null, member == "seq" ? IrShape.Ptr : IrShape.I64);
    }

    /// <summary>
    /// A member of a perf event's <c>struct bpf_perf_event_data</c>: the registers of what was interrupted, then the sample's period and address. The registers are
    /// the architecture's (<c>struct pt_regs</c> on x86_64, <c>struct user_pt_regs</c> on arm64), so where each member is differs between the two: a CO-RE "field
    /// exists" relocation chooses, and the verifier never looks at the other branch.
    /// </summary>
    private IrInst EmitPerfRead(IrInst context, string property, int argument)
    {
        // arm64's struct user_pt_regs, a stable part of its UAPI: x0 to x30, sp, pc and pstate. The sample's members follow it.
        const int arm64FramePointer = 29 * 8, arm64StackPointer = 31 * 8, arm64ProgramCounter = 32 * 8, arm64Size = 34 * 8;
        var x86Size = KernelPrototypes.Structure("pt_regs").SizeBytes;
        var (x86, arm64) = property switch
        {
            "SamplePeriod" => (x86Size, arm64Size),
            "Address" => (x86Size + 8, arm64Size + 8),
            "InstructionPointer" => (PtRegsOffset("ip"), arm64ProgramCounter),
            "StackPointer" => (PtRegsOffset("sp"), arm64StackPointer),
            "FramePointer" => (PtRegsOffset("bp"), arm64FramePointer),
            _ => (PtRegsOffset(X86ArgumentRegisters[argument]), argument * 8),
        };

        return PerArchitecture(IrShape.I64,
            () => Load(context, MemType.U64, IrShape.I64, x86),
            () => Load(context, MemType.U64, IrShape.I64, arm64));
    }
}
