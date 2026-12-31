using System;
using System.Collections.Generic;
using System.Windows;

namespace Freefify
{
    public partial class OverlayEditorWindow : Window
    {
        public OverlayEditorWindow()
        {
            InitializeComponent();

            var s = OverlaySettings.Current;
            var view = new LyricView { Shadow = true, LyricSize = s.FontSize, DimOpacity = s.DimOpacity };
            Preview.Child = view;
            view.SetLines(new List<ParsedLyricLine>
            {
                new ParsedLyricLine(TimeSpan.FromSeconds(1), "This is the previous line"),
                new ParsedLyricLine(TimeSpan.FromSeconds(2), "This is the line being sung now"),
                new ParsedLyricLine(TimeSpan.FromSeconds(3), "This is the next line")
            });
            view.SetPosition(TimeSpan.FromSeconds(2));
        }

        private void OnDrag(object sender, System.Windows.Input.MouseButtonEventArgs e) => DragMove();

        private void OnSaveClicked(object sender, RoutedEventArgs e)
        {
            var s = OverlaySettings.Current;
            s.Position = OverlayPosition.Custom;
            s.CustomLeft = Left;
            s.CustomTop = Top;
            s.CustomWidth = ActualWidth;
            s.CustomHeight = ActualHeight;
            s.Save();
            DialogResult = true;
        }
    }
}