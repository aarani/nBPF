using System.Collections.Concurrent;
using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>
/// Whether an fentry or fexit program on a function of a BPF program has been attached, which the kernel does once: see
/// <see cref="BpfProgram.AttachTracing"/> for the rule. Every <see cref="BpfProgram"/> of this process that stands for one such program, the one its object
/// loaded and those opened from its pins, shares one of these.
/// </summary>
/// <remarks>
/// nBPF refuses the second attach itself, and does not ask the kernel, because some kernels dereference a null pointer on it instead of refusing it:
/// upstream 5.13 to 6.7 (the long-term series until 5.15.148, 6.1.75 and 6.6.14 took the fix, 6.7 until 6.7.2) and RHEL 8.10's kernel.
/// </remarks>
/// <param name="kernelAttachesAgain">Whether the running kernel attaches such a program again once it is detached, as kernels before 5.10 do.</param>
internal sealed class OnProgramAttach(Func<bool> kernelAttachesAgain)
{
    private const int EINVAL = 22;

    /// <summary>By the id the kernel gave the program, which it hands out in order and so does not soon give to another.</summary>
    private static readonly ConcurrentDictionary<uint, OnProgramAttach> Loaded = new();

    private static readonly Lazy<bool> AttachesAgain = new(() => PredatesBindMap(BpfSyscall.TryBindMap(programFd: -1, mapFd: -1)));

    /// <summary>One attach at a time: of two at once, the second would reach the kernel before the first was known to have succeeded.</summary>
    private readonly Lock _attaching = new();

    private bool _attached;

    /// <summary>For the program with this id, which this process has just loaded on a function of a BPF program.</summary>
    internal static OnProgramAttach Track(uint programId) => Loaded.GetOrAdd(programId, _ => new OnProgramAttach(() => AttachesAgain.Value));

    /// <summary>That of the program with this id, or null when this process did not load it on a function of a BPF program.</summary>
    internal static OnProgramAttach? Find(uint programId) => Loaded.GetValueOrDefault(programId);

    /// <summary>
    /// What BPF_PROG_BIND_MAP of no program says of the kernel. The command came with 5.10, as the attach that forgets the program's target did, so it tells a
    /// backported kernel apart where the release number does not. Only a kernel that does not know the command (EINVAL) is taken to be older: any other answer,
    /// a refused one (EPERM) included, is not worth risking a crash on.
    /// </summary>
    internal static bool PredatesBindMap(int result) => result == -EINVAL;

    /// <summary>Attaches with <paramref name="attach"/>, which returns the new fd or the negated errno, unless the kernel would refuse it.</summary>
    /// <param name="what">What is attached, as the exception names it.</param>
    /// <param name="attach">The syscall; not called when this throws.</param>
    /// <exception cref="BpfException">The program has been attached before.</exception>
    internal int Attach(string what, Func<int> attach)
    {
        lock (_attaching)
        {
            if (_attached && !kernelAttachesAgain())
                throw new BpfException(
                    $"{what} is on a function of a BPF program and has been attached already: the kernel attaches such a program once, detached or not " +
                    "(some crash on a second attach instead of refusing it, so nBPF does not ask). Load it again to attach it again.", EINVAL);
            int result = attach();
            _attached |= result >= 0;
            return result;
        }
    }
}
