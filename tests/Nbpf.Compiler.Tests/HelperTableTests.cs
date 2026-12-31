using System.Reflection;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Helpers;
using Nbpf.Core;
using Nbpf.Core.Native;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The generated helper table and the decisions made from it. The table itself was read from the kernel's
/// headers by <c>eng/gen-helpers.cs</c>; these tests check that it is internally sound, that it agrees with the
/// things the repository already knew about helpers, and that the <c>Bpf.*</c> stubs and the probe data
/// checked in under <c>eng/helper-probes</c> are what the table says.
/// </summary>
public class HelperTableTests
{
    // ------------------------------------------------------------ the table

    [Fact]
    public void Ids_are_dense_from_one_and_names_are_unique()
    {
        Assert.Equal(Enumerable.Range(1, HelperTable.All.Length), HelperTable.All.Select(h => h.Id));
        Assert.Equal(HelperTable.All.Length, HelperTable.All.Select(h => h.Name).Distinct().Count());
        Assert.Equal(HelperTable.All.Length, HelperTable.All.Select(h => h.MethodName).Distinct().Count());
        Assert.Equal(211, HelperTable.All.Length); // every helper through Linux 6.18
        Assert.Equal(new KernelVersion(6, 18), HelperTable.NewestRelease);
    }

    [Fact]
    public void A_helper_is_never_older_than_the_one_before_it()
    {
        // Helper ids are only ever appended, so the release that added each one cannot go backwards.
        for (var i = 1; i < HelperTable.All.Length; i++)
            Assert.True(HelperTable.All[i - 1].Since <= HelperTable.All[i].Since, $"{HelperTable.All[i].KernelName} ({HelperTable.All[i].Since}) is older than {HelperTable.All[i - 1].KernelName} ({HelperTable.All[i - 1].Since})");
    }

    [Theory]
    [InlineData(1, "map_lookup_elem", 3, 19)]
    [InlineData(2, "map_update_elem", 3, 19)]
    [InlineData(3, "map_delete_elem", 3, 19)]
    [InlineData(4, "probe_read", 4, 1)]
    [InlineData(5, "ktime_get_ns", 4, 1)]
    [InlineData(14, "get_current_pid_tgid", 4, 2)]
    [InlineData(35, "get_current_task", 4, 8)]
    [InlineData(45, "probe_read_str", 4, 11)]
    [InlineData(112, "probe_read_user", 5, 5)]
    [InlineData(113, "probe_read_kernel", 5, 5)]
    [InlineData(114, "probe_read_user_str", 5, 5)]
    [InlineData(115, "probe_read_kernel_str", 5, 5)]
    [InlineData(130, "ringbuf_output", 5, 8)]
    [InlineData(131, "ringbuf_reserve", 5, 8)]
    [InlineData(132, "ringbuf_submit", 5, 8)]
    [InlineData(133, "ringbuf_discard", 5, 8)]
    [InlineData(134, "ringbuf_query", 5, 8)]
    [InlineData(160, "ktime_get_coarse_ns", 5, 11)]
    public void The_helpers_the_loader_already_catalogued_agree_with_the_table(int id, string name, int major, int minor)
    {
        // Nbpf.Core's KernelFeatureCatalog has these by hand, from the same kernel documentation.
        var helper = Assert.IsType<HelperInfo>(HelperTable.Find(id));
        Assert.Equal((name, new KernelVersion(major, minor)), (helper.Name, helper.Since));
        Assert.Same(helper, HelperTable.FindByKernelName("bpf_" + name));
    }

    [Fact]
    public void Prototypes_come_out_whole()
    {
        var update = HelperTable.Find(2)!;
        Assert.Equal("long", update.ReturnType);
        Assert.Equal(["struct bpf_map *map", "const void *key", "const void *value", "u64 flags"], update.Parameters);

        Assert.Equal("void *", HelperTable.Find(1)!.ReturnType);
        // Overloaded by program type: the header documents a prototype for each.
        Assert.Equal([["struct bpf_sk_lookup *ctx", "struct bpf_sock *sk", "u64 flags"]], HelperTable.FindByKernelName("bpf_sk_assign")!.OtherForms);
        Assert.Equal(3, HelperTable.FindByKernelName("bpf_get_socket_cookie")!.OtherForms.Length);
        Assert.Empty(HelperTable.FindByKernelName("bpf_ktime_get_ns")!.Parameters);
        Assert.Equal(["const char *fmt", "u32 fmt_size", "..."], HelperTable.FindByKernelName("bpf_trace_printk")!.Parameters);
        Assert.All(HelperTable.All, h => Assert.False(string.IsNullOrWhiteSpace(h.ReturnType), h.KernelName));
    }

