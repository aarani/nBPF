using System.Diagnostics;
using Nbpf.Core.ObjectFile;
using Nbpf.Elf;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// Signing in a build (<c>NbpfSign</c>). The stand-in facts hand the build a tool that writes a prepared skeleton or upatch, so everything but the tool runs
/// everywhere; the rest run bpftool (eng/fetch-bpftool.sh) or Shirudo's builder (NBPF_SHIRUDO_BUILD) themselves.
/// </summary>
public sealed partial class BuildIntegrationTests
{
    private string SignedPath => Path.Combine(_directory, "bin", "Debug", "net10.0", "Counter.bpf.signed");
    private string UpatchPath => Path.Combine(_directory, "bin", "Debug", "net10.0", "Counter.upatch");

    /// <summary>Keys for this test, outside the project, as a user's are.</summary>
    private (string Key, string Certificate) Keys(string name = "signer")
    {
        var directory = Path.Combine(_directory, "keys");
        Directory.CreateDirectory(directory);
        return SigningTools.WriteKeys(directory, name);
    }

    private static string[] SignWith(string key, string certificate, string format, string target, params string[] more) =>
        [$"-p:NbpfSign={format}", $"-p:NbpfSigningKey={key}", $"-p:NbpfSigningCertificate={certificate}", $"-p:NbpfTargetKernel={target}", .. more];

    /// <summary>The key is named to the tools by its path; not one line of what is in it may be in what a build says.</summary>
    private static void AssertKeyNotShown(string key, string output)
    {
        foreach (var line in File.ReadAllLines(key).Where(l => !l.StartsWith('-') && l.Length > 20))
            Assert.DoesNotContain(line, output);
    }

    [Fact]
    public void A_build_that_is_asked_to_sign_and_cannot_fails_and_writes_nothing_signed()
    {
        WriteProject(Counter);
        var (key, certificate) = Keys();

        // Signing is off unless asked for.
        var (off, offOutput) = Build();
        Assert.True(off == 0, offOutput);
        Assert.False(File.Exists(SignedPath));

        void Refused(string why, params string[] properties)
        {
            var (exit, output) = Build(properties);
            Assert.True(exit != 0, output);
            Assert.Contains(why, output);
            Assert.False(File.Exists(SignedPath));
            AssertKeyNotShown(key, output);
        }

        Refused("NBPFBUILD3: NbpfSign needs NbpfSigningKey", "-p:NbpfSign=kernel", "-p:NbpfTargetKernel=6.18");
        Refused("NBPFBUILD3: NbpfSign is 'yes'", SignWith(key, certificate, "yes", "6.18"));
        // The default target, 5.15, is a kernel with no signatures.
        Refused("set --target-kernel (NbpfTargetKernel in a build) to 6.18 or later", "-p:NbpfSign=kernel", $"-p:NbpfSigningKey={key}", $"-p:NbpfSigningCertificate={certificate}");
        Refused("there is no signing key", SignWith(key + ".not-there", certificate, "kernel", "6.18"));
        Refused("cannot be run", SignWith(key, certificate, "kernel", "6.18", "-p:NbpfBpftool=" + Path.Combine(_directory, "no-bpftool")));
        Refused("cannot be run", SignWith(key, certificate, "shirudo", "7.4", "-p:NbpfShirudoBuild=" + Path.Combine(_directory, "no-shirudo-build")));
    }

