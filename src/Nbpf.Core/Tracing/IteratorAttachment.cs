using System.Runtime.InteropServices;
using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>Which way a cgroup iterator walks from its start (enum bpf_cgroup_iter_order).</summary>
public enum CgroupIteratorOrder : uint
{
    /// <summary>The one cgroup.</summary>
    SelfOnly = 1,

    /// <summary>The cgroup and its descendants, parents first.</summary>
    DescendantsPre = 2,

    /// <summary>The cgroup and its descendants, children first.</summary>
    DescendantsPost = 3,

    /// <summary>The cgroup and its ancestors, up to the root.</summary>
    AncestorsUp = 4,
}

/// <summary>
/// What an iterator walks, for the iterators that take a say in it. Leave everything unset to walk all there is.
/// </summary>
public sealed record IteratorOptions
{
    /// <summary>The map whose elements to walk: <c>bpf_map_elem</c>, <c>bpf_sk_storage_map</c> and <c>sockmap</c> iterators need one (5.9).</summary>
    public BpfMapHandle? Map { get; init; }

    /// <summary>Only this thread (<c>task</c>, <c>task_file</c>, <c>task_vma</c> iterators, 6.1).</summary>
    public int? ThreadId { get; init; }

    /// <summary>Only the threads of this process (the same iterators, 6.1).</summary>
    public int? ProcessId { get; init; }

    /// <summary>Only the threads of the process this pidfd refers to (the same iterators, 6.1).</summary>
    public int? PidFd { get; init; }

    /// <summary>The cgroup directory a <c>cgroup</c> iterator starts at (6.1); the root of cgroup v2 by default.</summary>
    public string? CgroupPath { get; init; }

    /// <summary>The same, by the cgroup's id.</summary>
    public ulong? CgroupId { get; init; }

    /// <summary>How a <c>cgroup</c> iterator walks; <see cref="CgroupIteratorOrder.DescendantsPre"/> by default.</summary>
    public CgroupIteratorOrder? CgroupOrder { get; init; }
}

/// <summary>
/// An iterator program bound to what it walks: a bpf_link (5.8). Nothing runs until it is read: each <see cref="Open"/> (and <see cref="ReadAllText"/>)
/// walks the objects afresh, running the program once for each and once more, with none, at the end, and gives what it wrote.
/// <see cref="Dispose"/> ends it. A pinned one (<see cref="BpfAttachment.Pin"/>) can be read by anything that opens the pin, <c>cat</c> included.
/// </summary>
public sealed class IteratorAttachment : BpfAttachment
{
    private const int ENOENT = 2, EINVAL = 22;

    private readonly BpfLinkHandle _link;

    /// <summary>The iterator: <c>task</c>, <c>bpf_map_elem</c>.</summary>
    public string Target { get; }

    internal override BpfLinkHandle? LinkHandle => _link;

    private protected override string WhyNotPinnable => "";

    private IteratorAttachment(string target, BpfLinkHandle link)
    {
        Target = target;
        _link = link;
    }

    internal static IteratorAttachment Attach(BpfProgram program, IteratorOptions? options)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (program.TracingTarget is not { AttachType: TracingAttachType.Iterator } target)
            throw new ArgumentException("This is not an iterator program (section iter/<iterator>).", nameof(program));

