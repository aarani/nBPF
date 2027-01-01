using System.Text.Encodings.Web;
using System.Text.Json;
using Nbpf.Tool.Kernels;

namespace Nbpf.Tool.Registry;

/// <summary>A blob a manifest names.</summary>
internal sealed record Descriptor(string MediaType, string Digest, long Size, string? Title = null);

/// <summary>
/// How a kernel is published: an OCI artifact in a registry repository, tagged <see cref="Recipe.Tag"/>, with the compressed image and its config as layers. The
/// source it was built from, which the GPL asks to be offered with it, is an artifact of its own in the same repository (<c>source-&lt;release&gt;</c>).
/// </summary>
internal static class KernelArtifact
{
    public const string ArtifactType = "application/vnd.nbpf.kernel.v1";
    public const string ImageType = "application/vnd.nbpf.kernel.image.v1+gzip";
    public const string ConfigType = "application/vnd.nbpf.kernel.config.v1+gzip";
    public const string SourceArtifactType = "application/vnd.nbpf.kernel.source.v1";
    public const string SourceType = "application/vnd.nbpf.kernel.source.v1.tar+xz";
    private const string EmptyType = "application/vnd.oci.empty.v1+json";

    /// <summary>The config blob of every artifact: two bytes that mean there is none.</summary>
    public static readonly byte[] EmptyConfig = "{}"u8.ToArray();

    public static string SourceTag(string release) => "source-" + release;

    public static byte[] Manifest(string artifactType, IReadOnlyList<Descriptor> layers, IReadOnlyDictionary<string, string> annotations)
    {
        var buffer = new MemoryStream();
        // Media types are written as they are, "+gzip" and all: the default escapes the plus, which is the same JSON and harder to read.
        using (var json = new Utf8JsonWriter(buffer, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            json.WriteStartObject();
            json.WriteNumber("schemaVersion", 2);
            json.WriteString("mediaType", OciClient.ManifestType);
            json.WriteString("artifactType", artifactType);
            json.WritePropertyName("config");
            Write(json, new Descriptor(EmptyType, OciClient.Digest(EmptyConfig), EmptyConfig.Length));
            json.WriteStartArray("layers");
            foreach (var layer in layers)
                Write(json, layer);
            json.WriteEndArray();
            json.WriteStartObject("annotations");
            foreach (var (key, value) in annotations.OrderBy(a => a.Key, StringComparer.Ordinal))
                json.WriteString(key, value);
            json.WriteEndObject();
            json.WriteEndObject();
        }

        return buffer.ToArray();
    }

    private static void Write(Utf8JsonWriter json, Descriptor descriptor)
    {
        json.WriteStartObject();
        json.WriteString("mediaType", descriptor.MediaType);
        json.WriteString("digest", descriptor.Digest);
        json.WriteNumber("size", descriptor.Size);
        if (descriptor.Title is not null)
        {
            json.WriteStartObject("annotations");
            json.WriteString("org.opencontainers.image.title", descriptor.Title);
            json.WriteEndObject();
        }

        json.WriteEndObject();
    }

    /// <summary>The layers of a manifest.</summary>
    public static IReadOnlyList<Descriptor> Layers(byte[] manifest)
    {
        using var document = JsonDocument.Parse(manifest);
        if (!document.RootElement.TryGetProperty("layers", out var layers))
            throw new ToolException("The registry's manifest names no layers.");
        return [.. layers.EnumerateArray().Select(l => new Descriptor(
            l.GetProperty("mediaType").GetString()!,
            l.GetProperty("digest").GetString()!,
            l.GetProperty("size").GetInt64()))];
    }
}
