using System.Buffers.Binary;
using System.Text;

namespace Nbpf.Core.ObjectFile;

/// <summary>What a signed loader's signature covers, which the kernel fixes: it changed in Linux 7.3.</summary>
internal enum SignatureCoverage : uint
{
    /// <summary>Linux 6.18 to 7.2: the loader's instructions. The loader checks its data itself, against a hash the instructions hold.</summary>
    Instructions = 1,

    /// <summary>Linux 7.3 on: the loader's instructions followed by its data, which the kernel checks together.</summary>
    InstructionsAndData = 2,
}

/// <summary>
/// A <c>&lt;Type&gt;.bpf.signed</c> file: a signed loader program and what the host needs to use what it loads (<c>NbpfSign=kernel</c>, and
/// <see cref="BpfObject.LoadSigned(byte[], BpfSignedLoadOptions?)"/>). All integers are little-endian:
/// <code>
/// 0   "nBPFsign"
/// 8   version (1)
/// 12  what the signature covers (<see cref="SignatureCoverage"/>)
/// 16  the lengths of the object, the instructions, the data and the signature, and the number of maps and of programs (4 bytes each)
/// 40  the object, the instructions, the data, the signature, and the names of the maps and then the programs, each NUL-terminated
/// </code>
/// The instructions, the data and the signature are what the kernel is given. The object is the one the loader was generated from: the host reads names,
/// types, global variables and section names from it, and the signature does not cover it. The names are in the order the loader returns descriptors.
/// </summary>
internal sealed record SignedLoaderFile(
    SignatureCoverage Coverage, byte[] Object, byte[] Instructions, byte[] Data, byte[] Signature, IReadOnlyList<string> Maps, IReadOnlyList<string> Programs)
{
    private const int HeaderSize = 40;
    private const uint Version = 1;
    private const int MaxNames = 4096;

    private static ReadOnlySpan<byte> Magic => "nBPFsign"u8;

    internal byte[] Write()
    {
        var names = Encoding.UTF8.GetBytes(string.Concat(Maps.Concat(Programs).Select(n => n + '\0')));
        var file = new byte[HeaderSize + Object.Length + Instructions.Length + Data.Length + Signature.Length + names.Length];
        Magic.CopyTo(file);
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(8), Version);
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(12), (uint)Coverage);
        int[] counts = [Object.Length, Instructions.Length, Data.Length, Signature.Length, Maps.Count, Programs.Count];
        for (var i = 0; i < counts.Length; i++)
            BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(16 + 4 * i), counts[i]);

        var at = HeaderSize;
        foreach (var part in (byte[][])[Object, Instructions, Data, Signature, names])
        {
            part.CopyTo(file, at);
            at += part.Length;
        }

        return file;
    }

    /// <exception cref="InvalidDataException">The bytes are not such a file.</exception>
    internal static SignedLoaderFile Read(ReadOnlySpan<byte> file)
    {
        if (file.Length < HeaderSize || !file.StartsWith(Magic))
            throw new InvalidDataException("This is not a signed loader: a .bpf.signed file starts with \"nBPFsign\". A .bpf.o is loaded with BpfObject.Load.");
        if (BinaryPrimitives.ReadUInt32LittleEndian(file[8..]) is var version && version != Version)
            throw new InvalidDataException($"The signed loader is of format version {version}, and this Nbpf.Core reads version {Version}.");

        var coverage = (SignatureCoverage)BinaryPrimitives.ReadUInt32LittleEndian(file[12..]);
        Span<int> counts = stackalloc int[6];
        for (var i = 0; i < counts.Length; i++)
        {
            counts[i] = BinaryPrimitives.ReadInt32LittleEndian(file[(16 + 4 * i)..]);
            if (counts[i] < 0 || counts[i] > file.Length)
                throw Damaged();
        }

        var (maps, programs) = (counts[4], counts[5]);
        if (coverage is not (SignatureCoverage.Instructions or SignatureCoverage.InstructionsAndData) || maps > MaxNames || programs > MaxNames)
            throw Damaged();

        var rest = file[HeaderSize..];
        var parts = new byte[4][];
        for (var i = 0; i < parts.Length; i++)
        {
            if (counts[i] > rest.Length)
                throw Damaged();
            parts[i] = rest[..counts[i]].ToArray();
            rest = rest[counts[i]..];
        }

        // An unsigned program is one the kernel loads without a word, so a file without a signature is refused here.
        if (parts[0].Length == 0 || parts[1].Length == 0 || parts[1].Length % 8 != 0 || parts[2].Length == 0 || parts[3].Length == 0)
            throw Damaged();

        var names = new List<string>(maps + programs);
        while (names.Count < maps + programs)
        {
            var end = rest.IndexOf((byte)0);
            if (end < 0)
                throw Damaged();
            names.Add(Encoding.UTF8.GetString(rest[..end]));
            rest = rest[(end + 1)..];
        }

        if (!rest.IsEmpty)
            throw Damaged();
        return new SignedLoaderFile(coverage, parts[0], parts[1], parts[2], parts[3], names[..maps], names[maps..]);

        static InvalidDataException Damaged() => new("The signed loader is damaged: its parts are not what its header says.");
    }
}
