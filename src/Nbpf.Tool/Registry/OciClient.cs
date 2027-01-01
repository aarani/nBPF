using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Nbpf.Tool.Registry;

/// <summary>
/// The little of the OCI distribution API that is needed: read and write manifests and blobs of one repository of a registry (ghcr.io, where the kernels are, and
/// mcr.microsoft.com, where the .NET image of the guest is). Everything read is checked against its sha256 digest.
/// </summary>
internal sealed class OciClient(HttpClient http, string reference, string? credential = null, bool push = false)
{
    public const string ManifestType = "application/vnd.oci.image.manifest.v1+json";
    private static readonly string[] Accepted =
    [
        ManifestType,
        "application/vnd.oci.image.index.v1+json",
        "application/vnd.docker.distribution.manifest.v2+json",
        "application/vnd.docker.distribution.manifest.list.v2+json",
    ];

    private string? _token;

    /// <summary>Such as <c>ghcr.io</c>.</summary>
    public string Host { get; } = Split(reference).Host;

    /// <summary>Such as <c>aarani/nbpf-kernels</c>.</summary>
    public string Repository { get; } = Split(reference).Repository;

    private static (string Host, string Repository) Split(string reference)
    {
        var slash = reference.IndexOf('/');
        if (slash <= 0 || slash == reference.Length - 1)
            throw new ToolException($"'{reference}' is not a registry repository, such as ghcr.io/owner/name.");
        return (reference[..slash], reference[(slash + 1)..]);
    }

    private Uri Url(string rest) => new($"https://{Host}/v2/{Repository}/{rest}");

    /// <summary>The manifest of a tag or digest and its digest, or null when the registry has none of that name.</summary>
    public async Task<(byte[] Manifest, string Digest)?> TryGetManifestAsync(string tagOrDigest, CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(() =>
        {
            var request = new HttpRequestMessage(HttpMethod.Get, Url($"manifests/{tagOrDigest}"));
            foreach (var type in Accepted)
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(type));
            return request;
        }, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;
        Require(response, $"the manifest {tagOrDigest}");

        var content = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        var digest = Digest(content);
        if (tagOrDigest.StartsWith("sha256:", StringComparison.Ordinal) && digest != tagOrDigest)
            throw new ToolException($"{Host}/{Repository}: the manifest asked for as {tagOrDigest} has the digest {digest}. Nothing was used of it.");
        return (content, digest);
    }

    /// <summary>Writes a blob to <paramref name="destination"/>, and throws when it is not the bytes of its digest.</summary>
    public async Task DownloadBlobAsync(string digest, Stream destination, CancellationToken cancellationToken = default)
    {
        if (!digest.StartsWith("sha256:", StringComparison.Ordinal))
            throw new ToolException($"{Host}/{Repository}: '{digest}' is not a sha256 digest.");
        using var response = await SendAsync(() => new HttpRequestMessage(HttpMethod.Get, Url($"blobs/{digest}")), cancellationToken);
        Require(response, $"the blob {digest}");

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using var content = await response.Content.ReadAsStreamAsync(cancellationToken);
        var buffer = new byte[128 * 1024];
        int read;
        while ((read = await content.ReadAsync(buffer, cancellationToken)) > 0)
        {
            hash.AppendData(buffer, 0, read);
            await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }

        var actual = "sha256:" + Convert.ToHexStringLower(hash.GetHashAndReset());
        if (actual != digest)
            throw new ToolException($"{Host}/{Repository}: the download of {digest} arrived as {actual}. Nothing was used of it; try again.");
    }

