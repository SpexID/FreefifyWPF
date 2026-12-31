using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using Freefify.Properties;
using NotifyIcon = System.Windows.Forms.NotifyIcon;
using ContextMenuStrip = System.Windows.Forms.ContextMenuStrip;

namespace Freefify
{
    public partial class PlayerWindow : Window
    {
        private MainWindow? _overlay;
        private readonly LyricView _panel = new();
        private List<ParsedLyricLine> _lyrics = new();
        private NotifyIcon? _trayIcon;
        private bool _reallyClosing, _romanize, _seeking;
        private LyricMode _lyricMode = LyricMode.Off;
        private readonly ObservableCollection<Song> _allSongs = new();
        private readonly ObservableCollection<Song> _visibleSongs = new();
        private Song? _currentSong, _selectedSong;

        public PlayerWindow()
        {
            InitializeComponent();
            LyricPanelContainer.Child = _panel;
            SetupTrayIcon();
            ApplyLyricMode();
            UpdateModeButton(AudioService.Mode);

            LibraryList.ItemsSource = _visibleSongs;
            LibraryList.SelectionChanged += (_, _) => _selectedSong = LibraryList.SelectedItem as Song;

            AudioService.Initialize();
            AudioService.SongChanged += OnAudioSongChanged;
            AudioService.PlayStateChanged += playing =>
            {
                PlayPauseButton.Content = playing ? "\uE769" : "\uE768";
                PlayPauseButton.ToolTip = playing ? "Pause" : "Play";
            };
            AudioService.ProgressChanged += OnAudioProgressChanged;
            AudioService.QueueChanged += UpdateQueueBadge;
            AudioService.ModeChanged += UpdateModeButton;

            Loaded += OnLoaded;

            ProgressSlider.AddHandler(PreviewMouseLeftButtonDownEvent,
                new System.Windows.Input.MouseButtonEventHandler((_, _) => _seeking = true), true);
            ProgressSlider.AddHandler(PreviewMouseLeftButtonUpEvent,
                new System.Windows.Input.MouseButtonEventHandler((_, _) =>
                {
                    AudioService.Seek(TimeSpan.FromSeconds(ProgressSlider.Value));
                    _seeking = false;
                }), true);
        }

        public void AttachOverlay(MainWindow overlay)
        {
            _overlay = overlay;
            _overlay.SetLyrics(_lyrics);
            ApplyLyricMode();
        }

        // ── Button states ────────────────────────────────────────

        private static void SetActive(System.Windows.Controls.Button button, bool active)
        {
            if (active)
                button.Foreground = new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(0x1D, 0xB9, 0x54));
            else
                button.ClearValue(System.Windows.Controls.Control.ForegroundProperty);
        }

        private void UpdateModeButton(PlayMode mode)
        {
            ModeButton.Content = mode switch
            {
                PlayMode.Shuffle => "\uE8B1",
                PlayMode.Linear => "\uE8EE",
                _ => "\uE8ED"
            };
            ModeButton.ToolTip = mode switch
            {
                PlayMode.Shuffle => "Mode: Shuffle",
                PlayMode.Linear => "Mode: Linear (repeats the whole list)",
                _ => "Mode: Loop this song"
            };
            SetActive(ModeButton, true);
        }

        private void OnModeClicked(object sender, RoutedEventArgs e) => AudioService.CycleMode();

        private void OnStopClicked(object sender, RoutedEventArgs e)
        {
            if (AudioService.IsPlaying) AudioService.TogglePlayPause();
            AudioService.Seek(TimeSpan.Zero);
        }