        options ??= new IteratorOptions();
        var info = LinkInfo(target.Function, options, out var cgroup);
        try
        {
            int result = BpfSyscall.TryCreateIterLink(program.Handle, info);
            if (result < 0)
                throw BpfSyscall.TranslateError(-result, $"BPF_LINK_CREATE (iter/{target.Function})");

            var link = new BpfLinkHandle();
            link.SetFd(result);
            return new IteratorAttachment(target.Function, link);
        }
        finally
        {
            cgroup?.Dispose(); // the link holds the cgroup itself
        }
    }

    /// <summary>The union the kernel is given for <paramref name="options"/>, or null when there is nothing to say.</summary>
    private static IterLinkInfo? LinkInfo(string target, IteratorOptions options, out CgroupDirHandle? cgroup)
    {
        cgroup = null;
        var task = options.ThreadId is not null || options.ProcessId is not null || options.PidFd is not null;
        var cgroupParameters = options.CgroupPath is not null || options.CgroupId is not null || options.CgroupOrder is not null;

        // The kernel reads the union as the iterator's own member, so a parameter of another one would be taken for something else.
        var takesMap = target is "bpf_map_elem" or "bpf_sk_storage_map" or "sockmap";
        var takesTask = target is "task" or "task_file" or "task_vma";
        var takesCgroup = target == "cgroup";
        if (options.Map is not null && !takesMap || task && !takesTask || cgroupParameters && !takesCgroup)
            throw new ArgumentException($"The '{target}' iterator does not take these options.", nameof(options));

        if (takesMap)
        {
            var map = options.Map ?? throw new ArgumentException($"The '{target}' iterator needs the map to walk (IteratorOptions.Map).", nameof(options));
            return new IterLinkInfo { MapFd = (uint)map.Fd };
        }

        if (takesTask)
        {
            if (!task)
                return null;
            if (new[] { options.ThreadId, options.ProcessId, options.PidFd }.Count(o => o is not null) > 1)
                throw new ArgumentException("Give one of ThreadId, ProcessId and PidFd.", nameof(options));
            // A kernel without these parameters ignores them and walks every task, so it is asked first.
            RequireLinkInfo("task", "iterating one thread or process");
            return new IterLinkInfo
            {
                Tid = (uint)(options.ThreadId ?? 0),
                Pid = (uint)(options.ProcessId ?? 0),
                PidFd = (uint)(options.PidFd ?? 0),
            };
        }

        if (takesCgroup)
        {
            if (options.CgroupPath is not null && options.CgroupId is not null)
                throw new ArgumentException("Give CgroupPath or CgroupId, not both.", nameof(options));
            var info = new IterLinkInfo { CgroupOrder = (uint)(options.CgroupOrder ?? CgroupIteratorOrder.DescendantsPre), CgroupId = options.CgroupId ?? 0 };
            if (options.CgroupPath is { } path)
            {
                cgroup = CgroupAttachment.OpenCgroup(path);
                info.CgroupFd = (uint)cgroup.Fd;
            }
            return info;
        }

        return null;
    }

    private static void RequireLinkInfo(string member, string what)
    {
        var union = TracingAttachment.LoadKernelBtf().Find("bpf_iter_link_info", Btf.BtfKind.Union) as Btf.IBtfUnion;
        if (union is null || union.Members.All(m => m.Name != member))
            throw new BpfFeatureUnsupportedException(what, "6.1", EINVAL);
    }

    /// <summary>A new walk, to read what the program writes from. Dispose it when done.</summary>
    public Stream Open()
    {
        ObjectDisposedException.ThrowIf(_link.IsClosed, this);
        int fd = BpfSyscall.TryCreateIterator(_link);
        if (fd < 0)
            throw fd == -ENOENT
                ? new BpfException($"The '{Target}' iterator has nothing to walk any more.", ENOENT)
                : BpfSyscall.TranslateError(-fd, $"BPF_ITER_CREATE (iter/{Target})");

        var handle = new BpfIteratorHandle();
        handle.SetFd(fd);
        return new IteratorStream(handle);
    }

    /// <summary>One walk's output, all of it.</summary>
    public byte[] ReadAllBytes()
    {
        using var stream = Open();
        var all = new MemoryStream();
        stream.CopyTo(all);
        return all.ToArray();
    }

    /// <summary>One walk's output as text (UTF-8), for a program that writes it with <c>bpf_seq_printf</c>.</summary>
    public string ReadAllText() => System.Text.Encoding.UTF8.GetString(ReadAllBytes());

    /// <summary>One walk's output as records, for a program that writes one structure after another with <c>bpf_seq_write</c>.</summary>
    /// <exception cref="InvalidDataException">The output is not a whole number of records.</exception>
    public unsafe T[] ReadAll<T>() where T : unmanaged
    {
        var bytes = ReadAllBytes();
        if (bytes.Length % sizeof(T) != 0)
            throw new InvalidDataException($"The iterator wrote {bytes.Length} bytes, which is not a whole number of {typeof(T).Name} ({sizeof(T)} bytes).");
        return MemoryMarshal.Cast<byte, T>(bytes).ToArray();
    }

    /// <summary>Ends the iterator, unless it is pinned. Walks already open can still be read to their end.</summary>
    public override void Dispose() => _link.Dispose();

    private sealed class BpfIteratorHandle : BpfFdHandle { }

    private sealed class IteratorStream(BpfIteratorHandle handle) : Stream
    {
        private const int EINTR = 4, EAGAIN = 11;

        public override bool CanRead => !handle.IsClosed;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override unsafe int Read(Span<byte> buffer)
        {
            ObjectDisposedException.ThrowIf(handle.IsClosed, this);
            if (buffer.IsEmpty)
                return 0;

            fixed (byte* to = buffer)
            {
                while (true)
                {
                    long read = Libc.read(handle.Fd, to, (nuint)buffer.Length);
                    if (read >= 0)
                        return (int)read;
                    // EAGAIN: the kernel stops a read that has walked very many objects without output, to be called again.
                    int errno = Marshal.GetLastPInvokeError();
                    if (errno is not (EINTR or EAGAIN))
                        throw BpfSyscall.TranslateError(errno, "Reading an iterator");
                }
            }
        }

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                handle.Dispose();
            base.Dispose(disposing);
        }
    }
}
