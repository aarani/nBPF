using System.Net;
using System.Net.Http.Headers;
using Nbpf.Tool.Registry;

namespace Nbpf.Tool.Tests;

/// <summary>An OCI registry in memory, which asks for a token as ghcr.io does.</summary>
internal sealed class FakeRegistry : HttpMessageHandler
{
    public Dictionary<string, byte[]> Blobs { get; } = [];

    public Dictionary<string, byte[]> Manifests { get; } = [];

    public List<string> Requests { get; } = [];

    /// <summary>What the token service was given as a password.</summary>
    public string? Credential { get; private set; }

    public OciClient Client(string? credential = null) => new(new HttpClient(this, disposeHandler: false), "registry.test/owner/kernels", credential);

    public string AddBlob(byte[] content)
    {
        var digest = OciClient.Digest(content);
        Blobs[digest] = content;
        return digest;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath;
        Requests.Add($"{request.Method} {path}");

        if (path == "/token")
        {
            if (request.Headers.Authorization is { Scheme: "Basic", Parameter: { } basic })
                Credential = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(basic));
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"token\":\"t\"}") };
        }

        if (request.Headers.Authorization is not { Scheme: "Bearer", Parameter: "t" })
        {
            var refused = new HttpResponseMessage(HttpStatusCode.Unauthorized);
            refused.Headers.WwwAuthenticate.Add(new AuthenticationHeaderValue(
                "Bearer", "realm=\"https://registry.test/token\",service=\"registry.test\",scope=\"repository:owner/kernels:pull,push\""));
            return refused;
        }

        var name = path[(path.LastIndexOf('/') + 1)..];
        if (request.Method == HttpMethod.Post)
        {
            var accepted = new HttpResponseMessage(HttpStatusCode.Accepted);
            accepted.Headers.Location = new Uri("/v2/owner/kernels/blobs/uploads/1?state=x", UriKind.Relative);
            return accepted;
        }

        if (request.Method == HttpMethod.Put)
        {
            var content = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            if (path.Contains("/manifests/"))
                Manifests[name] = content;
            else
                Blobs[Uri.UnescapeDataString(request.RequestUri.Query.Split("digest=")[1])] = content;
            return new HttpResponseMessage(HttpStatusCode.Created);
        }

        var store = path.Contains("/manifests/") ? Manifests : Blobs;
        return store.TryGetValue(name, out var found)
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(found) }
            : new HttpResponseMessage(HttpStatusCode.NotFound);
    }
}
