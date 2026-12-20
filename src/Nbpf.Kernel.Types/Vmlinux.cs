namespace Nbpf.Kernel;

/// <summary>
/// Kernel types and their fields. The types and the field accessors (<c>task.Pid</c>) are in <c>Vmlinux.g.cs</c>, generated from
/// the pinned kernel BTF by <c>eng/gen-vmlinux.cs</c>, in PascalCase, with the kernel's own names in the attributes; what is
/// here is what a BTF cannot say.
/// </summary>
public static partial class Vmlinux
{
    /// <summary>
    /// <c>bpf_get_current_task</c>, as a pointer to the running thread's <c>task_struct</c>. A raw address: every
    /// field read through it is a <c>bpf_probe_read_kernel</c> that fails to zero, not to a fault. (A pointer-returning
    /// helper cannot be a <c>Bpf.*</c> stub, which are the helpers one to one, so these live here.)
    /// </summary>
    public static KPtr<TaskStruct> CurrentTask() => throw KernelOnly.Exception();

    /// <summary>
    /// The registers of the probed function, as a kernel pointer to a <c>struct pt_regs</c>: <c>ctx.Regs().Di</c> is the first argument (x86_64's calling convention; the
    /// fields are the pinned x86_64 BTF's, and on another architecture the relocation of a field it lacks is poisoned), and <c>ctx.Regs().Ax</c> in a kretprobe is the return value.
    /// </summary>
    public static KPtr<PtRegs> Regs(this KprobeContext ctx) => throw KernelOnly.Exception();

    /// <summary>
    /// Whether this kernel's <c>struct pt_regs</c> is x86_64's (it has <c>di</c>, which arm64's does not): a CO-RE "field exists" relocation, so the loader gives the program a
    /// constant and the verifier explores only the architecture the program runs on. It is what <see cref="KprobeContext"/>'s <c>Arg0</c> to <c>Arg5</c> and <c>ReturnValue</c> choose by.
    /// </summary>
    [KernelFieldExists("pt_regs", "di", 112)]
    public static bool HasX86Registers() => throw KernelOnly.Exception();

    extension(KPtr<PtRegs> regs)
    {
        /// <summary>
        /// A general-purpose register of arm64's <c>struct pt_regs</c> (<c>x0</c> to <c>x30</c>), which the kernel's own type holds in an anonymous <c>regs</c> array. The
        /// type here is the <c>pt_regs___arm64</c> flavor: a CO-RE name that matches the kernel's <c>pt_regs</c>, so the same object has both architectures' views of it.
        /// </summary>
        [KernelFieldArray("pt_regs___arm64", "regs", 0, 31, ElementSize = 8)]
        public ulong Arm64Register(int index) => throw KernelOnly.Exception();

        /// <summary>arm64's <c>sp</c>, at byte 248 of <c>struct pt_regs</c>.</summary>
        [KernelField("pt_regs___arm64", "sp", 248)]
        public ulong Arm64Sp => throw KernelOnly.Exception();

        /// <summary>arm64's <c>pc</c>, at byte 256 of <c>struct pt_regs</c>.</summary>
        [KernelField("pt_regs___arm64", "pc", 256)]
        public ulong Arm64Pc => throw KernelOnly.Exception();
    }

    extension(KprobeContext ctx)
    {
        /// <summary>The first argument of the probed function, in the register the architecture passes it in (x86_64 <c>di</c>, arm64 <c>x0</c>).</summary>
        public ulong Arg0 => HasX86Registers() ? ctx.Regs().Di : ctx.Regs().Arm64Register(0);

        /// <summary>The second argument (x86_64 <c>si</c>, arm64 <c>x1</c>).</summary>
        public ulong Arg1 => HasX86Registers() ? ctx.Regs().Si : ctx.Regs().Arm64Register(1);

        /// <summary>The third argument (x86_64 <c>dx</c>, arm64 <c>x2</c>).</summary>
        public ulong Arg2 => HasX86Registers() ? ctx.Regs().Dx : ctx.Regs().Arm64Register(2);

        /// <summary>The fourth argument (x86_64 <c>cx</c>, arm64 <c>x3</c>).</summary>
        public ulong Arg3 => HasX86Registers() ? ctx.Regs().Cx : ctx.Regs().Arm64Register(3);

        /// <summary>The fifth argument (x86_64 <c>r8</c>, arm64 <c>x4</c>).</summary>
        public ulong Arg4 => HasX86Registers() ? ctx.Regs().R8 : ctx.Regs().Arm64Register(4);

        /// <summary>The sixth argument (x86_64 <c>r9</c>, arm64 <c>x5</c>).</summary>
        public ulong Arg5 => HasX86Registers() ? ctx.Regs().R9 : ctx.Regs().Arm64Register(5);

        /// <summary>What the probed function returned, in a kretprobe (x86_64 <c>ax</c>, arm64 <c>x0</c>).</summary>
        public ulong ReturnValue => HasX86Registers() ? ctx.Regs().Ax : ctx.Regs().Arm64Register(0);

        /// <summary>The instruction pointer the probe fired at (x86_64 <c>ip</c>, arm64 <c>pc</c>).</summary>
        public ulong InstructionPointer => HasX86Registers() ? ctx.Regs().Ip : ctx.Regs().Arm64Pc;

        /// <summary>The stack pointer (x86_64 <c>sp</c>, arm64 <c>sp</c>).</summary>
        public ulong StackPointer => HasX86Registers() ? ctx.Regs().Sp : ctx.Regs().Arm64Sp;
    }
}
