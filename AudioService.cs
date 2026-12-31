using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using NAudio.Wave;

namespace Freefify
{
    public enum PlayMode { Shuffle, Linear, Loop }

    public static class AudioService
    {
        private static WaveOutEvent? _output;
        private static AudioFileReader? _reader;
        private static DispatcherTimer? _timer;
        private static TimeSpan _startOffset;
        private static int _failures;
        private static readonly Random _rng = new();

        public static Song? CurrentSong { get; private set; }
        public static PlayMode Mode { get; private set; } = PlayMode.Shuffle;
        public static bool IsPlaying => _output?.PlaybackState == PlaybackState.Playing;

        public static TimeSpan Position
        {
            get
            {
                if (_output == null || _reader == null) return TimeSpan.Zero;
                var played = TimeSpan.FromSeconds(
                    (double)_output.GetPosition() / _output.OutputWaveFormat.AverageBytesPerSecond);
                var position = _startOffset + played;
                return position > _reader.TotalTime ? _reader.TotalTime : position;
            }
        }

        private static List<Song> _playlist = new();
        private static int _index = -1;
        private static readonly ObservableCollection<Song> Queue = new();

        private static List<int> _shuffle = new();
        private static int _shufflePos = -1;

        public static event Action<Song?>? SongChanged;
        public static event Action<bool>? PlayStateChanged;
        public static event Action<TimeSpan, TimeSpan>? ProgressChanged;
        public static event Action<PlayMode>? ModeChanged;
        public static event Action? QueueChanged;

        public static void Initialize()
        {
            _timer = new DispatcherTimer(DispatcherPriority.Render)
            {
                Interval = TimeSpan.FromMilliseconds(33)
            };
            _timer.Tick += (_, _) => ReportProgress();
            _timer.Start();
        }

        private static void ReportProgress()
        {
            if (_reader != null && _output != null)
                ProgressChanged?.Invoke(Position, _reader.TotalTime);
        }

        public static void WarmUp(string? sampleFile)
        {
            Task.Run(() =>
            {
                try
                {
                    if (sampleFile != null)
                    {
                        using var reader = new AudioFileReader(sampleFile);
                        reader.Read(new float[4096], 0, 4096);
                    }

                    using var output = new WaveOutEvent();
                    output.Init(new SilenceProvider(new WaveFormat(44100, 16, 2)));
                    output.Play();
                    Thread.Sleep(300);
                    output.Stop();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Warm-up failed: {ex.Message}");
                }
            });
        }

        public static void SetPlaylist(IEnumerable<Song> songs)
        {
            _playlist = songs.ToList();
            // Keep our place when the list is searched or reordered
            _index = _playlist.FindIndex(s => s.FilePath == CurrentSong?.FilePath);
            RebuildShuffle();
        }

        public static void PlayFromPlaylist(Song song, IEnumerable<Song> playlist)
        {
            _playlist = playlist.ToList();
            _index = _playlist.FindIndex(s => s.FilePath == song.FilePath);
            if (_index < 0) _index = 0;
            RebuildShuffle();
            CurrentSong = song;
            LoadCurrent();
        }

        public static void TogglePlayPause()
        {
            if (_output == null) return;
            if (_output.PlaybackState == PlaybackState.Playing)
            {
                _output.Pause();
                PlayStateChanged?.Invoke(false);
            }
            else
            {
                _output.Play();
                PlayStateChanged?.Invoke(true);
            }
        }

        public static void Seek(TimeSpan pos)
        {
            if (_reader == null || _output == null) return;
            StartOutput(pos, IsPlaying);
            ReportProgress();
        }

        public static void Previous()
        {
            if (Position.TotalSeconds > 5)
            {
                Seek(TimeSpan.Zero);
                return;
            }
            PlayPreviousFromPlaylist();
        }

        public static void Next()
        {
            if (Queue.Count > 0)
            {
                var q = Queue[0];
                Queue.RemoveAt(0);
                QueueChanged?.Invoke();
                CurrentSong = q;
                LoadCurrent();
                return;
            }
            PlayNextFromPlaylist();
        }

        public static void CycleMode()
        {
            Mode = Mode switch
            {
                PlayMode.Shuffle => PlayMode.Linear,
                PlayMode.Linear  => PlayMode.Loop,
                _                => PlayMode.Shuffle
            };
            if (Mode == PlayMode.Shuffle) RebuildShuffle();
            ModeChanged?.Invoke(Mode);
        }

