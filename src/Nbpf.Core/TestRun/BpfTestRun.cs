namespace Nbpf.Core;

/// <summary>
/// What one <c>BPF_PROG_TEST_RUN</c> is given (<see cref="BpfProgram.TestRun(BpfTestRunOptions)"/>). Which of these a program type takes is the kernel's to say:
/// one that does not take something refuses the run with EINVAL. <c>Nbpf.Testing</c> has typed runs for each program type that can be test-run.
/// </summary>
public sealed record BpfTestRunOptions
{
    /// <summary>The input data, a packet for the programs that see one.</summary>
    public ReadOnlyMemory<byte> Data { get; init; }

    /// <summary>The room for the data the run hands back; 0 asks for none.</summary>
    public int DataOutSize { get; init; }

    /// <summary>The input context, the kernel's structure for the program type.</summary>
    public ReadOnlyMemory<byte> Context { get; init; }

    /// <summary>The room for the context the run hands back; 0 asks for none.</summary>
    public int ContextOutSize { get; init; }

    /// <summary>How many times to run the program, each on the data as the run before left it; 0 is once, and the only value some program types take.</summary>
    public uint Repeat { get; init; }

    public BpfTestRunFlags Flags { get; init; }

    /// <summary>The CPU to run on, with <see cref="BpfTestRunFlags.RunOnCpu"/>.</summary>
    public uint Cpu { get; init; }

    /// <summary>How many frames at a time, with <see cref="BpfTestRunFlags.XdpLiveFrames"/>.</summary>
    public uint BatchSize { get; init; }
}

/// <summary>What one <c>BPF_PROG_TEST_RUN</c> handed back.</summary>
/// <param name="ReturnValue">What the program returned, as the 32 bits the kernel reports; its meaning is the program type's. Of a flow dissector, a kernel
/// before 6.1 reports 1 for <c>BPF_OK</c> and 0 for anything else.</param>
/// <param name="Data">The data after the run; empty when none was asked for or the program type hands none back.</param>
/// <param name="Context">The context after the run, as long as the kernel's structure or the room given, whichever is less; empty when none was asked for.</param>
/// <param name="DurationNanoseconds">How long one run took, the mean of the repeats; 0 for a program type the kernel does not time.</param>
public sealed record BpfTestRunResult(uint ReturnValue, byte[] Data, byte[] Context, uint DurationNanoseconds);
