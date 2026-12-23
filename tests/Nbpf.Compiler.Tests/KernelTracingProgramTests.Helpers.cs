using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Nbpf.Btf;
using Nbpf.Compiler.Fixtures;
using Nbpf.Compiler.Helpers;
using Nbpf.Core;
using Nbpf.Core.Native;
using Nbpf.Core.ObjectFile;
using Xunit;
using SymbolLookup = Nbpf.Compiler.NegativeFixtures.SymbolLookup;
using SymbolName = Nbpf.Compiler.NegativeFixtures.SymbolName;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The helpers of tracing, hook, syscall and struct_ops programs, in the running kernel. The iterators' helpers, <c>bpf_sys_bpf</c> and
/// <c>bpf_perf_prog_read_value</c> are run by the program types' tests.
/// </summary>
public partial class KernelTracingProgramTests
{
    private const int ENOENT = 2, EOPNOTSUPP = 95;

    /// <summary>The first 32 bytes of <paramref name="name"/> and its zeros, as the four fields of a name.</summary>
    private static (ulong, ulong, ulong, ulong) NameFields(string name)
    {
        var bytes = new byte[32];
        Assert.True(Encoding.ASCII.GetBytes(name, bytes) < bytes.Length);
        ulong Field(int i) => BinaryPrimitives.ReadUInt64LittleEndian(bytes.AsSpan(i * 8));
        return (Field(0), Field(1), Field(2), Field(3));
    }

    [KernelFact(ProgType = BpfProgType.Syscall)]
    public void A_syscall_program_finds_a_type_of_the_kernel_by_name_and_kind()
    {
        using var obj = BpfObject.Load(ObjectOf("TypeFinder"));
        var find = new SyscallProgram(obj.Programs["Find"]);
        var kernel = BtfReader.Read(File.ReadAllBytes("/sys/kernel/btf/vmlinux"));
        const uint Struct = 4; // BTF_KIND_STRUCT

        long Id(string name)
        {
            var lookup = new TypeLookup { Kind = Struct };
            (lookup.Name.Part0, lookup.Name.Part1, lookup.Name.Part2, lookup.Name.Part3) = NameFields(name);
            Assert.Equal(0u, find.Run(ref lookup));
            return lookup.Id;
        }

        Assert.Equal(kernel.Find("task_struct", BtfKind.Struct)!.Id, Id("task_struct"));
        Assert.Equal(-ENOENT, Id("nbpf_no_such_type"));
    }

