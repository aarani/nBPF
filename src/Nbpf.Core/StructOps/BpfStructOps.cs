using System.Buffers.Binary;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;

namespace Nbpf.Core;

/// <summary>How a struct_ops implementation is registered.</summary>
public enum StructOpsAttachMechanism
{
    /// <summary>A bpf_link where the kernel has struct_ops links (6.4+) for the structure (6.4 and 6.5 link only one they can validate and update);
    /// the map alone otherwise, unless the object asks for a link.</summary>
    Auto = 0,

    /// <summary>A bpf_link (BPF_F_LINK map and BPF_LINK_CREATE, 6.4+): closing it, or the process exiting, unregisters.</summary>
    Link,

    /// <summary>The map alone, the only way before 6.4. The registration belongs to the kernel: it stays after the process exits, even if it crashes,
    /// until the attachment is disposed or the map's element is deleted.</summary>
    Map,
}

/// <summary>
/// An implementation of one of the kernel's interfaces (<c>struct_ops</c>) that an object declares: a TCP congestion control, a sched_ext
/// scheduler. Its programs are loaded with the object; <see cref="Attach"/> registers it with the kernel, under the name its structure gives.
/// </summary>
public sealed class BpfStructOps
{
    private const int EEXIST = 17, EINVAL = 22, EOPNOTSUPP = 95;
    private const uint BpfFLink = 1u << 13;

    private readonly StructOpsLayout _layout;
    private readonly IReadOnlyDictionary<string, BpfProgram> _programs;
    private readonly BpfBtfHandle _btf;

    /// <summary>The variable's name in the object: the class's, for a C# program.</summary>
    public string Name { get; }

    /// <summary>The kernel's structure it implements: <c>tcp_congestion_ops</c>.</summary>
    public string Structure { get; }

    /// <summary>The object declares it in <c>.struct_ops.link</c>, so it is only registered as a link.</summary>
    public bool RequiresLink { get; }

    private readonly Action<BpfFallback>? _onFallback;

    internal BpfStructOps(StructOpsDefinition definition, StructOpsLayout layout, IReadOnlyDictionary<string, BpfProgram> programs, BpfBtfHandle btf,
        Action<BpfFallback>? onFallback = null)
    {
        _onFallback = onFallback;
        Name = definition.Name;
        Structure = definition.Structure;
        RequiresLink = definition.Link;
        _layout = layout;
        _programs = programs;
        _btf = btf;
    }

