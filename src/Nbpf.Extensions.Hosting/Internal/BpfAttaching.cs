using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;

namespace Nbpf.Extensions.Hosting.Internal;

/// <summary>Attaching a program as the options say, by the kind of program it is, and naming what it is attached to.</summary>
internal static class BpfAttaching
{
    /// <summary>Whether the options ask for the program to be attached.</summary>
    internal static bool Wanted(BpfProgramOptions options) =>
        options.Attach ?? (options.Interface is not null || options.Cgroup is not null || options.NetworkNamespace is not null || options.LinkPinPath is not null);

    private enum Kind { Xdp, Tc, Netkit, Cgroup, Tracepoint, Kprobe, Uprobe, KprobeMulti, UprobeMulti, Usdt, RawTracepoint, Tracing, Freplace, FlowDissector, SkLookup }

    private static Kind? KindOf(BpfProgram program)
    {
        var section = program.SectionName ?? "";
        bool Is(string name) => section == name || section.StartsWith(name + "/", StringComparison.Ordinal);
        return program.Type switch
        {
            BpfProgType.Xdp when section is not ("xdp/devmap" or "xdp/cpumap" or "xdp.frags/devmap" or "xdp.frags/cpumap") => Kind.Xdp,
            BpfProgType.SchedCls => Is("netkit") ? Kind.Netkit : Kind.Tc,
            BpfProgType.CgroupSkb or BpfProgType.CgroupSock or BpfProgType.CgroupSockAddr or BpfProgType.CgroupDevice or BpfProgType.CgroupSysctl
                or BpfProgType.SockOps or BpfProgType.CgroupSockopt => Kind.Cgroup,
            BpfProgType.Lsm => program.CgroupAttachType == CgroupAttachType.LsmCgroup ? Kind.Cgroup : Kind.Tracing,
            BpfProgType.Tracepoint => Kind.Tracepoint,
            BpfProgType.Kprobe =>
                Is("kprobe") || Is("kretprobe") ? Kind.Kprobe
                : Is("uprobe") || Is("uretprobe") ? Kind.Uprobe
                : Is("kprobe.multi") || Is("kretprobe.multi") || Is("kprobe.session") ? Kind.KprobeMulti
                : Is("uprobe.multi") || Is("uretprobe.multi") || Is("uprobe.session") ? Kind.UprobeMulti
                : Is("usdt") ? Kind.Usdt
                : null,
            BpfProgType.RawTracepoint or BpfProgType.RawTracepointWritable => Kind.RawTracepoint,
            BpfProgType.Tracing when program.TracingTarget?.AttachType != TracingAttachType.Iterator => Kind.Tracing,
            BpfProgType.Ext => Kind.Freplace,
            BpfProgType.FlowDissector => Kind.FlowDissector,
            BpfProgType.SkLookup => Kind.SkLookup,
            _ => null,
        };
    }