    [KernelFact(ProgType = BpfProgType.Syscall, MinKernel = "5.16")]
    public void A_syscall_program_finds_a_kernel_symbols_address()
    {
        using var obj = BpfObject.Load(MapKindObjectTests.Newer("NewerSymbols", new CompilerOptions { TargetKernel = new KernelVersion(5, 16) }));
        var symbol = new SyscallProgram(obj.Programs["Find"]);

        SymbolLookup Look(string name)
        {
            var lookup = new SymbolLookup();
            (lookup.Name.Part0, lookup.Name.Part1, lookup.Name.Part2, lookup.Name.Part3) = NameFields(name);
            Assert.Equal(0u, symbol.Run(ref lookup));
            return lookup;
        }

        var listed = File.ReadLines("/proc/kallsyms").Select(l => l.Split(' ', '\t')).First(f => f[2] == "bpf_fentry_test1");
        var found = Look("bpf_fentry_test1");
        Assert.Equal((0L, ulong.Parse(listed[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture)), (found.Answer, found.Address));
        Assert.Equal(-ENOENT, Look("nbpf_no_such_symbol").Answer);
    }

    [KernelFact(ProgType = BpfProgType.PerfEvent)]
    public void A_perf_event_program_is_told_there_are_no_branch_records_of_a_clock_sample()
    {
        using var obj = BpfObject.Load(ObjectOf("BranchRecords"), ForWatchedThread());
        var answers = obj.Maps["answers"].AsTyped<uint, long>();
        using var attachment = new PerfEventProgram(obj.Programs["Sample"]).Attach(PerfEventOptions.CpuClock(2000));

        var spun = 0L;
        OnWatchedThread(() =>
        {
            Eventually(() =>
            {
                for (var i = 0; i < 1_000_000; i++)
                    spun += i;
                return answers[2u] > 0;
            }, $"no samples of the watched thread (spun {spun})");
            return 0;
        });

        // Records are asked for with the event, which a software clock cannot be: -ENOENT, and -EINVAL before 6.1 said so.
        Assert.Contains(answers[0u], new long[] { -ENOENT, -EINVAL });
        Assert.Contains(answers[1u], new long[] { -ENOENT, -EINVAL });
    }

    [KernelFact(ProgType = BpfProgType.Lsm, BpfLsm = true)]
    public void An_lsm_program_has_what_a_thread_executes_run_as_secure()
    {
        using var obj = BpfObject.Load(ObjectOf("SecureExec"), ForWatchedThread());

        // AT_SECURE (23) of the auxiliary vector a program was started with.
        static ulong Secure()
        {
            using var cat = Process.Start(new ProcessStartInfo("/bin/cat", "/proc/self/auxv") { RedirectStandardOutput = true })!;
            var vector = new MemoryStream();
            cat.StandardOutput.BaseStream.CopyTo(vector);
            cat.WaitForExit();
            var words = MemoryMarshal.Cast<byte, ulong>(vector.ToArray());
            for (var i = 0; i + 1 < words.Length; i += 2)
                if (words[i] == 23)
                    return words[i + 1];
            throw new InvalidDataException("no AT_SECURE in the auxiliary vector");
        }

        using (new LsmProgram(obj.Programs["Mark"]).Attach())
        {
            Assert.Equal(1ul, OnWatchedThread(Secure));
            Assert.Equal(0ul, Secure()); // any other thread
            Assert.Equal(1L, obj.Maps["answers"].AsTyped<uint, long>()[0u]); // the helper's 0, plus one
        }

        Assert.Equal(0ul, OnWatchedThread(Secure));
    }

    /// <summary>A script with content of its own, executed by the watched thread while <paramref name="program"/> is attached; its content.</summary>
    private static byte[] ExecutedUnder(BpfProgram program)
    {
        var content = Encoding.ASCII.GetBytes($"#!/bin/sh\n# nbpf measures this: {Guid.NewGuid()}\nexit 0\n");
        var path = Path.Combine(Path.GetTempPath(), $"nbpf-measured-{Guid.NewGuid():N}");
        File.WriteAllBytes(path, content);
        if (OperatingSystem.IsLinux())
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        try
        {
            using (new LsmProgram(program).Attach())
            {
                Assert.Equal(0, OnWatchedThread(() =>
                {
                    using var script = Process.Start(path)!;
                    script.WaitForExit();
                    return script.ExitCode;
                }));
            }
        }
        finally
        {
            File.Delete(path);
        }

        return content;
    }

    /// <summary>What an IMA helper answered: the algorithm of the digest it wrote (enum hash_algo), or that IMA has none to give.</summary>
    private static void AssertMeasured(long answer, ReadOnlySpan<byte> digest, byte[] content)
    {
        if (answer == -EOPNOTSUPP)
            return; // IMA is off, or has measured nothing: it has no policy
        var expected = answer switch
        {
            1 => MD5.HashData(content),
            2 => SHA1.HashData(content),
            4 => SHA256.HashData(content),
            5 => SHA384.HashData(content),
            6 => SHA512.HashData(content),
            _ => throw new InvalidDataException($"the helper answered {answer}"),
        };
        Assert.Equal(expected, digest[..expected.Length].ToArray());
    }

    [KernelFact(ProgType = BpfProgType.Lsm, BpfLsm = true)]
    public void An_lsm_program_asks_IMA_for_the_digest_it_has_of_an_inode()
    {
        using var obj = BpfObject.Load(ObjectOf("MeasuredExecutions"), ForWatchedThread());
        var content = ExecutedUnder(obj.Programs["Execute"]);

        var digest = obj.Maps["digests"].AsTyped<uint, FileDigest>()[0u];
        AssertMeasured(obj.Maps["answers"].AsTyped<uint, long>()[0u], MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref digest, 1)), content);
    }

    [KernelFact(ProgType = BpfProgType.Lsm, BpfLsm = true, MinKernel = "5.18")]
    public void An_lsm_program_has_IMA_hash_an_executed_file()
    {
        using var obj = BpfObject.Load(MapKindObjectTests.Newer("NewerMeasuredExecutions", new CompilerOptions { TargetKernel = new KernelVersion(5, 18) }), ForWatchedThread());
        var content = ExecutedUnder(obj.Programs["Hash"]);

        var digest = obj.Maps["digests"].AsTyped<uint, Nbpf.Compiler.NegativeFixtures.MeasuredDigest>()[0u];
        var answer = obj.Maps["answers"].AsTyped<uint, long>()[0u];
        // Where IMA is, it computes the digest of a file it has not measured; where it is not, there is none.
        if (Directory.Exists("/sys/kernel/security/ima"))
            Assert.True(answer > 0, $"the helper answered {answer}");
        AssertMeasured(answer, MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref digest, 1)), content);
    }

    [KernelFact(ProgType = BpfProgType.StructOps)]
    public void A_congestion_control_acknowledges_of_its_own_accord()
    {
        using var obj = BpfObject.Load(ObjectOf("AckingCongestionControl"));
        var seen = obj.Maps["seen"].AsTyped<uint, long>();

        using (Assert.Single(obj.StructOps).Value.Attach())
            SendWith("nbpf_acker");

        Assert.True(seen[0u] >= 1, "cong_avoid did not run");
        Assert.Equal(1L, seen[1u]); // the helper's 0, plus one
        Assert.True(seen[2u] >= seen[0u], $"{seen[2u]} segments sent in {seen[0u]} calls of the helper");
    }
}
