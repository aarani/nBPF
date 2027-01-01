using Nbpf.Compiler.Analysis;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.IL;
using Nbpf.Compiler.Ir;
using Nbpf.Compiler.NegativeFixtures;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>The kernel-surface table that the checker and the builder share, and the stack accounting.</summary>
public class RestrictionTests
{
    private static readonly string NegativePath = typeof(NullChecks).Assembly.Location;

    private static IrModule Compile(string name, out DiagnosticBag diagnostics, LoadedAssembly? assembly = null, bool optimize = true)
    {
        var set = new AssemblySet();
        assembly ??= set.Open(NegativePath);
        diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(assembly, diagnostics, t => t.FullName.EndsWith("." + name, StringComparison.Ordinal)));
        return new IlToIr(model, diagnostics, new Nbpf.Compiler.Helpers.CompilerOptions { Optimize = optimize }).BuildModule();
    }

    [Fact]
    public void Every_intrinsic_in_the_table_is_a_real_member_of_the_kernel_surface()
    {
        // A typo in the table would silently turn an intrinsic into a "not allowed" call.
        foreach (var key in KernelSurface.Intrinsics)
        {
            var (owner, member) = (key[..key.IndexOf("::", StringComparison.Ordinal)], key[(key.IndexOf("::", StringComparison.Ordinal) + 2)..]);
            var type = IlCorpus.KernelSurface.SelectMany(a => a.Types).SingleOrDefault(t => t.FullName == owner);
            Assert.True(type is not null, $"{key}: no type {owner} in Nbpf.Kernel");
            Assert.Contains(type.Methods, m => m.Name == member);
        }
    }

    [Fact]
    public void Every_stub_in_the_kernel_surface_is_an_intrinsic()
    {
        // A stub is a member whose body only throws KernelOnly; the compiler must know what it means,
        // or a program that calls it would be rejected with a puzzling "no BPF implementation yet".
        var stubs = IlCorpus.KernelSurface.SelectMany(a => a.Types)
            .SelectMany(t => t.Methods)
            .Where(m => m.Body is { } body && body.Instructions.Any(i => i.Operand is MethodRef { Name: "Exception", DeclaringType: NamedSig { FullName: "Nbpf.Kernel.KernelOnly" } }))
            .ToList();

        Assert.NotEmpty(stubs);
        foreach (var stub in stubs)
        {
            var owner = stub.DeclaringType.FullName;
            Assert.True(
                owner == "Nbpf.Kernel.Bpf" || KernelSurface.Intrinsics.Contains($"{owner}::{stub.Name}") || KernelSurface.IsKeyedMapMember(owner, stub.Name) || KernelSurface.IsSequenceMapMember(owner, stub.Name) || MapSurface.IsIntrinsic(owner, stub.Name) || KernelFields.Find(stub) is not null || ContextFields.Find(stub) is not null || ContextFields.FindPacket(stub) is not null || KernelFields.FindExists(stub) is not null || stub.CustomAttributes.Any(a => a.TypeName is "Nbpf.Kernel.HelperStubAttribute" or "Nbpf.Kernel.KfuncStubAttribute"),
                $"{owner}::{stub.Name} is a stub that the compiler does not lower");
        }
    }

    [Fact]
    public void The_register_argument_limit_is_five()
    {
        Assert.Equal(5, RestrictionChecker.MaxRegisterArguments);
    }

    // ------------------------------------------------------------ stack accounting

    [Fact]
    public void The_fixture_frame_is_its_three_header_slots_rounded_to_eight_plus_map_scratch()
    {
        var set = new AssemblySet();
        // The plain translation, where each header that is read is a slot.
        var module = Compile("XdpDrop", out var diagnostics, set.Open(IlCorpus.FixturesPath), optimize: false);
        var filter = module.Functions.Single(f => f.Method.Name == "Filter");

        Assert.Empty(diagnostics);
        Assert.Equal(16 + 24 + 8, filter.FrameBytes - filter.TemporaryBytes); // 14, 20 and 8 bytes, each up to a multiple of 8
        Assert.Equal(8, filter.TemporaryBytes); // the u32 lookup key
        Assert.Equal(56, filter.ChainBytes);
        Assert.Contains("; stack: 56 bytes (48 in slots, 8 map scratch); spills not counted", IrPrinter.Print(filter));
    }

    [Fact]
    public void The_fixture_frame_is_the_map_scratch_alone_once_its_headers_are_read_in_place()
    {
        var set = new AssemblySet();
        var module = Compile("XdpDrop", out var diagnostics, set.Open(IlCorpus.FixturesPath));
        var filter = module.Functions.Single(f => f.Method.Name == "Filter");

        Assert.Empty(diagnostics);
        Assert.Empty(filter.Slots);
        Assert.Equal((8, 8, 8), (filter.FrameBytes, filter.TemporaryBytes, filter.ChainBytes));
        Assert.Contains("; stack: 8 bytes (0 in slots, 8 map scratch); spills not counted", IrPrinter.Print(filter));
    }

    [Fact]
    public void A_struct_over_512_bytes_is_rejected_and_the_message_says_where_the_bytes_are()
    {
        Compile("StackUse", out var diagnostics);

        var message = diagnostics.Single(d => d.Message.StartsWith("'StackUse.OneBigLocal'", StringComparison.Ordinal));
        Assert.Equal(DiagnosticCodes.StackLimit, message.Code);
        Assert.Contains("needs at least 600 bytes", message.Message);
        Assert.Contains("BigScratch", message.Message);
        Assert.Contains("over BPF's 512-byte limit", message.Message);
    }

    [Fact]
    public void Frames_add_up_along_a_call_chain_and_a_program_that_fits_is_accepted()
    {
        var module = Compile("StackUse", out var diagnostics);

        var chain = diagnostics.Single(d => d.Message.StartsWith("'StackUse.ChainAddsUp'", StringComparison.Ordinal));
        Assert.Contains("608 bytes", chain.Message); // 304 + 304: each 300-byte struct rounds up to 304
        Assert.Contains("StackUse.ChainAddsUp 304 then StackUse.Inner 304", chain.Message);

        var fits = module.Functions.Single(f => f.Method.Name == "Fits");
        Assert.Equal(304, fits.ChainBytes);
        Assert.DoesNotContain(diagnostics, d => d.Message.Contains("'StackUse.Fits'"));
        Assert.Equal(2, diagnostics.Count);
    }

    [Fact]
    public void Stack_use_of_a_callee_is_counted_once_per_chain_not_once_per_call()
    {
        // Two calls to the same callee are two uses of the same frame, one after the other.
        var module = Compile("Restrictions", out _);
        var clean = module.Functions.Single(f => f.Method.Name == "CleanProgram");

        Assert.Equal(clean.FrameBytes, clean.ChainBytes); // its callees keep nothing in memory
    }

    // ------------------------------------------------------------ fields of the program's own structs

    [Fact]
    public void A_field_of_a_struct_local_is_read_in_place_at_its_offset_and_nested_structs_too()
    {
        var module = Compile("Restrictions", out var diagnostics);
        var function = module.Functions.Single(f => f.Method.Name == "ReadsFields");

        Assert.DoesNotContain(diagnostics, d => d.Message.Contains("ReadsFields"));
        var reads = function.Instructions.Where(i => i.Op == Op.Load && i.Operands[0].Kind == PtrKind.Stack).ToList();
        // Source (uint at 0), Port (ushort at 4), Bits.Flag (byte at 6: the struct's address plus 6).
        Assert.Equal([(MemType.U32, 0L), (MemType.U16, 4L)], reads.Take(2).Select(r => (r.MemType, r.Imm)));
        Assert.Equal(MemType.U8, reads[2].MemType);
        Assert.Equal(6, reads[2].Operands[0].Operands[1].Imm);
    }
}
