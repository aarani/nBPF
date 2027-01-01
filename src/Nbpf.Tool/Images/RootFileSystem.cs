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
/// specification's whiteouts). It is written out as the initramfs the guest boots.
/// </summary>
internal sealed class RootFileSystem
{
    private const string Whiteout = ".wh.";
    private const string Opaque = ".wh..wh..opq";

    // Ordinal order puts a directory before what is in it: its name is a prefix of theirs.
    private readonly SortedDictionary<string, Node> _nodes = new(StringComparer.Ordinal);

    public IReadOnlyDictionary<string, Node> Nodes => _nodes;

    /// <summary>Applies one layer, an uncompressed tar.</summary>
    public void Apply(Stream tar)
    {
        // What this layer wrote itself, which an opaque directory of the same layer must not remove.
        var written = new HashSet<string>(StringComparer.Ordinal);
        using var reader = new TarReader(tar);
        while (reader.GetNextEntry(copyData: false) is { } entry)
        {
            var path = Normalize(entry.Name);
            if (path.Length == 0)
                continue;
            var slash = path.LastIndexOf('/');
            var (parent, name) = slash < 0 ? ("", path) : (path[..slash], path[(slash + 1)..]);

            if (name == Opaque)
            {
                RemoveUnder(parent, keep: written);
                continue;
            }

            if (name.StartsWith(Whiteout, StringComparison.Ordinal))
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
                    var target = Normalize(entry.LinkName);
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
