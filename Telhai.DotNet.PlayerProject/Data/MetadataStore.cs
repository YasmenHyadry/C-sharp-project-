using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Telhai.DotNet.PlayerProject.Data
{
    public class MetadataStore
    {
        private readonly string _folderPath;

        public MetadataStore()
        {
            _folderPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "TelhaiMusicPlayer");

            Directory.CreateDirectory(_folderPath);
        }

        private string GetFilePath(string songPath)
        {
            var safeName = Path.GetFileNameWithoutExtension(songPath);
            return Path.Combine(_folderPath, safeName + ".json");
        }

        public SongMetadata Load(string songPath)
        {
            var path = GetFilePath(songPath);

            if (!File.Exists(path))
                return null;

            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<SongMetadata>(json);
        }

        public void Save(SongMetadata metadata)
        {
            var path = GetFilePath(metadata.FilePath);

            var json = JsonSerializer.Serialize(metadata,
                new JsonSerializerOptions
                {
                    WriteIndented = true
                });

            File.WriteAllText(path, json);
        }

        public bool Exists(string songPath)
        {
            return File.Exists(GetFilePath(songPath));
        }
    }
}