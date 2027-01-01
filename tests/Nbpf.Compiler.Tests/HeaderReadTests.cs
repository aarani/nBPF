using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Nbpf.Compiler.Fixtures;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Helpers;
using Nbpf.Compiler.Ir;
using Nbpf.Compiler.Tests.Machine;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>What the optimizer leaves of the local a header was read into.</summary>
public enum HeaderLocal
{
    /// <summary>Nothing: every read of it is a read of the packet.</summary>
    Gone,

    /// <summary>The fields that are read after the packet may have changed, each saved in a local of its own; the header is not copied.</summary>
    FieldsSaved,

    /// <summary>The whole copy: the local's address is handed on, or the read's result is kept for later.</summary>
    Copied,
}

/// <summary>What each program of the <see cref="HeaderReads"/> fixture has to leave in <c>seen</c> and return, worked out from the frame: the copy's answers.</summary>
internal static class HeaderReadModel
{
    internal const uint Written = 0x01020304;

    /// <summary>The programs that can be run with nothing but a packet and array maps, and what is left of the header's local.</summary>
    internal static readonly (string Program, HeaderLocal Local)[] Plain =
    [
        ("OnlyFields", HeaderLocal.Gone),
        ("SavedOrZero", HeaderLocal.FieldsSaved),
        ("AfterAWrite", HeaderLocal.FieldsSaved),
        ("AfterARawWrite", HeaderLocal.FieldsSaved),
        ("AfterACallThatWrites", HeaderLocal.FieldsSaved),
        ("AcrossACallThatLeavesThePacketAlone", HeaderLocal.Gone),
        ("WhenTheReadFails", HeaderLocal.Gone),
        ("WhenTheHeaderIsHandedOn", HeaderLocal.Copied),
        ("WhenTheResultsAreCombined", HeaderLocal.Copied),
    ];

    /// <summary>The programs that call a helper on the packet, which only a kernel runs. All of them read the local after it, and save the field they read.</summary>
    internal static readonly string[] WithHelpers = ["AfterTheHeadMoved", "AfterACallThatMoves", "AfterTcBytesWereStored"];

    private static uint Big32(byte[] frame, int at) => BinaryPrimitives.ReadUInt32BigEndian(frame.AsSpan(at));

    /// <summary>The action and the record for a frame. XDP's actions: 1 drop, 2 pass; the traffic control program returns 2 (shot) or 0.</summary>
    internal static (uint Action, HeaderSeen Seen) Expected(string program, byte[] frame)
    {
        var whole = frame.Length >= 34;
        if (program == "WhenTheResultsAreCombined")
        {
            var proto = frame.Length >= 14 ? BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(12)) : (ushort)0;
            return whole
                ? (1u, new HeaderSeen { Before = Big32(frame, 26), After = Big32(frame, 26), Now = proto, Done = 1 })
                : (1u, new HeaderSeen { Now = proto, Done = 2 });
        }

        if (program == "SavedOrZero")
        {
            return whole
                ? (1u, new HeaderSeen { After = Big32(frame, 26), Now = Big32(frame, 30), Done = 1 })
                : (1u, new HeaderSeen { Done = 2 });
        }

        if (!whole)
            return program == "WhenTheReadFails" ? (2, new HeaderSeen { Before = 7, After = 9, Done = 2 }) : (program == "AfterTcBytesWereStored" ? 0u : 2u, default);

