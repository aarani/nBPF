using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace Nbpf.Compiler.Tests;

/// <summary>
/// What a signing tool would write, made by the test: a skeleton header as bpftool's, or an upatch as Shirudo's, of a loader that is not one, signed
/// for real with the test's key. A shell script stands in for the tool and hands it over, so that everything around the tool is tested without it.
/// </summary>
internal static class SignedStandIn
{
    internal static readonly byte[] Instructions = [.. Enumerable.Range(0, 64).Select(i => (byte)i)];
    internal static readonly byte[] Data = "what the loader installs\0\0\0\0"u8.ToArray();

    /// <summary>A detached PKCS#7 signature of <paramref name="content"/> as the kernel takes one: the signer by key identifier, and no certificates or attributes.</summary>
    /// <param name="embed">Put the signer's certificate inside the signature, as a signing tool does not.</param>
    internal static byte[] Sign(byte[] content, string key, string certificate, bool embed = false)
    {
        using var rsa = RSA.Create();
        rsa.ImportFromPem(File.ReadAllText(key));
        using var signer = X509CertificateLoader.LoadCertificateFromFile(certificate);
        var cms = new SignedCms(new ContentInfo(content), detached: true);
        cms.ComputeSignature(new CmsSigner(SubjectIdentifierType.SubjectKeyIdentifier, signer, rsa) { IncludeOption = embed ? X509IncludeOption.EndCertOnly : X509IncludeOption.None });
        return cms.Encode();
    }

    /// <summary>A light skeleton's header with these maps and programs, signed over the instructions alone (Linux 6.18) or with the data (7.3).</summary>
    internal static string Header(string[] maps, string[] programs, byte[] signature)
    {
        static string Literal(string name, byte[] bytes)
        {
            var text = new StringBuilder($"\tstatic const char {name}[] __attribute__((__aligned__(8))) = \"\\\n");
            foreach (var (value, i) in bytes.Select((value, i) => (value, i)))
            {
                text.Append(value == 0 ? "\\0" : $"\\x{value:x2}");
                if (i % 19 == 18)
                    text.Append("\\\n");
            }

            return text.Append("\";\n").ToString();
        }

        return "struct s {\n\tstruct bpf_loader_ctx ctx;\n\tstruct {\n" +
               string.Concat(maps.Select(m => $"\t\tstruct bpf_map_desc {m};\n")) + "\t} maps;\n\tstruct {\n" +
               string.Concat(programs.Select(p => $"\t\tstruct bpf_prog_desc {p};\n")) + "\t} progs;\n};\n" +
               Literal("opts_data", Data) + Literal("opts_insn", Instructions) + Literal("opts_sig", signature);
    }

    /// <summary>A <c>.upatch</c> of this type (1 is a signed BPF loader), with the signature over the instructions and the data.</summary>
    internal static byte[] Upatch(byte[] signature, uint type = 1)
    {
        const int HeaderSize = 360;
        var file = new byte[HeaderSize + Instructions.Length + signature.Length + Data.Length];
        BinaryPrimitives.WriteUInt64LittleEndian(file, 0x53485244554e4150);
        var at = HeaderSize;
        foreach (var (field, part) in ((int, byte[])[])[(304, Instructions), (312, signature), (328, Data)])
        {
            BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(field), at);
            BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(field + 4), part.Length);
            part.CopyTo(file, at);
            at += part.Length;
        }

        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(352), type);
        return file;
    }

    /// <summary>A shell script at <paramref name="path"/> that runs <paramref name="body"/>, executable.</summary>
    internal static string Script(string path, string body)
    {
        File.WriteAllText(path, "#!/bin/sh\n" + body + "\n");
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return path;
    }
}