    /// <summary>
    /// Attaches the program. <paramref name="key"/> is the configuration key of the program's options; what is wrong is said with the key that holds it.
    /// </summary>
    internal static BpfAttachment Attach(string name, BpfProgram program, BpfProgramOptions options, string key)
    {
        if (KindOf(program) is not { } kind)
            throw new BpfStartException(key,
                $"Program '{name}' ({program.SectionName ?? program.Type.ToString()}) cannot be attached from options: attach it in code, with " +
                "Attach(skeleton => ...) on the builder, or not at all.");
        Applicable(name, kind, options, key);

        string Require(string? value, string option, string what) =>
            value is { Length: > 0 } ? value : throw new BpfStartException($"{key}:{option}", $"Program '{name}' attaches to {what}: set {option}.");
        T Mechanism<T>() where T : struct, Enum =>
            options.Mechanism is { } text ? BpfConfiguration.Named<T>($"{key}:Mechanism", text) : default; // every one's Auto is 0
        T? Direction<T>() where T : struct, Enum =>
            options.Direction is { } text ? BpfConfiguration.Named<T>($"{key}:Direction", text) : null;

        var target = kind is Kind.Xdp or Kind.Tc or Kind.Netkit ? "Interface" : kind == Kind.Cgroup ? "Cgroup" : null;
        try
        {
            switch (kind)
            {
                case Kind.Xdp:
                    return program.AttachXdp(Require(options.Interface, "Interface", "a network interface"),
                        options.Mode ?? XdpAttachMode.Default, Mechanism<XdpAttachMechanism>());
                case Kind.Tc:
                {
                    var device = Require(options.Interface, "Interface", "a network interface");
                    return Direction<TcAttachType>() is { } direction
                        ? program.AttachTc(device, direction, Mechanism<TcAttachMechanism>())
                        : program.AttachTc(device, Mechanism<TcAttachMechanism>());
                }
                case Kind.Netkit:
                {
                    var device = Require(options.Interface, "Interface", "a netkit device");
                    return Direction<NetkitAttachType>() is { } end ? program.AttachNetkit(device, end) : program.AttachNetkit(device);
                }
                case Kind.Cgroup:
                {
                    var cgroup = Require(options.Cgroup, "Cgroup", "a cgroup v2 directory");
                    return options.AttachType is { } hook
                        ? program.AttachCgroup(cgroup, hook, Mechanism<CgroupAttachMechanism>())
                        : program.AttachCgroup(cgroup, Mechanism<CgroupAttachMechanism>());
                }
                case Kind.Tracepoint: return program.AttachTracepoint(Mechanism<PerfEventAttachMechanism>());
                case Kind.Kprobe: return program.AttachKprobe(Mechanism<PerfEventAttachMechanism>());
                case Kind.Uprobe: return program.AttachUprobe(Mechanism<PerfEventAttachMechanism>());
                case Kind.KprobeMulti: return program.AttachKprobeMulti(Mechanism<MultiProbeMechanism>());
                case Kind.UprobeMulti: return program.AttachUprobeMulti(Mechanism<MultiProbeMechanism>());
                case Kind.Usdt: return program.AttachUsdt(mechanism: Mechanism<MultiProbeMechanism>());
                case Kind.RawTracepoint: return program.AttachRawTracepoint();
                case Kind.Tracing: return program.AttachTracing();
                case Kind.Freplace: return program.AttachFreplace();
                case Kind.FlowDissector: return program.AttachFlowDissector(options.NetworkNamespace, Mechanism<TargetAttachMechanism>());
                case Kind.SkLookup: return program.AttachSkLookup(options.NetworkNamespace);
                default: throw new InvalidOperationException($"No way to attach a {kind} program.");
            }
        }
        catch (Exception e) when (e is not BpfStartException)
        {
            var at = target is null ? key : $"{key}:{target}";
            var where = target == "Interface" ? $" to '{options.Interface}'" : target == "Cgroup" ? $" to '{options.Cgroup}'" : "";
            throw new BpfStartException(at, $"Program '{name}' could not be attached{where}: {e.Message}", e);
        }
    }

    /// <summary>An option the kind of program has no use for is a mistake, and refused.</summary>
    private static void Applicable(string name, Kind kind, BpfProgramOptions options, string key)
    {
        void Refuse(bool set, string option)
        {
            if (set)
                throw new BpfStartException($"{key}:{option}", $"{option} does not apply to program '{name}', a {kind} program.");
        }

        Refuse(options.Interface is not null && kind is not (Kind.Xdp or Kind.Tc or Kind.Netkit), "Interface");
        Refuse(options.Cgroup is not null && kind != Kind.Cgroup, "Cgroup");
        Refuse(options.NetworkNamespace is not null && kind is not (Kind.FlowDissector or Kind.SkLookup), "NetworkNamespace");
        Refuse(options.Mode is not null && kind != Kind.Xdp, "Mode");
        Refuse(options.Direction is not null && kind is not (Kind.Tc or Kind.Netkit), "Direction");
        Refuse(options.AttachType is not null && kind != Kind.Cgroup, "AttachType");
        Refuse(options.Mechanism is not null && kind is Kind.Netkit or Kind.RawTracepoint or Kind.Tracing or Kind.Freplace or Kind.SkLookup, "Mechanism");
    }

    /// <summary>What an attachment is on, in words.</summary>
    internal static string Describe(BpfAttachment attachment) => attachment switch
    {
        XdpAttachment xdp => $"interface {xdp.InterfaceName} (XDP)",
        TcAttachment tc => $"interface {tc.InterfaceName} (tc {tc.AttachType.ToString().ToLowerInvariant()})",
        NetkitAttachment netkit => $"netkit device {netkit.InterfaceName} ({netkit.AttachType.ToString().ToLowerInvariant()})",
        CgroupAttachment cgroup => $"cgroup {cgroup.CgroupPath} ({cgroup.AttachType})",
        TracepointAttachment tracepoint => $"tracepoint {tracepoint.Category}/{tracepoint.Name}",
        KprobeAttachment kprobe => $"{(kprobe.IsReturnProbe ? "kretprobe" : "kprobe")} {kprobe.Function}",
        UprobeAttachment uprobe => $"{(uprobe.IsReturnProbe ? "uretprobe" : "uprobe")} {uprobe.BinaryPath}:{uprobe.Function}",
        KprobeMultiAttachment multi => $"{multi.Functions.Count} kernel function(s)",
        UprobeMultiAttachment multi => $"functions of {multi.BinaryPath}",
        UsdtAttachment usdt => $"USDT probe {usdt.Provider}:{usdt.Name} of {usdt.BinaryPath}",
        TargetAttachment target => target.Target,
        LwtAttachment lwt => $"the route to {lwt.Destination} through {lwt.InterfaceName}",
        _ => attachment.GetType().Name.Replace("Attachment", "", StringComparison.Ordinal),
    };
}
