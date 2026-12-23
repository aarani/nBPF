using System.Buffers.Binary;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using Nbpf.Btf;
using Nbpf.Compiler.Helpers;
using Nbpf.Compiler.Object;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Nbpf.Core.Tests;
using Nbpf.Elf;
using Nbpf.Kernel;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The fields of a program's context (<c>SkBuffContext.Len</c> and the rest) are generated from the kernel's UAPI header by
/// <c>eng/gen-helpers.cs</c>. A context is read at fixed offsets that every kernel honors, so the offsets are checked here against a real
/// kernel's BTF, and the loads against a real kernel's answers.
/// </summary>
public class ContextFieldTests
{
    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory.FullName, "nBPF.sln")))
            directory = directory.Parent!;
        return directory.FullName;
    }

    private static string Pascal(string name) => string.Concat(name.Split('_', StringSplitOptions.RemoveEmptyEntries).Select(part => char.ToUpperInvariant(part[0]) + part[1..]));

    /// <summary>The types of the kernel surface whose members are fields of a kernel structure, and the structure of each.</summary>
    private static IEnumerable<(Type Type, string Structure)> Structures =>
        typeof(SkBuffContext).Assembly.GetExportedTypes()
            .Select(t => (Type: t, Structure: t.GetCustomAttribute<ProgramContextAttribute>()?.Structure))
            .Where(t => t.Structure is not null)
            .Select(t => (t.Type, t.Structure!))
            .Append((typeof(BpfFlowKeys), "bpf_flow_keys"))
            .Append((typeof(BpfSocket), "bpf_sock"))
            .Append((typeof(BpfTcpSocket), "bpf_tcp_sock"));

    /// <summary>A structure's members by name, those of its anonymous unions and structures with them, each at its offset in the whole.</summary>
    private static IEnumerable<(string Name, IBtfType Type, uint BitOffset)> Members(IBtfType type, uint at = 0)
    {
        var members = type switch
        {
            IBtfStruct structure => structure.Members,
            IBtfUnion union => union.Members,
            _ => throw new NotSupportedException($"{type.Kind}"),
        };
        foreach (var member in members)
            if (member.Name is { Length: > 0 } name)
                yield return (name, member.Type, at + member.BitOffset);
            else
                foreach (var inner in Members(member.Type, at + member.BitOffset))
                    yield return inner;
    }

    /// <summary>The BTF of the pinned kernel.</summary>
    private static Lazy<IBtfTypeGraph> Pinned { get; } = new(() =>
    {
        var path = Directory.GetFiles(Path.Combine(Root(), "eng", "vmlinux"), "vmlinux-*.btf.gz").Single();
        using var gzip = new GZipStream(File.OpenRead(path), CompressionMode.Decompress);
        using var bytes = new MemoryStream();
        gzip.CopyTo(bytes);
        return BtfReader.Read(bytes.ToArray());
    });

    private static IBtfStruct Kernel(string structure) => Pinned.Value.Types.OfType<IBtfStruct>().First(t => t.Name == structure);

    [Fact]
    public void Every_generated_field_is_at_the_offset_and_size_the_pinned_kernels_BTF_has_for_it()
    {
        var structures = Structures.ToList();
        Assert.True(structures.Count >= 14);
        var checkedMembers = 0;
        foreach (var (type, structure) in structures)
        {
            var members = Members(Kernel(structure)).ToList();
            // A member of the surface by its C# name: a property, or for an array the accessor that takes its index.
            foreach (var member in type.GetMembers(BindingFlags.Public | BindingFlags.Instance))
            {
                if (member.GetCustomAttribute<ContextFieldAttribute>() is { } field)
                {
                    var name = member is MethodInfo method && method.ReturnType == typeof(void) ? member.Name["Set".Length..] : member.Name;
                    var found = members.Single(m => Pascal(m.Name) == name);
                    Assert.True(found.BitOffset == (uint)field.Offset * 8, $"{structure}.{found.Name} is at {found.BitOffset / 8}, not {field.Offset}");
                    Assert.True(SizeOf(found.Type) == field.Size * field.Count, $"{structure}.{found.Name} has {SizeOf(found.Type)} bytes, not {field.Size * field.Count}");
                    checkedMembers++;
                }
                else if (member.GetCustomAttribute<ContextPacketAttribute>() is { Part: not ContextPacketPart.Cursor } packet)
                {
                    // A pointer is named for its field; a cursor has a name of its own, and the offset of one of these.
                    var found = members.Single(m => Pascal(m.Name) == member.Name);
                    var offset = packet.Offset + (packet.Part == ContextPacketPart.End ? packet.Width : 0);
                    Assert.True(found.BitOffset == (uint)offset * 8, $"{structure}.{found.Name} is at {found.BitOffset / 8}, not {offset}");
                    Assert.True(SizeOf(found.Type) == packet.Width, $"{structure}.{found.Name} has {SizeOf(found.Type)} bytes, not {packet.Width}");
                    if (packet.EndOffset >= 0)
                        Assert.Equal((uint)packet.EndOffset * 8, members.Single(m => m.Name == "data").BitOffset);
                    checkedMembers++;
                }
                else if (member.GetCustomAttribute<ContextPacketAttribute>() is { } cursor)
                {
                    var start = type.GetProperties().Select(p => p.GetCustomAttribute<ContextPacketAttribute>())
                        .Single(p => p is { Part: ContextPacketPart.Start } && p.Offset == cursor.Offset)!;
                    Assert.Equal((start.Width, start.EndOffset), (cursor.Width, cursor.EndOffset));
                }
            }
        }

        Assert.True(checkedMembers > 200, $"only {checkedMembers} members were checked");
    }

    /// <summary>The other way round, so that a field the generator leaves out is seen: every member of the kernel's structures is in the surface.</summary>
    [Fact]
    public void Every_member_the_pinned_kernels_BTF_has_is_in_the_surface()
    {
        var missing = new List<string>();
        foreach (var (type, structure) in Structures.Append((typeof(BpfXdpSock), "bpf_xdp_sock")))
            foreach (var (name, _, _) in Members(Kernel(structure)))
                if (!type.GetMember(Pascal(name), BindingFlags.Public | BindingFlags.Instance).Any(m => m is FieldInfo
                    || m.GetCustomAttribute<ContextFieldAttribute>() is not null || m.GetCustomAttribute<ContextPacketAttribute>() is not null))
                    missing.Add($"{structure}.{name} ({type.Name}.{Pascal(name)})");

        Assert.Empty(missing);
    }

    [Fact]
    public void The_objects_BTF_describes_each_context_as_the_pinned_kernels_BTF_lays_it_out()
    {
        var contexts = Structures.Select(s => s.Type.GetCustomAttribute<ProgramContextAttribute>()?.Structure).OfType<string>().Order().ToList();
        Assert.Equal(contexts, ContextLayouts.All.Keys.Order());

        foreach (var (structure, layout) in ContextLayouts.All)
        {
            Assert.Equal((int)Kernel(structure).SizeBytes, layout.Size);
            Assert.Equal(
                Members(Kernel(structure)).Select(m => (m.Name, Offset: (int)(m.BitOffset / 8), Size: SizeOf(m.Type))).OrderBy(m => m.Offset).ThenBy(m => m.Name),
                layout.Members.Select(m => (m.Name, m.Offset, Size: m.Size * m.Count)).OrderBy(m => m.Offset).ThenBy(m => m.Name));
        }
    }

    [Fact]
    public void Only_fields_that_some_program_type_may_write_have_setters()
    {
        static string[] Written(Type type) => type.GetMethods()
            .Where(m => m.GetCustomAttribute<ContextFieldAttribute>() is not null && m.ReturnType == typeof(void)).Select(m => m.Name["Set".Length..])
            .Concat(type.GetProperties().Where(p => p.GetCustomAttribute<ContextFieldAttribute>() is not null && p.SetMethod is not null).Select(p => p.Name))
            .Order(StringComparer.Ordinal).ToArray();

        Assert.Equal(["Cb", "Mark", "Priority", "QueueMapping", "TcClassid", "TcIndex", "Tstamp"], Written(typeof(SkBuffContext)));
        Assert.Equal(["BoundDevIf", "Mark", "Priority"], Written(typeof(SockContext)));
        Assert.Equal(["MsgSrcIp4", "MsgSrcIp6", "UserIp4", "UserIp6", "UserPort"], Written(typeof(SockAddrContext)));
        Assert.Equal(["Reply", "SkTxhash"], Written(typeof(SockOpsContext)));
        Assert.Equal(["Level", "Optlen", "Optname", "Retval"], Written(typeof(SockoptContext)));
        Assert.Equal(["FilePos"], Written(typeof(SysctlContext)));
        foreach (var type in new[] { typeof(XdpContext), typeof(SkMsgContext), typeof(SkReuseportContext), typeof(SkLookupContext), typeof(CgroupDevContext), typeof(BpfSocket), typeof(BpfTcpSocket) })
            Assert.Empty(Written(type));
    }

    private static int SizeOf(IBtfType type) => type switch
    {
        IBtfTypedef typedef => SizeOf(typedef.Target!),
        IBtfInt integer => integer.SizeBytes,
        IBtfPtr => 8,
        IBtfArray array => SizeOf(array.ElementType) * (int)array.Length,
        IBtfUnion union => union.SizeBytes,
        _ => throw new NotSupportedException($"{type.Kind}"),
    };

    private static (int Code, string Out, string Err) Run(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var code = Cli.Run(args, output, error);
        return (code, output.ToString(), error.ToString());
    }

    [Fact]
    public void A_field_is_one_load_at_its_offset_from_the_context()
    {
        var (code, output, error) = Run("asm", IlCorpus.FixturesPath, "--type", "TcFields", "--ref", Path.GetDirectoryName(IlCorpus.KernelPath)!);

        Assert.Equal(0, code);
        Assert.Equal("", error);
        Assert.Contains("(u32 *)(r6 + 0x0)", output);   // len
        Assert.Contains("(u32 *)(r6 + 0x10)", output);  // protocol, offset 16
        Assert.Contains("(u32 *)(r6 + 0x28)", output);  // ifindex, offset 40
    }

    [KernelFact(ProgType = Nbpf.Core.Native.BpfProgType.SchedCls)]
    public void The_kernel_gives_the_length_and_the_protocol_of_the_frame_it_is_run_on()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("TcFields"));
        var program = obj.Programs["Reads"];
        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();

        var frame = new byte[90];
        frame[12] = 0x86; // EtherType 0x86DD, IPv6
        frame[13] = 0xDD;
        Assert.Equal(0u, program.TestRun(frame));

        Assert.Equal((ulong)frame.Length, seen[0u]);
        Assert.Equal(0xDD86ul, seen[1u]); // __be16 in the context's 32-bit field: the two bytes as the frame has them, read little-endian
        Assert.True(seen[2u] > 0, "the frame is run on a device, whose index is not 0");
    }

    [KernelFact(ProgType = Nbpf.Core.Native.BpfProgType.SchedCls)]
    public void A_helper_that_takes_the_context_and_one_that_fills_a_stack_buffer_work_in_the_kernel()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("TcHelpers"));
        var program = obj.Programs["Reads"];
        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();

        var frame = new byte[90];
        frame[0] = 0xAB;
        frame[12] = 0x86;
        frame[13] = 0xDD;
        Assert.Equal(0u, program.TestRun(frame));

        Assert.Equal(0xDD86ul, seen[0u]); // the two bytes at 12 and 13 as a ushort, little-endian
        Assert.Equal(0ul, seen[1u]);      // bpf_skb_pull_data(ctx, 20) answered 0
        Assert.Equal(0xABul, seen[2u]);   // the cursor taken after the pull reads the packet's first byte
    }

    [Fact]
    public void An_element_of_an_array_and_the_socket_are_loads_and_stores_at_their_own_offsets()
    {
        var (code, output, error) = Run("asm", IlCorpus.FixturesPath, "--type", "TcContext", "--ref", Path.GetDirectoryName(IlCorpus.KernelPath)!);

        Assert.Equal(0, code);
        Assert.Equal("", error);
        Assert.Matches(@"\(u32 \*\)\(r\d \+ 0x30\)", output); // cb[0], offset 48
        Assert.Matches(@"\(u32 \*\)\(r\d \+ 0x40\) = w\d", output); // cb[4], offset 64, written from a register
        Assert.Matches(@"\(u64 \*\)\(r\d \+ 0xa8\)", output); // sk, offset 168
        Assert.Matches(@"\(u32 \*\)\(r\d \+ 0x28\)", output); // bpf_sock.src_ip6[3], offset 40 of the socket
    }

    [Fact]
    public void The_addresses_of_a_context_are_loads_at_their_elements()
    {
        var code = ElfReader.Read(MapKindObjectTests.Newer("ContextAddresses", CompilerOptions.Default)).Sections.Single(s => s.Name == "tc").Data;

        // Opcode 0x61 is a 32-bit load: remote_ip6 is at 100 and local_ip6 at 116, four words each.
        var loaded = Enumerable.Range(0, code.Length / 8).Where(i => code[i * 8] == 0x61).Select(i => (int)BinaryPrimitives.ReadInt16LittleEndian(code.AsSpan(i * 8 + 2))).Order();
        Assert.Equal([100, 112, 116, 128], loaded);
    }

    [Fact]
    public void The_metadata_is_between_data_meta_and_data()
    {
        var (code, assembly, error) = Run("asm", IlCorpus.FixturesPath, "--type", "XdpMetadata", "--ref", Path.GetDirectoryName(IlCorpus.KernelPath)!);

        Assert.Equal(0, code);
        Assert.Equal("", error);
        Assert.Matches(@"\(u32 \*\)\(r\d \+ 0x8\)", assembly);  // xdp_md.data_meta
        Assert.Matches(@"\(u32 \*\)\(r\d \+ 0x8c\)", assembly); // __sk_buff.data_meta, offset 140
        Assert.Matches(@"\(u32 \*\)\(r\d \+ 0x4c\)", assembly); // __sk_buff.data, where the metadata ends
    }

    [Fact]
    public void A_frame_on_the_host_has_no_metadata() => Assert.False(new XdpContext(new byte[64]).Metadata.Has<byte>(0));

    /// <summary>What BPF_PROG_TEST_RUN takes with a context (the test member of union bpf_attr up to ctx_out), which the library's TestRun does not give.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct TestRunWithContext
    {
        public uint ProgFd, Retval, DataSizeIn, DataSizeOut;
        public ulong DataIn, DataOut;
        public uint Repeat, Duration, ContextSizeIn, ContextSizeOut;
        public ulong ContextIn, ContextOut;
    }

    private static unsafe uint TestRun(BpfProgram program, byte[] frame, byte[] contextIn, byte[] contextOut)
    {
        fixed (byte* data = frame, into = contextIn, outOf = contextOut)
        {
            var attr = new TestRunWithContext
            {
                ProgFd = (uint)program.Handle.Fd,
                DataSizeIn = (uint)frame.Length,
                DataIn = (ulong)data,
                Repeat = 1,
                ContextSizeIn = (uint)contextIn.Length,
                ContextSizeOut = (uint)contextOut.Length,
                ContextIn = (ulong)into,
                ContextOut = (ulong)outOf,
            };
            var result = BpfSyscall.Invoke(BpfCmd.ProgTestRun, ref attr);
            Assert.True(result >= 0, $"BPF_PROG_TEST_RUN failed with errno {-result}");
            return attr.Retval;
        }
    }

    [KernelFact(ProgType = Nbpf.Core.Native.BpfProgType.SchedCls, MinKernel = "5.15")]
    public void The_control_block_is_read_and_written_where_the_kernel_keeps_it()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("TcContext"));
        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();
        // struct __sk_buff, of which the kernel takes cb (at 48) from the caller and gives it back, with the mark (8) and the priority (32).
        var context = new byte[192];
        for (var i = 0; i < 5; i++)
            BinaryPrimitives.WriteUInt32LittleEndian(context.AsSpan(48 + 4 * i), 100u + (uint)i);
        var after = new byte[192];
        uint At(int offset) => BinaryPrimitives.ReadUInt32LittleEndian(after.AsSpan(offset));

        Assert.Equal(0u, TestRun(obj.Programs["ControlBlock"], new byte[64], context, after));

        for (var i = 0; i < 5; i++)
            Assert.Equal(100ul + (ulong)i, seen[(uint)i]);
        Assert.Equal([104u, 103u, 103u, 101u, 100u], Enumerable.Range(0, 5).Select(i => At(48 + 4 * i)));
        Assert.Equal((100u, 101u), (At(8), At(32)));
    }

    [KernelFact(ProgType = Nbpf.Core.Native.BpfProgType.SchedCls, MinKernel = "5.15")]
    public void The_socket_of_a_context_and_its_addresses_are_read_from_it()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("TcContext"));
        var program = obj.Programs["OfTheSocket"];
        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();

        // The test run makes a socket for the frame, with the frame's addresses: an IPv6 header's source at 22 and destination at 38.
        var frame = new byte[60];
        frame[12] = 0x86;
        frame[13] = 0xDD;
        frame[14] = 0x60;
        for (var i = 0; i < 16; i++)
            (frame[22 + i], frame[38 + i]) = ((byte)(0x10 + i), (byte)(0x30 + i));
        ulong Word(int offset) => BinaryPrimitives.ReadUInt32LittleEndian(frame.AsSpan(offset));

        Assert.Equal(0u, program.TestRun(frame));

        Assert.Equal((10ul, 7ul), (seen[8u], seen[9u])); // AF_INET6, TCP_CLOSE
        for (var i = 0; i < 4; i++)
            Assert.Equal((Word(22 + 4 * i), Word(38 + 4 * i)), (seen[(uint)(12 + i)], seen[(uint)(16 + i)]));
        Assert.Equal((1ul, Word(34)), (seen[20u], seen[21u])); // the whole socket's mark (0) and its source address's last word

        // And an IPv4 header's source at 26 and destination at 30.
        frame = new byte[60];
        frame[12] = 0x08;
        frame[14] = 0x45;
        new byte[] { 10, 0, 0, 1, 10, 0, 0, 2 }.CopyTo(frame, 26);
        Assert.Equal(0u, program.TestRun(frame));

        Assert.Equal((2ul, Word(26), Word(30)), (seen[8u], seen[10u], seen[11u]));
    }

    private const ulong Tag = 0x6e627066;

    /// <summary>A frame of the EtherType for local experiments (0x88B5), which <c>XdpMetadata</c> tags.</summary>
    private static byte[] Experiment()
    {
        var frame = new byte[64];
        frame.AsSpan(0, 12).Fill(0xFF);
        frame[12] = 0x88;
        frame[13] = 0xB5;
        return frame;
    }

    [KernelFact(MinKernel = "5.15")]
    public void An_XDP_program_writes_metadata_before_the_packet_and_reads_it_back()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("XdpMetadata"));
        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();

        Assert.Equal(2u, obj.Programs["Tag"].TestRun(Experiment()));

        Assert.Equal((Tag, 1ul), (seen[0u], seen[1u])); // the test run's frame arrives on the loopback device
    }

    [KernelFact(ProgType = Nbpf.Core.Native.BpfProgType.SchedCls, MinKernel = "5.15")]
    public void Metadata_an_XDP_program_writes_is_read_by_the_tc_program_behind_it()
    {
        using var obj = BpfObject.Load(ObjectWriterTests.WriteObject("XdpMetadata"));
        var seen = obj.Maps["seen"].AsTyped<uint, ulong>();
        using var veth = TestVethPair.Create();
        using var xdp = obj.Programs["Tag"].AttachXdp(veth.Name, XdpAttachMode.Native);
        using var tc = obj.Programs["ReadTag"].AttachTc(veth.Name, TcAttachType.Ingress);
        using var sender = new TestPacketSocket(veth.PeerIndex);

        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(10);
        while (seen[2u] == 0 && DateTime.UtcNow < deadline)
        {
            sender.Send(Experiment());
            Thread.Sleep(20);
        }

        Assert.Equal((Tag, (ulong)veth.Index, Tag), (seen[2u], seen[3u], seen[4u]));
    }
}
