using System;
using System.ComponentModel;

namespace Freefify
{
    public class Song : INotifyPropertyChanged
    {
        private string _title = "";
        private string _artist = "";
        private string _filePath = "";
        private string _album = "";
        private double _durationSeconds;
        private DateTime _sortKey = DateTime.MinValue;

        public string Title
        {
            get => _title;
            set { _title = value; OnChanged(nameof(Title)); }
        }

        public string Artist
        {
            get => _artist;
            set { _artist = value; OnChanged(nameof(Artist)); }
        }

        public string Album
        {
            get => _album;
            set { _album = value; OnChanged(nameof(Album)); }
        }

        public string FilePath
        {
            get => _filePath;
            set { _filePath = value; OnChanged(nameof(FilePath)); }
        }

        public double DurationSeconds
        {
            get => _durationSeconds;
            set { _durationSeconds = value; OnChanged(nameof(DurationSeconds)); }
        }

        /// <summary>
        /// Sort key — higher = more recent = closer to top of the list.
        /// Set to DateTime.UtcNow.Ticks when a song is first seen or promoted.
        /// </summary>
        public DateTime SortKey
        {
            get => _sortKey;
            set { _sortKey = value; OnChanged(nameof(SortKey)); }
        }

        public string Display => $"{Title} — {Artist}";

        private void OnChanged(string name) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

        public event PropertyChangedEventHandler? PropertyChanged;
    }
}