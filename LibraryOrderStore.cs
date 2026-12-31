using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Freefify
{
    /// <summary>
    /// Persists per-file sort timestamps so the "recently added" order survives restarts.
    /// Stored in %AppData%\Freefify\library-order.json.
    /// </summary>
    public static class LibraryOrderStore
    {
        private static readonly string Folder =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Freefify");

        private static readonly string FilePath =
            Path.Combine(Folder, "library-order.json");

        private static Dictionary<string, DateTime> _cache = Load();

        private static Dictionary<string, DateTime> Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return new Dictionary<string, DateTime>();
                var json = File.ReadAllText(FilePath);
                var dict = JsonSerializer.Deserialize<Dictionary<string, DateTime>>(json);
                return dict ?? new Dictionary<string, DateTime>();
            }
            catch
            {
                return new Dictionary<string, DateTime>();
            }
        }

        private static void Save()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                var json = JsonSerializer.Serialize(_cache, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(FilePath, json);
            }
            catch
            {
                // swallow — order persistence is best-effort
            }
        }

        /// <summary>Returns the stored sort key for a file, or DateTime.MinValue if unseen.</summary>
        public static DateTime Get(string filePath)
        {
            return _cache.TryGetValue(filePath, out var dt) ? dt : DateTime.MinValue;
        }

        /// <summary>Records that a file was just promoted (or newly seen). Saves immediately.</summary>
        public static void Promote(string filePath)
        {
            _cache[filePath] = DateTime.UtcNow;
            Save();
        }

        /// <summary>
        /// Makes sure every scanned file has a sort key. Files that have never been seen
        /// get a fresh timestamp (so they land at the top on first scan). Existing keys
        /// are left alone. Saves if anything changed.
        /// </summary>
        public static void EnsureKeys(IEnumerable<string> filePaths)
        {
            bool changed = false;
            foreach (var p in filePaths)
            {
                if (!_cache.ContainsKey(p))
                {
                    _cache[p] = DateTime.UtcNow;
                    changed = true;
                }
            }
            if (changed) Save();
        }
    }
}