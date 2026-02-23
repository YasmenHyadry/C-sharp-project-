using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Telhai.DotNet.PlayerProject
{
    public class ItunesService
    {
        private static readonly HttpClient _client = new HttpClient();

        public async Task<SongApiResult> SearchAsync(string query, CancellationToken ct)
        {
            var url = $"https://itunes.apple.com/search?term={Uri.EscapeDataString(query)}&entity=song&limit=1";

            using var response = await _client.GetAsync(url, ct);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync(ct);

            var result = JsonSerializer.Deserialize<ItunesResponse>(
                json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            if (result != null && result.ResultCount > 0 && result.Results != null && result.Results.Length > 0)
            {
                var track = result.Results[0];

                return new SongApiResult
                {
                    Title = track.TrackName,
                    Artist = track.ArtistName,
                    Album = track.CollectionName,
                    ArtworkUrl = track.ArtworkUrl100
                };
            }

            return null;
        }
    }

    public class SongApiResult
    {
        public string Title { get; set; }
        public string Artist { get; set; }
        public string Album { get; set; }
        public string ArtworkUrl { get; set; }
    }

    public class ItunesResponse
    {
        public int ResultCount { get; set; }
        public ItunesTrack[] Results { get; set; }
    }

    public class ItunesTrack
    {
        public string TrackName { get; set; }
        public string ArtistName { get; set; }
        public string CollectionName { get; set; }
        public string ArtworkUrl100 { get; set; }
    }
}