    /// <summary>
    /// Registers the implementation: a struct_ops map is made of it and, with a link, linked. Dispose the result to unregister. What the kernel
    /// makes of it then is the structure's business: a congestion control can be chosen by sockets, a sched_ext scheduler runs tasks.
    /// </summary>
    public unsafe StructOpsAttachment Attach(StructOpsAttachMechanism mechanism = StructOpsAttachMechanism.Auto)
    {
        if (!Enum.IsDefined(mechanism))
            throw new ArgumentOutOfRangeException(nameof(mechanism), mechanism, "Not a struct_ops attach mechanism.");
        if (mechanism == StructOpsAttachMechanism.Map && RequiresLink)
            throw new ArgumentException($"'{Name}' is declared in .struct_ops.link, which is registered as a link.", nameof(mechanism));

        var value = (byte[])_layout.Value.Clone();
        foreach (var (offset, program, _) in _layout.Functions)
        {
            var handle = _programs[program].Handle;
            ObjectDisposedException.ThrowIf(handle.IsClosed, _programs[program]);
            BinaryPrimitives.WriteUInt64LittleEndian(value.AsSpan(offset), (ulong)handle.Fd);
        }

        ObjectDisposedException.ThrowIf(_btf.IsClosed, this);
        var moduleFd = _layout.Module?.Fd ?? 0; // the object holds it, as it does its own BTF
        MemlockLimit.EnsureRaised();
        var kernelName = Name.Length > 15 ? Name[..15] : Name;
        var link = mechanism != StructOpsAttachMechanism.Map;
        int fd = BpfSyscall.TryCreateStructOpsMap((uint)value.Length, (uint)_layout.ValueTypeId, link ? BpfFLink : 0, kernelName, _btf, moduleFd);
        if (fd < 0 && link && TriesWithoutLink(-fd, mechanism, RequiresLink))
        {
            // Before 6.4 the flag is unknown, and 6.4 refuses it for a structure it cannot link. Whether that is all that is wrong shows without it.
            int plain = BpfSyscall.TryCreateStructOpsMap((uint)value.Length, (uint)_layout.ValueTypeId, 0, kernelName, _btf, moduleFd);
            if (plain >= 0 && (mechanism == StructOpsAttachMechanism.Link || RequiresLink))
            {
                BpfFdHandle.CloseFd(plain);
                throw new BpfFeatureUnsupportedException("struct_ops links (BPF_F_LINK)", "6.4", EINVAL);
            }
            (fd, link) = (plain, false);
        }
        if (fd < 0)
        {
            if (-fd == EINVAL && !KernelFeatures.Running.HasMapType(BpfMapType.StructOps))
                throw KernelFeatureCatalog.Unsupported(BpfMapType.StructOps, -fd);
            throw BpfSyscall.TranslateError(-fd, $"BPF_MAP_CREATE (struct_ops {Structure})");
        }

        var map = new BpfMapHandle();
        map.SetFd(fd);
        try
        {
            ReadOnlySpan<byte> key = stackalloc byte[4];
            int updated = BpfSyscall.TryUpdateElem(map, key, value);
            if (updated < 0)
                throw Refused(-updated, "BPF_MAP_UPDATE_ELEM");

            if (!link)
            {
                if (mechanism == StructOpsAttachMechanism.Auto)
                    _onFallback?.Invoke(new BpfFallback(BpfFallbackKind.StructOpsWithoutLink, Name,
                        $"'{Name}' (struct_ops {Structure}) is registered by its map alone, not with a bpf_link, which this kernel does not have for it " +
                        "(Linux 6.4): the registration stays if this process ends without disposing it."));
                return new StructOpsAttachment(Name, map, null);
            }

            int created = BpfSyscall.TryCreateStructOpsLink(map);
            if (created < 0)
                throw Refused(-created, "BPF_LINK_CREATE");
            var linkHandle = new BpfLinkHandle();
            linkHandle.SetFd(created);
            return new StructOpsAttachment(Name, map, linkHandle);
        }
        catch
        {
            map.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Whether a struct_ops map the kernel refused with BPF_F_LINK, with <paramref name="errno"/>, is asked for again without it. EINVAL is a kernel that does not know the
    /// flag (before 6.4). EOPNOTSUPP is one that cannot link this structure (6.4 and 6.5 ask it for <c>validate</c> and <c>update</c>): where the caller left the
    /// mechanism open and the object asks for no link, the map alone registers it.
    /// </summary>
    internal static bool TriesWithoutLink(int errno, StructOpsAttachMechanism mechanism, bool requiresLink) =>
        errno == EINVAL || (errno == EOPNOTSUPP && mechanism == StructOpsAttachMechanism.Auto && !requiresLink);

    private BpfException Refused(int errno, string operation) => errno switch
    {
        EEXIST => new BpfException(
            $"{operation} (struct_ops {Structure} '{Name}') failed with EEXIST: an implementation is already registered under that name (or, " +
            "for a structure only one can implement, at all).", errno),
        EINVAL => new BpfException(
            $"{operation} (struct_ops {Structure} '{Name}') failed with EINVAL: the kernel refused the structure, for a member it requires " +
            "and does not find, or a value it does not take. The kernel log (dmesg) usually says which.", errno),
        _ => BpfSyscall.TranslateError(errno, $"{operation} (struct_ops {Structure} '{Name}')"),
    };
}

/// <summary>A registered struct_ops implementation. <see cref="Dispose"/> unregisters it.</summary>
public sealed class StructOpsAttachment : BpfAttachment
{
    private readonly BpfLinkHandle? _link;
    private bool _detached;

    /// <summary>The implementation's name in the object.</summary>
    public string Name { get; }

    /// <summary>The struct_ops map that holds it.</summary>
    public BpfMapHandle Map { get; }

    /// <summary>How it was registered: never <see cref="StructOpsAttachMechanism.Auto"/>.</summary>
    public StructOpsAttachMechanism Mechanism => _link is null ? StructOpsAttachMechanism.Map : StructOpsAttachMechanism.Link;

    /// <summary>True for a link that is not pinned, which the kernel drops when this process exits; false for the map alone, whose registration outlives it.</summary>
    public override bool DetachesOnProcessExit => _link is not null && PinnedPath is null;

    internal override BpfLinkHandle? LinkHandle => _link;

    private protected override string WhyNotPinnable =>
        "This implementation is registered by its struct_ops map alone, which already outlives the process: there is no link to pin.";

    internal StructOpsAttachment(string name, BpfMapHandle map, BpfLinkHandle? link)
    {
        Name = name;
        Map = map;
        _link = link;
    }

    /// <summary>A link is asked what it holds; a map alone is asked for the state of its registration.</summary>
    public override unsafe BpfAttachmentState QueryState()
    {
        if (_detached)
            return BpfAttachmentState.Detached;
        if (_link is not null)
            return LinkState(_link);

        // struct bpf_struct_ops_<structure> starts with refcnt and state; BPF_STRUCT_OPS_STATE_INUSE is 1.
        var value = new byte[BpfMapInfo.Read(Map).ValueSize];
        int key = 0;
        fixed (byte* into = value)
        {
            if (!BpfSyscall.LookupElem(Map, &key, into))
                return BpfAttachmentState.Detached;
        }
        return BinaryPrimitives.ReadInt32LittleEndian(value.AsSpan(4)) == 1 ? BpfAttachmentState.Attached : BpfAttachmentState.Detached;
    }

    /// <summary>Not supported: what is registered is a structure of functions, not one program.</summary>
    /// <exception cref="InvalidOperationException">Always.</exception>
    public override void Update(BpfProgram program) => throw new InvalidOperationException(
        "A struct_ops registration is of a whole structure, not of one program: register the new implementation, then dispose this one.");

    public override unsafe void Dispose()
    {
        if (_detached)
            return;
        _detached = true;
        if (_link is not null)
            _link.Dispose();
        else
        {
            int key = 0;
            var result = BpfSyscall.TryDeleteElem(Map, &key);
            // ENOENT and EINPROGRESS: someone else has unregistered it, or is doing so.
            if (result < 0 && -result is not (2 or 115))
                throw BpfSyscall.TranslateMapError(Map, -result, "BPF_MAP_DELETE_ELEM");
        }
        Map.Dispose();
    }
}
