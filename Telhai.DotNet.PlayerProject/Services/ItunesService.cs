using System;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace Telhai.DotNet.PlayerProject.Services
{
    public class ItunesService
    {
        private static readonly HttpClient _httpClient = CreateClient();

        private static HttpClient CreateClient()
        {
            var c = new HttpClient();
            c.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0");
            return c;
        }

        public async Task<ItunesSong?> SearchAsync(string term, CancellationToken token)
        {
            if (string.IsNullOrWhiteSpace(term))
                return null;

            // entity=song + limit=5 عشان نختار نتيجة فيها Album
            string url =
                "https://itunes.apple.com/search?media=music&entity=song&limit=5&term=" +
                Uri.EscapeDataString(term);

            try
            {
                using var response = await _httpClient.GetAsync(url, token);
                response.EnsureSuccessStatusCode();

                await using var stream = await response.Content.ReadAsStreamAsync(token);

                var data = await JsonSerializer.DeserializeAsync<ItunesResponse>(
                    stream,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true },
                    token);

                if (data?.Results == null || data.Results.Length == 0)
                    return null;

                var best = data.Results.FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.CollectionName))
                           ?? data.Results[0];

                return new ItunesSong
                {
                    TrackName = best.TrackName ?? "",
                    ArtistName = best.ArtistName ?? "",
                    AlbumName = best.CollectionName ?? "",
                    ArtworkUrl = best.ArtworkUrl100 ?? ""
                };
            }
            catch (OperationCanceledException) { throw; }
            catch { return null; }
        }
    }

    public class ItunesResponse
    {
        [JsonPropertyName("results")]
        public ItunesItem[]? Results { get; set; }
    }

    public class ItunesItem
    {
        [JsonPropertyName("trackName")]
        public string? TrackName { get; set; }

        [JsonPropertyName("artistName")]
        public string? ArtistName { get; set; }

        [JsonPropertyName("collectionName")]
        public string? CollectionName { get; set; }

        [JsonPropertyName("artworkUrl100")]
        public string? ArtworkUrl100 { get; set; }
    }

    public class ItunesSong
    {
        public string TrackName { get; set; } = "";
        public string ArtistName { get; set; } = "";
        public string AlbumName { get; set; } = "";
        public string ArtworkUrl { get; set; } = "";
    }
}