    [ShellFact]
    public void A_signed_loader_is_signed_again_when_it_must_be_is_cleaned_and_travels_into_a_host()
    {
        WriteProject(Counter, KernelDirectory);
        WriteHost(skeleton: true);
        // This compiles only where the class has LoadSigned, which it has for an object the build signed.
        File.WriteAllText(Path.Combine(HostDirectory, "Host.cs"), """
            namespace App;

            public static class Host
            {
                public static System.IDisposable Load() => CounterSkeleton.LoadSigned(new() { KeyringId = -3 });
                public static System.IDisposable Untyped() => Nbpf.Core.ObjectFile.BpfObject.LoadSigned(typeof(Counter));
            }
            """);
        var (key, certificate) = Keys();
        // The stand-in: a skeleton of the maps and programs Counter has, signed with the key.
        var header = Path.Combine(_directory, "skeleton.h");
        File.WriteAllText(header, SignedStandIn.Header(["hits"], ["Count"], SignedStandIn.Sign(SignedStandIn.Instructions, key, certificate)));
        var bpftool = SignedStandIn.Script(Path.Combine(_directory, "bpftool"), $"cat '{header}'");
        var sign = SignWith(key, certificate, "kernel", "6.18", "-p:NbpfBpftool=" + bpftool);

        var (exit, output) = DotnetIn(HostDirectory, ["build", .. sign]);
        Assert.True(exit == 0, output);
        var signed = Path.Combine(KernelDirectory, "bin", "Debug", "net10.0", "Counter.bpf.signed");
        var file = SignedLoaderFile.Read(File.ReadAllBytes(signed));
        Assert.Equal(["Count"], file.Programs);
        Assert.Equal(File.ReadAllBytes(signed), HostResources()["Nbpf/Sample/Counter.bpf.signed"]);
        AssertKeyNotShown(key, output);

        // Nothing changed: nothing is signed again.
        var (again, second) = DotnetIn(KernelDirectory, ["build", .. sign]);
        Assert.True(again == 0, second);
        Assert.Contains("Skipping target \"NbpfSignObjects\"", second);
        Assert.Contains("1 signed file(s) in", second);

        // A signed file that went missing, and then another key.
        File.Delete(signed);
        var (restored, third) = DotnetIn(KernelDirectory, ["build", .. sign]);
        Assert.True(restored == 0, third);
        Assert.True(File.Exists(signed));
        var (otherKey, otherCertificate) = Keys("other");
        var (changed, fourth) = DotnetIn(KernelDirectory, ["build", .. SignWith(otherKey, otherCertificate, "kernel", "6.18", "-p:NbpfBpftool=" + bpftool)]);
        // The stand-in still signs with the first key, which the other certificate does not verify: the old signed file goes too.
        Assert.True(changed != 0, fourth);
        Assert.Contains("does not verify with the certificate", fourth);
        Assert.False(File.Exists(signed));

        // Signing turned off takes the signed file away, and clean takes it with the rest.
        Assert.Equal(0, DotnetIn(KernelDirectory, ["build", .. sign]).Exit);
        Assert.True(File.Exists(signed));
        Assert.Equal(0, DotnetIn(KernelDirectory, ["build"]).Exit);
        Assert.False(File.Exists(signed));
        Assert.Equal(0, DotnetIn(KernelDirectory, ["build", .. sign]).Exit);
        Assert.Equal(0, DotnetIn(KernelDirectory, ["clean", .. sign]).Exit);
        Assert.False(File.Exists(signed));
        Assert.Empty(Directory.GetFiles(Path.Combine(KernelDirectory, "obj"), "nbpf*", SearchOption.AllDirectories));
    }

    [ShellFact]
    public void For_shirudo_the_build_signs_a_copy_of_the_objects_with_the_XDP_devices_in_their_sections()
    {
        WriteProject(Counter);
        var (key, certificate) = Keys();
        var prepared = Path.Combine(_directory, "prepared.upatch");
        File.WriteAllBytes(prepared, SignedStandIn.Upatch(SignedStandIn.Sign([.. SignedStandIn.Instructions, .. SignedStandIn.Data], key, certificate)));
        // Keeps the object it was given and its arguments, and writes where -o, the last, says.
        var given = Path.Combine(_directory, "given.bpf.o");
        var arguments = Path.Combine(_directory, "arguments.txt");
        var builder = SignedStandIn.Script(Path.Combine(_directory, "shirudo-build"),
            $"cp \"$1\" '{given}'; echo \"$@\" > '{arguments}'; for out; do :; done; cp '{prepared}' \"$out\"");

        var (exit, output) = Build(SignWith(key, certificate, "shirudo", "7.4", "-p:NbpfShirudoBuild=" + builder, "-p:NbpfShirudoXdpDevices=3"));

        Assert.True(exit == 0, output);
        Assert.Equal(File.ReadAllBytes(prepared), File.ReadAllBytes(UpatchPath));
        Assert.Contains(ElfReader.Read(File.ReadAllBytes(given)).Sections, s => s.Name == "xdp/3");
        Assert.Contains(ElfReader.Read(File.ReadAllBytes(ObjectPath)).Sections, s => s.Name == "xdp");
        var passed = File.ReadAllText(arguments);
        Assert.Contains($"--name Counter --key {key} --cert {certificate} -o ", passed);
        AssertKeyNotShown(key, output);

        Assert.Equal(0, Dotnet("clean").Exit);
        Assert.False(File.Exists(UpatchPath));
        Assert.Empty(Directory.GetFiles(Path.Combine(_directory, "obj"), "*.bpf.o", SearchOption.AllDirectories));
    }

