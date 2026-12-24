// SPDX-License-Identifier: GPL-2.0-only
// Checks that everyone who contributed to a pull request has agreed to the contributor agreement (CLA.md), and records
// an agreement when someone posts the signing comment. .github/workflows/cla.yml runs it on pull requests and on their comments:
//
//   dotnet run eng/cla.cs
//
// It reads the event GitHub hands the workflow (GITHUB_EVENT_PATH) and talks to the REST API with GITHUB_TOKEN. It never checks out
// or runs anything from the pull request, which matters because the workflow's token can write.
//
// What it does on each run:
//   1. A comment that is exactly the signing sentence records its author in the signatures file.
//   2. It lists who has to have agreed: the pull request's author and every commit author GitHub links to an account, without
//      bots and the accounts in CLA_ALLOWLIST. A commit whose email is linked to no account is the pull request author's to answer for.
//   3. It sets the commit status "CLA" on the head commit, and keeps one comment on the pull request that says who is missing.
//
// The signatures file is one JSON array on a branch of its own (CLA_BRANCH, CLA_FILE), so that recording one needs no pull request.
// A record is the account's login and id, the agreement's version, the time, and links to the comment and the pull request: nothing
// that is not already public on the pull request itself.
#:property PublishAot=false
#:property TreatWarningsAsErrors=false
#:property NuGetAudit=false
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

const string Marker = "<!-- cla-check -->";
const string SignPhrase = "I have read the Contributor License Agreement and I agree to it";
const string Context = "CLA";

