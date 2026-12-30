using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Nbpf.Compiler.Fixtures;
using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Signing;
using Nbpf.Compiler.Tests.Machine;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// Signed loaders in a kernel that verifies them (Linux 6.18): bpftool signs the compiled fixtures with a key made for the test, whose certificate goes
/// into a keyring of the test's own, and <see cref="BpfObject.LoadSigned(byte[], BpfSignedLoadOptions?)"/> loads them.
/// </summary>
[Collection(FixedArenaAddresses)]
public sealed class SignedLoaderKernelTests : IDisposable
{
    /// <summary>
    /// The collection of the classes that load <c>ArenaAtAddress</c>, so that one does not run while another does: the process can map an arena at its
    /// address only once.
    /// </summary>
    internal const string FixedArenaAddresses = "arenas at fixed addresses";

    /// <summary>
    /// The fixtures whose kfuncs kernels before 7.0 have only as "..._impl" (bpf_wq_set_callback, bpf_stream_vprintk). The loader of Nbpf.Core looks for
    /// that name too, and libbpf's loader generator does not, so there their signed loaders fail to find the kfunc (issue #239).
    /// </summary>
    private static readonly string[] CallKfuncsNamedImpl = ["KfuncCasts", "StreamWithoutArguments"];

    private const uint Drop = 1;
    private const int ENOENT = 2, ENOKEY = 126, EKEYREJECTED = 129;

