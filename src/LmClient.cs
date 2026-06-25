using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace RewriteTool;

/// <summary>Talks to LM Studio's OpenAI-compatible local server. No browser, so no CORS.</summary>
static class LmClient
{
    static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };

    public static string BaseUrl(string server)
    {
        var u = (server ?? "").Trim();
        u = Regex.Replace(u, @"\s", "");
        u = Regex.Replace(u, @"/+$", "");
        u = Regex.Replace(u, @"/v1$", "");
        if (!Regex.IsMatch(u, @"^https?://", RegexOptions.IgnoreCase)) u = "http://" + u;
        return u;
    }

    public static async Task<List<string>> GetModels(string server)
    {
        var url = BaseUrl(server) + "/v1/models";
        using var resp = await Http.GetAsync(url);
        resp.EnsureSuccessStatusCode();
        var json = await resp.Content.ReadAsStringAsync();
        var list = new List<string>();
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array)
            foreach (var el in data.EnumerateArray())
                if (el.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String)
                    list.Add(id.GetString() ?? "");
        return list;
    }

    /// <summary>Streams a chat completion, invoking onToken for each chunk of text.</summary>
    public static async Task ChatStream(Config cfg, string sys, string user, Action<string> onToken, CancellationToken ct)
    {
        var url = BaseUrl(cfg.ServerUrl) + "/v1/chat/completions";
        var model = !string.IsNullOrWhiteSpace(cfg.Model) ? cfg.Model : "local-model";
        double temp = cfg.Temperature;
        if (temp < 0) temp = 0;
        if (temp > 2) temp = 2;

        var payload = new
        {
            model,
            temperature = temp,
            max_tokens = -1,
            stream = true,
            messages = new object[]
            {
                new { role = "system", content = sys },
                new { role = "user", content = user }
            }
        };
        var body = JsonSerializer.Serialize(payload);

        using var req = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
        using var resp = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!resp.IsSuccessStatusCode)
        {
            string err = "";
            try { err = await resp.Content.ReadAsStringAsync(); } catch { }
            throw new Exception($"HTTP {(int)resp.StatusCode}: {Trunc(err, 160)}");
        }

        using var stream = await resp.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        while (true)
        {
            var line = await reader.ReadLineAsync();
            if (line == null) break;
            ct.ThrowIfCancellationRequested();
            line = line.Trim();
            if (line.Length == 0 || !line.StartsWith("data:")) continue;
            var data = line.Substring(5).Trim();
            if (data == "[DONE]") break;
            if (data.Length == 0) continue;

            string piece = null;
            try
            {
                using var doc = JsonDocument.Parse(data);
                var choices = doc.RootElement.GetProperty("choices");
                if (choices.ValueKind == JsonValueKind.Array && choices.GetArrayLength() > 0)
                {
                    var ch0 = choices[0];
                    if (ch0.TryGetProperty("delta", out var delta) &&
                        delta.TryGetProperty("content", out var c) && c.ValueKind == JsonValueKind.String)
                        piece = c.GetString();
                    else if (ch0.TryGetProperty("message", out var msg) &&
                             msg.TryGetProperty("content", out var mc) && mc.ValueKind == JsonValueKind.String)
                        piece = mc.GetString();
                }
            }
            catch (JsonException) { /* ignore a partial/odd line */ }

            if (!string.IsNullOrEmpty(piece)) onToken(piece);
        }
    }

    static string Trunc(string s, int n) => string.IsNullOrEmpty(s) ? "" : (s.Length <= n ? s : s.Substring(0, n));
}
