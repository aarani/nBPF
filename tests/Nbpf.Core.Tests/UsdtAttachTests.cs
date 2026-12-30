using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Nbpf.Core.Insns;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Core.Tests;

/// <summary>
/// USDT probes: the notes of usdt-target.so, the argument descriptions on x86_64 and arm64, and the usdt fixtures, whose BPF side is
/// libbpf's usdt.bpf.h (that of 1.6 and that of 1.7, which differ in layout), attached to the library this process has loaded.
/// </summary>
public class UsdtAttachTests
{
    private static readonly byte[] UsdtObject = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "usdt.bpf.o"));

    /// <summary>The same programs built against the usdt.bpf.h of libbpf 1.7.</summary>
    private static readonly byte[] Usdt17Object = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "usdt-1.7.bpf.o"));

    [InlineArray(8)]
    private struct Longs
    {
        private long _first;
    }

    /// <summary>struct pair of usdt-target.c.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Pair
    {
        public long First;
        public short Second;
        public sbyte Third;
    }

    // ---- Notes ------------------------------------------------------------------------

    [Fact]
    public void Notes_give_each_place_of_a_probe()
    {
        var probe = UsdtNotes.Read(UsdtTarget.Path, "nbpf", "twice");

        Assert.False(probe.IsFixedAddress);
        Assert.Equal(UsdtArguments.EM_X86_64, probe.Machine);
        Assert.Equal(["-8@%rax", "-8@%rsi"], probe.Locations.Select(l => l.Arguments));
        var function = ElfSymbols.FileOffsetOf(UsdtTarget.Path, "nbpf_usdt_twice");
        Assert.All(probe.Locations, l => Assert.InRange(l.FileOffset, function, function + 16));
        Assert.All(probe.Locations, l => Assert.Equal(0ul, l.SemaphoreOffset));
    }

    [Fact]
    public void Notes_give_the_semaphore_as_a_file_offset()
    {
        var guarded = Assert.Single(UsdtNotes.Read(UsdtTarget.Path, "nbpf", "guarded").Locations);

        Assert.NotEqual(0ul, guarded.SemaphoreOffset);
        Assert.Equal("", guarded.Arguments);
    }

    [Fact]
    public void A_probe_the_binary_lacks_is_refused_with_those_it_has()
    {
        var refused = Assert.Throws<ArgumentException>(() => UsdtNotes.Read(UsdtTarget.Path, "nbpf", "missing"));
        Assert.Contains("nbpf:twice", refused.Message);

        var noNotes = Assert.Throws<ArgumentException>(() => UsdtNotes.Read(typeof(UsdtAttachTests).Assembly.Location, "nbpf", "twice"));
        Assert.Contains("ELF", noNotes.Message);
    }

    // ---- Argument descriptions ---------------------------------------------------------

    [Theory]
    [InlineData("-4@%eax", 1, 0L, "ax", null, 0, 4, true)]
    [InlineData("8@%r8", 1, 0L, "r8", null, 0, 8, false)]
    [InlineData("1@%r10b", 1, 0L, "r10", null, 0, 1, false)]
    [InlineData("-4@$-7", 0, -7L, null, null, 0, 4, true)]
    [InlineData("8@$71", 0, 71L, null, null, 0, 8, false)]
    [InlineData("-4@-1204(%rbp)", 2, -1204L, "bp", null, 0, 4, true)]
    [InlineData("8@(%rsp)", 2, 0L, "sp", null, 0, 8, false)]
    [InlineData("8@(%rcx,%r8,8)", 3, 0L, "cx", "r8", 3, 8, false)]
    [InlineData("-1@-96(%rbp,%rax,4)", 3, -96L, "bp", "ax", 2, 1, true)]
    [InlineData("2@16(%rdi,%rsi)", 3, 16L, "di", "si", 0, 2, false)]
    public void X86_arguments_are_read(string text, int kind, long value, string? register, string? index, int shift, int size, bool signed)
    {
        var argument = Assert.Single(UsdtArguments.Parse(text, UsdtArguments.EM_X86_64));

        Assert.Equal(new UsdtArgument((UsdtArgumentKind)kind, (ulong)value, register, index, (byte)shift, size, signed), argument);
    }

    [Theory]
    [InlineData("8@x0", 1, 0L, "x0", 8, false)]
    [InlineData("-4@w3", 1, 0L, "x3", 4, true)]
    [InlineData("-4@[sp, 96]", 2, 96L, "sp", 4, true)]
    [InlineData("4@[x30]", 2, 0L, "x30", 4, false)]
    [InlineData("-8@[x1, -8]", 2, -8L, "x1", 8, true)]
    [InlineData("4@5", 0, 5L, null, 4, false)]
    [InlineData("-4@-1", 0, -1L, null, 4, true)]
    [InlineData("8@xzr", 0, 0L, null, 8, false)]
    public void Arm64_arguments_are_read(string text, int kind, long value, string? register, int size, bool signed)
    {
        var argument = Assert.Single(UsdtArguments.Parse(text, UsdtArguments.EM_AARCH64));

        Assert.Equal(new UsdtArgument((UsdtArgumentKind)kind, (ulong)value, register, null, 0, size, signed), argument);
    }

    [Fact]
    public void Arguments_are_separated_by_spaces_outside_brackets()
    {
        Assert.Equal(3, UsdtArguments.Parse("-4@[sp, 96] 8@x0 4@[x1, 4]", UsdtArguments.EM_AARCH64).Count);
        Assert.Empty(UsdtArguments.Parse("", UsdtArguments.EM_X86_64));
    }

    [Theory]
    [InlineData("8@%xmm0")]         // not a general-purpose register
    [InlineData("8f@%rax")]         // floating point
    [InlineData("3@%eax")]          // no integer of that size
    [InlineData("4@counter(%rip)")] // by symbol
    [InlineData("%eax")]
    public void Arguments_that_cannot_be_read_are_refused(string text)
    {
        var refused = Assert.Throws<NotSupportedException>(() => UsdtArguments.Parse(text, UsdtArguments.EM_X86_64));
        Assert.Contains(text, refused.Message);
    }

    [Fact]
    public void More_than_twelve_arguments_are_refused()
        => Assert.Throws<NotSupportedException>(
            () => UsdtArguments.Parse(string.Join(' ', Enumerable.Repeat("4@$1", 13)), UsdtArguments.EM_X86_64));

    // The bytes below are where clang puts the members of the two structures for the BPF target (and gcc for x86_64, which libbpf's own usdt.c
    // is built for): see UsdtArguments.Spec.
    [Fact]
    public void A_spec_is_laid_out_as_libbpf_17s()
    {
        var arguments = UsdtArguments.Parse("-4@-8(%rbp,%rax,4) 2@%rax", UsdtArguments.EM_X86_64);

        var spec = UsdtArguments.Spec(UsdtSpecLayout.Libbpf17, arguments, cookie: 0x1122334455667788, register => register == "bp" ? 32 : 80);

        Assert.Equal(304, spec.Length);
        Assert.Equal(
            new byte[]
            {
                0xF8, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, // val_off: -8
                3, 0,                                           // arg_type:8, BPF_USDT_ARG_SIB, and the byte the next bit-field cannot start in
                0x50, 0x20,                                     // idx_reg_off:12, 80, and scale_bitshift:4, 2
                0, 0,                                           // __reserved:8 and padding
                32, 0,                                          // reg_off
                1,                                              // arg_signed
                32,                                             // arg_bitshift of a 4-byte value
                0, 0, 0, 0, 0, 0,
            },
            spec[..24]);
        Assert.Equal(
            new byte[] { 0, 0, 0, 0, 0, 0, 0, 0, /* BPF_USDT_ARG_REG */ 1, 0, 0, 0, 0, 0, /* reg_off */ 80, 0, 0, /* 2 bytes */ 48, 0, 0, 0, 0, 0, 0 },
            spec[24..48]);
        Assert.All(spec[48..288], b => Assert.Equal(0, b));
        Assert.Equal(0x1122334455667788ul, BinaryPrimitives.ReadUInt64LittleEndian(spec.AsSpan(288)));
        Assert.Equal(2, BinaryPrimitives.ReadInt16LittleEndian(spec.AsSpan(296)));
        Assert.All(spec[298..], b => Assert.Equal(0, b));
    }

    [Fact]
    public void A_spec_is_laid_out_as_libbpf_16s_and_older()
    {
        var arguments = UsdtArguments.Parse("-4@-8(%rbp) 2@%rax 8@(%rcx,%rdx,8)", UsdtArguments.EM_X86_64);

        var spec = UsdtArguments.Spec(UsdtSpecLayout.Libbpf08, arguments, cookie: 0x1122334455667788, register => register == "bp" ? 32 : 80);

        Assert.Equal(208, spec.Length);
        Assert.Equal(
            new byte[]
            {
                0xF8, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, // val_off: -8
                2, 0, 0, 0,                                     // arg_type, an int: BPF_USDT_ARG_REG_DEREF
                32, 0,                                          // reg_off
                1,                                              // arg_signed
                32,                                             // arg_bitshift of a 4-byte value
            },
            spec[..16]);
        Assert.Equal(new byte[] { 0, 0, 0, 0, 0, 0, 0, 0, /* BPF_USDT_ARG_REG */ 1, 0, 0, 0, /* reg_off */ 80, 0, 0, /* 2 bytes */ 48 }, spec[16..32]);
        // An indexed argument has nowhere to put its index register here: it keeps the type, which these headers answer -EINVAL for.
        Assert.Equal(new byte[] { 0, 0, 0, 0, 0, 0, 0, 0, 3, 0, 0, 0, 80, 0, 0, 0 }, spec[32..48]);
        Assert.All(spec[48..192], b => Assert.Equal(0, b));
        Assert.Equal(0x1122334455667788ul, BinaryPrimitives.ReadUInt64LittleEndian(spec.AsSpan(192)));
        Assert.Equal(3, BinaryPrimitives.ReadInt16LittleEndian(spec.AsSpan(200)));
    }

    [Fact]
    public void The_size_of_a_spec_says_whose_it_is()
    {
        Assert.Equal(UsdtSpecLayout.Libbpf08, UsdtArguments.LayoutOf(208));
        Assert.Equal(UsdtSpecLayout.Libbpf17, UsdtArguments.LayoutOf(304));
        Assert.Null(UsdtArguments.LayoutOf(200));
    }

    [KernelBtfFact]
    public void Registers_are_where_the_kernels_pt_regs_has_them()
    {
        Assert.True(KernelBtf.TryLoadVmlinux(out var btf));
        if (RuntimeInformation.ProcessArchitecture == Architecture.X64)
        {
            Assert.Equal(112, UsdtArguments.RegisterOffset(btf, UsdtArguments.EM_X86_64, "di"));
            Assert.Equal(152, UsdtArguments.RegisterOffset(btf, UsdtArguments.EM_X86_64, "sp"));
            Assert.Equal(72, UsdtArguments.RegisterOffset(btf, UsdtArguments.EM_X86_64, "r8"));
        }
        else if (RuntimeInformation.ProcessArchitecture == Architecture.Arm64)
        {
            Assert.Equal(24, UsdtArguments.RegisterOffset(btf, UsdtArguments.EM_AARCH64, "x3"));
            Assert.Equal(248, UsdtArguments.RegisterOffset(btf, UsdtArguments.EM_AARCH64, "sp"));
        }
    }

    [Fact]
    public void Section_name_gives_the_probe()
    {
        Assert.Equal(("/lib/libc.so.6", "libc", "setjmp"), UsdtAttachment.ParseSection("usdt//lib/libc.so.6:libc:setjmp"));
        Assert.Throws<InvalidOperationException>(() => UsdtAttachment.ParseSection("usdt"));
        Assert.Throws<InvalidOperationException>(() => UsdtAttachment.ParseSection("usdt/lib.so:only"));
    }

    [Fact]
    public void Every_way_of_attaching_takes_the_process_before_the_cookie()
    {
        // AttachUsdt(1234) and AttachUsdt(binary, provider, name, 1234) must mean the same 1234.
        var methods = typeof(BpfProgram).GetMethods().Where(m => m.Name == nameof(BpfProgram.AttachUsdt))
            .Concat(typeof(UsdtProgram).GetMethods().Where(m => m.Name == nameof(UsdtProgram.Attach))).ToList();

        Assert.Equal(4, methods.Count);
        Assert.All(methods, m => Assert.Equal(["processId", "cookie", "mechanism"], m.GetParameters().Where(p => p.IsOptional).Select(p => p.Name)));
    }

    // ---- Live -------------------------------------------------------------------------

    [AttachFeatureFact(UsdtTarget = true)]
    public unsafe void Every_form_of_argument_reaches_the_program()
    {
        using var obj = BpfObject.Load(UsdtObject);
        var errors = ReadArguments(obj);

        // The indexed argument is one the header of libbpf 1.6 cannot read, and says so.
        Assert.Equal(-22, errors[5]);
    }

    [AttachFeatureFact(UsdtTarget = true)]
    public void The_header_of_libbpf_17_is_given_its_own_layout_and_reads_the_indexed_argument()
    {
        using var obj = BpfObject.Load(Usdt17Object);
        Assert.Equal(304u, obj.Maps[UsdtMaps.SpecsMap].ValueSize);
        var errors = ReadArguments(obj);

        Assert.Equal(0, errors[5]);
        var arguments = obj.Global<Longs>("arguments").Value;
        Assert.Equal(30, arguments[5]); // array[2]
    }

    /// <summary>Fires nbpf:args with read_args attached, checks all but the indexed argument (the sixth), and returns the errors of each.</summary>
    private static unsafe Longs ReadArguments(BpfObject obj)
    {
        var fire = UsdtTarget.Function<UsdtTarget.Arguments>("nbpf_usdt_args");
        var pair = new Pair { First = 1, Second = -2, Third = -5 };
        ulong* array = stackalloc ulong[] { 10, 20, 30, 40 };

        using var attachment = obj.Programs["read_args"].AttachUsdt(
            UsdtTarget.Path, "nbpf", "args", processId: Environment.ProcessId, cookie: 0xC00C1E);
        var (pairAt, arrayAt) = ((nint)(&pair), (nint)array);
        ProbeRuns.Count(
            () => fire(-3, 0x1234567890, pairAt, arrayAt, 2),
            ProbeCount.Exactly(obj.Programs["read_args"], "hits", () => obj.Global<ulong>("hits").Value, 1));
        Assert.Equal(0xC00C1Eul, obj.Global<ulong>("cookie").Value);
        Assert.Equal(7, obj.Global<long>("count").Value);
        var arguments = obj.Global<Longs>("arguments").Value;
        var errors = obj.Global<Longs>("errors").Value;
        Assert.Equal(-3, arguments[0]);
        Assert.Equal(0x1234567890, arguments[1]);
        Assert.Equal(42, arguments[2]);
        Assert.Equal(0xFFFE, arguments[3]);
        Assert.Equal(-5, arguments[4]);
        Assert.Equal(-7, arguments[6]);
        for (var i = 0; i < 7; i++)
        {
            if (i != 5)
                Assert.Equal(0, errors[i]);
        }

        Assert.Equal(-2, errors[7]); // -ENOENT: there are seven
        return errors;
    }

    [AttachFeatureFact(UsdtTarget = true)]
    public void A_probe_at_two_places_is_attached_at_both()
    {
        using var obj = BpfObject.Load(UsdtObject);
        var twice = UsdtTarget.Function<UsdtTarget.Twice>("nbpf_usdt_twice");
        var sum = obj.Global<long>("sum");

        using (var attachment = obj.Programs["sum_twice"].AttachUsdt(UsdtTarget.Path, "nbpf", "twice", Environment.ProcessId))
        {
            Assert.Equal(2, attachment.FileOffsets.Count);
            Assert.Equal(
                KernelFeatures.Running.HasAttachFeature(BpfAttachFeature.UprobeMulti) ? MultiProbeMechanism.Link : MultiProbeMechanism.PerProbe,
                attachment.Mechanism);
            // A run at each place, which adds 10 at one and 11 at the other.
            var program = obj.Programs["sum_twice"];
            ProbeRuns.Count(
                () => twice(10),
                ProbeCount.Exactly(program, "sum", () => (ulong)sum.Value, 21, mostPerRun: 11),
                ProbeCount.Exactly(program, "hits", () => obj.Global<ulong>("hits").Value, 2));
        }

        DetachSettle.Settle(() => twice(10), () => (ulong)sum.Value);

        // The spec ids and addresses were given back: attaching again works.
        using var again = obj.Programs["sum_twice"].AttachUsdt(UsdtTarget.Path, "nbpf", "twice", Environment.ProcessId);
        ProbeRuns.Count(
            () => twice(1),
            ProbeCount.Exactly(obj.Programs["sum_twice"], "sum after attaching again", () => (ulong)sum.Value, 3, mostPerRun: 2));
    }

    [AttachFeatureFact(UsdtTarget = true)]
    public void A_semaphore_is_counted_up_while_the_probe_is_attached()
    {
        using var obj = BpfObject.Load(UsdtObject);
        var guarded = UsdtTarget.Function<UsdtTarget.Guarded>("nbpf_usdt_guarded");
        var hits = obj.Global<ulong>("guarded");
        Assert.Equal(0, guarded());

        using (obj.Programs["count_guarded"].AttachUsdt(UsdtTarget.Path, "nbpf", "guarded", Environment.ProcessId))
        {
            ProbeRuns.Count(
                () => Assert.Equal(1, guarded()),
                ProbeCount.Exactly(obj.Programs["count_guarded"], "hits", () => hits.Value, 1));
        }

        DetachSettle.Settle(() => guarded(), () => hits.Value);
        DetachSettle.Until(() => guarded() == 0, "the probe's semaphore was still counted up");
    }

    [AttachFeatureFact(Cookies = true, UsdtTarget = true)]
    public void A_library_probe_is_attached_in_every_process()
    {
        using var obj = BpfObject.Load(UsdtObject);
        var twice = UsdtTarget.Function<UsdtTarget.Twice>("nbpf_usdt_twice");

        using var attachment = obj.Programs["sum_twice"].AttachUsdt(UsdtTarget.Path, "nbpf", "twice");
        Assert.Null(attachment.ProcessId);
        ProbeRuns.Count(
            () => twice(10),
            ProbeCount.Exactly(obj.Programs["sum_twice"], "sum", () => (ulong)obj.Global<long>("sum").Value, 21, mostPerRun: 11));
    }

    [AttachFeatureFact(UsdtTarget = true)]
    public void Without_cookies_a_library_probe_needs_a_process()
    {
        if (KernelFeatures.Running.HasAttachFeature(BpfAttachFeature.PerfLinkCookie))
            return;
        using var obj = BpfObject.Load(UsdtObject);

        var refused = Assert.Throws<BpfFeatureUnsupportedException>(
            () => obj.Programs["sum_twice"].AttachUsdt(UsdtTarget.Path, "nbpf", "twice"));
        Assert.Equal("5.15", refused.MinimumKernel);
    }

    [AttachFeatureFact(Cookies = true, UsdtTarget = true)]
    public void A_pinned_usdt_link_outlives_its_attachment()
    {
        if (!BpfFs.IsOnBpfFs(BpfFs.DefaultPath))
            return;
        using var pins = new PinDirectory();
        using var obj = BpfObject.Load(UsdtObject);
        var guarded = UsdtTarget.Function<UsdtTarget.Guarded>("nbpf_usdt_guarded");
        var hits = obj.Global<ulong>("guarded");

        using (var attachment = obj.Programs["count_guarded"].AttachUsdt(UsdtTarget.Path, "nbpf", "guarded", Environment.ProcessId))
            attachment.Pin(pins["usdt"]);
        ProbeRuns.Count(
            () => Assert.Equal(1, guarded()),
            ProbeCount.Exactly(obj.Programs["count_guarded"], "hits", () => hits.Value, 1));

        Assert.True(BpfFs.Unpin(pins["usdt"]));
        DetachSettle.Settle(() => guarded(), () => hits.Value);
        // The semaphore is the process's: the next test to read it starts from zero.
        DetachSettle.Until(() => guarded() == 0, "the probe's semaphore was still counted up");
    }

    [AttachFeatureFact(UsdtTarget = true)]
    public void A_program_without_usdt_maps_is_attached_without_arguments()
    {
        BpfInsn[] insns = [Asm.MovImm(Reg.R0, 0), Asm.Exit()];
        using var program = BpfProgram.LoadUprobeMulti(insns);

        using (var attachment = program.AttachUsdt(UsdtTarget.Path, "nbpf", "twice", Environment.ProcessId))
            Assert.Equal(2, attachment.FileOffsets.Count);
        Assert.Throws<ArgumentException>(() => program.AttachUsdt(UsdtTarget.Path, "nbpf", "twice", cookie: 1));
    }
}