        var source = Big32(frame, 26);
        return program switch
        {
            "OnlyFields" or "AcrossACallThatLeavesThePacketAlone" or "WhenTheReadFails" or "WhenTheHeaderIsHandedOn"
                => (1, new HeaderSeen { Before = source, After = source, Now = Big32(frame, 30), Done = 1 }),
            // The head moved four bytes on, so the header read again starts four bytes later: its source address is where the destination was.
            "AfterTheHeadMoved" or "AfterACallThatMoves" when frame.Length >= 38
                => (1, new HeaderSeen { Before = source, After = source, Now = Big32(frame, 30), Done = 1 }),
            "AfterTheHeadMoved" or "AfterACallThatMoves" => (2, new HeaderSeen { Before = source, After = source }),
            "AfterTcBytesWereStored" => (2, new HeaderSeen { Before = source, After = source, Now = Written, Done = 1 }),
            _ => (1, new HeaderSeen { Before = source, After = source, Now = Written, Done = 1 }),
        };
    }

    internal static string Describe(HeaderSeen seen) => $"{{before {seen.Before:x8} after {seen.After:x8} now {seen.Now:x8} done {seen.Done}}}";
}

/// <summary>
/// The header reads of the <see cref="HeaderReads"/> fixture: which locals the compiler reads from the packet and which keep their copy, and that either way a
/// program sees what the copy would hold. Here in the tests' interpreter, with the optimizer and without it; <c>KernelHeaderReadTests</c> runs them, and the
/// ones that call helpers on the packet, in a kernel.
/// </summary>
public class HeaderReadTests
{
    private static IrModule Module(bool optimize, string fixture = "HeaderReads")
    {
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith("." + fixture, StringComparison.Ordinal)));
        var module = new IlToIr(model, diagnostics, new CompilerOptions { Optimize = optimize }).BuildModule();
        Assert.Empty(diagnostics);
        return module;
    }

    private static readonly Lazy<IrModule> Optimized = new(() => Module(optimize: true));
    private static readonly Lazy<IrModule> Unoptimized = new(() => Module(optimize: false));

    private static IrFunction Function(IrModule module, string program) => module.Functions.Single(f => f.Name == $"HeaderReads.{program}");

    private static int HeaderSlots(IrFunction function) => function.Slots.Count(s => s.Type?.ToString().EndsWith("hdr", StringComparison.Ordinal) == true);

    /// <summary>The locals that hold one field of a header, saved when the header was read: the four bytes of the source address, in these programs.</summary>
    private static int SavedFields(IrFunction function) => function.Slots.Count(s => s.Type is null && s.Size == 4);

    public static TheoryData<string, HeaderLocal> Programs()
    {
        var data = new TheoryData<string, HeaderLocal>();
        foreach (var (program, local) in HeaderReadModel.Plain)
            data.Add(program, local);
        foreach (var program in HeaderReadModel.WithHelpers)
            data.Add(program, HeaderLocal.FieldsSaved);
        return data;
    }

    [Theory]
    [MemberData(nameof(Programs))]
    public void A_header_is_copied_only_where_its_address_is_needed_and_a_field_saved_where_the_packet_may_have_changed(string program, HeaderLocal local)
    {
        var plain = Function(Unoptimized.Value, program);
        var optimized = Function(Optimized.Value, program);

        // The plain translation copies every header it reads.
        Assert.Equal(plain.Instructions.Count(i => i.Op == Op.PacketTryRead), HeaderSlots(plain));
        // The header the program reads twice, around what it does in between.
        if (local == HeaderLocal.Copied)
        {
            Assert.True(HeaderSlots(optimized) > 0);
            Assert.Contains(optimized.Instructions, i => i.Op == Op.PacketTryRead);
            return;
        }

        // No header is copied: the reads are checks, and what is left on the stack is the one field read after the packet may have changed, or nothing.
        Assert.Equal(0, HeaderSlots(optimized));
        Assert.DoesNotContain(optimized.Instructions, i => i.Op == Op.PacketTryRead);
        // One field in these programs, kept on the stack across the map lookup between the read and its use. Where no call is in the way the saved
        // fields stay in registers and take no stack either (SavedOrZero).
        Assert.Equal(local == HeaderLocal.Gone || program == "SavedOrZero" ? 0 : 1, SavedFields(optimized));
        Assert.True(optimized.FrameBytes < plain.FrameBytes, $"{optimized.FrameBytes} bytes of stack against {plain.FrameBytes}");
    }

    [Fact]
    public void A_saved_field_is_read_from_the_packet_where_the_read_succeeded_and_is_zero_where_it_failed()
    {
        var optimized = Function(Optimized.Value, "AfterAWrite");
        var saved = Assert.Single(optimized.Slots, s => s.Type is null && s.Size == 4);
        bool Into(IrInst store) => store.Op == Op.Store && store.Operands[0] is { Op: Op.StackAddr } address && address.Aux == saved;

        // The source address, loaded from the packet through the check, on the side of the check's branch where it held.
        var check = Assert.Single(optimized.Instructions, i => i.Op == Op.PacketHas);
        var branch = check.Block.Terminator!;
        var kept = Assert.Single(branch.Targets[0].Insts, Into);
        Assert.Equal((Op.Load, 12L), (kept.Operands[1].Op, kept.Operands[1].Imm));
        Assert.Same(check, ((Analysis.PacketCover)kept.Operands[1].Operands[0].Aux!).Check);
        // Nothing reads it where the check failed (the program returns there), so the zero a failed read leaves is not written.
        Assert.DoesNotContain(branch.Targets[1].Insts, Into);

        // Before the write the field is read from the packet, after it from what was saved.
        var loads = optimized.Instructions.Where(i => i.Op == Op.Load && i.Shape == IrShape.I32 && i.MemType == MemType.U32).ToList();
        Assert.Contains(loads, l => l.Operands[0].Op == Op.PacketRefAt && l.Imm == 12 && l != kept.Operands[1]);
        Assert.Contains(loads, l => l.Operands[0] is { Op: Op.StackAddr } address && address.Aux == saved);
    }

    [Fact]
    public void A_read_moved_to_the_packet_goes_through_the_check_that_covers_it()
    {
        var optimized = Function(Optimized.Value, "OnlyFields");

        var check = Assert.Single(optimized.Instructions, i => i.Op == Op.PacketHas);
        Assert.Equal(20, check.Imm);
        var loads = optimized.Instructions.Where(i => i.Op == Op.Load && i.Operands[0].Op == Op.PacketRefAt).ToList();
        Assert.Equal([12L, 16L], loads.Select(l => l.Imm)); // saddr, loaded once for its two reads, and daddr
        Assert.All(loads, l =>
        {
            Assert.Equal(PtrKind.Packet, l.Operands[0].Kind);
            Assert.Same(check, ((Analysis.PacketCover)l.Operands[0].Aux!).Check);
            Assert.Equal(check.Operands.Take(2), l.Operands[0].Operands);
        });
    }

    [Fact]
    public void After_a_read_that_failed_the_fields_are_the_constant_zero()
    {
        var optimized = Function(Optimized.Value, "WhenTheReadFails");

        // ip.Saddr + 7 and ip.Ttl + 9 on the path where the read failed: nothing is loaded for them, and with the fields 0 the sums are the constants.
        var check = Assert.Single(optimized.Instructions, i => i.Op == Op.PacketHas);
        var failed = optimized.Blocks.Single(b => b.Preds.Count == 1 && b.Preds[0] == check.Block && b != check.Block.Terminator!.Targets[0]);
        Assert.DoesNotContain(failed.Insts, i => i.Op == Op.Load);
        Assert.Equal([7L, 9L, 2L], failed.Insts.Where(i => i.Op == Op.Store).Select(s => { Assert.Equal(Op.Const, s.Operands[1].Op); return s.Operands[1].Imm; }));
    }

    [Fact]
    public void A_saved_field_is_zero_where_the_read_failed_and_the_program_went_on()
    {
        var optimized = Function(Optimized.Value, "SavedOrZero");

        // The two fields read after the write, each what the packet held where the header was there and zero where it was not. Nothing is in the way of
        // keeping them in registers, so that is a phi of the two for each, and the program's only stack is its map key.
        var either = optimized.Instructions.Where(i => i.Op == Op.Phi && i.Shape == IrShape.I32).ToList();
        Assert.Equal(2, either.Count);
        Assert.All(either, phi =>
        {
            Assert.Single(phi.Operands, o => o is { Op: Op.Load } load && load.Operands[0].Op == Op.PacketRefAt);
            Assert.Single(phi.Operands, o => o is { Op: Op.Const, Imm: 0 });
        });
        Assert.Equal([12L, 16L], either.Select(phi => phi.Operands.Single(o => o.Op == Op.Load).Imm).Order());
        Assert.Empty(optimized.Slots);
        Assert.DoesNotContain(optimized.Instructions, i => i.Op == Op.PacketTryRead);
    }

    [Fact]
    public void Only_the_local_that_is_read_after_the_packet_moved_has_a_field_saved()
    {
        var optimized = Function(Optimized.Value, "AfterTheHeadMoved");

        // `ip` is read after the helper, and its source address is saved when it is read; `moved` is read after nothing. Neither is copied.
        Assert.Equal(0, HeaderSlots(optimized));
        Assert.Equal(1, SavedFields(optimized));
        Assert.DoesNotContain(optimized.Instructions, i => i.Op == Op.PacketTryRead);
        Assert.Equal(2, optimized.Instructions.Count(i => i.Op == Op.PacketHas));
    }

    [Fact]
    public void A_helper_that_writes_the_packet_where_it_is_has_the_field_saved_too()
    {
        var optimized = Module(optimize: true, "XdpFragsHeaderRead").Functions.Single();

        Assert.Equal(0, HeaderSlots(optimized));
        Assert.Equal(1, SavedFields(optimized));
        Assert.DoesNotContain(optimized.Instructions, i => i.Op == Op.PacketTryRead);
    }

    private static (long Action, HeaderSeen Seen) Run(IrModule module, string program, byte[] frame)
    {
        var diagnostics = new DiagnosticBag();
        var root = Function(module, program);
        var functions = Machine.Programs.Closure(root, diagnostics);
        Assert.Empty(diagnostics);

        var environment = new XdpEnvironment();
        var seen = environment.AddMap("seen", keySize: 4, valueSize: 16, maxEntries: 1);
        environment.AddMap("headers", keySize: 4, valueSize: 20, maxEntries: 1);
        environment.ScalarHelpers[2] = _ => 0; // bpf_map_update_elem: what it stores is not looked at
        var action = environment.Run(functions[root.Name], frame, functions);
        return (action, MemoryMarshal.Read<HeaderSeen>(seen.Bytes(0)));
    }

    public static TheoryData<string> PlainPrograms() => new(HeaderReadModel.Plain.Select(p => p.Program));

    [Theory]
    [MemberData(nameof(PlainPrograms))]
    public void With_the_optimizer_and_without_it_a_program_sees_what_the_copy_held(string program)
    {
        var answers = new HashSet<uint>();
        foreach (var (name, whole) in Frames.All())
        {
            for (var length = 0; length <= whole.Length; length++)
            {
                var frame = whole[..length];
                var (action, seen) = HeaderReadModel.Expected(program, frame);
                var plain = Run(Unoptimized.Value, program, frame);
                var optimized = Run(Optimized.Value, program, frame);

                Assert.True((action, seen).Equals(((uint)plain.Action, plain.Seen)),
                    $"{program} without the optimizer, {name}, {length} bytes: expected {action} {HeaderReadModel.Describe(seen)}, got {plain.Action} {HeaderReadModel.Describe(plain.Seen)}");
                Assert.True((action, seen).Equals(((uint)optimized.Action, optimized.Seen)),
                    $"{program}, {name}, {length} bytes: expected {action} {HeaderReadModel.Describe(seen)}, got {optimized.Action} {HeaderReadModel.Describe(optimized.Seen)}");
                answers.Add(seen.Done);
            }
        }

        Assert.Contains(1u, answers); // some frame took the program to its end
    }
}
