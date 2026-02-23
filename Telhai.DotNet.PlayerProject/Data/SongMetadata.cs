using System.Collections.Generic;

namespace Telhai.DotNet.PlayerProject.Data
{
    public class SongMetadata
    {
        public string FilePath { get; set; }

        public string Title { get; set; }

        public string Artist { get; set; }

        public string Album { get; set; }

        public string ApiArtworkUrl { get; set; }

        public List<string> LocalImages { get; set; } = new List<string>();
    }
}