using System.IO.Compression;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;

namespace SptLauncher;

/// <summary>Клиент /launcher/v2 API сервера SPT.</summary>
/// <remarks>EN: Client for the SPT server's /launcher/v2 API.</remarks>
public sealed class SptApi
{
    static readonly HttpClient Http = Create();

    static HttpClient Create()
    {
        // у локальных серверов SPT самоподписанный сертификат
        // EN: local SPT servers have a self-signed certificate
        var h = new HttpClientHandler { ServerCertificateCustomValidationCallback = (_, _, _, _) => true };
        return new HttpClient(h) { Timeout = TimeSpan.FromSeconds(15) };
    }

    readonly string _base;
    public SptApi(ServerEntry s) => _base = s.BaseUrl;

    // ---------- транспорт ----------
    // EN: ---------- transport ----------
    async Task<JsonNode?> SendAsync(HttpMethod m, string path, JsonNode? body, CancellationToken ct, TimeSpan? timeout = null)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout ?? TimeSpan.FromSeconds(15));
        using var req = new HttpRequestMessage(m, _base + path);
        // как в оригинальном лаунчере: тело запроса — JSON, сжатый zlib, без заголовка Content-Type
        // EN: as in the original launcher: the request body is JSON, zlib-compressed, with no Content-Type header
        if (body is not null) req.Content = new ByteArrayContent(Compress(Encoding.UTF8.GetBytes(body.ToJsonString())));
        Log.Info($"{m} {req.RequestUri}");
        using var resp = await Http.SendAsync(req, cts.Token).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        var bytes = await resp.Content.ReadAsByteArrayAsync(cts.Token).ConfigureAwait(false);
        var text = Decode(bytes);
        Log.Info($"<- {path}: {(text.Length > 300 ? text[..300] + "…" : text)}"); // ответ сервера виден в логе при включённом подробном режиме
        // EN: the server's response is visible in the log when verbose mode is enabled
        if (string.IsNullOrWhiteSpace(text)) return null;
        try { return JsonNode.Parse(text); }
        catch { return JsonValue.Create(text); } // например "pong!"
        // EN: e.g. "pong!"
    }

    static byte[] Compress(byte[] data)
    {
        using var ms = new MemoryStream();
        using (var z = new ZLibStream(ms, CompressionLevel.Optimal, leaveOpen: true)) z.Write(data, 0, data.Length);
        return ms.ToArray();
    }

    /// <summary>Сервер может отдать zlib-сжатый ответ: пробуем распаковать, иначе читаем как текст.</summary>
    /// <remarks>EN: The server may return a zlib-compressed response: we try to decompress it, otherwise read it as text.</remarks>
    static string Decode(byte[] b)
    {
        if (b.Length > 2 && b[0] == 0x78)
        {
            try
            {
                using var z = new ZLibStream(new MemoryStream(b), CompressionMode.Decompress);
                using var r = new StreamReader(z, Encoding.UTF8);
                return r.ReadToEnd();
            }
            catch { }
        }
        return Encoding.UTF8.GetString(b);
    }

    static JsonObject Body(params (string k, string v)[] kv)
    {
        var o = new JsonObject();
        foreach (var (k, v) in kv) o[k] = v;
        return o;
    }

    static bool Truthy(JsonNode? n)
    {
        n = J.Unwrap(n);
        if (n is null) return false;
        try { return n.GetValue<bool>(); } catch { }
        var s = n.ToString().Trim().ToLowerInvariant();
        return s is "true" or "ok" or "1";
    }

    // ---------- методы ----------
    // EN: ---------- methods ----------
    public async Task<bool> PingAsync(CancellationToken ct = default, int seconds = 4)
    {
        try
        {
            var r = await SendAsync(HttpMethod.Get, "/launcher/v2/ping", null, ct, TimeSpan.FromSeconds(seconds));
            return r is not null && J.Unwrap(r)?.ToString().Contains("pong", StringComparison.OrdinalIgnoreCase) == true;
        }
        catch (Exception ex) { LastPingError = ex.Message; return false; }
    }
    public string LastPingError { get; private set; } = "";

    public async Task<string> VersionAsync(CancellationToken ct = default)
    {
        var r = J.Unwrap(await SendAsync(HttpMethod.Get, "/launcher/v2/version", null, ct));
        if (r is JsonObject o) return J.Str(o, "version");
        return r?.ToString() ?? "";
    }

    public async Task<List<string>> EditionsAsync(CancellationToken ct = default)
    {
        var r = J.Unwrap(await SendAsync(HttpMethod.Get, "/launcher/v2/types", null, ct));
        var res = new List<string>();
        if (r is JsonArray a) foreach (var x in a) res.Add(x?.ToString() ?? "");
        else if (r is JsonObject o)
        {
            if (J.Get(o, "types") is JsonArray ta) foreach (var x in ta) res.Add(x?.ToString() ?? "");
            else if (J.Get(o, "types") is JsonObject to) res.AddRange(to.Select(kv => kv.Key));
            else res.AddRange(o.Select(kv => kv.Key));
        }
        res.RemoveAll(string.IsNullOrWhiteSpace);
        return res;
    }

    public async Task<List<MiniProfile>> ProfilesAsync(CancellationToken ct = default)
    {
        var r = J.Unwrap(await SendAsync(HttpMethod.Get, "/launcher/v2/profiles", null, ct));
        if (r is JsonObject o && J.Get(o, "profiles") is { } inner) r = inner;
        return r is JsonArray a ? a.Select(MiniProfile.From).ToList() : new List<MiniProfile>();
    }

    public async Task<MiniProfile?> ProfileAsync(string username, CancellationToken ct = default)
    {
        var r = J.Unwrap(await SendAsync(HttpMethod.Put, "/launcher/v2/profile", Body(("username", username)), ct));
        return r is JsonObject ? MiniProfile.From(r) : null;
    }

    public async Task<bool> LoginAsync(string username, CancellationToken ct = default)
        => Truthy(await SendAsync(HttpMethod.Put, "/launcher/v2/login", Body(("username", username)), ct));

    public async Task<bool> RegisterAsync(string username, string edition, CancellationToken ct = default)
        => Truthy(await SendAsync(HttpMethod.Put, "/launcher/v2/register", Body(("username", username), ("edition", edition)), ct));

    public async Task<bool> RemoveAsync(string username, CancellationToken ct = default)
        => Truthy(await SendAsync(HttpMethod.Put, "/launcher/v2/remove", Body(("username", username)), ct));

    public async Task<bool> WipeAsync(string username, string edition, CancellationToken ct = default)
        => Truthy(await SendAsync(HttpMethod.Put, "/launcher/v2/wipe", Body(("username", username), ("edition", edition)), ct));

    public async Task<List<ModPage>> ModPagesAsync(CancellationToken ct = default)
    {
        var r = J.Unwrap(await SendAsync(HttpMethod.Get, "/launcher/v2/mod-pages", null, ct));
        if (r is JsonObject o && J.Get(o, "modPages") is { } inner) r = inner;
        var res = new List<ModPage>();
        if (r is JsonArray a)
            foreach (var n in a.OfType<JsonObject>())
                res.Add(new ModPage { Name = J.Str(n, "name"), HomePage = J.Str(n, "homePage"), Description = J.Str(n, "description") });
        return res;
    }
}
