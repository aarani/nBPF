using Microsoft.Extensions.Logging;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;

namespace Nbpf.Extensions.Hosting.Internal;

/// <summary>One registered object, as the host's lifecycle service sees it.</summary>
internal interface IBpfInstance
{
    void Start(CancellationToken cancellationToken);

    void Stop();
}

/// <summary>What the kernel said of one attachment the host made.</summary>
internal sealed record AttachmentStatus(string Program, string Target, BpfAttachmentState State, Exception? Error);

/// <summary>
/// One object of the host: loaded when first asked for (a hosted service's constructor may ask before the host has started anything), attached when the host
/// starts, and detached and unloaded when it stops, or as far as it got when a start fails.
/// </summary>
internal sealed class BpfInstance<TSkeleton>(
    IServiceProvider services, BpfRegistration<TSkeleton> registration, BpfMeter meter, ILoggerFactory loggers) : IBpfInstance, IDisposable
    where TSkeleton : class, IBpfSkeleton<TSkeleton>
{
    /// <summary>What the host has in place: an attachment it made, or the pinned link of an earlier run that it took over.</summary>
    private sealed class Hosted
    {
        public required string Program { get; init; }
        public required string Target { get; init; }
        public BpfAttachment? Attachment { get; init; }
        public BpfLink? Link { get; init; }

        /// <summary>For a taken-over link: whether its program is still on the target.</summary>
        public Func<bool>? OnTarget { get; init; }

        public string? LinkPin { get; set; }
    }

    // Held while the object is loaded, attached or unloaded, and while anything reads it for the host: unloading unmaps memory a read would touch.
    private readonly Lock _gate = new();
    private readonly ILogger _logger = loggers.CreateLogger(Log.Category);
    private readonly List<Hosted> _hosted = [];
    private TSkeleton? _skeleton;
    private BpfOptions? _options;
    private bool _started, _stopped;

    public string ObjectName => TSkeleton.ObjectName;

    private string Key => registration.Key;

    public TSkeleton Skeleton
    {
        get
        {
            lock (_gate)
            {
                Load();
                return _skeleton!;
            }
        }
    }

    public void Start(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_started)
                return;
            try
            {
                Load();
                Attach(cancellationToken);
                foreach (var counter in registration.Counters)
                    counter(this, meter);
                _started = true;
            }
            catch
            {
                Stop();
                throw;
            }
        }
    }

    /// <summary>Reads the loaded object, or says that there is none.</summary>
    public bool TryUse<T>(Func<TSkeleton, T> read, out T value)
    {
        lock (_gate)
        {
            if (_skeleton is null)
            {
                value = default!;
                return false;
            }

            value = read(_skeleton);
            return true;
        }
    }

    /// <summary>Asks the kernel about every attachment; null when the host has not started the object or has stopped it.</summary>
    public IReadOnlyList<AttachmentStatus>? Query()
    {
        lock (_gate)
        {
            if (!_started || _stopped)
                return null;

            return _hosted.Select(hosted =>
            {
                try
                {
                    var state = hosted.Attachment?.QueryState()
                        ?? (hosted.OnTarget!() ? BpfAttachmentState.Attached : BpfAttachmentState.Detached);
                    return new AttachmentStatus(hosted.Program, hosted.Target, state, null);
                }
                catch (Exception e) when (e is BpfException or IOException or UnauthorizedAccessException or ArgumentException)
                {
                    return new AttachmentStatus(hosted.Program, hosted.Target, BpfAttachmentState.Unknown, e);
                }
            }).ToArray();
        }
    }

    // ------------------------------------------------------------ loading

    private void Load()
    {
        if (_skeleton is not null)
            return;
        if (_stopped)
            throw new InvalidOperationException($"{ObjectName} is not loaded: the host has stopped it, or its start failed.");

        try
        {
            _options = registration.Options(services);
            _skeleton = Load(_options);
        }
        catch (BpfStartException e)
        {
            Log.LoadFailed(_logger, ObjectName, e.Message);
            throw;
        }

        Log.Loaded(_logger, ObjectName, _skeleton.Loaded.Programs.Count, _skeleton.Loaded.Maps.Count);
    }

    private TSkeleton Load(BpfOptions options)
    {
        var given = options.Load;
        var constants = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var (name, value) in given?.Constants ?? new Dictionary<string, long>())
            constants[name] = value;

        foreach (var (name, text) in options.Globals)
        {
            var key = $"{Key}:Globals:{name}";
            var constant = TSkeleton.Constants.FirstOrDefault(c => c.Member.Equals(name, StringComparison.OrdinalIgnoreCase))
                ?? TSkeleton.Constants.FirstOrDefault(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                ?? throw new BpfStartException(key, $"{ObjectName} has no read-only global '{name}' that can be set; it has " +
                    (TSkeleton.Constants.Count == 0 ? "none." : $"{string.Join(", ", TSkeleton.Constants.Select(c => c.Member))}."));
            constants[constant.Name] = BpfConfiguration.Constant(key, text, constant.Type);
        }

        // Every pin the options ask for, with the key that asks for it.
        var pins = new List<(string Name, string Path, string Key)>();
        var mapPins = new Dictionary<string, string>(StringComparer.Ordinal);
        var programPins = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (name, path) in given?.MapPinPaths ?? new Dictionary<string, string>())
            mapPins[name] = path;
        foreach (var (name, path) in given?.ProgramPinPaths ?? new Dictionary<string, string>())
            programPins[name] = path;
        foreach (var (name, map) in options.Maps)
        {
            if (map.PinPath is not { } path)
                continue;
            mapPins[name] = path;
            pins.Add((name, RequireBpfFs($"{Key}:Maps:{name}:PinPath", path), $"{Key}:Maps:{name}:PinPath"));
        }
        foreach (var (name, program) in options.Programs)
        {
            if (program.PinPath is not { } path)
                continue;
            programPins[name] = path;
            pins.Add((name, RequireBpfFs($"{Key}:Programs:{name}:PinPath", path), $"{Key}:Programs:{name}:PinPath"));
        }
        if (options.PinRootPath is { } root)
            pins.Add(("", RequireBpfFs($"{Key}:PinRootPath", root), $"{Key}:PinRootPath"));

        foreach (var (name, path) in programPins)
            RemoveEarlierProgramPin(name, path);

        var load = new BpfLoadOptions
        {
            TargetBtf = given?.TargetBtf,
            Features = given?.Features,
            AttachTargets = given?.AttachTargets,
            Constants = constants,
            PinRootPath = options.PinRootPath ?? given?.PinRootPath,
            MapPinPaths = mapPins,
            ProgramPinPaths = programPins,
            OnFallback = fallback =>
            {
                given?.OnFallback?.Invoke(fallback);
                Log.Report(_logger, ObjectName, fallback);
            },
        };

        try
        {
            return TSkeleton.Load(load);
        }
        catch (Exception e)
        {
            // The message whole: it is what says why the verifier would not have the program.
            var program = e switch
            {
                BpfVerifierException refused => refused.ProgramName,
                BpfProgramTooLargeException tooLarge => tooLarge.ProgramName,
                BpfFeatureUnsupportedException missing => missing.ProgramName,
                _ => null,
            };
            if (program is not null)
            {
                Log.ProgramRefused(_logger, program, ObjectName, e.Message);
                throw;
            }

            // A pin the loader would not make or take: its message has the path or the name, and the caller is told which key held it.
            var pin = pins.FirstOrDefault(p => e.Message.Contains($"'{p.Path}", StringComparison.Ordinal)
                || (p.Name.Length > 0 && e.Message.Contains($"named '{p.Name}' (BpfLoadOptions.", StringComparison.Ordinal)));
            if (pin.Key is not null)
                throw new BpfStartException(pin.Key, e.Message, e);
            Log.LoadFailed(_logger, ObjectName, e.Message);
            throw;
        }
    }

    private static string RequireBpfFs(string key, string path)
    {
        try
        {
            if (!BpfFs.IsOnBpfFs(path))
                throw new BpfStartException(key, $"'{path}' is not on a BPF filesystem (mount -t bpf bpf {BpfFs.DefaultPath}).");
            return Path.GetFullPath(path);
        }
        catch (Exception e) when (e is BpfException or ArgumentException)
        {
            throw new BpfStartException(key, e.Message, e);
        }
    }

    /// <summary>The name the kernel has for a program: its first 15 characters.</summary>
    private static string KernelName(string name) => name.Length > 15 ? name[..15] : name;

    /// <summary>A program pin an earlier run left would fail the load: it goes, when what is pinned is a program of that name.</summary>
    private void RemoveEarlierProgramPin(string name, string path)
    {
        if (!File.Exists(path))
            return;
        try
        {
            using (var pinned = BpfProgram.Open(path))
            {
                if (pinned.GetInfo().Name != KernelName(name))
                    return;
            }
            BpfFs.Unpin(path);
            Log.PinRemoved(_logger, path);
        }
        catch (BpfException)
        {
            // Not a program, or not ours to open: the load says what is there.
        }
    }

    // ------------------------------------------------------------ attaching

    private void Attach(CancellationToken cancellationToken)
    {
        var loaded = _skeleton!.Loaded;
        var options = _options!;

        // Every entry names something the object has, before anything is attached.
        var programs = new List<(string Name, BpfProgram Program, BpfProgramOptions Options)>();
        foreach (var (name, entry) in options.Programs)
        {
            var match = loaded.Programs.ContainsKey(name) ? name : loaded.Programs.Keys.FirstOrDefault(k => k.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (match is null)
                throw new BpfStartException($"{Key}:Programs:{name}",
                    $"{ObjectName} has no program '{name}'; it has {string.Join(", ", loaded.Programs.Keys.Order(StringComparer.Ordinal))}.");
            programs.Add((match, loaded.Programs[match], entry));
        }
        foreach (var name in options.Maps.Keys)
            if (!loaded.Maps.Keys.Any(k => k.Equals(name, StringComparison.OrdinalIgnoreCase)))
                throw new BpfStartException($"{Key}:Maps:{name}",
                    $"{ObjectName} has no map '{name}'; it has {string.Join(", ", loaded.Maps.Keys.Order(StringComparer.Ordinal))}.");

        foreach (var (name, program, entry) in programs)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!BpfAttaching.Wanted(entry))
                continue;
            try
            {
                Attach(name, program, entry, $"{Key}:Programs:{name}");
            }
            catch (Exception e)
            {
                Log.AttachFailed(_logger, name, ObjectName, e.Message);
                throw;
            }
        }

        foreach (var attach in registration.Attach)
        {
            cancellationToken.ThrowIfCancellationRequested();
            BpfAttachment attachment;
            try
            {
                attachment = attach(services, _skeleton);
            }
            catch (Exception e)
            {
                Log.AttachFailed(_logger, "a program attached in code", ObjectName, e.Message);
                throw;
            }

            var hosted = new Hosted { Program = NameOf(attachment), Target = BpfAttaching.Describe(attachment), Attachment = attachment };
            _hosted.Add(hosted);
            Log.Attached(_logger, hosted.Program, ObjectName, hosted.Target);
        }
    }

    private void Attach(string name, BpfProgram program, BpfProgramOptions options, string key)
    {
        var pinKey = $"{key}:LinkPinPath";
        var pin = options.LinkPinPath is { } configured ? RequireBpfFs(pinKey, configured) : null;
        if (pin is not null && File.Exists(pin) && TakeOver(name, program, options, pin, pinKey))
            return;

        var attachment = BpfAttaching.Attach(name, program, options, key);
        // In the list before it is pinned, so that a pin that fails still leaves the attachment to be detached.
        var hosted = new Hosted { Program = name, Target = BpfAttaching.Describe(attachment), Attachment = attachment };
        _hosted.Add(hosted);
        if (pin is not null)
        {
            try
            {
                attachment.Pin(pin);
            }
            catch (Exception e) when (e is BpfException or InvalidOperationException or ArgumentException)
            {
                throw new BpfStartException(pinKey, e.Message, e);
            }
            hosted.LinkPin = pin;
        }
        Log.Attached(_logger, name, ObjectName, hosted.Target);
    }

    /// <summary>
    /// The link an earlier run left pinned. When it is on the target the options name, its program is replaced in one step and it is this run's attachment;
    /// otherwise the pin is removed, and the caller attaches anew.
    /// </summary>
    private bool TakeOver(string name, BpfProgram program, BpfProgramOptions options, string pin, string key)
    {
        BpfLink link;
        try
        {
            link = BpfLink.Open(pin);
        }
        catch (BpfException e)
        {
            throw new BpfStartException(key, e.Message, e);
        }

        var keep = false;
        try
        {
            RequireOurs(link, name, pin, key);
            if (IsOnTarget(link, program, options, out var target))
            {
                try
                {
                    link.Update(program);
                }
                catch (Exception e) when (e is BpfException or ArgumentException)
                {
                    throw new BpfStartException(key, e.Message, e);
                }

                keep = true;
                _hosted.Add(new Hosted
                {
                    Program = name, Target = target, Link = link, LinkPin = pin,
                    OnTarget = () => IsOnTarget(link, program, options, out _),
                });
                Log.TookOver(_logger, pin, name, ObjectName, target);
                return true;
            }
        }
        finally
        {
            if (!keep)
                link.Dispose();
        }

        BpfFs.Unpin(pin);
        Log.PinRemoved(_logger, pin);
        return false;
    }

    /// <summary>Refuses to touch a pinned link that runs another program than the one the options pin there.</summary>
    private static void RequireOurs(BpfLink link, string name, string pin, string key)
    {
        var id = link.ProgramId;
        if (id == 0)
            return;
        string running;
        try
        {
            using var current = BpfProgram.OpenById(id);
            running = current.GetInfo().Name;
        }
        catch (BpfException)
        {
            return; // opening a program by id needs CAP_SYS_ADMIN: without it, the path the options name is taken to be this service's
        }

        if (running.Length > 0 && running != KernelName(name))
            throw new BpfStartException(key, $"what is pinned at '{pin}' runs program '{running}', not '{name}': remove the pin, or pin somewhere else.");
    }

    private static bool IsOnTarget(BpfLink link, BpfProgram program, BpfProgramOptions options, out string target)
    {
        target = "";
        var id = link.ProgramId;
        if (id == 0)
            return false;
        bool Ends(string suffix) => program.SectionName?.EndsWith(suffix, StringComparison.Ordinal) == true;
        try
        {
            switch (link.Type)
            {
                case BpfLinkType.Xdp when program.Type == BpfProgType.Xdp && options.Interface is { } device:
                    target = $"interface {device} (XDP)";
                    return InterfaceAttachments.Query(device).Xdp.Any(p => p.ProgramId == id);
                case BpfLinkType.Tcx when program.Type == BpfProgType.SchedCls && options.Interface is { } device:
                {
                    var egress = options.Direction is { } text ? text.Equals(nameof(TcAttachType.Egress), StringComparison.OrdinalIgnoreCase) : Ends("/egress");
                    var there = InterfaceAttachments.Query(device);
                    target = $"interface {device} (tc {(egress ? "egress" : "ingress")})";
                    return (egress ? there.Egress : there.Ingress).Tcx?.Programs.Any(p => p.ProgramId == id) == true;
                }
                case BpfLinkType.Netkit when program.Type == BpfProgType.SchedCls && options.Interface is { } device:
                {
                    var peer = options.Direction is { } text ? text.Equals(nameof(NetkitAttachType.Peer), StringComparison.OrdinalIgnoreCase) : Ends("/peer");
                    var netkit = InterfaceAttachments.Query(device).Netkit;
                    target = $"netkit device {device} ({(peer ? "peer" : "primary")})";
                    return (peer ? netkit?.Peer : netkit?.Primary)?.Programs.Any(p => p.ProgramId == id) == true;
                }
                case BpfLinkType.Cgroup when options.Cgroup is { } cgroup && (options.AttachType ?? program.CgroupAttachType) is { } hook:
                    target = $"cgroup {cgroup} ({hook})";
                    return Directory.Exists(cgroup) && BpfQuery.Cgroup(cgroup, hook).Programs.Any(p => p.ProgramId == id);
                default:
                    return false;
            }
        }
        catch (ArgumentException)
        {
            return false; // the interface or the cgroup is gone
        }
    }

    private string NameOf(BpfAttachment attachment)
    {
        if (attachment is StructOpsAttachment registration)
            return registration.Name;
        foreach (var (name, program) in _skeleton!.Loaded.Programs)
            if (program.GetInfo().Id == attachment.ProgramId)
                return name;
        return "a program that is not the object's";
    }

    // ------------------------------------------------------------ stopping

    public void Stop()
    {
        lock (_gate)
        {
            if (_stopped)
                return;
            _stopped = true;
            // A start that did not finish leaves nothing behind, whatever the options say of pins.
            var keep = _started && _options?.KeepPins == true;

            for (var i = _hosted.Count - 1; i >= 0; i--)
                Detach(_hosted[i], keep);
            _hosted.Clear();

            if (_skeleton is not { } skeleton)
                return;
            var created = skeleton.Loaded.CreatedPins;
            _skeleton = null;
            Try("the object", skeleton.Dispose);
            if (!keep)
            {
                for (var i = created.Count - 1; i >= 0; i--)
                {
                    var path = created[i];
                    Try($"the pin {path}", () =>
                    {
                        if (BpfFs.Unpin(path))
                            Log.PinRemoved(_logger, path);
                    });
                }
            }
            Log.Unloaded(_logger, ObjectName);
        }
    }

    private void Detach(Hosted hosted, bool keep)
    {
        Try($"the attachment of {hosted.Program} to {hosted.Target}", () =>
        {
            var stays = keep && hosted.LinkPin is not null;
            if (!stays && hosted.LinkPin is { } pin)
                BpfFs.Unpin(pin);
            hosted.Attachment?.Dispose();
            hosted.Link?.Dispose();
            if (stays)
                Log.LeftAttached(_logger, hosted.Program, ObjectName, hosted.Target, hosted.LinkPin!);
            else
                Log.Detached(_logger, hosted.Program, ObjectName, hosted.Target);
        });
    }

    // One thing that cannot be cleaned up is logged and does not keep the rest from being.
    private void Try(string what, Action cleanUp)
    {
        try
        {
            cleanUp();
        }
        catch (Exception e)
        {
            Log.CleanupFailed(_logger, what, ObjectName, e);
        }
    }

    public void Dispose() => Stop();
}
