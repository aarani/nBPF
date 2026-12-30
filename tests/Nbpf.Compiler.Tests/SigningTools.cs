using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Xunit;

namespace Nbpf.Compiler.Tests;

/// <summary>What the signing tests run, and the keys they sign with, which are made for the run and deleted with it.</summary>
internal static class SigningTools
{
    /// <summary>The oldest bpftool release that signs, for Linux 6.18 to 7.2; and the one for 7.3 and later.</summary>
    internal const string Older = "7.7.0", Newer = "7.8.1";

    /// <summary>The bpftool of that release, where eng/fetch-bpftool.sh puts it (or under NBPF_BPFTOOL_DIR); null when it has not been fetched.</summary>
    internal static string? Bpftool(string version)
    {
        var directory = Environment.GetEnvironmentVariable("NBPF_BPFTOOL_DIR") ?? Path.Combine(Root(), "artifacts", "bpftool");
        var path = Path.Combine(directory, version, "bpftool");
        return File.Exists(path) ? path : null;
    }

    /// <summary>
    /// Why a test that runs bpftool is skipped, or null. Not skipped where NBPF_SIGNING_REQUIRED is set, as in CI, so that a fetch that failed or a moved
    /// directory fails those tests instead of passing them by.
    /// </summary>
    internal static string? BpftoolSkipReason() =>
        Environment.GetEnvironmentVariable("NBPF_SIGNING_REQUIRED") is { Length: > 0 } ? null
        : Bpftool(Older) is null || Bpftool(Newer) is null ? "run eng/fetch-bpftool.sh to run this"
        : null;

    /// <summary>
    /// Shirudo's shirudo-build, named by NBPF_SHIRUDO_BUILD (eng/build-shirudo.sh builds one); null when the variable is not set. A name that is not there
    /// fails the test rather than skipping it.
    /// </summary>
    internal static string? ShirudoBuild => Environment.GetEnvironmentVariable("NBPF_SHIRUDO_BUILD") is { Length: > 0 } path ? path : null;

    internal static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory.FullName, "nBPF.sln")))
            directory = directory.Parent!;
        return directory.FullName;
    }

    /// <summary>A new RSA key, as PEM, and a self-signed certificate of it, as DER, in <paramref name="directory"/>.</summary>
    internal static (string Key, string Certificate) WriteKeys(string directory, string name = "signer")
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest($"CN=nbpf test {name}", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(certificateAuthority: false, hasPathLengthConstraint: false, 0, critical: true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, critical: false));
        // The signature names its signer by this.
        request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, critical: false));
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));

        var key = Path.Combine(directory, name + ".key");
        var der = Path.Combine(directory, name + ".der");
        File.WriteAllText(key, rsa.ExportPkcs8PrivateKeyPem());
        File.WriteAllBytes(der, certificate.Export(X509ContentType.Cert));
        return (key, der);
    }
}

/// <summary>A test that runs bpftool on Linux; skipped where eng/fetch-bpftool.sh has not fetched it.</summary>
public sealed class BpftoolFactAttribute : FactAttribute
{
    public BpftoolFactAttribute() => Skip = !OperatingSystem.IsLinux() ? "bpftool runs on Linux" : SigningTools.BpftoolSkipReason();
}

/// <summary>A test that runs Shirudo's own builder; skipped where NBPF_SHIRUDO_BUILD does not name one.</summary>
public sealed class ShirudoFactAttribute : FactAttribute
{
    public ShirudoFactAttribute() => Skip = SigningTools.ShirudoBuild is null ? "set NBPF_SHIRUDO_BUILD to Shirudo's shirudo-build to run this" : null;
}

/// <summary>A test whose stand-in for a signing tool is a shell script.</summary>
public sealed class ShellFactAttribute : FactAttribute
{
    public ShellFactAttribute() => Skip = OperatingSystem.IsWindows() ? "the stand-in tool is a shell script" : null;
}
