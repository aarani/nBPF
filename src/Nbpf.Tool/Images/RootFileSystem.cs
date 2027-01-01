using System.Formats.Tar;

namespace Nbpf.Tool.Images;

/// <summary>What an entry of a file system is.</summary>
internal enum NodeKind
{
    Directory,
    File,
    Symlink,
    CharacterDevice,
    BlockDevice,
    Fifo,
}

/// <param name="Content">A file's bytes, or null for anything else.</param>
/// <param name="Target">A symbolic link's target.</param>
internal sealed record Node(NodeKind Kind, int Mode, byte[]? Content = null, string? Target = null, uint Major = 0, uint Minor = 0);

/// <summary>
/// The file system of a container image, made of its layers: each a tar of what it adds or replaces, with <c>.wh.</c> files for what it removes (the OCI image
/// specification's whiteouts). Debian packages are then installed into it. It is written out as the initramfs the guest boots.
/// </summary>
internal sealed class RootFileSystem
{
    private const string Whiteout = ".wh.";
    private const string Opaque = ".wh..wh..opq";

    // Ordinal order puts a directory before what is in it: its name is a prefix of theirs.
    private readonly SortedDictionary<string, Node> _nodes = new(StringComparer.Ordinal);

    public IReadOnlyDictionary<string, Node> Nodes => _nodes;

    /// <summary>Applies one layer, an uncompressed tar.</summary>
    public void Apply(Stream tar) => Read(tar, layer: true);

    /// <summary>
    /// Unpacks a package's files, an uncompressed tar, the way <c>dpkg</c> does: where the image has a link to a directory, such as <c>/bin</c> to
    /// <c>usr/bin</c>, what the package puts there goes into the directory and the link stays.
    /// </summary>
    public void Install(Stream tar) => Read(tar, layer: false);

    /// <summary>Puts a file at <paramref name="path"/>, following the links to directories on its way.</summary>
    public void Add(string path, byte[] content, int mode) => Set(Resolve(Normalize(path)), new Node(NodeKind.File, mode, content));

    /// <summary>Puts a symbolic link at <paramref name="path"/>, following the links to directories on its way.</summary>
    public void Link(string path, string target) => Set(Resolve(Normalize(path)), new Node(NodeKind.Symlink, 0x1FF, Target: target));

    private void Read(Stream tar, bool layer)
    {
        // What this layer wrote itself, which an opaque directory of the same layer must not remove.
        var written = new HashSet<string>(StringComparer.Ordinal);
        using var reader = new TarReader(tar);
        while (reader.GetNextEntry(copyData: false) is { } entry)
        {
            var path = Normalize(entry.Name);
            if (path.Length == 0)
                continue;
            if (!layer)
            {
                path = Resolve(path);
                // A package's directory where the image has a link to one: the link stays.
                if (entry.EntryType == TarEntryType.Directory && _nodes.TryGetValue(path, out var there) && there.Kind == NodeKind.Symlink)
                    continue;
            }

            var slash = path.LastIndexOf('/');
            var (parent, name) = slash < 0 ? ("", path) : (path[..slash], path[(slash + 1)..]);

            if (layer && name == Opaque)
            {
                RemoveUnder(parent, keep: written);
                continue;
            }

            if (layer && name.StartsWith(Whiteout, StringComparison.Ordinal))
            {
                var removed = (parent.Length > 0 ? parent + "/" : "") + name[Whiteout.Length..];
                _nodes.Remove(removed);
                RemoveUnder(removed);
                continue;
            }

            var mode = (int)entry.Mode & 0xFFF;
            switch (entry.EntryType)
            {
                case TarEntryType.Directory:
                    Set(path, new Node(NodeKind.Directory, mode));
                    break;
                case TarEntryType.RegularFile or TarEntryType.V7RegularFile or TarEntryType.ContiguousFile:
                {
                    var content = new MemoryStream(checked((int)entry.Length));
                    entry.DataStream?.CopyTo(content);
                    Set(path, new Node(NodeKind.File, mode, content.ToArray()));
                    break;
                }

                case TarEntryType.SymbolicLink:
                    Set(path, new Node(NodeKind.Symlink, mode, Target: entry.LinkName));
                    break;
                case TarEntryType.HardLink:
                {
                    // A copy: the initramfs is small, and newc's hard links are a protocol of their own.
                    var target = layer ? Normalize(entry.LinkName) : Resolve(Normalize(entry.LinkName));
                    if (!_nodes.TryGetValue(target, out var node))
                        throw new ToolException($"The image's '{path}' is a hard link to '{target}', which it does not have.");
                    Set(path, node);
                    break;
                }

                case TarEntryType.CharacterDevice:
                    Set(path, new Node(NodeKind.CharacterDevice, mode, Major: (uint)((PosixTarEntry)entry).DeviceMajor, Minor: (uint)((PosixTarEntry)entry).DeviceMinor));
                    break;
                case TarEntryType.BlockDevice:
                    Set(path, new Node(NodeKind.BlockDevice, mode, Major: (uint)((PosixTarEntry)entry).DeviceMajor, Minor: (uint)((PosixTarEntry)entry).DeviceMinor));
                    break;
                case TarEntryType.Fifo:
                    Set(path, new Node(NodeKind.Fifo, mode));
                    break;
                default:
                    continue;
            }

            written.Add(path);
        }
    }

