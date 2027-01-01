using System.Reflection;
using System.Reflection.Emit;
using Nbpf.Compiler.IL;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>What the IL reader says about the XdpDrop fixture, which is what the rest of the compiler will consume.</summary>
public class IlReaderFixtureTests
{
    private static IEnumerable<MethodRef> Calls(ClrMethod method) =>
        method.Body!.Instructions.Select(i => i.Operand).OfType<MethodRef>();

    [Fact]
    public void Filter_calls_resolve_to_definitions_in_the_Kernel_assembly()
    {
        var atomicAdd = Calls(IlCorpus.Filter).Single(c => c.Name == "Add");
        Assert.Equal("void Nbpf.Kernel.Atomic::Add(ulong&, ulong)", atomicAdd.ToString());

        // The call goes through a reference into Nbpf.Kernel; the reader chased it to the definition.
        var definition = Assert.NotNull(atomicAdd.Definition);
        Assert.Equal("Nbpf.Kernel", definition.Assembly.Name);
        Assert.Equal(atomicAdd.Name, definition.Assembly.Metadata.GetString(
            definition.Assembly.Metadata.GetMethodDefinition((System.Reflection.Metadata.MethodDefinitionHandle)definition.Handle).Name));
    }

    [Fact]
    public void Filter_map_lookup_names_the_instantiated_generic_and_resolves_its_method()
    {
        var lookup = Calls(IlCorpus.Filter).Single(c => c.Name == "Lookup");

        Assert.Equal("Nbpf.Kernel.ArrayMap<uint, ulong>", lookup.DeclaringType.ToString());
        Assert.IsType<GenericInstSig>(lookup.DeclaringType);
        Assert.True(lookup.Signature.HasThis);
        Assert.Equal("Nbpf.Kernel.MapValue<!1>", lookup.Signature.ReturnType.ToString());
        Assert.Equal("Nbpf.Kernel", lookup.Definition!.Value.Assembly.Name);
    }

    [Fact]
    public void Filter_TryRead_calls_are_generic_method_instantiations()
    {
        var reads = Calls(IlCorpus.Filter).Where(c => c.Name == "TryRead").ToList();

        Assert.Equal(
            ["Nbpf.Kernel.Structs.Ethhdr", "Nbpf.Kernel.Structs.Iphdr", "Nbpf.Kernel.Structs.Udphdr"],
            reads.Select(r => Assert.Single(r.GenericArguments).ToString()));
        Assert.All(reads, r => Assert.Equal("Nbpf.Kernel", r.Definition!.Value.Assembly.Name));
        // The element types are structs; a struct is not a class when the compiler lays out locals.
        Assert.All(reads, r => Assert.True(((NamedSig)r.GenericArguments[0]).IsValueType));
    }

    [Fact]
    public void Filter_reads_the_rodata_field_and_the_map_field_from_its_own_class()
    {
        var fields = IlCorpus.Filter.Body!.Instructions
            .Where(i => i.OpCode == OpCodes.Ldsfld).Select(i => (FieldRef)i.Operand!).ToList();

        Assert.Equal(["BlockedPort", "drops"], fields.Select(f => f.Name));
        Assert.Equal("ushort", fields[0].FieldType.ToString());
        Assert.Equal("Nbpf.Kernel.ArrayMap<uint, ulong>", fields[1].FieldType.ToString());
        Assert.All(fields, f => Assert.Equal("Nbpf.Compiler.Fixtures", f.Definition!.Value.Assembly.Name));
    }

    [Fact]
    public void Filter_locals_are_the_headers_and_the_map_result()
    {
        Assert.Equal(
            ["Nbpf.Kernel.Packet", "Nbpf.Kernel.Structs.Ethhdr", "Nbpf.Kernel.Structs.Iphdr", "Nbpf.Kernel.Structs.Udphdr", "Nbpf.Kernel.MapValue<ulong>"],
            IlCorpus.Filter.Body!.Locals.Select(l => l.ToString()));
    }

    [Fact]
    public void The_static_constructor_stores_the_rodata_constant()
    {
        // The one static-constructor shape the compiler recognizes (docs/compiler/authoring-surface.md).
        var cctor = IlCorpus.Method(IlCorpus.Fixtures, "Nbpf.Compiler.Fixtures.XdpDrop", ".cctor");
        var body = cctor.Body!.Instructions;

        Assert.Equal(["ldc.i4", "stsfld", "ret"], body.Select(i => i.OpCode.Name));
        Assert.Equal(13132, body[0].Operand);
        Assert.Equal("BlockedPort", ((FieldRef)body[1].Operand!).Name);
    }

