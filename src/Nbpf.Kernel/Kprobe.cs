namespace Nbpf.Kernel;

/// <summary>
/// The context of a kprobe or kretprobe program, passed by value: in compiled code the program's R1 pointer, a <c>struct pt_regs *</c> holding the registers of the probed
/// function when it was entered (or, for a kretprobe, when it returned). It has no members of its own: <c>ctx.Regs()</c>, in <c>Nbpf.Kernel.Types</c>, is that pointer
/// as a <c>KPtr&lt;PtRegs&gt;</c>, whose fields (<c>Di</c>, <c>Si</c>, <c>Ax</c>, ...) are read like any kernel structure's, with a CO-RE relocation.
/// </summary>
public readonly ref struct KprobeContext;
