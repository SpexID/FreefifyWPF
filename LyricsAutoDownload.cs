using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Freefify
{
    public static class LyricsAutoDownload
    {
        // Only tracks searches that are running right now, so a failed song is retried next play
        private static readonly Dictionary<string, Task<bool>> _running = new();

        public static bool IsSearching(string filePath) => _running.ContainsKey(filePath);

        /// Call from the UI thread.
        public static async Task<bool> TryOnceAsync(Song song)
        {
            var path = song.FilePath;
            if (LyricsCache.HasLyrics(path)) return true;
            if (_running.TryGetValue(path, out var existing)) return await existing;

            var task = Task.Run(() => DownloadAsync(song));
            _running[path] = task;
            try { return await task; }
            finally { _running.Remove(path); }
        }

        private static async Task<bool> DownloadAsync(Song song)
        {
            try
            {
                var title = LrcLib.CleanTitle(song.Title);
                var artist = LrcLib.CleanArtist(song.Artist);
                if (string.IsNullOrWhiteSpace(title)) return false;

                LrcLibResponse? best = null;
                if (!string.IsNullOrWhiteSpace(artist))
                {
                    try { best = await LrcLib.GetExactAsync(artist, title); }
                    catch { /* fall through to the search */ }
                }

                if (string.IsNullOrWhiteSpace(best?.SyncedLyrics))
                {
                    var query = string.IsNullOrWhiteSpace(artist) ? title : $"{artist} {title}";
                    var candidates = await LrcLib.SearchAsync(query);
                    best = LrcLib.PickBest(candidates, title, artist) ?? best;
                }

                var text = !string.IsNullOrWhiteSpace(best?.SyncedLyrics)
                    ? best!.SyncedLyrics!
                    : best?.PlainLyrics;
                if (string.IsNullOrWhiteSpace(text)) return false;

                LyricsCache.Save(song.FilePath, text);
                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Lyric download failed: {ex.Message}");
                return false;
            }
        }
    }
}