    [Fact]
    public void Sequence_points_map_each_statement_to_its_source_line()
    {
        var filter = IlCorpus.Filter;
        var body = filter.Body!;
        var document = body.SequencePoints.First(p => !p.IsHidden).Document;
        Assert.True(File.Exists(document), $"the PDB names {document}, which should be this checkout's fixture source");
        var source = File.ReadAllLines(document);

        string LineAt(Instruction instruction) => source[body.SourceAt(instruction.Offset)!.StartLine - 1];

        Assert.Contains("Atomic.Add", LineAt(body.Instructions.Single(i => i.Operand is MethodRef { Name: "Add" })));
        Assert.Contains("drops.Lookup", LineAt(body.Instructions.Single(i => i.Operand is MethodRef { Name: "Lookup" })));
        Assert.Contains("BlockedPort", LineAt(body.Instructions.First(i => i.Operand is FieldRef { Name: "BlockedPort" })));
        Assert.Contains("return XdpAction.Drop", LineAt(body.Instructions[^2]));
        Assert.Contains("return XdpAction.Drop", LineAt(body.Instructions[^1]));
    }

    [Fact]
    public void Every_instruction_of_Filter_has_a_source_line()
    {
        var body = IlCorpus.Filter.Body!;

        Assert.All(body.Instructions, i => Assert.NotNull(body.SourceAt(i.Offset)));
    }

    [Fact]
    public void Attributes_decode_with_their_arguments()
    {
        var xdpDrop = IlCorpus.Type(IlCorpus.Fixtures, "Nbpf.Compiler.Fixtures.XdpDrop");

        var bpfObject = Assert.Single(xdpDrop.CustomAttributes, a => a.TypeName == "Nbpf.Kernel.BpfObjectAttribute");
        var license = Assert.Single(bpfObject.NamedArguments);
        Assert.Equal(("License", "GPL"), (license.Name, license.Value));

        var drops = xdpDrop.Fields.Single(f => f.Name == "drops");
        var maxEntries = Assert.Single(drops.CustomAttributes, a => a.TypeName == "Nbpf.Kernel.MaxEntriesAttribute");
        Assert.Equal(1, Assert.Single(maxEntries.FixedArguments).Value);

        var filter = IlCorpus.Filter;
        var xdp = Assert.Single(filter.CustomAttributes, a => a.TypeName == "Nbpf.Kernel.XdpAttribute");
        Assert.Empty(xdp.FixedArguments);
    }

    [Fact]
    public void Attribute_arguments_decode_across_assemblies_including_enums_and_strings()
    {
        // XdpAttribute is declared in Nbpf.Kernel with [AttributeUsage(AttributeTargets.Method, ...)].
        var xdp = IlCorpus.Type(IlCorpus.Kernel, "Nbpf.Kernel.XdpAttribute");
        var usage = Assert.Single(xdp.CustomAttributes, a => a.TypeName == "System.AttributeUsageAttribute");

        Assert.Equal((int)AttributeTargets.Method, Assert.Single(usage.FixedArguments).Value);
        Assert.Equal(["AllowMultiple", "Inherited"], usage.NamedArguments.Select(n => n.Name));
        Assert.All(usage.NamedArguments, n => Assert.Equal(false, n.Value));
    }

    [Fact]
    public void Value_types_in_other_assemblies_are_known_to_be_value_types()
    {
        // XdpContext is a ref struct defined in Nbpf.Kernel; the fixture only references it.
        var parameter = Assert.IsType<NamedSig>(IlCorpus.Filter.Signature.Parameters[0]);

        Assert.Equal("Nbpf.Kernel.XdpContext", parameter.FullName);
        Assert.True(parameter.IsValueType);
        Assert.Equal("Nbpf.Kernel", parameter.Definition!.Value.Assembly.Name);
    }

    [Fact]
    public void A_reference_into_an_assembly_that_is_not_found_stays_symbolic()
    {
        using var set = new AssemblySet();
        var kernel = set.Open(IlCorpus.KernelPath); // its own directory is searched, so System.* isn't there

        var fetchAdd = IlCorpus.Type(kernel, "Nbpf.Kernel.Atomic").Methods
            .Single(m => m.Name == "FetchAdd" && m.Signature.Parameters[0].ToString() == "int&");
        var interlocked = fetchAdd.Body!.Instructions.Select(i => i.Operand).OfType<MethodRef>().First();

        Assert.Equal("System.Threading.Interlocked", interlocked.DeclaringType.ToString());
        Assert.Null(interlocked.Definition);
        Assert.Null(((NamedSig)interlocked.DeclaringType).Definition);
    }
}
