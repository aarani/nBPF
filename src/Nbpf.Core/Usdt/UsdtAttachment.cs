using System.Globalization;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;

namespace Nbpf.Core;

/// <summary>
/// A kprobe-type program attached to a USDT probe (a <c>DTRACE_PROBE</c> of <c>sys/sdt.h</c>) of an executable or shared library: a uprobe at every
/// place the probe was compiled into, with the probe's semaphore counted up, and the argument descriptions of each place where the program reads them.
/// <see cref="Dispose"/> detaches it.
/// </summary>
/// <remarks>
/// One uprobe_multi link where the program was loaded for one (Linux 6.6), and a uprobe for each place otherwise. Before Linux 5.15, which has
/// no BPF cookies, a program finds a probe's arguments by the address it was hit at, so a shared library or position-independent executable can
/// only be probed in one process.
/// </remarks>
public sealed class UsdtAttachment : BpfAttachment
{
    private readonly BpfLinkHandle? _link;
    private readonly IReadOnlyList<UprobeAttachment> _probes;
    private readonly UsdtMaps? _maps;
    private readonly IReadOnlyList<int> _specs;
    private readonly IReadOnlyList<ulong> _addresses;
    private bool _disposed;

    /// <summary>The probed binary, as an absolute path.</summary>
    public string BinaryPath { get; }

    /// <summary>The probe's provider.</summary>
    public string Provider { get; }

    /// <summary>The probe's name.</summary>
    public string Name { get; }

    /// <summary>The file offsets in <see cref="BinaryPath"/> of the places the probe is at.</summary>
    public IReadOnlyList<ulong> FileOffsets { get; }

    /// <summary>The one process the probe fires in, or null for every process.</summary>
    public int? ProcessId { get; }

    /// <summary>The value the program reads as its USDT cookie.</summary>
    public ulong Cookie { get; }

    /// <summary>How the program was attached: never <see cref="MultiProbeMechanism.Auto"/>.</summary>
    public MultiProbeMechanism Mechanism { get; }

    internal override BpfLinkHandle? LinkHandle => _link ?? (_probes.Count == 1 ? _probes[0].LinkHandle : null);

    private protected override string WhyNotPinnable => _probes.Count == 1
        ? PerfEventAttach.NotPinnable
        : "This probe is at several places, each with a uprobe of its own, so there is no one link to pin. On Linux 6.6 or newer one link holds them all.";

    private UsdtAttachment(
        string binaryPath, string provider, string name, IReadOnlyList<ulong> offsets, int? processId, ulong cookie, MultiProbeMechanism mechanism,
        BpfLinkHandle? link, IReadOnlyList<UprobeAttachment> probes, UsdtMaps? maps, IReadOnlyList<int> specs, IReadOnlyList<ulong> addresses)
    {
        BinaryPath = binaryPath;
        Provider = provider;
        Name = name;
        FileOffsets = offsets;
        ProcessId = processId;
        Cookie = cookie;
        Mechanism = mechanism;
        _link = link;
        _probes = probes;
        _maps = maps;
        _specs = specs;
        _addresses = addresses;
    }

    internal static UsdtAttachment Attach(
        BpfProgram program, string binaryPath, string provider, string name, int? processId, ulong cookie, MultiProbeMechanism mechanism)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentException.ThrowIfNullOrEmpty(binaryPath);
        ArgumentException.ThrowIfNullOrEmpty(provider);
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (program.Type != BpfProgType.Kprobe)
            throw new ArgumentException($"Only kprobe-type programs can be attached to USDT probes; this one is {program.Type}.", nameof(program));
        if (!Enum.IsDefined(mechanism))
            throw new ArgumentOutOfRangeException(nameof(mechanism), mechanism, "Not a multi-probe mechanism.");
        if (processId is <= 0)
            throw new ArgumentOutOfRangeException(nameof(processId), processId, "A process id is positive; pass null for every process.");
        if (program.LoadedForMulti is not { } multiProgram)
            throw new InvalidOperationException(
                "A program opened from a pin has not the maps that a USDT program reads its arguments by: attach it where its object was loaded.");
        var maps = program.Usdt;
        if (maps is null && cookie != 0)
            throw new ArgumentException(
                $"A USDT cookie is read from the program's {UsdtMaps.SpecsMap} map, and this program's object has none.", nameof(cookie));
        if (mechanism == MultiProbeMechanism.Link && !multiProgram)
            throw KernelFeatures.Running.HasAttachFeature(BpfAttachFeature.UprobeMulti)
                ? new InvalidOperationException("This program was not loaded for a uprobe_multi link: load it from a usdt section (or BpfProgram.LoadUprobeMulti).")
                : KernelFeatureCatalog.Unsupported(BpfAttachFeature.UprobeMulti, errno: 22);
        if (mechanism == MultiProbeMechanism.PerProbe && multiProgram)
            throw new InvalidOperationException("The kernel attaches a program loaded for a uprobe_multi link with nothing else.");

