using Nbpf.Shared;
using Nbpf.Core.Native;

namespace Nbpf.Core.ObjectFile;

/// <summary>
/// The pins of one <see cref="BpfObject.Load(byte[], BpfLoadOptions?)"/>: which maps and programs are pinned where, the reuse of maps pinned already
/// (as libbpf does it), and undoing what was pinned if the load fails.
/// </summary>
internal sealed class LoadPins
{
    private const int ENOENT = 2, EEXIST = 17, EINVAL = 22;

    private readonly BpfLoadOptions? _options;
    private readonly List<string> _made = [];

    internal LoadPins(BpfLoadOptions? options) => _options = options;

    /// <summary>The paths this load pinned something at.</summary>
    internal IReadOnlyList<string> Made => _made;

    /// <summary>Refuses maps the object does not have, and two things pinned at one path, before anything is made.</summary>
    internal void CheckMaps(IReadOnlyList<BpfMapSpec> maps, bool hasConfig)
    {
        var mapNames = maps.Select(m => m.Name).ToHashSet();
        foreach (var (name, path) in _options?.MapPinPaths ?? new Dictionary<string, string>())
        {
            if (GlobalDataSections.Classify(name) == GlobalDataKind.ReadOnly || (name == ".kconfig" && hasConfig))
                throw new BpfPinFailure(Path.GetFullPath(path), name, null).On(new ArgumentException(
                    $"'{name}' holds one load's values, so it is not pinned by the load; pin it afterwards with Maps[\"{name}\"].Pin if another process needs it."));
            if (!mapNames.Contains(name))
                throw new BpfPinFailure(Path.GetFullPath(path), name, null).On(new ArgumentException($"The object has no map named '{name}' (BpfLoadOptions.MapPinPaths)."));
        }

        var paths = maps.Select(PathOf).Concat((_options?.ProgramPinPaths?.Values ?? []).Select(Path.GetFullPath)).OfType<string>();
        if (paths.GroupBy(p => p).FirstOrDefault(g => g.Count() > 1) is { } twice)
            throw new BpfPinFailure(twice.Key, null, null).On(new ArgumentException($"Two things would be pinned at '{twice.Key}'."));
    }

    /// <summary>Refuses programs the object does not have, before any is loaded.</summary>
    internal void CheckPrograms(IReadOnlyList<LinkedProgram> programs)
    {
        var names = programs.Select(p => p.Name).ToHashSet();
        foreach (var (name, path) in _options?.ProgramPinPaths ?? new Dictionary<string, string>())
            if (!names.Contains(name))
                throw new BpfPinFailure(Path.GetFullPath(path), null, name).On(
                    new ArgumentException($"The object has no program named '{name}' (BpfLoadOptions.ProgramPinPaths)."));
    }

    /// <summary>Where <paramref name="map"/> is to be pinned, or null.</summary>
    internal string? PathOf(BpfMapSpec map)
    {
        if (_options?.MapPinPaths?.TryGetValue(map.Name, out var path) == true)
            return Path.GetFullPath(path);
        if (!map.PinByName)
            return null;

        // The name is the object's own (its BTF), and is to be a file in the root: not a path that leaves it.
        if (map.Name is "" or "." or ".." || map.Name.Contains('/'))
            throw new BpfPinFailure(null, map.Name, null).On(new InvalidDataException(
                $"The object's map '{map.Name}' is pinned by name, and that name is no file name: it would be pinned outside the pin root. " +
                "Name where it goes with BpfLoadOptions.MapPinPaths."));
        return Path.GetFullPath(Path.Combine(_options?.PinRootPath ?? BpfFs.DefaultPath, map.Name));
    }

