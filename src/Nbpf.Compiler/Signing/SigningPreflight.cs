using Nbpf.Btf;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Elf;
using Nbpf.Shared;

namespace Nbpf.Compiler.Signing;

/// <summary>
/// What an object may not have if it is to be signed. libbpf's loader generator (which bpftool and Shirudo both use) cannot carry these: it fails, crashes,
/// or writes into what gets signed something it read from the machine doing the build. So they are refused here, by name, before it runs.
/// </summary>
internal static class SigningPreflight
{
    /// <summary>The maps the loader makes for the object, by the names <see cref="BpfObject"/> gives them.</summary>
    /// <exception cref="NotSupportedException">The object has something a signed loader cannot carry; the message says what.</exception>
    internal static IReadOnlyList<string> Check(byte[] objectFile)
    {
        var elf = ElfReader.Read(objectFile);
        var rawBtf = elf.FindSection(".BTF") is { } section
            ? BtfHiddenFunctions.Apply(BtfDatasecFixup.Apply(section.Data, elf), elf)
            : null;
        var btf = rawBtf is null ? null : BtfReader.Read(rawBtf);

        var programs = BpfLinker.Programs(elf);
        if (programs.Any(p => p.Type == BpfProgType.StructOps))
            Refuse("it has struct_ops programs, which libbpf's loader generator does not support");
        if (programs.FirstOrDefault(p => p.Type == BpfProgType.Ext) is { Name: { } replacement })
            Refuse($"'{replacement}' is an [Freplace] program, which is loaded for a program already in the kernel: the build does not have one");
        if (btf?.Find(".kconfig", BtfKind.Datasec) is not null)
            Refuse("it reads the kernel's configuration (a __kconfig extern), which the loader generator would take from the machine doing the build");

        var specs = BpfMapPlanner.Plan(elf, btf);
        foreach (var spec in specs)
        {
            if (spec.ArenaData is not null)
                Refuse("it has [ArenaGlobal] variables, which libbpf's loader generator does not support");
            // The kernel loads no program that uses an arena until it knows the arena's address: map_extra, or the first mmap, which a loader cannot do.
            if (spec is { Type: BpfMapType.Arena, MapExtra: 0 })
                Refuse($"arena map '{spec.Name}' has no address, and a loader that runs in the kernel cannot map an arena to choose one: give it one with [ArenaAddress]");
            if (spec.PinByName)
                Refuse($"map '{spec.Name}' is pinned by name, which a loader that runs in the kernel cannot do: pin it from the host after the load");
            if (spec.Slots is { } slots && slots.Any(s => s.IsProgram))
                Refuse($"program array '{spec.Name}' has programs in it from the start, which libbpf's loader generator does not support: " +
                       "put them in from the host after the load");
            foreach (var each in (BpfMapSpec[])[spec, .. spec.Inner is { } inner ? [inner.Spec] : Array.Empty<BpfMapSpec>()])
            {
                if (each is { Type: BpfMapType.PerfEventArray, MaxEntries: 0 })
                    Refuse($"perf event array '{spec.Name}' has no [MaxEntries], so the loader generator would sign the number of CPUs of the machine " +
                           "doing the build: give it one for the machines it runs on");
            }
        }

        return [.. specs.Select(s => s.Name)];

        static void Refuse(string why) => throw new NotSupportedException($"This object cannot be signed: {why}.");
    }

    /// <summary>The name bpftool gives a map in a skeleton (<c>get_map_ident</c> in its gen.c).</summary>
    internal static string SkeletonName(string map)
    {
        if (GlobalDataSections.Classify(map) == GlobalDataKind.PerCpu)
            return Identifier(map[1..]);
        foreach (var kind in (string[])[".data", ".rodata", ".bss", ".kconfig"])
        {
            var at = map.IndexOf(kind, StringComparison.Ordinal);
            if (at >= 0)
                return Identifier(map[(at + 1)..]);
        }

        return map;
    }

    /// <summary>A C identifier, as bpftool makes one of a name.</summary>
    internal static string Identifier(string name) => new([.. name.Select(c => char.IsAsciiLetterOrDigit(c) ? c : '_')]);
}
