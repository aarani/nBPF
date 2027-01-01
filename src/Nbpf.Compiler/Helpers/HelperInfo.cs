namespace Nbpf.Compiler.Helpers;

/// <summary>A kernel release, as major and minor (patch releases never add helpers).</summary>
public readonly record struct KernelVersion(int Major, int Minor) : IComparable<KernelVersion>
{
    public int CompareTo(KernelVersion other) => Major != other.Major ? Major.CompareTo(other.Major) : Minor.CompareTo(other.Minor);

    public static bool operator <(KernelVersion a, KernelVersion b) => a.CompareTo(b) < 0;
    public static bool operator >(KernelVersion a, KernelVersion b) => a.CompareTo(b) > 0;
    public static bool operator <=(KernelVersion a, KernelVersion b) => a.CompareTo(b) <= 0;
    public static bool operator >=(KernelVersion a, KernelVersion b) => a.CompareTo(b) >= 0;

    public override string ToString() => $"{Major}.{Minor}";

    /// <summary>A release as <c>Nbpf.Core</c>'s tables have it.</summary>
    internal static KernelVersion Of(Version release) => new(release.Major, release.Minor);

    /// <summary>Parses "5.15" or "5.15.227".</summary>
    public static bool TryParse(string text, out KernelVersion version)
    {
        var parts = text.Split('.');
        version = default;
        if (parts.Length < 2 || !int.TryParse(parts[0], out var major) || !int.TryParse(parts[1], out var minor))
            return false;
        version = new KernelVersion(major, minor);
        return true;
    }
}

/// <summary>The size parameter of a helper that takes a structure which has had more than one size (<c>HelperStructureSizes.g.cs</c>).</summary>
/// <param name="Helper">The kernel's name, <c>bpf_skb_set_tunnel_key</c>.</param>
/// <param name="SizeParameter">The C parameter that is the size, counted from 0: the operand of the call.</param>
/// <param name="Structure">The kernel's name of the structure.</param>
/// <param name="TypeName">The C# type in <c>Nbpf.Kernel.Structs</c>, whose <c>SizeFromLinux</c> constants are these sizes.</param>
/// <param name="Sizes">Each size the structure has had, with the first release that had it, oldest first.</param>
internal sealed record GrownStructureArgument(string Helper, int SizeParameter, string Structure, string TypeName, (KernelVersion Since, int Bytes)[] Sizes);

/// <summary>One BPF helper, as the kernel's UAPI header describes it.</summary>
/// <param name="Id">The number in <c>call</c>'s immediate.</param>
/// <param name="Name">The kernel name without the <c>bpf_</c> prefix.</param>
/// <param name="Since">The first release whose header lists it.</param>
/// <param name="ReturnType">The C return type from the header, such as <c>long</c> or <c>void *</c>.</param>
/// <param name="Parameters">The C parameters, each as the header writes them.</param>
internal sealed record HelperInfo(int Id, string Name, KernelVersion Since, string ReturnType, string[] Parameters)
{
    /// <summary>The parameters of the further forms the header documents, for a helper overloaded by program type (<c>bpf_sk_assign</c>).</summary>
    internal string[][] OtherForms { get; init; } = [];

    /// <summary>The kernel's own name, <c>bpf_ktime_get_ns</c>.</summary>
    internal string KernelName => "bpf_" + Name;

    /// <summary>The name of the <c>Bpf.*</c> stub in <c>Nbpf.Kernel</c>: <c>KtimeGetNs</c>.</summary>
    internal string MethodName => string.Concat(Name.Split('_').Select(part => char.ToUpperInvariant(part[0]) + part[1..]));
}
