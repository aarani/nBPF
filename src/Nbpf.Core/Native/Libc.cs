using System.Runtime.InteropServices;

namespace Nbpf.Core.Native;

/// <summary>Raw libc wrappers for the mmap/epoll/eventfd plumbing the ring buffer needs.</summary>
internal static unsafe partial class Libc
{
    internal const int PROT_READ = 0x1, PROT_WRITE = 0x2;
    private const int MAP_SHARED = 0x01;
    private const int EFD_NONBLOCK = 0x800, EFD_CLOEXEC = 0x80000;

    [LibraryImport("libc", SetLastError = true)]
    private static partial void* mmap(void* addr, nuint length, int prot, int flags, int fd, long offset);

    [LibraryImport("libc", SetLastError = true)]
    private static partial int munmap(void* addr, nuint length);

    [LibraryImport("libc", SetLastError = true)]
    internal static partial int epoll_create1(int flags);

    [LibraryImport("libc", SetLastError = true)]
    internal static partial int epoll_ctl(int epfd, int op, int fd, void* ev);

    [LibraryImport("libc", SetLastError = true)]
    internal static partial int epoll_wait(int epfd, void* events, int maxEvents, int timeoutMs);

    [LibraryImport("libc", SetLastError = true)]
    private static partial int eventfd(uint initval, int flags);

    [LibraryImport("libc", SetLastError = true)]
    internal static partial long read(int fd, void* buf, nuint count);

    [LibraryImport("libc", SetLastError = true)]
    internal static partial long write(int fd, void* buf, nuint count);

    [LibraryImport("libc", SetLastError = true)]
    internal static partial int close(int fd);

    // fcntl(2); the values are the same on x86-64 and arm64.
    internal const int F_GETFL = 3, F_DUPFD_CLOEXEC = 1030, O_ACCMODE = 3, O_WRONLY = 1;

    /// <summary>fcntl(2) of the commands that take an int or nothing (the third argument is then ignored).</summary>
    [LibraryImport("libc", SetLastError = true)]
    internal static partial int fcntl(int fd, int command, int argument);

    /// <summary>RLIMIT_MEMLOCK (asm-generic/resource.h; the same on x86-64 and arm64).</summary>
    internal const int RLIMIT_MEMLOCK = 8;

    /// <summary>RLIM_INFINITY for 64-bit rlim_t.</summary>
    internal const ulong RLIM_INFINITY = ulong.MaxValue;

    /// <summary>struct rlimit with 64-bit rlim_t, as on every 64-bit Linux ABI.</summary>
    internal struct RLimit
    {
        public ulong Current;
        public ulong Maximum;
    }

    [LibraryImport("libc", SetLastError = true)]
    internal static partial int getrlimit(int resource, out RLimit rlim);

    [LibraryImport("libc", SetLastError = true)]
    internal static partial int setrlimit(int resource, in RLimit rlim);

    /// <summary>IF_NAMESIZE: interface names are at most 15 bytes plus a NUL.</summary>
    internal const int IF_NAMESIZE = 16;

    /// <summary>The index of the named interface, or 0 if there is none.</summary>
    [LibraryImport("libc", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial uint if_nametoindex(string name);

    /// <summary>Writes the name of interface <paramref name="index"/> into
    /// <paramref name="name"/> (IF_NAMESIZE bytes); returns null if there is none.</summary>
    [LibraryImport("libc", SetLastError = true)]
    internal static partial byte* if_indextoname(uint index, byte* name);

    // Sockets, for rtnetlink (see RtNetlink). Values are the same on x86-64 and arm64.
    internal const int AF_NETLINK = 16, SOCK_RAW = 3, SOCK_CLOEXEC = 0x80000, NETLINK_ROUTE = 0;
    internal const int SOL_SOCKET = 1, SO_RCVTIMEO = 20;
    internal const int SOL_NETLINK = 270, NETLINK_CAP_ACK = 10, NETLINK_EXT_ACK = 11;

    [LibraryImport("libc", SetLastError = true)]
    internal static partial int socket(int domain, int type, int protocol);

    [LibraryImport("libc", SetLastError = true)]
    internal static partial int bind(int fd, void* addr, uint addrLength);

    [LibraryImport("libc", SetLastError = true)]
    internal static partial int setsockopt(int fd, int level, int name, void* value, uint valueLength);

    [LibraryImport("libc", SetLastError = true)]
    internal static partial nint send(int fd, void* buf, nuint length, int flags);

    [LibraryImport("libc", SetLastError = true)]
    internal static partial nint recv(int fd, void* buf, nuint length, int flags);

    // open(2) flags; O_RDONLY and O_CLOEXEC are the same on x86-64 and arm64.
    internal const int O_RDONLY = 0, O_CLOEXEC = 0x80000;

    /// <summary>Opens a path; for a directory, O_RDONLY is enough (O_DIRECTORY's value
    /// differs per architecture, so it isn't used).</summary>
    [LibraryImport("libc", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int open(string path, int flags);

    [LibraryImport("libc", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial byte* realpath(string path, byte* resolved);

    /// <summary>access(2) modes, and faccessat's directory and flag for "the current one" and "as the effective user"; the same on every architecture.</summary>
    internal const int R_OK = 4, X_OK = 1;
    private const int AT_FDCWD = -100, AT_EACCESS = 0x200;

    [LibraryImport("libc", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int faccessat(int dirfd, string path, int mode, int flags);

    /// <summary>Whether the path is there and the process, as its effective user, may access it in <paramref name="mode"/>.</summary>
    internal static bool CanAccess(string path, int mode) => faccessat(AT_FDCWD, path, mode, AT_EACCESS) == 0;

    /// <summary>The path with every symbolic link in it followed, as /proc/&lt;pid&gt;/maps names files.</summary>
    internal static string RealPath(string path)
    {
        byte* buffer = stackalloc byte[4096]; // PATH_MAX
        if (realpath(path, buffer) == null)
            throw new IOException($"realpath({path}) failed with errno {Marshal.GetLastPInvokeError()}.");
        return Marshal.PtrToStringUTF8((nint)buffer)!;
    }

    internal static void* Mmap(nuint length, int prot, int fd, long offset, void* address = null)
    {
        // The address is a hint, not MAP_FIXED, which would take over whatever is there.
        void* p = mmap(address, length, prot, MAP_SHARED, fd, offset);
        if (p == (void*)(-1))
            throw new IOException($"mmap({length} bytes, offset {offset}) failed with errno {Marshal.GetLastPInvokeError()}.");
        return p;
    }

    internal static void Munmap(void* addr, nuint length) => munmap(addr, length);

    internal static int EventFd()
    {
        int fd = eventfd(0, EFD_NONBLOCK | EFD_CLOEXEC);
        if (fd < 0)
            throw new IOException($"eventfd failed with errno {Marshal.GetLastPInvokeError()}.");
        return fd;
    }
}