        public static IReadOnlyList<Song> GetQueue() => Queue.ToList();

        public static bool AddToQueue(Song song)
        {
            if (Queue.Any(s => s.FilePath == song.FilePath)) return false;
            Queue.Add(song);
            QueueChanged?.Invoke();
            return true;
        }

        public static void RemoveFromQueue(Song song)
        {
            var item = Queue.FirstOrDefault(s => s.FilePath == song.FilePath);
            if (item != null) { Queue.Remove(item); QueueChanged?.Invoke(); }
        }

        public static void MoveQueueUp(int index)
        {
            if (index <= 0 || index >= Queue.Count) return;
            Queue.Move(index, index - 1);
            QueueChanged?.Invoke();
        }

        public static void MoveQueueDown(int index)
        {
            if (index < 0 || index >= Queue.Count - 1) return;
            Queue.Move(index, index + 1);
            QueueChanged?.Invoke();
        }

        public static void ClearQueue()
        {
            Queue.Clear();
            QueueChanged?.Invoke();
        }

        private static void LoadCurrent()
        {
            if (CurrentSong == null) return;
            try
            {
                ReleaseOutput();
                _reader?.Dispose();
                _reader = null;

                _reader = new AudioFileReader(CurrentSong.FilePath);
                StartOutput(TimeSpan.Zero, play: true);
                _failures = 0;

                PlayStateChanged?.Invoke(true);
                SongChanged?.Invoke(CurrentSong);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Load failed: {ex.Message}");
                PlayStateChanged?.Invoke(false);
                // Skip a broken file so playback keeps going (gives up after 10 in a row)
                if (++_failures <= 10) Next();
            }
        }

        private static void StartOutput(TimeSpan from, bool play)
        {
            if (_reader == null) return;
            ReleaseOutput();

            _reader.CurrentTime = from;
            _startOffset = from;

            _output = new WaveOutEvent { DesiredLatency = 150 };
            _output.Init(_reader);
            _output.PlaybackStopped += OnPlaybackStopped;
            if (play) _output.Play();
        }

        private static void ReleaseOutput()
        {
            if (_output == null) return;
            _output.PlaybackStopped -= OnPlaybackStopped;
            _output.Stop();
            _output.Dispose();
            _output = null;
        }

        private static void OnPlaybackStopped(object? sender, StoppedEventArgs e)
        {
            if (!ReferenceEquals(sender, _output) || e.Exception != null) return;

            if (Mode == PlayMode.Loop) StartOutput(TimeSpan.Zero, play: true);
            else Next();
        }

        private static void PlayNextFromPlaylist()
        {
            if (_playlist.Count == 0) return;

            if (Mode == PlayMode.Shuffle)
            {
                _shufflePos++;
                if (_shufflePos >= _shuffle.Count)
                {
                    // Every song has played: start a fresh random round
                    Shuffle();
                    if (_shuffle.Count > 1 && _shuffle[0] == _index)
                        (_shuffle[0], _shuffle[^1]) = (_shuffle[^1], _shuffle[0]);
                    _shufflePos = 0;
                }
                _index = _shuffle[_shufflePos];
            }
            else
            {
                _index = (_index + 1) % _playlist.Count;
            }

            CurrentSong = _playlist[_index];
            LoadCurrent();
        }

        private static void PlayPreviousFromPlaylist()
        {
            if (_playlist.Count == 0) return;

            if (Mode == PlayMode.Shuffle)
            {
                _shufflePos--;
                if (_shufflePos < 0) _shufflePos = _shuffle.Count - 1;
                _index = _shuffle[_shufflePos];
            }
            else
            {
                _index--;
                if (_index < 0) _index = _playlist.Count - 1;
            }

            CurrentSong = _playlist[_index];
            LoadCurrent();
        }

        private static void Shuffle()
        {
            _shuffle = Enumerable.Range(0, _playlist.Count).ToList();
            for (int i = _shuffle.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                (_shuffle[i], _shuffle[j]) = (_shuffle[j], _shuffle[i]);
            }
        }

        // New random order, with the current song counted as already played
        private static void RebuildShuffle()
        {
            Shuffle();
            _shufflePos = -1;
            if (_index >= 0 && _shuffle.Remove(_index))
            {
                _shuffle.Insert(0, _index);
                _shufflePos = 0;
            }
        }
    }
}