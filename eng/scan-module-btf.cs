// SPDX-License-Identifier: GPL-2.0-only
// Reads the BTF of every kernel module under the given directories (the unpacked module packages of a release) and writes that of each module which has
// something a BPF program uses, as <output directory>/module-<name>.btf:
//
//   - a kernel function for programs to call: a function of the module's own tagged bpf_kfunc, or
//   - a struct_ops structure programs can implement: a structure of its own called bpf_struct_ops_<name>, which the loader looks for in modules.
//
// No module is named here or anywhere else: what the release ships and what is in its BTF is the whole list. eng/fetch-ubuntu-btf.sh runs it.
//
//   dotnet run eng/scan-module-btf.cs -- <vmlinux.btf> <output directory> <directory of modules>...
//
// Needs zstd on the PATH.
#:project ../src/Nbpf.Btf/Nbpf.Btf.csproj
#:property PublishAot=false
#:property TreatWarningsAsErrors=false
#:property NuGetAudit=false
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using Nbpf.Btf;

if (args.Length < 3)
    return Fail("usage: dotnet run eng/scan-module-btf.cs -- <vmlinux.btf> <output directory> <directory of modules>...");

var kernel = BtfReader.Read(File.ReadAllBytes(args[0]));
var output = args[1];
Directory.CreateDirectory(output);

// Every file named like a module, whatever it is compressed with: one that cannot be read fails the run, rather than being left out in silence.
var files = args[2..].SelectMany(directory => Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories)
        .Where(path => path.EndsWith(".ko", StringComparison.Ordinal) || Path.GetFileName(path).Contains(".ko.", StringComparison.Ordinal))
        .Select(path => (Package: Path.GetFileName(directory), Path: path, Relative: Path.GetRelativePath(directory, path))))
    .OrderBy(f => f.Package, StringComparer.Ordinal).ThenBy(f => f.Relative, StringComparer.Ordinal).ToList();

var found = new ConcurrentBag<Module>();
var failed = new ConcurrentBag<string>();
var withoutBtf = 0;
Parallel.ForEach(files, file =>
{
    try
    {
        var elf = Contents(file.Path);
        var btf = Section(elf, ".BTF");
        if (btf is null)
        {
            Interlocked.Increment(ref withoutBtf);
            return;
        }

        // A module built outside the kernel's tree may be split from a base of its own (.BTF.base) that the loading kernel relocates.
        var own = Section(elf, ".BTF.base") is { } distilled
            ? BtfReader.ReadSplit(btf, BtfReader.Read(distilled))
            : BtfReader.ReadSplit(btf, kernel);
        var kfuncs = own.OwnTypes.OfType<IBtfDeclTag>().Count(t => t.Value == "bpf_kfunc" && t.ComponentIndex == -1 && t.Target is IBtfFunc);
        var structOps = own.OwnTypes.OfType<IBtfStruct>().Where(t => t.Name?.StartsWith("bpf_struct_ops_", StringComparison.Ordinal) == true)
            .Select(t => t.Name!["bpf_struct_ops_".Length..]).Order(StringComparer.Ordinal).ToList();
        if (kfuncs == 0 && structOps.Count == 0)
            return;

        if (Section(elf, ".BTF.base") is not null)
            throw new InvalidDataException("has something for programs, and its BTF is split from a base of its own, which is not the form pinned here");

        // The kernel's name of a module (as under /sys/kernel/btf) has underscores where the file may have hyphens.
        var name = Path.GetFileName(file.Path);
        name = name[..name.IndexOf(".ko", StringComparison.Ordinal)].Replace('-', '_');
        found.Add(new Module(name, file.Package, file.Relative, kfuncs, structOps, btf));
    }
    catch (Exception e)
    {
        failed.Add($"{file.Package}: {file.Relative}: {e.Message}");
    }
});

if (!failed.IsEmpty)
    return Fail($"{failed.Count} module(s) could not be read:\n  " + string.Join("\n  ", failed.Order(StringComparer.Ordinal).Take(20)));
if (found.IsEmpty)
    return Fail($"none of the {files.Count} modules has a kernel function or a struct_ops structure, which no kernel release is like: the packages or the test are wrong");

var kept = found.OrderBy(m => m.Name, StringComparer.Ordinal).ThenBy(m => m.Package, StringComparer.Ordinal).GroupBy(m => m.Name).ToList();
foreach (var same in kept)
{
    var first = same.First();
    if (same.Any(m => !m.Btf.AsSpan().SequenceEqual(first.Btf)))
        return Fail($"two different modules called '{same.Key}' have something for programs: {string.Join(", ", same.Select(m => $"{m.Package}: {m.Path}"))}");

    File.WriteAllBytes(Path.Combine(output, $"module-{same.Key}.btf"), first.Btf);
    var has = new List<string>();
    if (first.Kfuncs > 0)
        has.Add($"{first.Kfuncs} kfuncs");
    if (first.StructOps.Count > 0)
        has.Add("struct_ops " + string.Join(", ", first.StructOps));
    Console.WriteLine($"{same.Key}: {string.Join("; ", has)} ({first.Package}: {first.Path})");
}

Console.WriteLine($"{kept.Count} of {files.Count} modules have something for programs; {withoutBtf} have no BTF");
foreach (var package in files.GroupBy(f => f.Package).OrderBy(g => g.Key, StringComparer.Ordinal))
    Console.WriteLine($"  {package.Key}: {package.Count()} modules");
return 0;

static int Fail(string message)
{
    Console.Error.WriteLine("scan-module-btf: " + message);
    return 1;
}

static byte[] Contents(string path)
{
    if (path.EndsWith(".ko", StringComparison.Ordinal))
        return File.ReadAllBytes(path);
    if (!path.EndsWith(".ko.zst", StringComparison.Ordinal))
        throw new InvalidDataException("a compression this script does not read");

    var info = new ProcessStartInfo("zstd", ["-dcq", path]) { RedirectStandardOutput = true };
    using var process = Process.Start(info) ?? throw new InvalidOperationException("cannot start zstd");
    var bytes = new MemoryStream();
    process.StandardOutput.BaseStream.CopyTo(bytes);
    process.WaitForExit();
    return process.ExitCode == 0 ? bytes.ToArray() : throw new InvalidDataException($"zstd failed with {process.ExitCode}");
}

// The contents of a section of a little-endian ELF64, by name.
static byte[]? Section(byte[] elf, string wanted)
{
    if (elf is not [0x7f, (byte)'E', (byte)'L', (byte)'F', 2, 1, ..])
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

sealed record Module(string Name, string Package, string Path, int Kfuncs, List<string> StructOps, byte[] Btf);