        var path = ProbeBinary.Resolve(binaryPath);
        var probe = UsdtNotes.Read(path, provider, name);
        var offsets = probe.Locations.Select(l => l.FileOffset).ToArray();

        var specs = new List<int>();
        var addresses = new List<ulong>();
        try
        {
            var idOfLocation = maps is null ? null : Describe(maps, probe, path, processId, cookie, specs, addresses);
            if (multiProgram)
            {
                var semaphores = probe.Locations.Select(l => l.SemaphoreOffset).ToArray();
                int result = BpfSyscall.TryCreateUprobeMultiLink(
                    program.Handle, path, offsets, semaphores.Any(s => s != 0) ? semaphores : null,
                    idOfLocation?.Select(id => (ulong)id).ToArray(), returnProbe: false, processId ?? 0);
                if (result >= 0)
                {
                    var link = new BpfLinkHandle();
                    link.SetFd(result);
                    return new UsdtAttachment(path, provider, name, offsets, processId, cookie, MultiProbeMechanism.Link, link, [], maps, specs, addresses);
                }

                throw UprobeMultiAttachment.LinkError(-result, path, processId);
            }

            var cookies = maps is not null && Externs.HasBpfCookie;
            var probes = new List<UprobeAttachment>(offsets.Length);
            try
            {
                for (var i = 0; i < offsets.Length; i++)
                    probes.Add(UprobeAttachment.Attach(
                        program, path, function: null, offsets[i], isReturnProbe: false, processId, PerfEventAttachMechanism.Auto,
                        cookies ? (ulong)idOfLocation![i] : null, probe.Locations[i].SemaphoreOffset, report: false).Of(program));
            }
            catch
            {
                foreach (var attached in probes)
                    attached.Dispose();
                throw;
            }

            if (mechanism == MultiProbeMechanism.Auto)
                program.Report(BpfFallbackKind.ProbePerFunction,
                    $"{program.Described} is attached with a uprobe for each of the {offsets.Length} places of {provider}:{name}, not with one uprobe_multi link (Linux 6.6).");
            if (maps is not null && !Externs.HasBpfCookie)
                program.Report(BpfFallbackKind.UsdtWithoutCookies,
                    $"{program.Described} finds the arguments of {provider}:{name} by the probe's address, as this kernel has no BPF cookies (Linux 5.15).");

            return new UsdtAttachment(path, provider, name, offsets, processId, cookie, MultiProbeMechanism.PerProbe, null, probes, maps, specs, addresses);
        }
        catch
        {
            Forget(maps, specs, addresses);
            throw;
        }
    }

    /// <summary>
    /// Puts the argument description of every location in the specs map, one for each way the arguments are laid out, and returns the spec id of
    /// each location. Without BPF cookies the ids are recorded by address too.
    /// </summary>
    private static int[] Describe(
        UsdtMaps maps, UsdtProbe probe, string path, int? processId, ulong cookie, List<int> specs, List<ulong> addresses)
    {
        var byCookie = Externs.HasBpfCookie;
        if (!byCookie && !probe.IsFixedAddress && processId is null)
            throw new BpfFeatureUnsupportedException(
                "attaching a USDT probe of a shared library or position-independent executable to every process (BPF cookies; give a process id instead)",
                "5.15", errno: 22);

        var btf = new Lazy<Nbpf.Btf.IBtfTypeGraph>(() => KernelBtf.TryLoadVmlinux(out var vmlinux)
            ? vmlinux
            : throw new BpfFeatureUnsupportedException(
                $"kernel BTF ({KernelBtf.VmlinuxPath}, CONFIG_DEBUG_INFO_BTF), which says where the registers of USDT arguments are", errno: 2));
        var mappings = byCookie || probe.IsFixedAddress ? null : Mappings(processId!.Value, path);

        var ids = new int[probe.Locations.Count];
        var known = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < ids.Length; i++)
        {
            var location = probe.Locations[i];
            if (!known.TryGetValue(location.Arguments, out var id))
            {
                var arguments = UsdtArguments.Parse(location.Arguments, probe.Machine);
                id = maps.Add(UsdtArguments.Spec(
                    maps.Layout, arguments, cookie, register => UsdtArguments.RegisterOffset(btf.Value, probe.Machine, register)));
                specs.Add(id);
                known.Add(location.Arguments, id);
            }

            ids[i] = id;
            if (byCookie)
                continue;

            var address = location.Address;
            if (mappings is not null)
            {
                var mapping = mappings.FirstOrDefault(m => location.FileOffset >= m.Offset && location.FileOffset - m.Offset < m.End - m.Start);
                if (mapping.End == 0)
                    throw new InvalidOperationException($"Process {processId} has not mapped the code of '{path}' that the probe is in.");
                address = mapping.Start - mapping.Offset + location.FileOffset;
            }

            maps.AddAddress(address, id);
            addresses.Add(address);
        }

        return ids;
    }

    /// <summary>The executable mappings of <paramref name="path"/> in a process.</summary>
    private static List<(ulong Start, ulong End, ulong Offset)> Mappings(int processId, string path)
    {
        var resolved = Libc.RealPath(path);
        var mappings = new List<(ulong, ulong, ulong)>();
        var file = string.Create(CultureInfo.InvariantCulture, $"/proc/{processId}/maps");
        if (!File.Exists(file))
            throw new BpfException($"There is no process {processId}.", errno: 3);
        foreach (var line in File.ReadLines(file))
        {
            var fields = line.Split(' ', 6, StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length < 6 || fields[1].Length < 3 || fields[1][2] != 'x' || fields[5].TrimStart() != resolved)
                continue;
            var range = fields[0].Split('-');
            mappings.Add((Hex(range[0]), Hex(range[1]), Hex(fields[2])));
        }

        return mappings;

        static ulong Hex(string text) => ulong.Parse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
    }

    private static void Forget(UsdtMaps? maps, IReadOnlyList<int> specs, IReadOnlyList<ulong> addresses)
    {
        if (maps is null)
            return;
        foreach (var address in addresses)
            maps.RemoveAddress(address);
        foreach (var spec in specs)
            maps.Release(spec);
    }

    /// <summary>What the kernel says of the one link, or of every probe.</summary>
    public override BpfAttachmentState QueryState() =>
        _disposed ? BpfAttachmentState.Detached : _link is not null ? LinkState(_link) : StateOfAll(_probes);

    /// <summary>Detaches the program from the probe, unless the attachment is pinned.</summary>
    public override void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _link?.Dispose();
        foreach (var probe in _probes)
            probe.Dispose();
        // A pinned link goes on running the program, which goes on reading its specs: their ids stay taken.
        if (PinnedPath is null)
            Forget(_maps, _specs, _addresses);
    }

    /// <summary>The binary and probe a <c>usdt/&lt;path&gt;:&lt;provider&gt;:&lt;name&gt;</c> section names, as libbpf reads it.</summary>
    internal static (string Path, string Provider, string Name) ParseSection(string sectionName)
    {
        if (sectionName.StartsWith("usdt/", StringComparison.Ordinal))
        {
            var parts = sectionName["usdt/".Length..].Split(':');
            if (parts.Length == 3 && parts.All(p => p.Length > 0))
                return (parts[0], parts[1], parts[2]);
        }

        throw new InvalidOperationException(
            $"Section '{sectionName}' doesn't name a USDT probe; expected 'usdt/<path>:<provider>:<name>'. " +
            "Pass the binary, provider and name to AttachUsdt instead.");
    }
}
