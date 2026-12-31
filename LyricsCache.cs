using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Freefify
{
    /// <summary>
    /// Disk cache for LRC lyrics, keyed by song file path hash.
    /// Stored in %AppData%\Freefify\lyrics\&lt;hash&gt;.lrc
    /// </summary>
    public static class LyricsCache
    {
        private static readonly string LyricsDir =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                         "Freefify", "lyrics");

        private static string HashPath(string filePath)
        {
            using var sha = SHA1.Create();
            var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(filePath));
            return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
        }

        public static string GetCachePath(string filePath)
        {
            Directory.CreateDirectory(LyricsDir);
            return Path.Combine(LyricsDir, HashPath(filePath) + ".lrc");
        }

        public static bool HasLyrics(string filePath) => File.Exists(GetCachePath(filePath));

        /// <summary>Raw LRC text, or null if none cached.</summary>
        public static string? ReadRaw(string filePath)
        {
            var path = GetCachePath(filePath);
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }

        public static void Save(string filePath, string lrcText)
        {
            var path = GetCachePath(filePath);
            File.WriteAllText(path, lrcText);
        }

        public static void Delete(string filePath)
        {
            var path = GetCachePath(filePath);
            if (File.Exists(path)) File.Delete(path);
        }
    }
}