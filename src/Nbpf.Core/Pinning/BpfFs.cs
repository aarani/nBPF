using System.Globalization;
using System.Runtime.InteropServices;
using Nbpf.Core.Native;

namespace Nbpf.Core;

/// <summary>What a pinned fd turned out to be.</summary>
internal enum BpfObjectKind
{
    Map,
    Program,
    Link,
}

/// <summary>
/// The BPF filesystem (bpffs), where maps, programs and links are pinned: a pin is a file that keeps its object alive in the kernel, for another
/// process (or this one, restarted) to open. It is usually mounted at <see cref="DefaultPath"/>; where it is not, <c>mount -t bpf bpf /sys/fs/bpf</c>
/// mounts it. A pin is owned by the process's user and group and readable and writable by the owner only (mode 0600, less the umask);
/// <c>File.SetUnixFileMode</c> changes that. bpffs refuses names that contain a '.'.
/// </summary>
public static partial class BpfFs
{
    /// <summary>Where bpffs is normally mounted.</summary>
    public const string DefaultPath = "/sys/fs/bpf";

    private const uint BpfFsMagic = 0xcafe4a11;
    private const int EPERM = 1, ENOENT = 2, EACCES = 13, EEXIST = 17, EINVAL = 22;

    [LibraryImport("libc", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static unsafe partial int statfs(string path, void* buffer);

    /// <summary>
    /// True when <paramref name="path"/>, or the nearest directory above it that exists, is on a BPF filesystem: what has to hold for something to be
    /// pinned there. Linux only.
    /// </summary>
    /// <exception cref="BpfPermissionException">A directory on the way may not be searched by this process.</exception>
    public static bool IsOnBpfFs(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        for (var current = Path.GetFullPath(path); current is not null; current = Path.GetDirectoryName(current))
        {
            var (magic, errno) = FileSystemOf(current);
            if (errno == 0)
                return magic == BpfFsMagic;
            if (errno == EACCES)
                throw new BpfPermissionException($"statfs ({current})", errno,
                    "This process may not search a directory on the way there: it needs execute permission on every one.");
            if (errno != ENOENT)
                throw new BpfException($"statfs on '{current}' failed with errno {errno}.", errno);
        }

        return false;
    }

    /// <summary>
    /// Removes the pin at <paramref name="path"/>. The object goes once nothing else holds it: a link nothing holds detaches its program. Returns
    /// false when there is nothing there. A file that is not on a BPF filesystem is left alone, a symbolic link to a pin included.
    /// </summary>
    /// <exception cref="InvalidOperationException">The path is not on a BPF filesystem.</exception>
    public static bool Unpin(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        // The file system of the directory the name is in. That of the name itself would be the one a symbolic link points into, and it is the
        // link that would be deleted.
        var full = Path.GetFullPath(path);
        if (!IsOnBpfFs(Directory.Exists(full) ? full : Path.GetDirectoryName(full) ?? full))
            throw new InvalidOperationException($"'{path}' is not on a BPF filesystem, so it is no pin.");
        if (!File.Exists(path))
            return false;
        File.Delete(path);
        return true;
    }

    /// <summary>Pins <paramref name="handle"/>'s object at <paramref name="path"/>, making the directories above it that are missing (mode 0700).</summary>
    /// <returns>The full path it is pinned at.</returns>
    internal static string Pin(BpfFdHandle handle, string path)
    {
        ArgumentNullException.ThrowIfNull(handle);
        ArgumentException.ThrowIfNullOrEmpty(path);
        ObjectDisposedException.ThrowIf(handle.IsClosed, handle);
        if (!OperatingSystem.IsLinux())
            throw new PlatformNotSupportedException("A BPF filesystem is a Linux one.");

        var full = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(full)
            ?? throw new ArgumentException($"'{path}' names no file to pin to.", nameof(path));

        // Said first: BPF_OBJ_PIN's own errno (EPERM) does not tell a missing mount from anything else.
        if (!IsOnBpfFs(full))
            throw NotBpfFs(full);
        RefuseDots(full);
        try
        {
            Directory.CreateDirectory(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
        catch (UnauthorizedAccessException)
        {
            throw new BpfPermissionException($"Creating {directory}", EACCES,
                "This process needs write permission on the directory above it on the BPF filesystem.");
        }

        int result = BpfSyscall.TryObjPin(handle, full);
        if (result >= 0)
            return full;

        int errno = -result;
        throw errno switch
        {
            EEXIST => new BpfException($"Something is already pinned at '{full}'. Remove it (BpfFs.Unpin) or pin somewhere else.", errno),
            EACCES => new BpfPermissionException($"BPF_OBJ_PIN ({full})", errno,
                "This process needs write and search permission on the directory on the BPF filesystem."),
            EPERM => new BpfPermissionException($"BPF_OBJ_PIN ({full})", errno, PermissionHint()),
            EINVAL when FdName(handle.Fd) == "bpf-raw-tracepoint" =>
                new BpfFeatureUnsupportedException("pinning a tracing attachment (a bpf_link)", "5.7", errno),
            _ => BpfSyscall.TranslateError(errno, $"BPF_OBJ_PIN ({full})"),
        };
    }

    /// <summary>
    /// Opens what is pinned at <paramref name="path"/> and says what it is. <paramref name="fileFlags"/> is BPF_F_RDONLY or BPF_F_WRONLY for a map
    /// opened for less than reading and writing, 0 otherwise. The caller owns the fd.
    /// </summary>
    internal static (int Fd, BpfObjectKind Kind) Get(string path, uint fileFlags)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        var full = Path.GetFullPath(path);
        int result = BpfSyscall.TryObjGet(full, fileFlags);
        if (result < 0)
            throw GetError(full, -result);

        var name = FdName(result);
        if (KindOf(name) is { } known)
            return (result, known);

        BpfFdHandle.CloseFd(result);
        throw UnknownKind(full, name);
    }

    /// <summary>That <paramref name="fd"/>, a descriptor somebody gave, is one of a map.</summary>
    internal static void RequireMap(int fd)
    {
        var name = FdName(fd);
        var kind = KindOf(name);
        if (kind == BpfObjectKind.Map)
            return;
        if (kind is { } other)
            throw new BpfException($"The descriptor is of a {Describe(other)}, not a map.", 0);
        throw name is null
            ? new BpfException(
                "Whether the descriptor is of a map is read from /proc/self/fd, which is not there. " +
                "Mount /proc where this process runs (mount -t proc proc /proc): a container or chroot may lack it.", 0)
            : new BpfException($"The descriptor is not one of a map (the kernel calls it '{name}').", 0);
    }

    /// <summary>What the kernel's name of an fd says the object is, or null.</summary>
    internal static BpfObjectKind? KindOf(string? fdName) => fdName switch
    {
        "bpf-map" => BpfObjectKind.Map,
        "bpf-prog" => BpfObjectKind.Program,
        "bpf_link" or "bpf-link" => BpfObjectKind.Link,
        _ => null,
    };

    /// <summary>
    /// Why what is pinned at <paramref name="full"/> cannot be used: its fd has another name than a map's, a program's or a link's, or no name could
    /// be read (null). The name is the only thing that tells the three apart: BPF_OBJ_GET takes no kind, and BPF_OBJ_GET_INFO_BY_FD answers for
    /// whichever it is without saying which.
    /// </summary>
    internal static BpfException UnknownKind(string full, string? fdName) => fdName is null
        ? new BpfException(
            $"'{full}' is pinned, but whether it is a map, a program or a link is read from /proc/self/fd, which is not there. " +
            "Mount /proc where this process runs (mount -t proc proc /proc): a container or chroot may lack it.", 0)
        : new BpfException($"'{full}' is pinned but is neither a map, a program nor a link (the kernel calls its fd '{fdName}').", 0);

    /// <summary>Opens what is pinned at <paramref name="path"/>, which must be a <paramref name="expected"/>, into <paramref name="handle"/>.</summary>
    internal static THandle Get<THandle>(string path, BpfObjectKind expected, THandle handle, uint fileFlags = 0)
        where THandle : BpfFdHandle
    {
        var (fd, kind) = Get(path, fileFlags);
        if (kind != expected)
        {
            BpfFdHandle.CloseFd(fd);
            throw new BpfException($"'{path}' is a pinned {Describe(kind)}, not a {Describe(expected)}.", 0);
        }

        handle.SetFd(fd);
        return handle;
    }

    private static string Describe(BpfObjectKind kind) => kind == BpfObjectKind.Program ? "program" : kind.ToString().ToLowerInvariant();

    private static BpfException GetError(string full, int errno)
    {
        // A path that is not on bpffs gives whatever errno its file system makes of the request: say that instead.
        if (errno != EACCES && !IsOnBpfFs(full))
            return NotBpfFs(full);

        return errno switch
        {
            ENOENT => new BpfException($"Nothing is pinned at '{full}'.", errno),
            EACCES => new BpfPermissionException($"BPF_OBJ_GET ({full})", errno,
                "The pin's file mode decides who may open it (0600 as made: its owner only), for reading and writing unless a map is opened for one; " +
                "every directory above it needs search permission."),
            EPERM => new BpfPermissionException($"BPF_OBJ_GET ({full})", errno, PermissionHint()),
            _ => BpfSyscall.TranslateError(errno, $"BPF_OBJ_GET ({full})"),
        };
    }

    /// <summary>Why a kernel refuses bpf(2) altogether, which for a process without CAP_BPF is <c>kernel.unprivileged_bpf_disabled</c>.</summary>
    internal static string PermissionHint()
    {
        const string Sysctl = "/proc/sys/kernel/unprivileged_bpf_disabled";
        string value;
        try
        {
            value = File.ReadAllText(Sysctl).Trim();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            value = "unknown";
        }

        return value == "0"
            ? "The kernel refused it though unprivileged BPF is enabled: a security module (or a seccomp filter) may forbid bpf(2)."
            : $"kernel.unprivileged_bpf_disabled is {value}: before Linux 5.19 that refuses every bpf(2) command, opening a pin included, to a process " +
              "without CAP_BPF (CAP_SYS_ADMIN before 5.8).";
    }

    private static BpfException NotBpfFs(string full) => new(
        $"'{full}' is not on a BPF filesystem. Is bpffs mounted? It is usually at {DefaultPath}: mount -t bpf bpf {DefaultPath}.", 0);

    /// <summary>bpffs keeps names with a '.' for itself and says EPERM to them, so name the cause here. Only the parts that are not there yet are new names.</summary>
    private static void RefuseDots(string full)
    {
        var current = full;
        var first = true;
        while (current is not null && (first || !Directory.Exists(current)))
        {
            if (Path.GetFileName(current).Contains('.'))
                throw new ArgumentException($"A BPF filesystem refuses names that contain '.': '{Path.GetFileName(current)}' in '{full}'.");
            first = false;
            current = Path.GetDirectoryName(current);
        }
    }

    /// <summary>The kernel's name of an anonymous inode fd, such as "bpf-map", from <c>/proc/self/fd</c>; null where /proc is not mounted.</summary>
    private static string? FdName(int fd)
    {
        try
        {
            return FdNameOf(new FileInfo(string.Create(CultureInfo.InvariantCulture, $"/proc/self/fd/{fd}")).LinkTarget);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>The name in what <c>/proc/self/fd/N</c> links to ("anon_inode:bpf-map", "anon_inode:[bpf-map]"), or null when there is no such link.</summary>
    internal static string? FdNameOf(string? target)
    {
        if (string.IsNullOrEmpty(target))
            return null;
        const string Prefix = "anon_inode:";
        var name = target.StartsWith(Prefix, StringComparison.Ordinal) ? target[Prefix.Length..] : target;
        return name.Trim('[', ']');
    }

    /// <summary>statfs(2): the file system's magic number (the first field of struct statfs, a long), or the errno.</summary>
    private static unsafe (uint Magic, int Errno) FileSystemOf(string path)
    {
        if (!OperatingSystem.IsLinux())
            throw new PlatformNotSupportedException("A BPF filesystem is a Linux one.");
        nint* buffer = stackalloc nint[64]; // struct statfs is 120 bytes on 64-bit Linux
        return statfs(path, buffer) == 0 ? (unchecked((uint)buffer[0]), 0) : (0u, Marshal.GetLastPInvokeError());
    }
}