    public async Task<bool> HasBlobAsync(string digest, CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(() => new HttpRequestMessage(HttpMethod.Head, Url($"blobs/{digest}")), cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return false;
        Require(response, $"the blob {digest}");
        return true;
    }

    /// <summary>Uploads a blob, unless the repository has it: a POST that opens the upload and a PUT of the whole content.</summary>
    public async Task PushBlobAsync(Func<Stream> content, string digest, long length, CancellationToken cancellationToken = default)
    {
        if (await HasBlobAsync(digest, cancellationToken))
            return;

        using var opened = await SendAsync(() => new HttpRequestMessage(HttpMethod.Post, Url("blobs/uploads/")) { Content = new ByteArrayContent([]) }, cancellationToken);
        Require(opened, "an upload", HttpStatusCode.Accepted);
        var location = opened.Headers.Location ?? throw new ToolException($"{Host}: an upload was opened with nowhere to send it to.");
        var target = location.IsAbsoluteUri ? location : new Uri(new Uri($"https://{Host}"), location);
        var separator = target.Query.Length == 0 ? "?" : "&";

        using var put = await SendAsync(() =>
        {
            var body = new StreamContent(content());
            body.Headers.ContentLength = length;
            body.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            return new HttpRequestMessage(HttpMethod.Put, new Uri(target + separator + "digest=" + Uri.EscapeDataString(digest))) { Content = body };
        }, cancellationToken);
        Require(put, $"the upload of {digest}", HttpStatusCode.Created);
    }

    public async Task PushManifestAsync(string tag, byte[] manifest, CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(() =>
        {
            var body = new ByteArrayContent(manifest);
            body.Headers.ContentType = new MediaTypeHeaderValue(ManifestType);
            return new HttpRequestMessage(HttpMethod.Put, Url($"manifests/{tag}")) { Content = body };
        }, cancellationToken);
        Require(response, $"the manifest {tag}", HttpStatusCode.Created);
    }

    public static string Digest(byte[] content) => "sha256:" + Convert.ToHexStringLower(SHA256.HashData(content));

    private void Require(HttpResponseMessage response, string what, HttpStatusCode expected = HttpStatusCode.OK)
    {
        if (response.StatusCode == expected)
            return;
        var hint = response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
            ? " The repository is private or does not exist; for a private one set NBPF_KERNEL_REGISTRY_TOKEN."
            : "";
        throw new ToolException($"{Host}/{Repository}: {what}: {(int)response.StatusCode} {response.ReasonPhrase}.{hint}");
    }

    /// <summary>
    /// Sends, and on a 401 that names a token service gets a token from it and sends again: anonymously for a public repository, with the credential when there
    /// is one. The request is made anew each time, as one can be sent only once.
    /// </summary>
    private async Task<HttpResponseMessage> SendAsync(Func<HttpRequestMessage> make, CancellationToken cancellationToken)
    {
        // Each request is disposed with its content once answered: HttpClient leaves that to its caller, and an upload's content is an open file.
        var response = await SendOnceAsync(make(), cancellationToken);
        if (response.StatusCode != HttpStatusCode.Unauthorized)
            return response;

        var challenge = response.Headers.WwwAuthenticate.FirstOrDefault(h => h.Scheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase));
        if (challenge?.Parameter is null)
            return response;
        var token = await TokenAsync(ParseChallenge(challenge.Parameter), cancellationToken);
        if (token is null)
            return response;

        _token = token;
        response.Dispose();
        return await SendOnceAsync(make(), cancellationToken);
    }

    private async Task<HttpResponseMessage> SendOnceAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using var sent = request;
        if (_token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        try
        {
            return await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (HttpRequestException e)
        {
            throw new ToolException($"Can't reach {request.RequestUri?.Host}: {e.Message}", e);
        }
    }

    private async Task<string?> TokenAsync(IReadOnlyDictionary<string, string> challenge, CancellationToken cancellationToken)
    {
        if (!challenge.TryGetValue("realm", out var realm))
            return null;
        var asked = new Dictionary<string, string>(challenge, StringComparer.OrdinalIgnoreCase);
        // One that will push asks for that from the first request, as `docker push` does: a registry may refuse to say whether a repository that does not
        // exist yet has a tag to someone who only asks to read it.
        if (push)
            asked["scope"] = $"repository:{Repository}:pull,push";
        var query = string.Join('&', asked.Where(p => p.Key is "service" or "scope").Select(p => p.Key + "=" + Uri.EscapeDataString(p.Value)));
        var request = new HttpRequestMessage(HttpMethod.Get, new Uri(realm + (query.Length > 0 ? "?" + query : "")));
        if (credential is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes("token:" + credential)));

        using var response = await http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
            return null;
        using var document = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(cancellationToken));
        return document.RootElement.TryGetProperty("token", out var token) || document.RootElement.TryGetProperty("access_token", out token)
            ? token.GetString()
            : null;
    }

    /// <summary><c>realm="...",service="...",scope="..."</c>; a quoted value may hold commas (<c>pull,push</c>).</summary>
    internal static IReadOnlyDictionary<string, string> ParseChallenge(string parameters)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var at = 0;
        while (at < parameters.Length)
        {
            var equals = parameters.IndexOf('=', at);
            if (equals < 0)
                break;
            var key = parameters[at..equals].Trim(' ', ',');
            var quoted = equals + 1 < parameters.Length && parameters[equals + 1] == '"';
            var start = equals + (quoted ? 2 : 1);
            var end = parameters.IndexOf(quoted ? '"' : ',', start);
            if (end < 0)
                end = parameters.Length;
            values[key] = parameters[start..end];
            at = end + 1;
        }

        return values;
    }
}