string repo = Env("GITHUB_REPOSITORY");
string eventName = Env("GITHUB_EVENT_NAME");
JsonNode ev = JsonNode.Parse(File.ReadAllText(Env("GITHUB_EVENT_PATH")))!;
string api = Env("GITHUB_API_URL", "https://api.github.com").TrimEnd('/');
string server = Env("GITHUB_SERVER_URL", "https://github.com").TrimEnd('/');
string version = Env("CLA_VERSION", "1");
string branch = Env("CLA_BRANCH", "cla-signatures");
string file = Env("CLA_FILE", "signatures.json");
string document = Env("CLA_DOCUMENT", $"{server}/{repo}/blob/HEAD/CLA.md");
var allowed = new HashSet<string>(
    Env("CLA_ALLOWLIST", "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries),
    StringComparer.OrdinalIgnoreCase);

using var http = new HttpClient();
http.DefaultRequestHeaders.Authorization = new("Bearer", Env("GITHUB_TOKEN"));
http.DefaultRequestHeaders.UserAgent.ParseAdd("cla-check");
http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
http.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");

// Which pull request, and the comment if a comment is what started this.
int number;
JsonNode? comment = null;
switch (eventName)
{
    case "pull_request_target":
        number = (int)ev["pull_request"]!["number"]!;
        break;
    case "issue_comment":
        if (ev["issue"]?["pull_request"] is null)
            return 0;   // a comment on an issue
        number = (int)ev["issue"]!["number"]!;
        comment = ev["comment"];
        break;
    default:
        Console.WriteLine($"cla: nothing to do for a {eventName} event");
        return 0;
}

string pullUrl = $"{server}/{repo}/pull/{number}";

if (comment is not null)
{
    string body = (string?)comment["body"] ?? "";
    bool signs = IsSignature(body);
    if (!signs && !body.Trim().Equals("recheck", StringComparison.OrdinalIgnoreCase))
        return 0;   // some other comment
    JsonNode? author = comment["user"];
    if (signs && author is not null && (string?)author["type"] != "Bot")
    {
        await Sign((string)author["login"]!, (long)author["id"]!, (string?)comment["created_at"], (string?)comment["html_url"]);
        Console.WriteLine($"cla: {(string)author["login"]!} agreed to version {version}");
    }
}

JsonNode? pull = await Get($"/repos/{repo}/pulls/{number}");
if (pull is null || (string?)pull["state"] != "open")
    return 0;
string head = (string)pull["head"]!["sha"]!;
JsonNode? pullAuthor = pull["user"];

// Who has to have agreed: account id -> login.
var contributors = new SortedDictionary<long, string>();
AddContributor(pullAuthor);
for (int page = 1; ; page++)
{
    JsonArray commits = (await Get($"/repos/{repo}/pulls/{number}/commits?per_page=100&page={page}"))?.AsArray() ?? [];
    foreach (JsonNode? commit in commits)
        AddContributor(commit?["author"]);
    if (commits.Count < 100)
        break;
}

var (signatures, _, _) = await LoadSignatures();
var signed = signatures
    .Where(s => (string?)s?["cla_version"] == version)
    .Select(s => (long)s!["id"]!)
    .ToHashSet();
var missing = contributors.Where(c => !signed.Contains(c.Key)).ToList();

await Post($"/repos/{repo}/statuses/{head}", new JsonObject
{
    ["state"] = missing.Count == 0 ? "success" : "failure",
    ["context"] = Context,
    ["description"] = missing.Count == 0
        ? "Everyone who contributed has agreed to the contributor agreement"
        : $"Waiting for {missing.Count} contributor{(missing.Count == 1 ? "" : "s")} to agree to the contributor agreement",
    ["target_url"] = document,
});

// One comment of ours on the pull request, written when someone is missing and brought up to date afterwards.
JsonNode? ours = await FindOurComment();
string? text = missing.Count > 0 ? AskComment(missing) : ours is not null ? ThanksComment() : null;
if (text is not null && ours is null)
    await Post($"/repos/{repo}/issues/{number}/comments", new JsonObject { ["body"] = text });
else if (text is not null && (string?)ours!["body"] != text)
    await Send(HttpMethod.Patch, $"/repos/{repo}/issues/comments/{(long)ours["id"]!}", new JsonObject { ["body"] = text }, mustSucceed: true);

Console.WriteLine(missing.Count == 0
    ? $"cla: pull request {number}: everyone has agreed ({contributors.Count} to check)"
    : $"cla: pull request {number}: waiting for {string.Join(", ", missing.Select(m => m.Value))}");
return 0;

// ---- what counts ----

// The whole comment is the sentence: whitespace, case and a closing full stop or exclamation mark aside. A comment that
// quotes it ("> I have read ...") or says more is not a signature.
static bool IsSignature(string body)
{
    string text = string.Join(' ', body.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).TrimEnd('.', '!');
    return text.Equals(SignPhrase, StringComparison.OrdinalIgnoreCase);
}

void AddContributor(JsonNode? user)
{
    if (user is null || (string?)user["type"] == "Bot")
        return;
    string login = (string)user["login"]!;
    if (!allowed.Contains(login))
        contributors[(long)user["id"]!] = login;
}

// Only the pull request's author is mentioned (and so notified). The others are named without a mention, because GitHub
// links a commit to whichever account owns its email, and that is not always someone who knows about this pull request.
string AskComment(List<KeyValuePair<long, string>> who)
{
    long authorId = pullAuthor is null ? 0 : (long)pullAuthor["id"]!;
    string names = string.Join(", ", who.Select(w => w.Key == authorId ? $"@{w.Value}" : $"`{w.Value}`"));
    return $"""
        {Marker}
        Thank you for the contribution. Before it can be merged, the people who wrote it have to agree to the [Contributor License Agreement]({document}), once.

        Still needed from: {names}

        To agree, post a comment on this pull request that says exactly:

        > {SignPhrase}

        There is no form and nothing else to fill in: the comment from your GitHub account is the signature. In short, you keep the copyright of what you contribute, the project may license it under other terms as well, and it promises your contribution always stays available under the open-source license it was contributed under. The agreement itself is what counts, so please read it.

        If this looks wrong (a commit made with someone else's email address, say), comment `recheck` after fixing it.
        """;
}

string ThanksComment() => $"""
    {Marker}
    Everyone who contributed to this pull request has agreed to the [Contributor License Agreement]({document}). Thank you.
    """;

// ---- the signatures file ----

async Task<(JsonArray Signatures, string? FileSha, bool BranchExists)> LoadSignatures()
{
    JsonNode? entry = await Get($"/repos/{repo}/contents/{file}?ref={Uri.EscapeDataString(branch)}");
    if (entry is null)
        return ([], null, await Get($"/repos/{repo}/git/ref/heads/{branch}") is not null);
    string sha = (string)entry["sha"]!;
    string encoded = (string?)entry["content"] ?? "";
    string text = encoded.Length > 0
        ? Encoding.UTF8.GetString(Convert.FromBase64String(encoded.ReplaceLineEndings("")))
        : await GetRaw($"/repos/{repo}/contents/{file}?ref={Uri.EscapeDataString(branch)}");   // over 1 MB the API leaves the content out
    return (JsonNode.Parse(text)?.AsArray() ?? [], sha, true);
}

// Adds one record. Two pull requests can sign at the same moment, so a write the API refuses as stale is read again and retried.
async Task Sign(string login, long id, string? when, string? commentUrl)
{
    for (int attempt = 1; attempt <= 5; attempt++)
    {
        var (list, fileSha, branchExists) = await LoadSignatures();
        if (list.Any(s => (long)s!["id"]! == id && (string?)s["cla_version"] == version))
            return;
        list.Add((JsonNode)new JsonObject
        {
            ["login"] = login,
            ["id"] = id,
            ["cla_version"] = version,
            ["signed_at"] = when ?? DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            ["comment"] = commentUrl,
            ["pull_request"] = pullUrl,
        });
        string text = list.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n";
        string message = $"{login} agreed to the contributor agreement, version {version}";

        if (!branchExists)
        {
            if (await CreateBranch(text, message))
                return;
        }
        else
        {
            var body = new JsonObject
            {
                ["message"] = message,
                ["content"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(text)),
                ["branch"] = branch,
            };
            if (fileSha is not null)
                body["sha"] = fileSha;
            using HttpResponseMessage response = await Send(HttpMethod.Put, $"/repos/{repo}/contents/{file}", body);
            if (response.IsSuccessStatusCode)
                return;
            if (response.StatusCode is not (HttpStatusCode.Conflict or HttpStatusCode.UnprocessableEntity))
                throw new InvalidOperationException($"cla: writing {file} failed: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
        }
        await Task.Delay(TimeSpan.FromMilliseconds(400 * attempt));
    }
    throw new InvalidOperationException($"cla: could not record the agreement of {login} after five tries");
}

// The branch has no parent: it holds the signatures and a note, not the project. False when someone else made it first.
async Task<bool> CreateBranch(string text, string message)
{
    string note = $"This branch holds the record of who agreed to the [contributor agreement]({document}).\n\n"
        + $"`eng/cla.cs` on the default branch writes `{file}`; nothing here is edited by hand.\n";
    JsonNode tree = (await Post($"/repos/{repo}/git/trees", new JsonObject
    {
        ["tree"] = new JsonArray(
            new JsonObject { ["path"] = file, ["mode"] = "100644", ["type"] = "blob", ["content"] = text },
            new JsonObject { ["path"] = "README.md", ["mode"] = "100644", ["type"] = "blob", ["content"] = note }),
    }))!;
    JsonNode commit = (await Post($"/repos/{repo}/git/commits", new JsonObject
    {
        ["message"] = message,
        ["tree"] = (string)tree["sha"]!,
        ["parents"] = new JsonArray(),
    }))!;
    using HttpResponseMessage response = await Send(HttpMethod.Post, $"/repos/{repo}/git/refs", new JsonObject
    {
        ["ref"] = $"refs/heads/{branch}",
        ["sha"] = (string)commit["sha"]!,
    });
    if (response.IsSuccessStatusCode)
        return true;
    if (response.StatusCode == HttpStatusCode.UnprocessableEntity)
        return false;
    throw new InvalidOperationException($"cla: creating the branch {branch} failed: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
}

// Our comment is the one with the marker that the workflow's own account wrote: a marker anyone else typed does not count.
async Task<JsonNode?> FindOurComment()
{
    for (int page = 1; ; page++)
    {
        JsonArray comments = (await Get($"/repos/{repo}/issues/{number}/comments?per_page=100&page={page}"))?.AsArray() ?? [];
        foreach (JsonNode? c in comments)
            if ((string?)c?["user"]?["type"] == "Bot" && ((string?)c["body"] ?? "").StartsWith(Marker, StringComparison.Ordinal))
                return c;
        if (comments.Count < 100)
            return null;
    }
}

// ---- the API ----

static string Env(string name, string? fallback = null) =>
    Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value
    : fallback ?? throw new InvalidOperationException($"cla: {name} is not set");

// Null for "not found", which is an answer here (no file yet, no branch yet).
async Task<JsonNode?> Get(string path)
{
    using HttpResponseMessage response = await http.GetAsync(api + path);
    if (response.StatusCode == HttpStatusCode.NotFound)
        return null;
    string text = await response.Content.ReadAsStringAsync();
    if (!response.IsSuccessStatusCode)
        throw new InvalidOperationException($"cla: GET {path} failed: {(int)response.StatusCode} {text}");
    return JsonNode.Parse(text);
}

async Task<string> GetRaw(string path)
{
    using var request = new HttpRequestMessage(HttpMethod.Get, api + path);
    request.Headers.Accept.ParseAdd("application/vnd.github.raw+json");
    using HttpResponseMessage response = await http.SendAsync(request);
    response.EnsureSuccessStatusCode();
    return await response.Content.ReadAsStringAsync();
}

async Task<JsonNode?> Post(string path, JsonObject body)
{
    using HttpResponseMessage response = await Send(HttpMethod.Post, path, body, mustSucceed: true);
    return JsonNode.Parse(await response.Content.ReadAsStringAsync());
}

async Task<HttpResponseMessage> Send(HttpMethod method, string path, JsonObject body, bool mustSucceed = false)
{
    using var request = new HttpRequestMessage(method, api + path)
    {
        Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
    };
    HttpResponseMessage response = await http.SendAsync(request);
    if (mustSucceed && !response.IsSuccessStatusCode)
    {
        string text = await response.Content.ReadAsStringAsync();
        response.Dispose();
        throw new InvalidOperationException($"cla: {method} {path} failed: {(int)response.StatusCode} {text}");
    }
    return response;
}
