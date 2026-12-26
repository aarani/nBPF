using System.Net.Sockets;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Nbpf.Core.Tests;

/// <summary>Descriptors sent over a Unix socket (<c>SCM_RIGHTS</c>), which gives the receiver descriptors of its own for the same open files.</summary>
internal static unsafe partial class PassedDescriptors
{
    private const int SOL_SOCKET = 1, SCM_RIGHTS = 1, MSG_CMSG_CLOEXEC = 0x40000000;

    // struct iovec, msghdr and cmsghdr of 64-bit Linux.
    private struct IoVector
    {
        public byte* Base;
        public nuint Length;
    }

    private struct MessageHeader
    {
        public void* Name;
        public uint NameLength;
        public IoVector* Vectors;
        public nuint VectorCount;
        public byte* Control;
        public nuint ControlLength;
        public int Flags;
    }

    private struct ControlHeader
    {
        public nuint Length;
        public int Level;
        public int Type;
    }

    [LibraryImport("libc", SetLastError = true)]
    private static partial nint sendmsg(int socket, MessageHeader* message, int flags);

    [LibraryImport("libc", SetLastError = true)]
    private static partial nint recvmsg(int socket, MessageHeader* message, int flags);

    /// <summary>The bytes of a control message that holds <paramref name="count"/> descriptors (CMSG_SPACE).</summary>
    private static int Space(int count) => sizeof(ControlHeader) + (count * sizeof(int) + 7) / 8 * 8;

    internal static void Send(Socket socket, params SafeHandle[] descriptors)
    {
        var control = new byte[Space(descriptors.Length)];
        byte data = 0;
        fixed (byte* c = control)
        {
            var header = (ControlHeader*)c;
            header->Length = (nuint)(sizeof(ControlHeader) + descriptors.Length * sizeof(int));
            header->Level = SOL_SOCKET;
            header->Type = SCM_RIGHTS;
            var fds = (int*)(c + sizeof(ControlHeader));
            for (var i = 0; i < descriptors.Length; i++)
                fds[i] = (int)descriptors[i].DangerousGetHandle();

            var vector = new IoVector { Base = &data, Length = 1 };
            var message = new MessageHeader { Vectors = &vector, VectorCount = 1, Control = c, ControlLength = (nuint)control.Length };
            var sent = sendmsg((int)socket.Handle, &message, 0);
            if (sent != 1)
                throw new InvalidOperationException($"sendmsg failed with errno {Marshal.GetLastPInvokeError()}.");
        }

        GC.KeepAlive(descriptors);
    }

    internal static SafeFileHandle[] Receive(Socket socket, int count)
    {
        var control = new byte[Space(count)];
        byte data = 0;
        fixed (byte* c = control)
        {
            var vector = new IoVector { Base = &data, Length = 1 };
            var message = new MessageHeader { Vectors = &vector, VectorCount = 1, Control = c, ControlLength = (nuint)control.Length };
            var received = recvmsg((int)socket.Handle, &message, MSG_CMSG_CLOEXEC);
            var header = (ControlHeader*)c;
            if (received != 1 || header->Type != SCM_RIGHTS || (int)header->Length != sizeof(ControlHeader) + count * sizeof(int))
                throw new InvalidOperationException($"recvmsg gave no {count} descriptors (errno {Marshal.GetLastPInvokeError()}).");

            var fds = (int*)(c + sizeof(ControlHeader));
            var handles = new SafeFileHandle[count];
            for (var i = 0; i < count; i++)
                handles[i] = new SafeFileHandle(fds[i], ownsHandle: true);
            return handles;
        }
    }
}
