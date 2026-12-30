using Nbpf.Compiler.Frontend;
using Nbpf.Compiler.Helpers;
using Nbpf.Compiler.Signing;
using Nbpf.Core.ObjectFile;
using Nbpf.Elf;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// The sign command and the file it writes, without a kernel and, but for the facts that say so, without the signing tools: what is refused and why, and
/// that a file under a signed name is only ever one whose signature verifies.
/// </summary>
public sealed class SigningTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("nbpf-sign-").FullName;
    private readonly string _key, _certificate;

    public SigningTests() => (_key, _certificate) = SigningTools.WriteKeys(_directory);

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    /// <summary>A fixture compiled to <c>&lt;name&gt;.bpf.o</c> in the test's directory.</summary>
    private string Object(string fixture, CompilerOptions? options = null)
    {
        var diagnostics = new DiagnosticBag();
        var model = Assert.Single(ObjectModelReader.Read(IlCorpus.Fixtures, diagnostics, t => t.FullName.EndsWith("." + fixture, StringComparison.Ordinal)));
        var bytes = BpfCompiler.Compile(model, diagnostics, options).ObjectFile;
        Assert.NotNull(bytes);
        var path = Path.Combine(_directory, fixture + ".bpf.o");
        File.WriteAllBytes(path, bytes);
        return path;
    }

    private static (int Exit, string Output) Run(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var exit = Cli.Run(args, output, error);
        return (exit, output.ToString() + error);
    }

    private (int Exit, string Output) Sign(string objectFile, string format = "kernel", string? tool = null, string target = "6.18", string? key = null, string? certificate = null) =>
        Run(["sign", objectFile, "--format", format, "--key", key ?? _key, "--cert", certificate ?? _certificate, "--target-kernel", target, "--out", _directory,
            .. tool is null ? Array.Empty<string>() : ["--tool", tool]]);

    private string Signed => Path.Combine(_directory, "XdpDrop.bpf.signed");

    /// <summary>A stand-in for bpftool that writes a skeleton of XdpDrop, signed over what a kernel of one side of 7.3 or the other verifies.</summary>
    private string FakeBpftool(bool dataSigned, string? key = null, string? certificate = null, string name = "bpftool", bool embed = false)
    {
        var content = dataSigned ? (byte[])[.. SignedStandIn.Instructions, .. SignedStandIn.Data] : SignedStandIn.Instructions;
        var header = Path.Combine(_directory, name + ".h");
        File.WriteAllText(header, SignedStandIn.Header(["drops", "rodata"], ["Filter"], SignedStandIn.Sign(content, key ?? _key, certificate ?? _certificate, embed)));
        return SignedStandIn.Script(Path.Combine(_directory, name), $"cat '{header}'");
    }

    [ShellFact]
    public void The_signed_file_holds_the_object_the_loader_and_the_names_in_the_order_the_loader_returns_them()
    {
        var objectFile = Object("XdpDrop");

        var (exit, output) = Sign(objectFile, tool: FakeBpftool(dataSigned: false));
        Assert.True(exit == 0, output);

        var file = SignedLoaderFile.Read(File.ReadAllBytes(Signed));
        Assert.Equal(SignatureCoverage.Instructions, file.Coverage);
        Assert.Equal(File.ReadAllBytes(objectFile), file.Object);
        Assert.Equal(SignedStandIn.Instructions, file.Instructions);
        Assert.Equal(SignedStandIn.Data, file.Data);
        Assert.Equal(["drops", ".rodata"], file.Maps);
        Assert.Equal(["Filter"], file.Programs);

        Assert.True(Sign(objectFile, tool: FakeBpftool(dataSigned: true), target: "7.3").Exit == 0);
        Assert.Equal(SignatureCoverage.InstructionsAndData, SignedLoaderFile.Read(File.ReadAllBytes(Signed)).Coverage);
    }

    [ShellFact]
    public void A_signature_that_does_not_verify_with_the_certificate_leaves_no_signed_file_not_even_an_earlier_one()
    {
        var objectFile = Object("XdpDrop");
        Assert.Equal(0, Sign(objectFile, tool: FakeBpftool(dataSigned: false)).Exit);
        var (otherKey, otherCertificate) = SigningTools.WriteKeys(_directory, "other");

        var (exit, output) = Sign(objectFile, tool: FakeBpftool(dataSigned: false, otherKey, otherCertificate, "wrong-key"));

        Assert.Equal(1, exit);
        Assert.Contains("error NBPFBUILD4: the signature does not verify with the certificate", output);
        Assert.False(File.Exists(Signed));

        // Nor when the signature brings its own certificate along.
        var (embedded, said) = Sign(objectFile, tool: FakeBpftool(dataSigned: false, otherKey, otherCertificate, "brings-its-own", embed: true));
        Assert.True(embedded == 1, said);
        Assert.Contains("does not verify with the certificate", said);
        Assert.False(File.Exists(Signed));
    }

    [ShellFact]
    public void A_bpftool_that_signs_for_the_other_side_of_7_3_is_refused()
    {
        var objectFile = Object("XdpDrop");

        var (older, olderOutput) = Sign(objectFile, tool: FakeBpftool(dataSigned: false), target: "7.3");
        var (newer, newerOutput) = Sign(objectFile, tool: FakeBpftool(dataSigned: true), target: "6.18");

        Assert.Equal((1, 1), (older, newer));
        Assert.Contains("use bpftool 7.8 or newer", olderOutput);
        Assert.Contains("set NbpfTargetKernel to 7.3, or use bpftool 7.7", newerOutput);
        Assert.False(File.Exists(Signed));
    }

    [ShellFact]
    public void A_tool_that_fails_or_is_not_there_says_so()
    {
        var objectFile = Object("XdpDrop");

        var (missing, missingOutput) = Sign(objectFile, tool: Path.Combine(_directory, "no-such-bpftool"));
        var (old, oldOutput) = Sign(objectFile, tool: SignedStandIn.Script(Path.Combine(_directory, "old"), "echo \"invalid option -- 'S'\" >&2; exit 255"));

        Assert.Equal((1, 1), (missing, old));
        Assert.Contains("cannot be run", missingOutput);
        Assert.Contains("needs bpftool 7.7 or newer", missingOutput);
        Assert.Contains("needs bpftool 7.7 or newer", oldOutput);
        Assert.False(File.Exists(Signed));
    }

    [Fact]
    public void Signing_without_a_usable_key_certificate_or_kernel_is_refused()
    {
        var objectFile = Object("XdpDrop");
        var encrypted = Path.Combine(_directory, "encrypted.key");
        File.WriteAllText(encrypted, "-----BEGIN ENCRYPTED PRIVATE KEY-----\nAAAA\n-----END ENCRYPTED PRIVATE KEY-----\n");

        Assert.Contains("needs a private key and its certificate", Run("sign", objectFile, "--format", "kernel").Output);
        Assert.Contains("there is no signing key", Sign(objectFile, key: Path.Combine(_directory, "none.key")).Output);
        Assert.Contains("there is no certificate", Sign(objectFile, certificate: Path.Combine(_directory, "none.der")).Output);
        Assert.Contains("is encrypted", Sign(objectFile, key: encrypted).Output);
        Assert.Contains("a kernel verifies BPF signatures from 6.18 on", Sign(objectFile, target: "6.12").Output);
        Assert.Contains("Shirudo runs from 7.4 on", Sign(objectFile, format: "shirudo", target: "7.3").Output);
        Assert.Equal(2, Run("sign", objectFile, "--format", "rsa").Exit);
        Assert.False(File.Exists(Signed));
    }

    [ShellFact]
    public void A_upatch_is_kept_only_when_it_is_a_signed_loader_whose_signature_verifies()
    {
        var objectFile = Object("XdpDrop", new CompilerOptions { ShirudoXdpDevices = 3 });
        var signature = SignedStandIn.Sign([.. SignedStandIn.Instructions, .. SignedStandIn.Data], _key, _certificate);
        var upatch = Path.Combine(_directory, "XdpDrop.upatch");

        // The stand-in copies what was prepared to where -o says, the last argument.
        string Builder(byte[] written, string name)
        {
            var prepared = Path.Combine(_directory, name + ".prepared");
            File.WriteAllBytes(prepared, written);
            return SignedStandIn.Script(Path.Combine(_directory, name), $"for out; do :; done; cp '{prepared}' \"$out\"");
        }

        var (exit, output) = Sign(objectFile, "shirudo", Builder(SignedStandIn.Upatch(signature), "good"), "7.4");
        Assert.True(exit == 0, output);
        Assert.True(File.Exists(upatch));

        var unsigned = SignedStandIn.Upatch(signature, type: 2);
        Assert.Contains("is not a signed BPF upatch", Sign(objectFile, "shirudo", Builder(unsigned, "unsigned"), "7.4").Output);
        Assert.False(File.Exists(upatch));

        var tampered = SignedStandIn.Upatch(signature);
        tampered[^1] ^= 1;
        Assert.Contains("does not verify", Sign(objectFile, "shirudo", Builder(tampered, "tampered"), "7.4").Output);
        Assert.False(File.Exists(upatch));
        Assert.Empty(Directory.GetFiles(_directory, "*.tmp"));
    }

    /// <summary>Every fixture that cannot be signed, with what its refusal says of why. The kernel tests expect the same of them.</summary>
    internal static readonly IReadOnlyDictionary<string, string> CannotBeSigned = new SortedDictionary<string, string>(StringComparer.Ordinal)
    {
        ["AckingCongestionControl"] = "struct_ops",
        ["ArenaMaps"] = "[ArenaGlobal]",
        ["ArenaPages"] = "give it one with [ArenaAddress]",
        ["ArenaReserve"] = "give it one with [ArenaAddress]",
        ["CongestionControl"] = "struct_ops",
        ["CongestionKfuncs"] = "struct_ops",
        ["DroppingQueue"] = "struct_ops",
        ["FilterReplacement"] = "[Freplace]",
        ["HidKfuncs"] = "struct_ops",
        ["LinkedCongestionControl"] = "struct_ops",
        ["PartialScheduler"] = "struct_ops",
        ["PinnedArena"] = "[ArenaGlobal]",
        ["PinnedMapKinds"] = "is pinned by name",
        ["PinnedMaps"] = "is pinned by name",
        ["RedirectMaps"] = "has no [MaxEntries]",
        ["SchedulerKfuncs"] = "struct_ops",
        ["SchedulerSuffixedKfuncs"] = "struct_ops",
        ["TracingMaps"] = "has no [MaxEntries]",
        ["XdpOutputTracing"] = "has no [MaxEntries]",
    };

    [Fact]
    public void What_a_loader_cannot_carry_is_refused_by_name()
    {
        var refused = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var model in ObjectModelReader.Read(IlCorpus.Fixtures, new DiagnosticBag()))
        {
            if (BpfCompiler.Compile(model, new DiagnosticBag()).ObjectFile is not { } objectFile)
                continue;
            try
            {
                SigningPreflight.Check(objectFile);
            }
            catch (NotSupportedException e)
            {
                Assert.StartsWith("This object cannot be signed: ", e.Message);
                refused.Add(BpfCompiler.FileName(model)[..^".bpf.o".Length], e.Message);
            }
        }

        Assert.Equal(CannotBeSigned.Keys, refused.Keys);
        Assert.All(refused, r => Assert.Contains(CannotBeSigned[r.Key], r.Value));
    }

    /// <summary>The older kind of encrypted key says so in a header line, and either kind may have text before it.</summary>
    [Theory]
    [InlineData("-----BEGIN RSA PRIVATE KEY-----\nProc-Type: 4,ENCRYPTED\nDEK-Info: AES-256-CBC,00\n\nAAAA\n-----END RSA PRIVATE KEY-----\n")]
    [InlineData("Bag Attributes\n    friendlyName: signer\nKey Attributes: <No Attributes>\n-----BEGIN ENCRYPTED PRIVATE KEY-----\nAAAA\n-----END ENCRYPTED PRIVATE KEY-----\n")]
    public void An_encrypted_key_is_refused_before_a_tool_can_ask_for_its_passphrase(string text)
    {
        var key = Path.Combine(_directory, "encrypted.key");
        File.WriteAllText(key, text);

        Assert.Contains("is encrypted", Sign(Object("XdpDrop"), key: key).Output);
    }

    [Theory]
    [InlineData("counts", "counts")]
    [InlineData(".rodata", "rodata")]
    [InlineData(".data", "data")]
    [InlineData(".rodata.tables", "rodata_tables")]
    [InlineData(".bss", "bss")]
    [InlineData(".percpu.data", "percpu_data")]
    public void Maps_are_found_under_the_names_bpftool_gives_them(string map, string skeleton) =>
        Assert.Equal(skeleton, SigningPreflight.SkeletonName(map));

    [Fact]
    public void A_damaged_or_unsigned_file_is_not_loaded()
    {
        var good = new SignedLoaderFile(SignatureCoverage.Instructions, [1], new byte[8], [2], [3], ["m"], ["p"]).Write();
        Assert.Equal(["p"], SignedLoaderFile.Read(good).Programs);

        var unsigned = new SignedLoaderFile(SignatureCoverage.Instructions, [1], new byte[8], [2], [], ["m"], ["p"]).Write();
        var version = (byte[])good.Clone();
        version[8] = 2;
        foreach (var bytes in (byte[][])[unsigned, version, good[..^1], good[..20], [.. good, 0], File.ReadAllBytes(Object("XdpDrop"))])
            Assert.Throws<InvalidDataException>(() => SignedLoaderFile.Read(bytes));

        // BpfObject.LoadSigned reads the file before it asks anything of a kernel.
        Assert.Throws<InvalidDataException>(() => BpfObject.LoadSigned(unsigned));
    }

    [Fact]
    public void The_shirudo_option_names_XDP_sections_by_the_devices_and_nothing_else()
    {
        static string[] Sections(string path) => [.. ElfReader.Read(File.ReadAllBytes(path)).Sections.Select(s => s.Name).Where(n => n.StartsWith("xdp", StringComparison.Ordinal))];

        Assert.Equal(["xdp"], Sections(Object("XdpDrop")));
        Assert.Equal(["xdp/27"], Sections(Object("XdpDrop", new CompilerOptions { ShirudoXdpDevices = 27 })));
        // 4 is not a class of Shirudo's.
        Assert.Equal(2, Run("obj", "x.dll", "--shirudo-xdp-devices", "4").Exit);
        Assert.Equal(2, Run("obj", "x.dll", "--shirudo-xdp-devices", "0").Exit);
    }
}
