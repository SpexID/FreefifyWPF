using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Brushes = System.Windows.Media.Brushes;
using Colors = System.Windows.Media.Colors;
using Point = System.Windows.Point;

namespace Freefify
{
    public class LyricView : Canvas
    {
        private readonly StackPanel _stack = new();
        private readonly TranslateTransform _move = new();
        private List<ParsedLyricLine> _lines = new();
        private int _current = -1;
        private bool _synced;

        public double LyricSize { get; set; } = 18;
        public double DimOpacity { get; set; } = 0.3;
        public TextAlignment Align { get; set; } = TextAlignment.Center;
        public bool Shadow { get; set; }

        public LyricView()
        {
            ClipToBounds = true;
            Background = Brushes.Transparent;
            _stack.RenderTransform = _move;
            Children.Add(_stack);

            SizeChanged += (_, _) => { _stack.Width = ActualWidth; Center(false); };
            MouseWheel += (_, e) =>
            {
                if (_synced) return;
                double lowest = Math.Min(0, ActualHeight - _stack.ActualHeight);
                double y = Math.Clamp(_move.Y + e.Delta / 2.0, lowest, 0);
                _move.BeginAnimation(TranslateTransform.YProperty, null);
                _move.Y = y;
            };
        }

        public void SetLines(List<ParsedLyricLine> lines)
        {
            _lines = lines;
            _synced = lines.Any(l => l.Time > TimeSpan.Zero);
            _current = -1;
            _stack.Children.Clear();

            foreach (var line in lines)
            {
                _stack.Children.Add(new TextBlock
                {
                    Text = line.Text,
                    Foreground = Brushes.White,
                    FontWeight = FontWeights.SemiBold,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(8, 6, 8, 6),
                    Effect = Shadow
                        ? new DropShadowEffect { Color = Colors.Black, BlurRadius = 10, ShadowDepth = 0 }
                        : null
                });
            }

            Refresh();
        }

        // Call after changing size, opacity or alignment
        public void Refresh()
        {
            for (int i = 0; i < _stack.Children.Count; i++)
            {
                var text = (TextBlock)_stack.Children[i];
                text.FontSize = LyricSize;
                text.TextAlignment = Align;
                text.Opacity = !_synced || i == _current ? 1.0 : DimOpacity;
            }
            Dispatcher.BeginInvoke(new Action(() => Center(false)), DispatcherPriority.Loaded);
        }

        public void SetPosition(TimeSpan position)
        {
            if (!_synced) return;
            int index = _lines.FindLastIndex(l => l.Time <= position);
            if (index == _current) return;

            _current = index;
            for (int i = 0; i < _stack.Children.Count; i++)
                _stack.Children[i].Opacity = i == index ? 1.0 : DimOpacity;
            Center(true);
        }

        private void Center(bool animate)
        {
            if (_stack.Children.Count == 0 || ActualHeight == 0) return;
            UpdateLayout();

            double target = 0;
            if (_synced || _stack.Children.Count == 1)
            {
                var line = (TextBlock)_stack.Children[Math.Max(0, _current)];
                double middle = line.TranslatePoint(new Point(0, line.ActualHeight / 2), _stack).Y;
                target = ActualHeight / 2 - middle;
            }

            if (!animate)
            {
                _move.BeginAnimation(TranslateTransform.YProperty, null);
                _move.Y = target;
                return;
            }

            _move.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(target, TimeSpan.FromMilliseconds(300))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                });
        }
    }
}