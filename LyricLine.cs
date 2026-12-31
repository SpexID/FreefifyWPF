using System.ComponentModel;

namespace Freefify
{
    public class LyricLine : INotifyPropertyChanged
    {
        private double _opacity = 0.7;
        private string _text = "";

        public string Text
        {
            get => _text;
            set { _text = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Text))); }
        }

        public double Opacity
        {
            get => _opacity;
            set { _opacity = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Opacity))); }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }
}