    /// <summary>The map pinned at <paramref name="path"/> as <paramref name="spec"/>'s, or null when nothing is pinned there.</summary>
    /// <exception cref="BpfException">What is pinned there is not such a map.</exception>
    internal BpfObjectMap? TryReuse(in BpfMapSpec spec, string path)
    {
        if (!File.Exists(path))
            return null;

        BpfMapHandle handle;
        try
        {
            handle = BpfFs.Get(path, BpfObjectKind.Map, new BpfMapHandle());
        }
        catch (Exception e)
        {
            new BpfPinFailure(path, spec.Name, null).On(e);
            throw;
        }

        try
        {
            var pinned = BpfMapInfo.Read(handle);
            var differences = Differences(spec, pinned);
            if (differences.Count > 0)
                throw new BpfException(
                    $"The map pinned at '{path}' is not the object's map '{spec.Name}' ({string.Join("; ", differences)}). Remove the pin (BpfFs.Unpin) to " +
                    "have a new map made, or pin this object's elsewhere (BpfLoadOptions.MapPinPaths, PinRootPath).",
                    EINVAL);

            var map = new BpfObjectMap(spec with { Flags = (BpfMapCreateFlags)pinned.Flags }, handle) { Reused = true };
            map.SetPinned(path);
            return map;
        }
        catch (Exception e)
        {
            new BpfPinFailure(path, spec.Name, null).On(e);
            handle.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Pins a map this load made, which a failing load unpins again. False when something was pinned there since <see cref="TryReuse"/> looked: another
    /// loader that started at the same moment pinned its map first, and <see cref="ReuseOfAnother"/> takes that one.
    /// </summary>
    internal bool TryPin(BpfObjectMap map, string path)
    {
        _options?.BeforeMapPin?.Invoke(path);
        try
        {
            map.Pin(path);
        }
        catch (BpfException taken) when (taken.Errno == EEXIST)
        {
            return false;
        }
        catch (Exception e)
        {
            new BpfPinFailure(path, map.Name, null).On(e);
            throw;
        }

        _made.Add(path);
        return true;
    }

    /// <summary>The map another loader pinned at <paramref name="path"/> while this one made its own: the reuse, tried once more, as libbpf does.</summary>
    /// <exception cref="BpfException">What is pinned there is not such a map, or is gone again.</exception>
    internal BpfObjectMap ReuseOfAnother(in BpfMapSpec spec, string path) =>
        TryReuse(spec, path) ?? throw new BpfPinFailure(path, spec.Name, null).On(new BpfException(
            $"Something was pinned at '{path}' while the object's map '{spec.Name}' was being made, and removed before it could be used. Load the object again.",
            ENOENT));

    /// <summary>Pins the programs <see cref="BpfLoadOptions.ProgramPinPaths"/> names.</summary>
    internal void PinPrograms(IReadOnlyDictionary<string, BpfProgram> programs)
    {
        foreach (var (name, path) in _options?.ProgramPinPaths ?? new Dictionary<string, string>())
        {
            var failure = new BpfPinFailure(Path.GetFullPath(path), null, name);
            if (!programs.TryGetValue(name, out var program))
                throw failure.On(new ArgumentException($"The program '{name}' is a struct_ops program no variable names, so it was not loaded (BpfLoadOptions.ProgramPinPaths)."));
            try
            {
                program.Pin(path);
            }
            catch (Exception e)
            {
                failure.On(e);
                throw;
            }
            _made.Add(Path.GetFullPath(path));
        }
    }

    /// <summary>Removes what this load pinned (not what it reused).</summary>
    internal void Undo()
    {
        foreach (var path in _made)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // The load's own failure is the one to report.
            }
        }
    }

    /// <summary>libbpf's compatibility check: type, key size, value size, max entries, flags and <c>map_extra</c>.</summary>
    internal static List<string> Differences(in BpfMapSpec spec, in BpfMapInfo pinned)
    {
        var differences = new List<string>();
        void Compare(string what, uint ofPinned, uint ofObject)
        {
            if (ofPinned != ofObject)
                differences.Add($"{what} {ofPinned} pinned, {ofObject} in the object");
        }

        // A writable global-data section is mapped into the host where the kernel can, a flag the object itself does not ask for.
        var ignored = GlobalDataSections.Classify(spec.Name) is GlobalDataKind.Data or GlobalDataKind.Bss ? (uint)BpfMapCreateFlags.Mmapable : 0u;
        // The kernel makes a device map read-only to programs whether it was asked to or not (libbpf allows for that too).
        var added = spec.Type is BpfMapType.DevMap or BpfMapType.DevMapHash ? (uint)BpfMapCreateFlags.RdonlyProg : 0u;
        if (pinned.MapExtra != spec.MapExtra)
            differences.Add($"map_extra {pinned.MapExtra} pinned, {spec.MapExtra} in the object");
        if (pinned.Type != spec.Type)
            differences.Add($"type {pinned.Type} pinned, {spec.Type} in the object");
        Compare("key size", pinned.KeySize, spec.KeySize);
        Compare("value size", pinned.ValueSize, spec.ValueSize);
        Compare("max entries", pinned.MaxEntries, spec.MaxEntries);
        Compare("flags", pinned.Flags & ~ignored, ((uint)spec.Flags | added) & ~ignored);
        return differences;
    }
}