    [Fact]
    public void Unknown_names_and_ids_are_not_found()
    {
        Assert.Null(HelperTable.Find(0));
        Assert.Null(HelperTable.Find(HelperTable.All.Length + 1));
        Assert.Null(HelperTable.FindByKernelName("bpf_not_a_helper"));
        Assert.Null(HelperTable.FindByMethodName("NotAHelper"));
    }

    [Fact]
    public void The_backends_map_helper_ids_are_the_tables()
    {
        // SelectorOps passes 1, 2 and 3 for the map operations it lowers itself.
        Assert.Equal(["bpf_map_lookup_elem", "bpf_map_update_elem", "bpf_map_delete_elem"], new[] { 1, 2, 3 }.Select(i => HelperTable.Find(i)!.KernelName));
    }

    // ------------------------------------------------------------ the Bpf.* stubs

    private static readonly Dictionary<string, Type> Scalars = new()
    {
        ["u8"] = typeof(byte), ["u16"] = typeof(ushort), ["u32"] = typeof(uint), ["u64"] = typeof(ulong),
        ["s8"] = typeof(sbyte), ["s16"] = typeof(short), ["s32"] = typeof(int), ["s64"] = typeof(long),
        ["int"] = typeof(int), ["long"] = typeof(long), ["unsigned long"] = typeof(ulong), ["size_t"] = typeof(ulong),
        ["__be16"] = typeof(ushort), ["__be32"] = typeof(uint), ["__wsum"] = typeof(uint),
    };

    /// <summary>"u32 ifindex": a scalar type and a name. "__be32 *from" is a pointer, whose star sits on the name.</summary>
    private static bool IsScalarParameter(string parameter) =>
        System.Text.RegularExpressions.Regex.Match(parameter, @"^(?<type>unsigned long|\w+) \w+$") is { Success: true } m
        && Scalars.ContainsKey(m.Groups["type"].Value);

    /// <summary>The program's own context, which the stubs take as a parameter of its own type ("struct sk_buff *skb" is how the headers' doc comments name <c>__sk_buff</c>).</summary>
    private static Type? ContextType(string parameter) =>
        System.Text.RegularExpressions.Regex.Match(parameter, @"^struct (?<struct>\w+) \*\w+$") is { Success: true } m
            ? m.Groups["struct"].Value switch
            {
                "__sk_buff" or "sk_buff" => typeof(Nbpf.Kernel.SkBuffContext),
                "xdp_md" or "xdp_buff" => typeof(Nbpf.Kernel.XdpContext),
                "pt_regs" => typeof(Nbpf.Kernel.KprobeContext),
                "bpf_sock_ops" => typeof(Nbpf.Kernel.SockOpsContext),
                "bpf_sock_addr" => typeof(Nbpf.Kernel.SockAddrContext),
                "sk_msg_buff" => typeof(Nbpf.Kernel.SkMsgContext),
                _ => null,
            }
            : null;

    private static bool IsExpressibleParameter(string parameter) => IsScalarParameter(parameter) || ContextType(parameter) is not null;

    private static Type TypeOfParameter(string parameter) => ContextType(parameter) ?? Scalars[parameter[..parameter.LastIndexOf(' ')]];

