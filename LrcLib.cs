using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Freefify
{
    public class LrcLibResponse
    {
        [JsonPropertyName("id")] public int? Id { get; set; }
        [JsonPropertyName("trackName")] public string? TrackName { get; set; }
        [JsonPropertyName("artistName")] public string? ArtistName { get; set; }
        [JsonPropertyName("albumName")] public string? AlbumName { get; set; }
        [JsonPropertyName("duration")] public double? Duration { get; set; }
        [JsonPropertyName("syncedLyrics")] public string? SyncedLyrics { get; set; }
        [JsonPropertyName("plainLyrics")] public string? PlainLyrics { get; set; }
    }

    public static class LrcLib
    {
        private static readonly HttpClient Http = CreateClient();

        private static HttpClient CreateClient()
        {
            var c = new HttpClient { BaseAddress = new Uri("https://lrclib.net/") };
            c.DefaultRequestHeaders.Add("User-Agent", "Freefify/1.0 (Windows WPF)");
            c.Timeout = TimeSpan.FromSeconds(15);
            return c;
        }

        // ── API calls ────────────────────────────────────────────

        public static async Task<LrcLibResponse?> GetExactAsync(string artist, string track)
        {
            try
            {
                var url = $"api/get?artist_name={Uri.EscapeDataString(artist)}&track_name={Uri.EscapeDataString(track)}";
                var resp = await Http.GetAsync(url);
                if (!resp.IsSuccessStatusCode) return null;
                return await resp.Content.ReadFromJsonAsync<LrcLibResponse>();
            }
            catch { return null; }
        }

        public static async Task<List<LrcLibResponse>> SearchAsync(string query)
        {
            try
            {
                var resp = await Http.GetAsync($"api/search?q={Uri.EscapeDataString(query)}");
                if (!resp.IsSuccessStatusCode) return new();
                return await resp.Content.ReadFromJsonAsync<List<LrcLibResponse>>() ?? new();
            }
            catch { return new(); }
        }

        // ── Cleanup + scoring (same as Android) ──────────────────

        private static readonly Regex BracketRegex = new(@"\s*[\(\[\{][^\)\]\}]*[\)\]\}]", RegexOptions.Compiled);
        private static readonly Regex FeatRegex = new(@"(?i)\s*[\(\[]?\s*(feat\.?|ft\.?|featuring)\s.*$", RegexOptions.Compiled);
        private static readonly Regex JunkRegex = new(@"(?i)\b(official\s*(music\s*)?(video|audio)|lyric\s*video|lyrics?|video\s*clip|hd|hq|mv)\b", RegexOptions.Compiled);
        private static readonly Regex TrackNumRegex = new(@"^\s*\d{1,3}\s*[.\-_)]\s*", RegexOptions.Compiled);
        private static readonly Regex SpaceRegex = new(@"\s+", RegexOptions.Compiled);
        private static readonly Regex NonWordRegex = new(@"[^\p{L}\p{N}]+", RegexOptions.Compiled);

        public static string CleanTitle(string raw)
        {
            var s = raw.Replace('_', ' ');
            s = TrackNumRegex.Replace(s, "");
            s = BracketRegex.Replace(s, "");
            s = FeatRegex.Replace(s, "");
            s = JunkRegex.Replace(s, "");
            return SpaceRegex.Replace(s, " ").Trim(' ', '-');
        }

        public static string CleanArtist(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw) || raw.Equals("Unknown Artist", StringComparison.OrdinalIgnoreCase)) return "";
            var s = raw.Replace('_', ' ');
            s = BracketRegex.Replace(s, "");
            s = FeatRegex.Replace(s, "");
            var idx = s.IndexOf(',');
            if (idx >= 0) s = s[..idx];
            idx = s.IndexOf(" & ", StringComparison.Ordinal);
            if (idx >= 0) s = s[..idx];
            return SpaceRegex.Replace(s, " ").Trim(' ', '-');
        }

        private static string Norm(string s) => SpaceRegex.Replace(NonWordRegex.Replace(s.ToLowerInvariant(), " "), " ").Trim();

        public static LrcLibResponse? PickBest(List<LrcLibResponse> list, string title, string artist)
        {
            var t = Norm(title);
            var a = Norm(artist);
            return list
                .Select(r => (r, score: Score(r, t, a)))
                .Where(x => x.score > 0)
                .OrderByDescending(x => x.score)
                .Select(x => x.r)
                .FirstOrDefault();
        }

        private static int Score(LrcLibResponse r, string t, string a)
        {
            var rt = Norm(r.TrackName ?? "");
            var ra = Norm(r.ArtistName ?? "");
            if (rt.Length == 0) return 0;

            var hasSynced = !string.IsNullOrWhiteSpace(r.SyncedLyrics);
            var hasPlain = !string.IsNullOrWhiteSpace(r.PlainLyrics);
            if (!hasSynced && !hasPlain) return 0;

            int sc;
            if (rt == t) sc = 4;
            else if (a.Length > 0 && rt.Length >= 3 && (rt.Contains(t) || t.Contains(rt))) sc = 2;
            else if (a.Length == 0 && rt.Length >= 4 && ra.Length > 0 && t.Contains(rt) && t.Contains(ra)) sc = 3;
            else return 0;

            if (a.Length > 0)
            {
                if (ra == a) sc += 3;
                else if (ra.Length > 0 && (ra.Contains(a) || a.Contains(ra))) sc += 2;
                else return 0;
            }
            if (hasSynced) sc += 3;
            return sc;
        }

        // ── LRC parsing (kept here so the manager can preview) ───

        private static readonly Regex TimeRegex = new(@"\[(\d+):(\d+)(?:[.:](\d+))?\]", RegexOptions.Compiled);

        /// <summary>
        /// Parse LRC text into lines. If no timestamps exist, returns the plain lines
        /// with 0 timestamp (so plain lyrics still render).
        /// </summary>
        public static List<ParsedLyricLine> ParseLrc(string text)
        {
            var result = new List<ParsedLyricLine>();
            var rawLines = text.Replace("\r\n", "\n").Split('\n');
            bool anyTimestamp = false;

            foreach (var line in rawLines)
            {
                var matches = TimeRegex.Matches(line);
                if (matches.Count == 0)
                {
                    var txt = line.Trim();
                    if (txt.Length > 0)
                        result.Add(new ParsedLyricLine(TimeSpan.Zero, txt));
                    continue;
                }

                anyTimestamp = true;
                var textPart = TimeRegex.Replace(line, "").Trim();
                if (textPart.Length == 0) continue;

                foreach (Match m in matches)
                {
                    int min = int.Parse(m.Groups[1].Value);
                    int sec = int.Parse(m.Groups[2].Value);
                    int frac = 0;
                    if (m.Groups[3].Success)
                    {
                        var f = m.Groups[3].Value;
                        if (f.Length == 1) frac = int.Parse(f) * 100;
                        else if (f.Length == 2) frac = int.Parse(f) * 10;
                        else frac = int.Parse(f[..3]);
                    }
                    var ts = new TimeSpan(0, 0, min, sec, frac);
                    result.Add(new ParsedLyricLine(ts, textPart));
                }
            }

            if (anyTimestamp)
                result = result.OrderBy(l => l.Time).ToList();

            return result;
        }
    }

    public record ParsedLyricLine(TimeSpan Time, string Text);
}