using Nbpf.Kernel;

namespace Nbpf.Compiler.Fixtures;

/// <summary>A sleepable program on <c>getpgid</c> that copies 8 bytes of the caller's memory (<c>bpf_copy_from_user</c>). The system call's function has a name for each architecture.</summary>
[BpfObject(License = "GPL")]
public static partial class SleepableX64
{
    static readonly ulong Process = 0;
    static readonly ulong Address = 0;

    [MaxEntries(1)] static ArrayMap<uint, ulong> seen;

    [Fentry("__x64_sys_getpgid", Sleepable = true)]
    public static int OnGetpgid(FentryContext ctx)
    {
        if (Bpf.GetCurrentPidTgid() >> 32 != Process)
            return 0;

        ulong value = 0;
        var entry = seen.Lookup(0);
        if (Bpf.CopyFromUser(ref value, Address) == 0 && !entry.IsNull)
            entry.Value = value;
        return 0;
    }
}

/// <summary>A sleepable program on <c>getpgid</c> that copies 8 bytes of the caller's memory (<c>bpf_copy_from_user</c>). The system call's function has a name for each architecture.</summary>
[BpfObject(License = "GPL")]
public static partial class SleepableArm64
{
    static readonly ulong Process = 0;
    static readonly ulong Address = 0;

    [MaxEntries(1)] static ArrayMap<uint, ulong> seen;

    [Fentry("__arm64_sys_getpgid", Sleepable = true)]
    public static int OnGetpgid(FentryContext ctx)
    {
        if (Bpf.GetCurrentPidTgid() >> 32 != Process)
            return 0;

        ulong value = 0;
        var entry = seen.Lookup(0);
        if (Bpf.CopyFromUser(ref value, Address) == 0 && !entry.IsNull)
            entry.Value = value;
        return 0;
    }
}