    [BpftoolFact]
    public void A_build_signs_what_bpftool_generates_for_the_target_kernel_and_openssl_verifies_it()
    {
        WriteProject(Counter);
        var (key, certificate) = Keys();
        Assert.True(SigningTools.Bpftool(SigningTools.Older) is not null && SigningTools.Bpftool(SigningTools.Newer) is not null, "eng/fetch-bpftool.sh has not fetched bpftool");

        foreach (var (target, version, coverage) in ((string, string, SignatureCoverage)[])
                 [("6.18", SigningTools.Older, SignatureCoverage.Instructions), ("7.3", SigningTools.Newer, SignatureCoverage.InstructionsAndData)])
        {
            var (exit, output) = Build(SignWith(key, certificate, "kernel", target, "-p:NbpfBpftool=" + SigningTools.Bpftool(version)));
            Assert.True(exit == 0, output);
            AssertKeyNotShown(key, output);

            var file = SignedLoaderFile.Read(File.ReadAllBytes(SignedPath));
            Assert.Equal(coverage, file.Coverage);
            Assert.Equal(["hits"], file.Maps);
            Assert.Equal(["Count"], file.Programs);
            Assert.Equal(File.ReadAllBytes(ObjectPath), file.Object);

            // Not only .NET's reading of the signature: openssl's, over the bytes the kernel of that side of 7.3 verifies, and not over the others.
            byte[] both = [.. file.Instructions, .. file.Data];
            var (covered, other) = coverage == SignatureCoverage.Instructions ? (file.Instructions, both) : (both, file.Instructions);
            Assert.True(OpensslVerifies(covered, file.Signature, certificate), $"openssl does not verify the {target} signature");
            Assert.False(OpensslVerifies(other, file.Signature, certificate));
        }

        // The bpftool of the other side of 7.3.
        var (older, olderOutput) = Build(SignWith(key, certificate, "kernel", "7.3", "-p:NbpfBpftool=" + SigningTools.Bpftool(SigningTools.Older)));
        Assert.True(older != 0, olderOutput);
        Assert.Contains("use bpftool 7.8 or newer", olderOutput);
        Assert.False(File.Exists(SignedPath));
    }

    [ShirudoFact]
    public void Shirudos_builder_signs_an_XDP_program_into_a_upatch_that_openssl_verifies()
    {
        WriteProject(Counter);
        var directory = Path.Combine(_directory, "keys");
        Directory.CreateDirectory(directory);
        // ML-DSA-87, the one kind of key Shirudo signs with.
        var (key, pem, der) = (Path.Combine(directory, "key.pem"), Path.Combine(directory, "cert.pem"), Path.Combine(directory, "cert.der"));
        Openssl("req", "-new", "-x509", "-nodes", "-newkey", "mldsa87", "-days", "30", "-subj", "/CN=nbpf test", "-keyout", key, "-out", pem);
        Openssl("x509", "-in", pem, "-outform", "DER", "-out", der);
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(key, UnixFileMode.UserRead | UnixFileMode.UserWrite); // shirudo-build refuses a key others can read

        var (exit, output) = Build(SignWith(key, der, "shirudo", "7.4", "-p:NbpfShirudoBuild=" + SigningTools.ShirudoBuild, "-p:NbpfShirudoXdpDevices=3"));

        Assert.True(exit == 0, output);
        AssertKeyNotShown(key, output);
        var upatch = File.ReadAllBytes(UpatchPath);
        byte[] Part(int at) => upatch.AsSpan(BitConverter.ToInt32(upatch, at), BitConverter.ToInt32(upatch, at + 4)).ToArray();
        Assert.True(OpensslVerifies([.. Part(304), .. Part(328)], Part(312), der), "openssl does not verify the upatch's signature");

        // Without the devices, Shirudo refuses the XDP program, and the build says what to set.
        var (bare, refused) = Build(SignWith(key, der, "shirudo", "7.4", "-p:NbpfShirudoBuild=" + SigningTools.ShirudoBuild));
        Assert.True(bare != 0, refused);
        Assert.Contains("set NbpfShirudoXdpDevices", refused);
        Assert.False(File.Exists(UpatchPath));
    }

    private bool OpensslVerifies(byte[] content, byte[] signature, string certificateDer)
    {
        var (contentFile, signatureFile, pem) = (Path.Combine(_directory, "content"), Path.Combine(_directory, "signature"), Path.Combine(_directory, "certificate.pem"));
        File.WriteAllBytes(contentFile, content);
        File.WriteAllBytes(signatureFile, signature);
        Openssl("x509", "-inform", "DER", "-in", certificateDer, "-out", pem);
        return Run("openssl", "cms", "-verify", "-binary", "-inform", "DER", "-in", signatureFile, "-content", contentFile, "-certfile", pem, "-nointern", "-noverify",
            "-out", Path.Combine(_directory, "verified")).Exit == 0;
    }

    private void Openssl(params string[] args)
    {
        var (exit, output) = Run("openssl", args);
        Assert.True(exit == 0, output);
    }

    private (int Exit, string Output) Run(string program, params string[] args)
    {
        var start = new ProcessStartInfo(program) { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in args)
            start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        Assert.True(process.WaitForExit(TimeSpan.FromMinutes(1)), $"{program} did not finish");
        return (process.ExitCode, output.Result + error.Result);
    }
}