    private readonly string _directory = Directory.CreateTempSubdirectory("nbpf-signed-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private static Version Running => Environment.OSVersion.Version;

    private static bool DataSigned => Running >= new Version(7, 3);

    /// <summary>A keyring of this thread's process with one new key's certificate in it, and the key that signs for it.</summary>
    private (string Key, string Certificate, BpfSignedLoadOptions Options) Signer(string name = "signer")
    {
        var (key, certificate) = SigningTools.WriteKeys(_directory, name);
        var keyring = AddKey("keyring", $"nbpf-test-{Guid.NewGuid():N}", null, ProcessKeyring);
        AddKey("asymmetric", null, File.ReadAllBytes(certificate), keyring);
        return (key, certificate, new BpfSignedLoadOptions { KeyringId = keyring });
    }

    /// <summary>The object signed as the build signs it, for the running kernel unless <paramref name="dataSigned"/> says otherwise.</summary>
    private byte[] Sign(string name, byte[] objectFile, string key, string certificate, bool? dataSigned = null)
    {
        var path = Path.Combine(_directory, name + ".bpf.o");
        File.WriteAllBytes(path, objectFile);
        var newer = dataSigned ?? DataSigned;
        var tool = SigningTools.Bpftool(newer ? SigningTools.Newer : SigningTools.Older);
        Assert.True(tool is not null, "eng/fetch-bpftool.sh has not fetched bpftool");
        var target = dataSigned is null ? $"{Running.Major}.{Running.Minor}" : newer ? "7.3" : "6.18";

        var said = new StringWriter();
        var exit = Cli.Run(["sign", path, "--format", "kernel", "--key", key, "--cert", certificate, "--tool", tool!, "--target-kernel", target, "--out", _directory], said, said);
        Assert.True(exit == 0, said.ToString());
        return File.ReadAllBytes(Path.Combine(_directory, name + ".bpf.signed"));
    }

    [KernelFact(MinKernel = "6.18", Signing = true)]
    public void A_signed_program_does_in_the_kernel_what_the_unsigned_one_does()
    {
        var (key, certificate, options) = Signer();
        var objectFile = ObjectWriterTests.XdpDropObject.Value;
        using var plain = BpfObject.Load(objectFile);
        using var signed = BpfObject.LoadSigned(Sign("XdpDrop", objectFile, key, certificate), options);

        Assert.Equal(BpfProgType.Xdp, signed.Programs["Filter"].Type);
        foreach (var frame in (byte[][])[PacketBuilder.Udp(), PacketBuilder.Udp(destPort: 80), PacketBuilder.Udp(protocol: 6)])
            Assert.Equal(plain.Programs["Filter"].TestRun(frame), signed.Programs["Filter"].TestRun(frame));
        Assert.Equal(plain.Maps["drops"].AsTyped<uint, ulong>()[0u], signed.Maps["drops"].AsTyped<uint, ulong>()[0u]);
    }

    [KernelFact(MinKernel = "6.18", Signing = true)]
    public void The_globals_and_the_ring_buffer_of_a_signed_load_are_the_hosts_to_read()
    {
        var (key, certificate, options) = Signer();
        using var obj = BpfObject.LoadSigned(Sign("Events", ObjectWriterTests.WriteObject("Events"), key, certificate), options);
        var frame = new byte[64];
        (frame[0], frame[1]) = (5, 1);

        Assert.Equal(7, obj.Global<ushort>("Tag").Value);
        Assert.Equal(Drop, obj.Programs["Copies"].TestRun(frame));
        Assert.Equal(1ul, obj.Global<ulong>("seen").Value);
        obj.Global<ulong>("seen").Value = 40;
        Assert.Equal(Drop, obj.Programs["Reserves"].TestRun(frame));

        var events = new List<PacketEvent>();
        using var ring = obj.Maps["events"].AsRingBuf<PacketEvent>();
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        ring.Consume((scoped ref readonly PacketEvent e) =>
        {
            events.Add(e);
            if (events.Count == 2)
                stop.Cancel();
        }, stop.Token);
        Assert.Equal(
            [new PacketEvent { Sequence = 1, Tag = 7, First = 5, Second = 1 }, new PacketEvent { Sequence = 41, Tag = 7, First = 5, Second = 1 }],
            events);
    }

    /// <summary>
    /// Every fixture that can be signed and that this kernel loads from its object is also loaded from its signed loader, with the same maps and
    /// programs: the loader libbpf generates makes of nBPF's objects what nBPF's own loader makes of them. Those that cannot be signed are the ones
    /// <see cref="SigningTests.CannotBeSigned"/> names, each refused for the reason it gives. What it says of the kernel goes to the test run's log.
    /// </summary>
    [KernelFact(MinKernel = "6.18", Signing = true)]
    public void Every_compiled_fixture_this_kernel_loads_it_loads_signed_too()
    {
        var (key, certificate, options) = Signer();
        var coverage = DataSigned ? SignatureCoverage.InstructionsAndData : SignatureCoverage.Instructions;
        var (loaded, refused) = (0, 0);
        var failures = new List<string>();
        var notLoaded = new List<string>();
        var notFound = new List<string>();
        foreach (var model in ObjectModelReader.Read(IlCorpus.Fixtures, new DiagnosticBag()))
        {
            var name = BpfCompiler.FileName(model)[..^".bpf.o".Length];
            if (BpfCompiler.Compile(model, new DiagnosticBag()).ObjectFile is not { } objectFile)
                continue;
            if (SigningTests.CannotBeSigned.TryGetValue(name, out var why))
            {
                Assert.Contains(why, Assert.Throws<NotSupportedException>(() => SigningPreflight.Check(objectFile)).Message);
                refused++;
                continue;
            }

            BpfObject plain;
            try
            {
                plain = BpfObject.Load(objectFile);
            }
            catch (Exception e) when (e is NotSupportedException or BpfException or InvalidOperationException or ArgumentException)
            {
                notLoaded.Add(name); // what this kernel does not have, or what a load needs from the host
                continue;
            }

            // The unsigned load is let go before the signed one: the process can map an arena at its address only once.
            var (programs, maps) = Described(plain);
            plain.Dispose();
            loaded++;
            try
            {
                var file = Sign(name, objectFile, key, certificate);
                Assert.Equal(coverage, SignedLoaderFile.Read(file).Coverage);
                if (Running < new Version(7, 0) && CallKfuncsNamedImpl.Contains(name))
                {
                    Assert.Equal(ENOENT, Assert.ThrowsAny<BpfException>(() => BpfObject.LoadSigned(file, options).Dispose()).Errno);
                    notFound.Add(name);
                    continue;
                }

                using var signed = BpfObject.LoadSigned(file, options);
                var (signedPrograms, signedMaps) = Described(signed);
                Assert.Equal(programs, signedPrograms);
                Assert.Equal(maps, signedMaps);
            }
            catch (Exception e)
            {
                failures.Add($"{name}: {e.Message}");
            }
        }

        // Console, not the test's output: a passing test's output is not in the log at the verbosity CI runs with.
        Console.WriteLine(
            $"signed loaders on Linux {Running}: {loaded - failures.Count - notFound.Count} of {loaded} objects loaded signed, each signed over " +
            $"{(DataSigned ? "its instructions and data (the form of 7.3 on" : "its instructions (the form of 6.18 to 7.2")}, bpftool {(DataSigned ? SigningTools.Newer : SigningTools.Older)}); " +
            $"{refused} refused by sign; {notLoaded.Count} this kernel does not load unsigned: {string.Join(", ", notLoaded)}; " +
            $"{notFound.Count} whose loader does not find a kfunc named _impl here: {string.Join(", ", notFound)}");
        Assert.True(failures.Count == 0, $"{failures.Count} of {loaded} objects did not load signed:\n{string.Join("\n", failures)}");
        Assert.True(loaded > 60, $"only {loaded} fixtures loaded at all");
    }

    /// <summary>What an object's programs and maps are, to hold one load of it against another.</summary>
    private static (string[] Programs, (string, BpfMapType, uint, uint, uint)[] Maps) Described(BpfObject obj) => (
        [.. obj.Programs.Keys.Order()],
        // .kconfig is the loader's own map, and an object with one is not signed.
        [.. obj.Maps.Values.OrderBy(m => m.Name).Select(m => (m.Name, m.Type, m.KeySize, m.ValueSize, m.MaxEntries))]);

    [KernelFact(MinKernel = "6.18", Signing = true)]
    public void A_loader_that_was_changed_or_that_no_key_of_the_keyring_signed_is_refused()
    {
        var (key, certificate, options) = Signer();
        var good = Sign("XdpDrop", ObjectWriterTests.XdpDropObject.Value, key, certificate);
        BpfObject.LoadSigned(good, options).Dispose();
        var file = SignedLoaderFile.Read(good);

        static byte[] Flip(byte[] bytes, int at)
        {
            var copy = (byte[])bytes.Clone();
            copy[at] ^= 1;
            return copy;
        }

        BpfException Refused(SignedLoaderFile changed, BpfSignedLoadOptions? with = null) =>
            Assert.ThrowsAny<BpfException>(() => BpfObject.LoadSigned(changed.Write(), with ?? options));

        Assert.Equal(EKEYREJECTED, Refused(file with { Signature = Flip(file.Signature, file.Signature.Length - 1) }).Errno);
        // An immediate of the first mov of one (BPF_ALU64 | BPF_MOV | BPF_K).
        var mov = Enumerable.Range(0, file.Instructions.Length / 8).First(i => file.Instructions[8 * i] == 0xb7);
        Assert.Equal(EKEYREJECTED, Refused(file with { Instructions = Flip(file.Instructions, 8 * mov + 4) }).Errno);
        // The data: the kernel's to check from 7.3, and before that the loader's own, against the hash in its signed instructions.
        var data = Refused(file with { Data = Flip(file.Data, file.Data.Length / 2) });
        if (DataSigned)
            Assert.Equal(EKEYREJECTED, data.Errno);

        var (_, _, other) = Signer("other");
        var unknown = Refused(file, other);
        Assert.Equal(ENOKEY, unknown.Errno);
        Assert.Contains("the certificate that signed the loader is not in it", unknown.Message);

        // A keyring that is not there.
        var none = Refused(file, new BpfSignedLoadOptions { KeyringId = int.MaxValue });
        Assert.Contains($"no keyring {int.MaxValue} that this process can search", none.Message);

        // A file that names more than its loader makes: the object and the names of another program, around XdpDrop's loader.
        var events = ObjectWriterTests.WriteObject("Events");
        var more = SignedLoaderFile.Read(Sign("Events", events, key, certificate));
        Assert.True(more.Maps.Count > file.Maps.Count);
        var mixed = file with { Object = more.Object, Maps = more.Maps, Programs = more.Programs };
        Assert.Contains("did not make every map and program", Assert.Throws<InvalidDataException>(() => BpfObject.LoadSigned(mixed.Write(), options)).Message);
        Assert.True(File.Exists("/proc/self/fd/0"), "a slot the loader left empty was taken for descriptor 0, and closed");
    }

    /// <summary>
    /// What a signature does not stop before 7.3: the loader libbpf 1.7 makes (bpftool 7.7) takes a map's size and a data section's first value from
    /// whoever runs it. The one libbpf 1.8 makes, which is what is signed for 7.3 on, does not. <see cref="BpfObject.LoadSigned(byte[],
    /// BpfSignedLoadOptions?)"/> gives a loader neither; this runs one as somebody else would.
    /// </summary>
    [KernelFact(MinKernel = "6.18", Signing = true)]
    public unsafe void Only_a_loader_signed_for_before_7_3_takes_map_sizes_and_initial_values_from_whoever_runs_it()
    {
        const int Header = 24, MapSize = 16; // struct bpf_loader_ctx, and each struct bpf_map_desc after it
        var (key, certificate, options) = Signer();
        var file = SignedLoaderFile.Read(Sign("XdpDrop", ObjectWriterTests.XdpDropObject.Value, key, certificate));
        var names = file.Maps.ToList();
        var (drops, rodata) = (names.IndexOf("drops"), names.IndexOf(".rodata"));
        var theirs = GC.AllocateArray<byte>(4096, pinned: true);
        theirs.AsSpan().Fill(0x5a);

        using var data = BpfSyscall.CreateLoaderData(file.Instructions, file.Data, file.Coverage);
        using var loader = BpfSyscall.LoadSignedLoader(file.Instructions, file.Signature, options.KeyringId, data, file.Coverage);
        var context = new byte[Header + names.Count * MapSize + file.Programs.Count * sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(context, context.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(context.AsSpan(Header + drops * MapSize + 4), 4); // max_entries
        fixed (byte* at = theirs)
            BinaryPrimitives.WriteUInt64LittleEndian(context.AsSpan(Header + rodata * MapSize + 8), (ulong)at); // initial_value
        Assert.Equal(0, BpfSyscall.RunLoader(loader, context));

        BpfMapHandle Map(int index)
        {
            var handle = new BpfMapHandle();
            handle.SetFd(BinaryPrimitives.ReadInt32LittleEndian(context.AsSpan(Header + index * MapSize)));
            return handle;
        }

        using var counts = Map(drops);
        using var constants = Map(rodata);
        using var program = new BpfProgHandle();
        program.SetFd(BinaryPrimitives.ReadInt32LittleEndian(context.AsSpan(Header + names.Count * MapSize)));

        Assert.Equal(DataSigned ? 1u : 4u, BpfMapInfo.Read(counts).MaxEntries);
        var zero = 0u;
        var value = stackalloc byte[4096];
        Assert.True(BpfSyscall.LookupElem(constants, &zero, value));
        Assert.Equal(DataSigned, value[0] != 0x5a);
    }

    [KernelFact]
    public void A_map_that_is_not_of_the_sizes_the_object_says_is_refused()
    {
        var spec = new BpfMapSpec("sizes", BpfMapType.Array, 4, 8, 1, 0, InitialValue: null, Freeze: false);
        var map = BpfObject.CreateMap(spec, mmap: false, btf: null, btfError: null);
        try
        {
            var refused = Assert.Throws<InvalidDataException>(() => BpfObject.WrapLoaded(spec with { ValueSize = 4 }, map.Handle));
            Assert.Contains("4-byte keys and 8-byte values", refused.Message);
        }
        finally
        {
            map.Release();
        }
    }

    [KernelFact(MinKernel = "6.18", Signing = true, ProgType = BpfProgType.SchedCls)]
    public void A_signed_loader_makes_an_arena_at_its_address_which_the_host_and_the_program_share()
    {
        var (key, certificate, options) = Signer();
        using var obj = BpfObject.LoadSigned(Sign("ArenaAtAddress", ObjectWriterTests.WriteObject("ArenaAtAddress"), key, certificate), options);
        var arena = obj.Maps["placed"].AsArena();
        Assert.Equal(0x2000_0000_0000ul, arena.Address);

        var at = arena.Address + (ulong)Environment.SystemPageSize;
        arena.Ref<ulong>(at) = 41;
        obj.Global<ulong>("address").Value = at;
        obj.Programs["Bump"].TestRun(new byte[64]);

        Assert.Equal(42ul, arena.Ref<ulong>(at));
    }

    [KernelFact(MinKernel = "6.18", Signing = true)]
    public void A_loader_signed_for_the_other_side_of_7_3_is_refused_and_the_message_says_which_it_was_signed_for()
    {
        var (key, certificate, options) = Signer();
        var other = Sign("XdpDrop", ObjectWriterTests.XdpDropObject.Value, key, certificate, dataSigned: !DataSigned);

        var refused = Assert.ThrowsAny<BpfException>(() => BpfObject.LoadSigned(other, options));

        Assert.Contains(DataSigned ? "the loader was signed for Linux 6.18 to 7.2" : "the loader was signed for Linux 7.3 and later", refused.Message);
    }

    // ------------------------------------------------------------ add_key(2), which has no libc wrapper without libkeyutils

    private const int ProcessKeyring = -2; // KEY_SPEC_PROCESS_KEYRING

    private static int AddKey(string type, string? description, byte[]? payload, int keyring)
    {
        long number = RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? 217 : 248;
        var serial = Syscall(number, type, description, payload, (nuint)(payload?.Length ?? 0), keyring);
        Assert.True(serial > 0, $"add_key({type}) failed with errno {Marshal.GetLastPInvokeError()}");
        return (int)serial;
    }

    [DllImport("libc", EntryPoint = "syscall", SetLastError = true)]
    private static extern long Syscall(
        long number, [MarshalAs(UnmanagedType.LPUTF8Str)] string type, [MarshalAs(UnmanagedType.LPUTF8Str)] string? description, byte[]? payload, nuint length, int keyring);
}
