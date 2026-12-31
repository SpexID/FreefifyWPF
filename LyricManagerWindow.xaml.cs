using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace Freefify
{
    public partial class LyricManagerWindow : Window
    {
        private readonly Song _song;
        private List<LrcLibResponse> _results = new();

        public LyricManagerWindow(Song song)
        {
            InitializeComponent();
            _song = song;

            TargetSongText.Text = string.IsNullOrWhiteSpace(song.Artist)
                ? song.Title
                : $"{song.Artist} — {song.Title}";

            // Pre-fill search box with artist + title and auto-search
            var query = string.IsNullOrWhiteSpace(song.Artist)
                ? LrcLib.CleanTitle(song.Title)
                : $"{LrcLib.CleanArtist(song.Artist)} {LrcLib.CleanTitle(song.Title)}";
            SearchBox.Text = query;

            Loaded += async (_, _) => await DoSearchAsync();

            // Pre-fill manual box if lyrics already cached, show Delete button
            var existing = LyricsCache.ReadRaw(song.FilePath);
            if (existing != null)
            {
                ManualBox.Text = existing;
                DeleteButton.Visibility = Visibility.Visible;
                StatusText.Text = "Lyrics currently cached — edit and save, or delete.";
            }
        }

        // ── Search ───────────────────────────────────────────────

        private async void OnSearchClicked(object sender, RoutedEventArgs e)
        {
            await DoSearchAsync();
        }

        private async void OnSearchKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == Key.Enter) await DoSearchAsync();
        }

        private async Task DoSearchAsync()
        {
            var q = SearchBox.Text?.Trim() ?? "";
            if (q.Length == 0) return;

            StatusText.Text = "Searching…";
            ResultsList.ItemsSource = null;
            _results = await LrcLib.SearchAsync(q);

            var view = _results.Select(r => new ResultView(r)).ToList();
            ResultsList.ItemsSource = view;

            StatusText.Text = _results.Count == 0
                ? "No results. Try a different query."
                : $"{_results.Count} results — double-click to save.";

            ResultsList.MouseDoubleClick -= OnResultDoubleClicked;
            ResultsList.MouseDoubleClick += OnResultDoubleClicked;
        }

        private async void OnResultDoubleClicked(object sender, MouseButtonEventArgs e)
        {
            if (ResultsList.SelectedItem is not ResultView rv) return;

            var r = rv.Response;
            var text = !string.IsNullOrWhiteSpace(r.SyncedLyrics)
                ? r.SyncedLyrics!
                : r.PlainLyrics;

            if (string.IsNullOrWhiteSpace(text))
            {
                StatusText.Text = "That result has no lyrics.";
                return;
            }

            LyricsCache.Save(_song.FilePath, text);
            ManualBox.Text = text;
            DeleteButton.Visibility = Visibility.Visible;
            StatusText.Text = $"Saved lyrics from {r.ArtistName} — {r.TrackName}.";

            LyricsChanged?.Invoke(this, _song);
            await Task.CompletedTask;
        }

        // ── Manual save ──────────────────────────────────────────

        private void OnPasteClipboardClicked(object sender, RoutedEventArgs e)
        {
            if (System.Windows.Clipboard.ContainsText())
                ManualBox.Text = System.Windows.Clipboard.GetText();
            else
                StatusText.Text = "Clipboard has no text.";
        }

        private void OnSaveManualClicked(object sender, RoutedEventArgs e)
        {
            var text = ManualBox.Text;
            if (string.IsNullOrWhiteSpace(text))
            {
                StatusText.Text = "Nothing to save — paste or type some lyrics first.";
                return;
            }

            LyricsCache.Save(_song.FilePath, text);
            DeleteButton.Visibility = Visibility.Visible;
            StatusText.Text = "Saved manually.";
            LyricsChanged?.Invoke(this, _song);
        }

        private void OnDeleteClicked(object sender, RoutedEventArgs e)
        {
            LyricsCache.Delete(_song.FilePath);
            ManualBox.Text = "";
            DeleteButton.Visibility = Visibility.Collapsed;
            StatusText.Text = "Lyrics deleted.";
            LyricsChanged?.Invoke(this, _song);
        }

        private void OnCloseClicked(object sender, RoutedEventArgs e) => Close();

        // ── Event for the player/overlay to know lyrics changed ──

        public event EventHandler<Song>? LyricsChanged;

        private class ResultView
        {
            public LrcLibResponse Response { get; }
            public ResultView(LrcLibResponse r) => Response = r;
            public string TrackName => Response.TrackName ?? "(no title)";
            public string ArtistName => Response.ArtistName ?? "(unknown)";
            public string AlbumName => Response.AlbumName ?? "";
            public string KindLabel =>
                !string.IsNullOrWhiteSpace(Response.SyncedLyrics) ? "♪ synced" :
                !string.IsNullOrWhiteSpace(Response.PlainLyrics) ? "¶ plain" : "— none";
        }
    }
}