    private static IEnumerable<MethodInfo> AllStubs => typeof(Nbpf.Kernel.Bpf).GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);

    private static bool HasHelperStub(MethodInfo stub) => stub.GetCustomAttribute<Nbpf.Kernel.HelperStubAttribute>() is not null;

    /// <summary>The stubs of plain integers in and out. The ones that take memory say how in [HelperStub], or are written by hand (a buffer on the stack, sized by its type).</summary>
    private static IEnumerable<MethodInfo> Stubs => AllStubs.Where(s => !s.IsGenericMethodDefinition && !HasHelperStub(s));

    /// <summary>Every member that says which helper it calls and how, wherever it is.</summary>
    private static IEnumerable<MethodInfo> TypedStubs => new[] { typeof(Nbpf.Kernel.Bpf), typeof(Nbpf.Kernel.Vmlinux), typeof(Nbpf.Kernel.RingBuffer), typeof(Nbpf.Kernel.ArrayMap<,>), typeof(Nbpf.Kernel.HashMap<,>), typeof(Nbpf.Kernel.LruHashMap<,>), typeof(Nbpf.Kernel.PerCpuArrayMap<,>), typeof(Nbpf.Kernel.PerCpuHashMap<,>), typeof(Nbpf.Kernel.LruPerCpuHashMap<,>) }
        .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly))
        .Where(HasHelperStub);

    [Fact]
    public void Every_helper_stub_fills_the_helpers_registers_from_its_parameters()
    {
        Assert.True(TypedStubs.Count() >= 50);
        foreach (var stub in TypedStubs)
        {
            var says = stub.GetCustomAttribute<Nbpf.Kernel.HelperStubAttribute>()!;
            var helper = HelperTable.FindByKernelName("bpf_" + says.Helper);
            Assert.True(helper is not null, $"{stub.Name} names {says.Helper}, which is no helper");

            var registers = says.Registers.Split(',', StringSplitOptions.RemoveEmptyEntries);
            var variadic = helper!.Parameters is [.., "..."];
            Assert.True(
                variadic ? registers.Length >= helper.Parameters.Length - 1 && registers.Length <= 5 : helper.Parameters.Length == registers.Length,
                $"{stub.Name} fills {registers.Length} registers of bpf_{says.Helper}, which takes {helper.Parameters.Length}");

            // The receiver of an instance method is the first argument of the call, as it is in IL.
            var parameters = stub.GetParameters().Select(p => p.ParameterType).ToList();
            if (!stub.IsStatic)
                parameters.Insert(0, stub.DeclaringType!);
            foreach (var register in registers)
            {
                if (register is "sR" or "z" || register[0] == '#')
                    continue;
                var index = int.Parse(register.TrimStart('s', 't', 'n', 'v', 'b', 'c', 'o'));
                // What may be null is a socket: the one pointer of a program's that a helper takes a null one of.
                if (register[0] == 'o')
                    Assert.Equal(typeof(Nbpf.Kernel.BpfSocket), parameters[index]);
                Assert.InRange(index, 0, register[0] == 'v' ? parameters.Count : parameters.Count - 1);
                if (register[0] == 's')
                    Assert.True(parameters[index].IsByRef && parameters[index].GetElementType()!.IsGenericMethodParameter, $"{stub.Name}: {register} is the size of something that is not a ref to a type argument");
                // A size the program gives ("c") is of the parameter before it, which is such a ref, and is an integer itself.
                if (register[0] == 'c')
                    Assert.True(parameters[index - 1].IsByRef && parameters[index - 1].GetElementType()!.IsGenericMethodParameter && parameters[index].IsPrimitive, $"{stub.Name}: {register} is not the size of a ref to a type argument");
            }
        }
    }

    [Fact]
    public void Every_Bpf_stub_is_a_helper_with_the_same_signature()
    {
        Assert.True(Stubs.Count() >= 15);
        foreach (var stub in Stubs)
        {
            var helper = HelperTable.FindByMethodName(stub.Name);
            Assert.True(helper is not null, $"Bpf.{stub.Name} is not a helper");
            Assert.Equal(helper!.ReturnType == "void" ? typeof(void) : Scalars[helper.ReturnType], stub.ReturnType);
            // A flags, mode or level the headers define values for is an enum of the parameter's integer type.
            var declared = stub.GetParameters().Select(p => p.ParameterType.IsEnum ? Enum.GetUnderlyingType(p.ParameterType) : p.ParameterType).ToList();
            // One of the helper's forms, the only one where it has no other.
            Assert.Single(helper.OtherForms.Prepend(helper.Parameters), form => form.All(IsExpressibleParameter) && form.Select(TypeOfParameter).SequenceEqual(declared));
        }
    }

    [Fact]
    public void The_hand_written_buffer_stubs_are_helpers_whose_sizes_the_buffer_types_give()
    {
        // KptrRead is no helper: it is a load of a map value that the verifier knows by the field.
        var written = AllStubs.Where(s => s.IsGenericMethodDefinition && !HasHelperStub(s) && s.Name != nameof(Nbpf.Kernel.Bpf.KptrRead)).ToList();
        Assert.Equal(["CsumDiff", "CsumDiff", "GetCurrentComm", "SkbLoadBytes"], written.Select(s => s.Name).Order());
        foreach (var stub in written)
        {
            var helper = HelperTable.FindByMethodName(stub.Name);
            Assert.True(helper is not null, $"Bpf.{stub.Name} is not a helper");
            Assert.Equal(Scalars[helper!.ReturnType], stub.ReturnType);
            Assert.All(stub.GetGenericArguments(), t => Assert.Contains(typeof(System.ValueType), new[] { t.BaseType }));

            // The helper's pointers are the stub's by-reference parameters, its sizes are not parameters (the type has them), and what is left is the same.
            // The context ("const void *skb" for skb_load_bytes) is a parameter of its own type, not a buffer.
            bool IsContext(string p) => p.EndsWith(" *skb", StringComparison.Ordinal);
            var context = helper.Parameters.Where(IsContext).Select(_ => typeof(Nbpf.Kernel.SkBuffContext));
            var pointers = helper.Parameters.Count(p => p.Contains('*') && !IsContext(p));
            var sizes = helper.Parameters.Count(p => !p.Contains('*') && (p.Contains("size") || p.EndsWith(" len", StringComparison.Ordinal)));
            var rest = helper.Parameters.Where(p => !p.Contains('*') && !p.Contains("size") && !p.EndsWith(" len", StringComparison.Ordinal)).Select(p => Scalars[p[..p.LastIndexOf(' ')]]);
            var byRef = stub.GetParameters().Count(p => p.ParameterType.IsByRef);
            Assert.Equal(context.Count() + pointers + sizes + rest.Count(), helper.Parameters.Length);
            Assert.InRange(byRef, 1, pointers);
            Assert.Equal(context.Concat(rest), stub.GetParameters().Where(p => !p.ParameterType.IsByRef).Select(p => p.ParameterType));
        }
    }

    [Fact]
    public void Every_helper_with_integer_arguments_and_result_has_a_stub()
    {
        var stubs = Stubs.Select(s => s.Name).ToHashSet();
        var expressible = HelperTable.All.Where(h =>
            (h.ReturnType == "void" || Scalars.ContainsKey(h.ReturnType))
            && h.Parameters.All(IsExpressibleParameter));

        Assert.Empty(expressible.Select(h => h.MethodName).Except(stubs.Concat(TypedStubs.Select(s => s.Name))));
    }

    // ------------------------------------------------------------ the probe data

    [Fact]
    public void The_probe_data_in_the_table_is_what_is_checked_in_under_eng_helper_probes()
    {
        var files = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "HelperProbes"), "*.txt").Order().ToList();
        Assert.NotEmpty(files);
        Assert.Equal(files.Select(Path.GetFileNameWithoutExtension), HelperTable.Probed.Select(k => k.Release).Order());

        foreach (var file in files)
        {
            var release = Path.GetFileNameWithoutExtension(file);
            Assert.True(KernelVersion.TryParse(release, out var version));
            var expected = ProbeFile.Parse(release, version, File.ReadAllText(file));
            var actual = HelperTable.Probed.Single(k => k.Release == release);

            Assert.Equal(version, actual.Version);
            Assert.Equal(expected.Available.Keys.Order(), actual.Available.Keys.Order());
            foreach (var type in expected.Available.Keys)
                Assert.True(expected.Available[type].SetEquals(actual.Available[type]), $"{release} {type}: HelperPrograms.g.cs is out of date; rerun dotnet run eng/gen-helpers.cs");
        }
    }

    [Fact]
    public void No_probe_finds_a_helper_before_its_release()
    {
        // The measured kernels against the headers: a helper cannot load on a kernel older than its release.
        foreach (var kernel in HelperTable.Probed)
            foreach (var (type, ids) in kernel.Available)
                foreach (var id in ids)
                {
                    var helper = HelperTable.Find(id);
                    Assert.True(helper is not null, $"{kernel.Release} {type}: helper {id} is not in the table");
                    Assert.True(helper!.Since <= kernel.Version, $"{kernel.Release} {type}: {helper.KernelName} loads, but the table dates it to {helper.Since}");
                }
    }

    // ------------------------------------------------------------ the decisions

    private static HelperDecision Decide(string kernelName, ProgramKind kind, int major, int minor) =>
        HelperAvailability.Decide(HelperTable.FindByKernelName(kernelName)!, kind, new KernelVersion(major, minor));

    [Fact]
    public void A_helper_newer_than_the_target_needs_its_release()
    {
        var decision = Decide("bpf_ktime_get_tai_ns", ProgramKind.Xdp, 5, 15);
        Assert.Equal((HelperVerdict.TooNew, new KernelVersion(6, 1)), (decision.Verdict, decision.Needs));

        Assert.Equal(HelperVerdict.Allowed, Decide("bpf_ktime_get_tai_ns", ProgramKind.Xdp, 6, 1).Verdict);
        Assert.Equal(HelperVerdict.Allowed, Decide("bpf_ktime_get_coarse_ns", ProgramKind.Xdp, 5, 15).Verdict);
        Assert.Equal(HelperVerdict.TooNew, Decide("bpf_ktime_get_coarse_ns", ProgramKind.Xdp, 5, 10).Verdict);
    }

    [Fact]
    public void A_helper_the_measured_kernels_refuse_for_the_program_type_is_refused_where_they_speak()
    {
        // bpf_redirect_peer is for tc programs: neither 6.8 nor 6.18 lets XDP call it.
        Assert.Equal(HelperVerdict.WrongProgramType, Decide("bpf_redirect_peer", ProgramKind.Xdp, 6, 8).Verdict);
        Assert.Equal(HelperVerdict.WrongProgramType, Decide("bpf_redirect_peer", ProgramKind.Xdp, 6, 18).Verdict);

        // bpf_ktime_get_coarse_ns is not for tracing programs, though XDP may call it.
        Assert.Equal(HelperVerdict.WrongProgramType, Decide("bpf_ktime_get_coarse_ns", ProgramKind.Tracepoint, 6, 8).Verdict);
        Assert.Equal(HelperVerdict.WrongProgramType, Decide("bpf_ktime_get_coarse_ns", ProgramKind.Kprobe, 6, 18).Verdict);
        Assert.Equal(HelperVerdict.Allowed, Decide("bpf_ktime_get_coarse_ns", ProgramKind.Xdp, 6, 8).Verdict);
    }

    [Fact]
    public void A_helper_refused_on_one_measured_kernel_and_allowed_on_a_newer_one_needs_the_newer()
    {
        // XDP may call bpf_get_current_pid_tgid on 6.18 but not on 6.8.
        var decision = Decide("bpf_get_current_pid_tgid", ProgramKind.Xdp, 6, 8);
        Assert.Equal((HelperVerdict.NeedsNewerKernel, new KernelVersion(6, 18)), (decision.Verdict, decision.Needs));
        Assert.Contains("6.8.12", decision.Detail);
        Assert.Contains("6.18.64", decision.Detail);

        Assert.Equal(HelperVerdict.Allowed, Decide("bpf_get_current_pid_tgid", ProgramKind.Xdp, 6, 18).Verdict);
        // Between 6.8 and 6.18 nobody measured: the compiler does not guess.
        Assert.Equal(HelperVerdict.NeedsNewerKernel, Decide("bpf_get_current_pid_tgid", ProgramKind.Xdp, 6, 12).Verdict);
    }

    [Fact]
    public void Below_the_oldest_measured_kernel_the_compiler_makes_no_claim_about_program_types()
    {
        // 5.15 is the oldest kernel measured: for an older target only the release dates are known, and a wrong error
        // blocks a valid program where the verifier would have said.
        Assert.Equal(HelperVerdict.Allowed, Decide("bpf_redirect_peer", ProgramKind.Xdp, 5, 10).Verdict);
        Assert.Equal(HelperVerdict.Allowed, Decide("bpf_get_current_pid_tgid", ProgramKind.Xdp, 5, 4).Verdict);
        Assert.Equal(HelperVerdict.TooNew, Decide("bpf_ktime_get_coarse_ns", ProgramKind.Xdp, 5, 10).Verdict);
    }

    [Fact]
    public void The_floor_5_15_speaks_for_the_program_types_it_was_measured_on()
    {
        // Read from the 5.15.227 probe: what XDP programs may call there is a good deal less than on 6.8.
        Assert.Equal(HelperVerdict.WrongProgramType, Decide("bpf_redirect_peer", ProgramKind.Xdp, 5, 15).Verdict);
        Assert.Equal(HelperVerdict.WrongProgramType, Decide("bpf_ktime_get_coarse_ns", ProgramKind.Tracepoint, 5, 15).Verdict);

        // bpf_get_current_ancestor_cgroup_id (5.7) is refused to XDP on 5.15 and allowed on 6.8: a program that calls it needs 6.8.
        var ancestor = Decide("bpf_get_current_ancestor_cgroup_id", ProgramKind.Xdp, 5, 15);
        Assert.Equal((HelperVerdict.NeedsNewerKernel, new KernelVersion(6, 8)), (ancestor.Verdict, ancestor.Needs));
        Assert.Contains("5.15.227", ancestor.Detail);
        Assert.Contains("6.8.12", ancestor.Detail);
        Assert.Equal(HelperVerdict.Allowed, Decide("bpf_get_current_ancestor_cgroup_id", ProgramKind.Xdp, 6, 8).Verdict);

        // bpf_get_current_pid_tgid is allowed to XDP only from 6.18 among the kernels measured.
        Assert.Equal(new KernelVersion(6, 18), Decide("bpf_get_current_pid_tgid", ProgramKind.Xdp, 5, 15).Needs);

        // bpf_redirect, which a program does use, is allowed to XDP on every kernel measured.
        Assert.Equal(HelperVerdict.Allowed, Decide("bpf_redirect", ProgramKind.Xdp, 5, 15).Verdict);
    }

    [Fact]
    public void A_kernel_older_than_a_helper_says_nothing_about_which_programs_may_call_it()
    {
        // bpf_ktime_get_tai_ns arrived in 6.1; the 5.15 probe does not have it for any program type, which tells nothing.
        // Without this a 6.1 target would be told "needs 6.8" for a helper 6.1 has.
        Assert.Equal(HelperVerdict.Allowed, Decide("bpf_ktime_get_tai_ns", ProgramKind.Xdp, 6, 1).Verdict);
        Assert.Equal(HelperVerdict.Allowed, Decide("bpf_ktime_get_tai_ns", ProgramKind.Xdp, 6, 8).Verdict);
        Assert.Equal(HelperVerdict.TooNew, Decide("bpf_ktime_get_tai_ns", ProgramKind.Xdp, 5, 15).Verdict);
    }

    [Fact]
    public void Tracing_programs_have_no_program_type_data_and_only_the_release_is_checked()
    {
        Assert.Null(HelperAvailability.ProbeTypeOf(ProgramKind.Fentry));
        Assert.Equal(HelperVerdict.Allowed, Decide("bpf_redirect_peer", ProgramKind.Fentry, 6, 8).Verdict);
        Assert.Equal(HelperVerdict.TooNew, Decide("bpf_ktime_get_tai_ns", ProgramKind.Fentry, 5, 15).Verdict);
    }

    [Fact]
    public void The_decision_follows_the_data_it_is_given()
    {
        var helper = HelperTable.FindByKernelName("bpf_ktime_get_ns")!;
        var kernels = new[]
        {
            new ProbedKernel("5.15.0", new(5, 15), new Dictionary<string, IReadOnlySet<int>> { ["Xdp"] = new HashSet<int>() }),
            new ProbedKernel("6.1.0", new(6, 1), new Dictionary<string, IReadOnlySet<int>> { ["Xdp"] = new HashSet<int> { helper.Id } }),
        };

        // Refused on 5.15 and allowed on 6.1: at 5.15 it needs 6.1; from 6.1 it is fine.
        Assert.Equal((HelperVerdict.NeedsNewerKernel, new KernelVersion(6, 1)), Pair(HelperAvailability.Decide(helper, ProgramKind.Xdp, new(5, 15), kernels)));
        Assert.Equal(HelperVerdict.Allowed, HelperAvailability.Decide(helper, ProgramKind.Xdp, new(6, 1), kernels).Verdict);
        Assert.Equal(HelperVerdict.Allowed, HelperAvailability.Decide(helper, ProgramKind.Xdp, new(7, 0), kernels).Verdict);

        // Refused on every kernel measured: wrong for the type, wherever they speak.
        var never = new[] { kernels[0] };
        Assert.Equal(HelperVerdict.WrongProgramType, HelperAvailability.Decide(helper, ProgramKind.Xdp, new(5, 15), never).Verdict);
        Assert.Equal(HelperVerdict.WrongProgramType, HelperAvailability.Decide(helper, ProgramKind.Xdp, new(6, 6), never).Verdict);

        static (HelperVerdict, KernelVersion?) Pair(HelperDecision d) => (d.Verdict, d.Needs);
    }

    [Fact]
    public void A_hook_nobody_measured_is_not_refused_for_what_another_hook_may_not_call()
    {
        var helper = HelperTable.FindByKernelName("bpf_setsockopt")!;
        ProbedKernel Kernel(params (string Name, int[] Ids)[] lines) => new("5.15.0", new(5, 15), lines.ToDictionary(l => l.Name, l => (IReadOnlySet<int>)l.Ids.ToHashSet()));
        HelperVerdict At(string section, ProbedKernel kernel) => HelperAvailability.Decide(helper, ProgramKind.CgroupSockopt, new(5, 15), [kernel], section).Verdict;

        // A probe file from before hooks were measured apart has the type's line alone, measured on getsockopt.
        var old = Kernel(("CgroupSockopt", []));
        Assert.Equal(HelperVerdict.WrongProgramType, At("cgroup/getsockopt", old));
        Assert.Equal(HelperVerdict.Allowed, At("cgroup/setsockopt", old));

        Assert.Equal(HelperVerdict.Allowed, At("cgroup/setsockopt", Kernel(("CgroupSockopt", []), ("CgroupSockopt/setsockopt", [helper.Id]))));
        Assert.Equal(HelperVerdict.WrongProgramType, At("cgroup/setsockopt", Kernel(("CgroupSockopt", []), ("CgroupSockopt/setsockopt", []))));

        // And with the recorded files, whichever they have: the kernel lets this hook call it.
        Assert.Equal(HelperVerdict.Allowed, HelperAvailability.Decide(helper, ProgramKind.CgroupSockopt, new(5, 15), section: "cgroup/setsockopt").Verdict);
    }

    [Fact]
    public void The_compiler_and_the_probe_name_a_hooks_measurements_alike()
    {
        foreach (var (kind, type, sections) in new[]
        {
            (ProgramKind.CgroupSockAddr, BpfProgType.CgroupSockAddr, ProgramTypes.CgroupSockAddrSections),
            (ProgramKind.CgroupSockopt, BpfProgType.CgroupSockopt, ProgramTypes.CgroupSockoptSections),
        })
        {
            Assert.Equal(sections.Length, KernelFeatures.HelperHooks(type).Count);
            foreach (var section in sections)
                Assert.Equal(KernelFeatures.HelperProbeName(type, CgroupAttachment.ParseSection(section)!.Value), HelperAvailability.ProbeTypeOf(kind, section));
        }
    }

    [Fact]
    public void Kernel_versions_parse_and_compare()
    {
        Assert.True(KernelVersion.TryParse("5.15.227", out var a));
        Assert.True(KernelVersion.TryParse("6.8.12-nbpf", out var b));
        Assert.Equal(new KernelVersion(5, 15), a);
        Assert.Equal(new KernelVersion(6, 8), b);
        Assert.True(a < b && new KernelVersion(5, 4) < a && new KernelVersion(5, 15) < new KernelVersion(5, 100));
        Assert.False(KernelVersion.TryParse("5", out _));
        Assert.False(KernelVersion.TryParse("x.y", out _));
        Assert.Equal("5.15", a.ToString());
    }
}
