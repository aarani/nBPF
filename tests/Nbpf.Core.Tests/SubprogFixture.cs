using Nbpf.Btf;
using Nbpf.Core.ObjectFile;
using Nbpf.Elf;
using Nbpf.Shared;

namespace Nbpf.Core.Tests;

/// <summary>The clang object of tests/Nbpf.Elf.Tests/Fixtures/subprog-calls.bpf.c: subprograms, several globals, and maps that take BTF and refuse it.</summary>
internal static class SubprogFixture
{
    internal static byte[] Bytes { get; } =
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "subprog-calls.bpf.o"));

    internal static IElfObject Elf => ElfReader.Read(Bytes);

    /// <summary>The BTF as the loader has it, fixed up.</summary>
    internal static byte[] Btf => BtfDatasecFixup.Apply(Elf.FindSection(".BTF")!.Data, Elf);

    internal static IBtfExtInfo BtfExt => BtfExtReader.Read(Elf.FindSection(".BTF.ext")!.Data, Elf.FindSection(".BTF")!.Data);

    internal static readonly Dictionary<string, int> Fds = new()
    {
        ["counts"] = 101, ["pending"] = 102, [".rodata"] = 103, [".data"] = 104, [".bss"] = 105,
    };

    internal static LinkedProgram Linked => BpfLinker.Link(Elf, Fds).Single();
}
