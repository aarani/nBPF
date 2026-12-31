using System.Buffers.Binary;
using System.Reflection;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Core.Tests;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The kernel takes the BTF the compiler writes: every compiled fixture loads with it, each program with a function record for itself and whatever it
/// calls, and line info to say where it came from. (A kernel that refused the BTF would still load the object, so no other test would say.)
/// </summary>
public class KernelObjectBtfTests
{
    /// <summary>The fixtures that use what a kernel newer than the compiled programs' floor brought: a map type, a kfunc or a program type.</summary>
    private static readonly Dictionary<string, Version> Since = new()
    {
        ["BloomMaps"] = new(5, 16), ["ArenaMaps"] = new(6, 9), ["PinnedArena"] = new(6, 9), ["ArenaPages"] = new(6, 9), ["ArenaReserve"] = new(6, 16),
        ["NetfilterPrograms"] = new(6, 4), ["HidKfuncs"] = new(6, 11), ["RefuseBind"] = new(6, 0), ["StreamWithoutArguments"] = new(6, 18),
        ["SkLookupSteering"] = new(5, 9), ["SocketCookies"] = new(5, 12), ["ResSpinLockCounts"] = new(6, 15),
    };

    private static readonly Dictionary<string, string> KfuncNeeded = new()
    {
        ["KprobeSessions"] = "bpf_session_cookie", ["UprobeSessions"] = "bpf_session_cookie", ["SchedulerKfuncs"] = "scx_bpf_dsq_insert",
        ["HidKfuncs"] = "hid_bpf_get_data", ["DroppingQueue"] = "bpf_qdisc_skb_drop", ["SchedulerSuffixedKfuncs"] = "scx_bpf_reenqueue_local___v2",
        ["Conntrack"] = "bpf_ct_insert_entry", // in nf_conntrack, a module or built in
    };

    public static TheoryData<string> Fixtures()
    {
        var names = new TheoryData<string>();
        foreach (var type in typeof(Nbpf.Compiler.Fixtures.XdpDrop).Assembly.GetTypes().OrderBy(t => t.Name, StringComparer.Ordinal))
            // BadMapFlags is made to be refused; a sleepable program needs, before 7.1, a kernel with error injection, and the function of its architecture (KernelHelperTests).
            if (type.GetCustomAttribute<Nbpf.Kernel.BpfObjectAttribute>() is not null && type.Name != "BadMapFlags" && !type.Name.StartsWith("Sleepable", StringComparison.Ordinal)
                // FilterReplacement is loaded for a function of another program, which KernelTracingProgramTests gives it.
                && type.Name != "FilterReplacement"
                && !(type.Name.StartsWith("Kfunc", StringComparison.Ordinal) && Environment.OSVersion.Version < new Version(6, 10))
                && !(type.Name.StartsWith("Latest", StringComparison.Ordinal) && Environment.OSVersion.Version < new Version(6, 16))
                // xdp.frags and bpf_xdp_get_buff_len (KernelXdpFragsTests), and attach cookies, which USDT programs and MultiProbes read.
                && !(type.Name.StartsWith("XdpFrags", StringComparison.Ordinal) && Environment.OSVersion.Version < new Version(5, 18))
                && !((type.Name is "MultiProbes" or "UsdtProbes") && Environment.OSVersion.Version < new Version(5, 15))
                // Not every kernel is built to decode infrared (the CI runner's is not).
                && !(type.Name.StartsWith("Lirc", StringComparison.Ordinal) && KernelRequirement.SkipReason(Nbpf.Core.Native.BpfProgType.LircMode2) is not null)
                && !(Since.TryGetValue(type.Name, out var since) && Environment.OSVersion.Version < since)
                // The kfuncs of session programs and struct_ops interfaces, which not every kernel has (KernelKfuncProgramTests).
                && !(KfuncNeeded.TryGetValue(type.Name, out var kfunc) && !KernelRequirement.HasFunction(kfunc))
                && !(type.Name == "UprobeSessions" && Environment.OSVersion.Version < new Version(6, 13))
                // A sched_ext scheduler names a structure only kernels with sched_ext have.
                && !(type.Name == "PartialScheduler" && !Directory.Exists("/sys/kernel/sched_ext"))
                // It names the module its function is in, so it loads only where conntrack is one.
                && !(type.Name == "ConntrackProbes" && TestModules.SkipReason("nf_conntrack") is not null))
                names.Add(type.Name);
        return names;
    }

    [KernelTheory]
    [MemberData(nameof(Fixtures))]
    public void Every_compiled_object_loads_with_its_btf(string name)
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject(name));

        Assert.Null(obj.BtfError);
        Assert.NotNull(obj.BtfHandle);
        foreach (var program in obj.Programs.Values)
        {
            // struct bpf_prog_info: btf_id at 128, nr_func_info at 144, nr_line_info at 148.
            var info = new byte[160];
            BpfSyscall.GetInfo(program.Handle, info);
            Assert.NotEqual(0u, BinaryPrimitives.ReadUInt32LittleEndian(info.AsSpan(128)));
            Assert.True(BinaryPrimitives.ReadUInt32LittleEndian(info.AsSpan(144)) >= 1);
            Assert.True(BinaryPrimitives.ReadUInt32LittleEndian(info.AsSpan(148)) >= 1);
        }
    }
}
