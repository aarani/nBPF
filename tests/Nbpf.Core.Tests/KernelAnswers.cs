using Nbpf.Btf;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// What the running kernel has, asked of the kernel itself where no probe of <see cref="KernelFeatures"/> can tell, or where the probe is what is under
/// test: what its own BTF declares, and what it calls its file descriptors. For tests to decide by what they assert (<see cref="KernelReleaseGate.Has"/>).
/// A kernel without BTF of its own fails the test that asks, rather than answering that it lacks the thing.
/// </summary>
internal static class KernelAnswers
{
    private static readonly Lazy<IBtfTypeGraph> Vmlinux = new(KernelBtf.LoadVmlinux);

    /// <summary>The enumerators of the kernel's enum <paramref name="name"/>; none when it has no such enum.</summary>
    internal static IReadOnlyList<BtfEnumValue> Enumerators(string name) =>
        Vmlinux.Value.Find(name, BtfKind.Enum) is IBtfEnum found ? found.Values : [];

    /// <summary>Whether the kernel's enum <paramref name="name"/> lists <paramref name="enumerator"/>.</summary>
    internal static bool Lists(string name, string enumerator) => Enumerators(name).Any(v => v.Name == enumerator);

    /// <summary>Whether the kernel's BTF has a struct <paramref name="name"/>.</summary>
    internal static bool HasStruct(string name) => Vmlinux.Value.Find(name, BtfKind.Struct) is IBtfStruct;

    /// <summary>Whether the kernel's union <paramref name="name"/> has a member <paramref name="member"/>.</summary>
    internal static bool UnionHasMember(string name, string member) =>
        Vmlinux.Value.Find(name, BtfKind.Union) is IBtfUnion found && found.Members.Any(m => m.Name == member);

    /// <summary>The name of the type the kernel's function <paramref name="name"/> returns.</summary>
    internal static string? ReturnTypeOf(string name)
    {
        var function = Assert.IsAssignableFrom<IBtfFunc>(Vmlinux.Value.Find(name, BtfKind.Func));
        return Assert.IsAssignableFrom<IBtfFuncProto>(function.Proto).ReturnType?.Name;
    }

    /// <summary>Whether <paramref name="fd"/> is a bpf_link, by the name the kernel gives it in /proc ("bpf_link", or "bpf-link" on some releases).</summary>
    internal static bool IsLink(int fd) =>
        new FileInfo($"/proc/self/fd/{fd}").LinkTarget is "anon_inode:bpf_link" or "anon_inode:bpf-link" or "anon_inode:[bpf_link]" or "anon_inode:[bpf-link]";
}
