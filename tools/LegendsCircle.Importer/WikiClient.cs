using System.Net;
using System.Text.Json.Nodes;

namespace LegendsCircle.Importer;

/// <summary>Sequential, polite access to the Wikimedia APIs: one request at a time, backing off when asked to.</summary>
public sealed class WikiClient : IDisposable
{
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(60) };

    public WikiClient(string userAgent) => _http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", userAgent);

    public async Task<JsonNode> GetJsonAsync(string api, params (string Key, string Value)[] query)
    {
        var url = api + "?format=json&formatversion=2&" +
            string.Join('&', query.Select(q => $"{q.Key}={Uri.EscapeDataString(q.Value)}"));
        var json = JsonNode.Parse(await GetBytesAsync(url))!;
        return json["error"] is { } error ? throw new InvalidOperationException($"{api}: {error["info"]}") : json;
    }

    public async Task<byte[]> GetBytesAsync(string url)
    {
        for (var attempt = 1; ; attempt++)
        {
            using var response = await _http.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadAsByteArrayAsync();
            }

            var retry = response.StatusCode == HttpStatusCode.TooManyRequests || (int)response.StatusCode >= 500;
            if (!retry || attempt == 5)
            {
                throw new HttpRequestException($"{(int)response.StatusCode} from {url}");
            }

            await Task.Delay(response.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(5 * attempt));
        }
    }

    public void Dispose() => _http.Dispose();
}
