using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Interop;

namespace Freefify
{
    public partial class MainWindow : Window
    {
        private readonly LyricView _view = new() { Shadow = true };

        private const int HOTKEY_ID = 9000;
        private const int WM_HOTKEY = 0x0312;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_ALT = 0x0001;
        private const uint VK_L = 0x4C;

        public MainWindow()
        {
            InitializeComponent();
            Content = _view;
            ApplySettings();
        }

        public void ApplySettings()
        {
            var s = OverlaySettings.Current;
            var area = SystemParameters.WorkArea;
            var position = s.Position;

            if (position == OverlayPosition.Custom && s.CustomWidth > 0)
            {
                Width = Math.Min(s.CustomWidth, area.Width);
                Height = Math.Min(s.CustomHeight, area.Height);
                Left = Math.Clamp(s.CustomLeft, area.Left, Math.Max(area.Left, area.Right - Width));
                Top = Math.Clamp(s.CustomTop, area.Top, Math.Max(area.Top, area.Bottom - Height));
                _view.Align = TextAlignment.Center;
            }
            else
            {
                if (position == OverlayPosition.Custom) position = OverlayPosition.MiddleCenter;
                int column = (int)position % 3; // 0 left, 1 center, 2 right
                int row = (int)position / 3;    // 0 top, 1 middle, 2 bottom

                Width = Math.Min(column == 1 ? 900 : 600, area.Width);
                Height = Math.Min(Math.Max(250, s.FontSize * 8), area.Height);
                Left = area.Left + (area.Width - Width) * column / 2;
                Top = area.Top + (area.Height - Height) * row / 2;
                _view.Align = column == 0 ? TextAlignment.Left
                            : column == 2 ? TextAlignment.Right
                            : TextAlignment.Center;
            }

            _view.LyricSize = s.FontSize;
            _view.DimOpacity = s.DimOpacity;
            _view.Refresh();
        }

        public void SetLyrics(List<ParsedLyricLine> lines) => _view.SetLines(lines);

        public void OnPosition(TimeSpan position) => _view.SetPosition(position);

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);

            var hwnd = new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(hwnd)?.AddHook(WndProc);
            NativeMethods.RegisterHotKey(hwnd, HOTKEY_ID, MOD_CONTROL | MOD_ALT, VK_L);

            var style = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
            NativeMethods.SetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE,
                style | NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_LAYERED);
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_HOTKEY && wParam.ToInt32() == HOTKEY_ID)
            {
                if (Visibility == Visibility.Visible) Hide();
                else Show();
                handled = true;
            }
            return IntPtr.Zero;
        }
    }
}