    /// <summary><paramref name="path"/> with every link among its directories followed; the last name is left as it is.</summary>
    private string Resolve(string path)
    {
        var parts = new Queue<string>(path.Split('/'));
        var resolved = new List<string>();
        var followed = 0;
        while (parts.TryDequeue(out var part))
        {
            if (part is "." or "")
                continue;
            if (part == "..")
            {
                if (resolved.Count > 0)
                    resolved.RemoveAt(resolved.Count - 1);
                continue;
            }

            resolved.Add(part);
            if (parts.Count == 0 || !_nodes.TryGetValue(string.Join('/', resolved), out var node) || node.Kind != NodeKind.Symlink)
                continue;
            if (++followed > 40)
                throw new ToolException($"The image's links go in a circle at '{path}'.");
            resolved.RemoveAt(resolved.Count - 1);
            if (node.Target!.StartsWith('/'))
                resolved.Clear();
            parts = new Queue<string>(node.Target.Split('/').Concat(parts));
        }

        return string.Join('/', resolved);
    }

    private void Set(string path, Node node)
    {
        if (node.Kind != NodeKind.Directory && _nodes.TryGetValue(path, out var previous) && previous.Kind == NodeKind.Directory)
            RemoveUnder(path);
        _nodes[path] = node;
    }

    private void RemoveUnder(string directory, HashSet<string>? keep = null)
    {
        var prefix = directory.Length == 0 ? "" : directory + "/";
        foreach (var path in _nodes.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal) && keep?.Contains(k) != true).ToList())
            _nodes.Remove(path);
    }

    /// <summary>A tar's name as a path from the root: without <c>./</c>, a leading or a trailing slash, and never above the root.</summary>
    internal static string Normalize(string name)
    {
        var parts = name.Split('/', StringSplitOptions.RemoveEmptyEntries).Where(p => p != ".").ToArray();
        if (parts.Contains(".."))
            throw new ToolException($"The image names '{name}', which leaves its root.");
        return string.Join('/', parts);
    }

    public void Write(CpioWriter cpio)
    {
        var directories = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (path, node) in _nodes)
        {
            // The kernel does not make the directory of a file that has none, and a layer need not have an entry for each.
            for (var slash = path.IndexOf('/'); slash > 0; slash = path.IndexOf('/', slash + 1))
            {
                var parent = path[..slash];
                if (!_nodes.ContainsKey(parent) && directories.Add(parent))
                    cpio.Directory(parent);
            }

            switch (node.Kind)
            {
                case NodeKind.Directory:
                    cpio.Directory(path, node.Mode);
                    break;
                case NodeKind.File:
                    cpio.File(path, node.Content!, node.Mode);
                    break;
                case NodeKind.Symlink:
                    cpio.Symlink(path, node.Target!);
                    break;
                case NodeKind.CharacterDevice:
                    cpio.CharacterDevice(path, node.Major, node.Minor, node.Mode);
                    break;
                case NodeKind.BlockDevice:
                    cpio.BlockDevice(path, node.Major, node.Minor, node.Mode);
                    break;
                case NodeKind.Fifo:
                    cpio.Fifo(path, node.Mode);
                    break;
            }
        }
    }
}