        // ── Library ──────────────────────────────────────────────

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            var folder = Settings.Default.MusicFolder;
            if (!string.IsNullOrWhiteSpace(folder) && Directory.Exists(folder)) ScanFolder(folder);
            UpdateQueueBadge();
        }

        private void OnChooseFolderClicked(object sender, RoutedEventArgs e)
        {
            using var dlg = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "Choose your music folder",
                SelectedPath = Settings.Default.MusicFolder ?? ""
            };
            if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
            Settings.Default.MusicFolder = dlg.SelectedPath;
            Settings.Default.Save();
            ScanFolder(dlg.SelectedPath);
        }

        private void ScanFolder(string folder)
        {
            _allSongs.Clear();
            try
            {
                var types = new[] { ".mp3", ".flac", ".m4a", ".wav", ".ogg" };
                var files = Directory.EnumerateFiles(folder, "*.*", SearchOption.AllDirectories)
                    .Where(f => types.Contains(Path.GetExtension(f).ToLowerInvariant()))
                    .ToList();

                LibraryOrderStore.EnsureKeys(files);

                foreach (var file in files)
                {
                    var song = new Song
                    {
                        FilePath = file,
                        Title = Path.GetFileNameWithoutExtension(file),
                        SortKey = LibraryOrderStore.Get(file)
                    };

                    try
                    {
                        using var tag = TagLib.File.Create(file);
                        if (!string.IsNullOrWhiteSpace(tag.Tag.Title)) song.Title = tag.Tag.Title;
                        if (tag.Tag.Performers.Length > 0) song.Artist = tag.Tag.FirstPerformer;
                        if (!string.IsNullOrWhiteSpace(tag.Tag.Album)) song.Album = tag.Tag.Album;
                        song.DurationSeconds = tag.Properties.Duration.TotalSeconds;
                    }
                    catch { /* fallback to filename */ }

                    _allSongs.Add(song);
                }
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Error scanning folder: {ex.Message}", "Freefify");
            }

            ApplySearch();
            AudioService.WarmUp(_visibleSongs.FirstOrDefault()?.FilePath);
        }

        private void OnSearchTextChanged(object sender, TextChangedEventArgs e) => ApplySearch();

        private void ApplySearch()
        {
            var query = SearchBox.Text?.Trim() ?? "";
            _visibleSongs.Clear();

            foreach (var s in _allSongs.OrderByDescending(s => s.SortKey))
            {
                if (s.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    s.Artist.Contains(query, StringComparison.OrdinalIgnoreCase))
                    _visibleSongs.Add(s);
            }

            AudioService.SetPlaylist(_visibleSongs);
        }

        private void OnLibraryDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (_selectedSong != null) AudioService.PlayFromPlaylist(_selectedSong, _visibleSongs);
        }

        private void OnMoveToTopClicked(object sender, RoutedEventArgs e)
        {
            if (sender is not FrameworkElement fe || fe.Tag is not Song song) return;
            song.SortKey = DateTime.UtcNow;
            LibraryOrderStore.Promote(song.FilePath);
            ApplySearch();
        }

        private void OnAddToQueueClicked(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.Tag is Song song) AudioService.AddToQueue(song);
        }

        private void OnManageLyricsClicked(object sender, RoutedEventArgs e)
        {
            if (sender is not FrameworkElement fe || fe.Tag is not Song song) return;
            var win = new LyricManagerWindow(song) { Owner = this };
            win.LyricsChanged += (_, changed) =>
            {
                if (_currentSong?.FilePath == changed.FilePath)
                    _ = PushLyricsToWindowsAsync(_currentSong!);
            };
            win.ShowDialog();
        }

        private void UpdateQueueBadge()
        {
            var count = AudioService.GetQueue().Count;
            QueueBadge.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
            QueueBadgeText.Text = count.ToString();
        }

        // ── Lyrics ───────────────────────────────────────────────

        private void OnCycleLyricModeClicked(object sender, RoutedEventArgs e) =>
            SetLyricMode(_lyricMode switch
            {
                LyricMode.Off => LyricMode.Overlay,
                LyricMode.Overlay => LyricMode.Panel,
                _ => LyricMode.Off
            });

        public void SetLyricMode(LyricMode mode)
        {
            _lyricMode = mode;
            ApplyLyricMode();
        }

        private void ApplyLyricMode()
        {
            if (_lyricMode == LyricMode.Overlay)
            {
                if (_overlay == null)
                {
                    _overlay = new MainWindow();
                    _overlay.SetLyrics(_lyrics);
                }
                _overlay.Show();
            }
            else _overlay?.Hide();

            LyricPanelContainer.Visibility =
                _lyricMode == LyricMode.Panel ? Visibility.Visible : Visibility.Collapsed;

            // Microphone = off, screen = overlay, side list = panel
            LyricModeButton.Content = _lyricMode switch
            {
                LyricMode.Overlay => "\uE7F4",
                LyricMode.Panel => "\uE90D",
                _ => "\uE720"
            };
            LyricModeButton.ToolTip = $"Lyrics: {_lyricMode}";
            SetActive(LyricModeButton, _lyricMode != LyricMode.Off);
        }

        private void ShowLyrics(List<ParsedLyricLine> lines)
        {
            _lyrics = lines;
            _panel.SetLines(lines);
            _overlay?.SetLyrics(lines);
        }

        private void ShowStatus(string message) =>
            ShowLyrics(new List<ParsedLyricLine> { new ParsedLyricLine(default, message) });

        private async void OnAudioSongChanged(Song? song)
        {
            _currentSong = song;
            TrackTitle.Text = song?.Title ?? "No track playing";
            TrackArtist.Text = song?.Artist ?? "";
            if (song == null) { ShowStatus("No lyrics available for the moment"); return; }

            if (!LyricsCache.HasLyrics(song.FilePath))
            {
                var download = LyricsAutoDownload.TryOnceAsync(song);
                ShowStatus("Searching and downloading lyrics...");
                await download;
            }
            await PushLyricsToWindowsAsync(song);
        }

        private async Task PushLyricsToWindowsAsync(Song song)
        {
            var raw = LyricsCache.ReadRaw(song.FilePath);
            var lines = string.IsNullOrWhiteSpace(raw)
                ? new List<ParsedLyricLine>()
                : LrcLib.ParseLrc(raw);

            if (_romanize)
            {
                bool isJp = TextTransliterator.IsJapaneseSong(lines.Select(l => l.Text));
                lines = await Task.Run(() => lines.Select(l => new ParsedLyricLine(
                    l.Time, TextTransliterator.Transliterate(l.Text, isJp) ?? l.Text)).ToList());
            }

            if (_currentSong?.FilePath != song.FilePath) return;

            if (lines.Count > 0) ShowLyrics(lines);
            else ShowStatus(LyricsAutoDownload.IsSearching(song.FilePath)
                ? "Searching and downloading lyrics..."
                : "No lyrics available for the moment");
        }

        private async void OnRomanizeClicked(object sender, RoutedEventArgs e)
        {
            _romanize = !_romanize;
            RomanizeButton.ToolTip = $"Romanize lyrics: {(_romanize ? "On" : "Off")}";
            SetActive(RomanizeButton, _romanize);
            if (_currentSong != null) await PushLyricsToWindowsAsync(_currentSong);
        }

        // ── Playback ─────────────────────────────────────────────

        private void OnAudioProgressChanged(TimeSpan pos, TimeSpan dur)
        {
            _panel.SetPosition(pos);
            _overlay?.OnPosition(pos);

            DurationText.Text = FormatTime(dur);
            if (_seeking) return;
            ProgressSlider.Maximum = dur.TotalSeconds;
            ProgressSlider.Value = pos.TotalSeconds;
            ElapsedText.Text = FormatTime(pos);
        }

        private void OnSeekValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_seeking) ElapsedText.Text = FormatTime(TimeSpan.FromSeconds(e.NewValue));
        }

        private static string FormatTime(TimeSpan t) => $"{(int)t.TotalMinutes}:{t.Seconds:00}";

        private void OnPlayPauseClicked(object sender, RoutedEventArgs e)
        {
            if (AudioService.CurrentSong == null && _selectedSong != null)
                AudioService.PlayFromPlaylist(_selectedSong, _visibleSongs);
            else
                AudioService.TogglePlayPause();
        }

        private void OnNextClicked(object sender, RoutedEventArgs e) => AudioService.Next();
        private void OnPreviousClicked(object sender, RoutedEventArgs e) => AudioService.Previous();

        // ── Window / tray ────────────────────────────────────────

        protected override void OnClosing(CancelEventArgs e)
        {
            if (!_reallyClosing)
            {
                e.Cancel = true;
                Hide();
            }
            base.OnClosing(e);
        }

        public void ForceClose()
        {
            _reallyClosing = true;
            Close();
        }

        private void SetupTrayIcon()
        {
            _trayIcon = new NotifyIcon
            {
                Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!),                Visible = true,
                Text = "Freefify"
            };

            void ShowPlayer()
            {
                Show();
                WindowState = WindowState.Normal;
                Activate();
            }

            var menu = new ContextMenuStrip();
            menu.Items.Add("Show Player", null, (_, _) => ShowPlayer());
            menu.Items.Add("Lyrics: Off", null, (_, _) => SetLyricMode(LyricMode.Off));
            menu.Items.Add("Lyrics: Overlay", null, (_, _) => SetLyricMode(LyricMode.Overlay));
            menu.Items.Add("Lyrics: Panel", null, (_, _) => SetLyricMode(LyricMode.Panel));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Quit", null, (_, _) =>
            {
                _trayIcon!.Visible = false;
                _trayIcon.Dispose();
                System.Windows.Application.Current.Shutdown();
            });
            _trayIcon.ContextMenuStrip = menu;
            _trayIcon.DoubleClick += (_, _) => ShowPlayer();
        }
    }
}