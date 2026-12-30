using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Nbpf.Core.ObjectFile;

namespace Nbpf.Core.Native;

/// <summary>The bpf(2) commands a signed loader takes, as libbpf's light skeleton issues them (tools/lib/bpf/skel_internal.h).</summary>
internal static unsafe partial class BpfSyscall
{
    private const int ENOPKG = 65, EBADMSG = 74, ENOKEY = 126, EKEYEXPIRED = 127, EKEYREVOKED = 128, EKEYREJECTED = 129;

    /// <summary>
    /// The map a signed loader reads what it installs from: one value, the data, which only the program with these instructions may use, frozen so that
    /// it cannot change once the kernel has checked it.
    /// </summary>
    internal static BpfMapHandle CreateLoaderData(ReadOnlySpan<byte> instructions, ReadOnlySpan<byte> data, SignatureCoverage coverage)
    {
        MemlockLimit.EnsureRaised();
        Span<byte> digest = stackalloc byte[SHA256.HashSizeInBytes];
        SHA256.HashData(instructions, digest);

        var map = new BpfMapHandle();
        fixed (byte* hash = digest)
        {
            var attr = new KernelMapCreateAttr
            {
                MapType = (uint)BpfMapType.Array,
                KeySize = sizeof(uint),
                ValueSize = (uint)data.Length,
                MaxEntries = 1,
                ExclProgHash = (ulong)hash,
                ExclProgHashSize = (uint)digest.Length,
            };
            CopyName("__loader.map", attr.MapName);
            var fd = Invoke(BpfCmd.MapCreate, ref attr);
            if (fd < 0)
            {
                // A kernel before 6.18 knows nothing of the hash, and says so of the bytes it does not know.
                throw -fd is EINVAL or E2BIG
                    ? new BpfFeatureUnsupportedException("signed BPF programs", "6.18", -fd)
                    : TranslateError(-fd, "BPF_MAP_CREATE of a signed loader's data");
            }

            map.SetFd(fd);
        }

        try
        {
            ReadOnlySpan<byte> key = stackalloc byte[sizeof(uint)];
            UpdateElem(map, key, data, MapUpdateFlags.Any);
            FreezeMap(map);

            // Before 7.3 the loader compares the map's hash with the one in its instructions, and the kernel computes it when asked for it.
            if (coverage == SignatureCoverage.Instructions)
            {
                byte* computed = stackalloc byte[SHA256.HashSizeInBytes];
                var info = new KernelMapInfo { Hash = (ulong)computed, HashSize = SHA256.HashSizeInBytes };
                GetInfo(map, MemoryMarshal.AsBytes(new Span<KernelMapInfo>(ref info)));
            }

            return map;
        }
        catch
        {
            map.Dispose();
            throw;
        }
    }

    /// <summary>Loads the loader, whose signature the kernel verifies against the keyring before it verifies the program.</summary>
    internal static BpfProgHandle LoadSignedLoader(
        ReadOnlySpan<byte> instructions, ReadOnlySpan<byte> signature, int keyringId, BpfMapHandle data, SignatureCoverage coverage)
    {
        var log = new byte[64 * 1024];
        var license = "Dual BSD/GPL\0"u8;
        var mapFd = data.Fd;
        int fd;
        fixed (byte* insns = instructions)
        fixed (byte* sig = signature)
        fixed (byte* logPtr = log)
        fixed (byte* licensePtr = license)
        {
            var attr = new KernelProgLoadAttr
            {
                ProgType = (uint)BpfProgType.Syscall,
                InsnCnt = (uint)(instructions.Length / 8),
                Insns = (ulong)insns,
                License = (ulong)licensePtr,
                LogLevel = 1,
                LogSize = (uint)log.Length,
                LogBuf = (ulong)logPtr,
                ProgFlags = SleepableFlag,
                FdArray = (ulong)(&mapFd),
                FdArrayCnt = coverage == SignatureCoverage.InstructionsAndData ? 1u : 0,
                Signature = (ulong)sig,
                SignatureSize = (uint)signature.Length,
                KeyringId = keyringId,
            };
            CopyName("__loader.prog", attr.ProgName);
            var copy = attr; // a lambda cannot take a local by reference
            fd = RetryWhileInterrupted(() =>
            {
                var attempt = copy;
                return Invoke(BpfCmd.ProgLoad, ref attempt);
            });
        }

        if (fd < 0)
            throw SignedLoadError(-fd, keyringId, coverage, LogText(log));

        var handle = new BpfProgHandle();
        handle.SetFd(fd);
        return handle;
    }

    private static string LogText(byte[] log)
    {
        var end = Array.IndexOf<byte>(log, 0);
        return Encoding.UTF8.GetString(log, 0, end < 0 ? log.Length : end);
    }

    /// <summary>Why a kernel would not have a signed loader, in words; the log is the verifier's, where it wrote one.</summary>
    internal static BpfException SignedLoadError(int errno, int keyringId, SignatureCoverage coverage, string log)
    {
        const string operation = "BPF_PROG_LOAD of a signed loader";
        var made = coverage == SignatureCoverage.InstructionsAndData ? "for Linux 7.3 and later" : "for Linux 6.18 to 7.2";
        var why = errno switch
        {
            EPERM when log.Length == 0 => null,
            // Before 7.3 the kernel says nothing more than EINVAL of a keyring it cannot find.
            EINVAL when log.Trim().Length == 0 || log.Contains("cannot resolve signing keyring", StringComparison.Ordinal) =>
                $"the kernel refused it as invalid (errno {EINVAL}): most often there is no keyring {keyringId} that this process can search",
            ENOKEY => $"no key in keyring {keyringId} verifies the signature: the certificate that signed the loader is not in it",
            EKEYEXPIRED => "the key that signed the loader has expired",
            EKEYREVOKED => "the key that signed the loader has been revoked",
            EKEYREJECTED => $"the kernel rejected the signature (the loader was signed {made}: on a kernel of the other side of 7.3 it does not verify)",
            ENOPKG => "the kernel has no verifier for the signature's algorithm",
            EBADMSG => "the kernel cannot read the signature",
            _ => $"errno {errno} (the loader was signed {made})",
        };
        if (why is null)
            return TranslateError(errno, operation);
        var tail = log.Trim();
        return new BpfException(
            $"{operation} failed: {why}.{(tail.Length == 0 ? "" : $"\n--- verifier log ---\n{(tail.Length > 4000 ? tail[^4000..] : tail)}")}", errno);
    }

    /// <summary>
    /// Runs the loader, which makes the maps and loads the programs and writes their descriptors into <paramref name="context"/>. Returns 0, or what it
    /// (or running it) failed with, negated.
    /// </summary>
    internal static int RunLoader(BpfProgHandle loader, byte[] context)
    {
        fixed (byte* ctx = context)
        {
            var result = TryProgRunContext(loader, ctx, (uint)context.Length, out var error);
            return error != 0 ? -error : (int)result;
        }
    }
}
