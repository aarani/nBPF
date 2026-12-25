// SPDX-License-Identifier: GPL-2.0-only
// Cuts the .BTF section out of a Linux boot image (a bzImage / vmlinuz) or a compressed module (.ko.zst): what scripts/extract-vmlinux does (find a
// compressed stream that inflates to an ELF), then reads that ELF's .BTF section by hand, because the tools in a container only read their own
// architecture and the file may be for another.
//
//   dotnet run eng/extract-vmlinux-btf.cs -- <vmlinuz or .ko.zst> <output.btf>
//
// Needs zstd, xz, gzip and lz4 on the PATH for whichever the image uses.
#:property PublishAot=false
#:property TreatWarningsAsErrors=false
#:property NuGetAudit=false
using System.Buffers.Binary;
using System.Diagnostics;
using System.Text;

if (args.Length != 2)
    return Fail("usage: dotnet run eng/extract-vmlinux-btf.cs -- <vmlinuz or .ko.zst> <output.btf>");

byte[] image = File.ReadAllBytes(args[0]);
byte[]? elf = Vmlinux(image);
if (elf is null)
    return Fail($"no compressed ELF found in {args[0]}");
byte[]? btf = Section(elf, ".BTF");
if (btf is null)
    return Fail($"{args[0]} has no .BTF section");
File.WriteAllBytes(args[1], btf);
return 0;

static int Fail(string message)
{
    Console.Error.WriteLine(message);
    return 1;
}

// The first compressed stream in the image that inflates to an ELF.
static byte[]? Vmlinux(byte[] image)
{
    (byte[] Magic, string Tool)[] codecs =
    [
        ([0x28, 0xb5, 0x2f, 0xfd], "zstd"),
        ([0xfd, (byte)'7', (byte)'z', (byte)'X', (byte)'Z', 0x00], "xz"),
        ([0x1f, 0x8b, 0x08], "gzip"),
        ([0x02, 0x21, 0x4c, 0x18], "lz4"), // the legacy frame the kernel writes
    ];
    foreach (var (magic, tool) in codecs)
    {
        int pos = Find(image, magic, 0);
        while (pos != -1)
        {
            byte[] output = Decompress(tool, image.AsMemory(pos));
            if (output.Length >= 4 && output[0] == 0x7f && output[1] == (byte)'E' && output[2] == (byte)'L' && output[3] == (byte)'F')
                return output;
            pos = Find(image, magic, pos + 1);
        }
    }
    return null;
}

static int Find(byte[] data, byte[] needle, int start)
{
    int i = data.AsSpan(start).IndexOf(needle);
    return i < 0 ? -1 : start + i;
}

// Runs `<tool> -dcq` over the data and returns what it wrote, whatever its exit code: the stream is followed by the rest of the image, which makes the tool complain.
static byte[] Decompress(string tool, ReadOnlyMemory<byte> input)
{
    var info = new ProcessStartInfo(tool, "-dcq")
    {
        RedirectStandardInput = true,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
    };
    using var process = Process.Start(info) ?? throw new InvalidOperationException($"cannot start {tool}");
    var stdout = new MemoryStream();
    Task copy = process.StandardOutput.BaseStream.CopyToAsync(stdout);
    Task drain = process.StandardError.BaseStream.CopyToAsync(Stream.Null);
    try
    {
        process.StandardInput.BaseStream.Write(input.Span);
        process.StandardInput.Close();
    }
    catch (IOException)
    {
        // The tool stopped reading at the end of its stream.
    }
    Task.WaitAll(copy, drain);
    process.WaitForExit();
    return stdout.ToArray();
}

// The contents of a section of a little-endian ELF64, by name.
static byte[]? Section(byte[] elf, string wanted)
{
    if (elf[4] != 2 || elf[5] != 1)
        throw new InvalidDataException("expected a little-endian ELF64");
    ulong shoff = BinaryPrimitives.ReadUInt64LittleEndian(elf.AsSpan(0x28));
    int shentsize = BinaryPrimitives.ReadUInt16LittleEndian(elf.AsSpan(0x3A));
    int shnum = BinaryPrimitives.ReadUInt16LittleEndian(elf.AsSpan(0x3C));
    int shstrndx = BinaryPrimitives.ReadUInt16LittleEndian(elf.AsSpan(0x3E));

    // Section header: name (u32), type (u32), flags (u64), address (u64), file offset (u64), size (u64).
    (uint Name, long Offset, long Size) Header(int i)
    {
        var h = elf.AsSpan((int)shoff + i * shentsize);
        return (BinaryPrimitives.ReadUInt32LittleEndian(h), (long)BinaryPrimitives.ReadUInt64LittleEndian(h[24..]), (long)BinaryPrimitives.ReadUInt64LittleEndian(h[32..]));
    }

    long strings = Header(shstrndx).Offset;
    for (int i = 0; i < shnum; i++)
    {
        var (name, offset, size) = Header(i);
        var nameBytes = elf.AsSpan((int)(strings + name));
        nameBytes = nameBytes[..nameBytes.IndexOf((byte)0)];
        if (Encoding.ASCII.GetString(nameBytes) == wanted)
            return elf.AsSpan((int)offset, (int)size).ToArray();
    }
    return null;
}
