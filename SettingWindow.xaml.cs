using System.Windows;
using System.Windows.Controls;

namespace Freefify
{
    public partial class SettingsWindow : Window
    {
        private readonly MainWindow _overlay;
        private bool _loading = true; // ignore events while filling the controls

        public SettingsWindow(MainWindow overlay)
        {
            _overlay = overlay;
            InitializeComponent();

            var s = OverlaySettings.Current;
            PositionBox.SelectedIndex = (int)s.Position;
            SizeSlider.Value = s.FontSize;
            OpacitySlider.Value = s.DimOpacity;
            UpdateLabels();
            _loading = false;
        }

        private void UpdateLabels()
        {
            SizeLabel.Text = $"Font size: {SizeSlider.Value:0}";
            OpacityLabel.Text = $"Other lines opacity: {OpacitySlider.Value:P0}";
        }

        private void Apply()
        {
            OverlaySettings.Current.Save();
            _overlay.ApplySettings();
        }

        private void OnPositionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            OverlaySettings.Current.Position = (OverlayPosition)PositionBox.SelectedIndex;
            Apply();
        }

        private void OnSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_loading) return;
            OverlaySettings.Current.FontSize = SizeSlider.Value;
            OverlaySettings.Current.DimOpacity = OpacitySlider.Value;
            UpdateLabels();
            Apply();
        }

        private void OnEditCustomClicked(object sender, RoutedEventArgs e)
        {
            bool wasVisible = _overlay.IsVisible;
            _overlay.Hide();

            var editor = new OverlayEditorWindow
            {
                Owner = this,
                Left = _overlay.Left,
                Top = _overlay.Top,
                Width = _overlay.Width,
                Height = _overlay.Height
            };

            if (editor.ShowDialog() == true)
            {
                PositionBox.SelectedIndex = (int)OverlayPosition.Custom;
                _overlay.ApplySettings();
            }

            if (wasVisible) _overlay.Show();
        }
    }
}