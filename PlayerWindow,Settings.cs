using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Freefify
{
    public partial class PlayerWindow
    {
        private QueueWindow? _queueWindow;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        private void OnSettingsClicked(object sender, RoutedEventArgs e)
        {
            if (_overlay == null)
            {
                _overlay = new MainWindow();
                _overlay.SetLyrics(_lyrics);
            }
            new SettingsWindow(_overlay) { Owner = this }.ShowDialog();
        }

        private void OnQueueClicked(object sender, RoutedEventArgs e)
        {
            if (_queueWindow == null)
            {
                _queueWindow = new QueueWindow { Owner = this };
                _queueWindow.Closed += (_, _) => _queueWindow = null;
                _queueWindow.Show();
            }
            else _queueWindow.Activate();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);

            // Dark title bar
            int dark = 1;
            DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20, ref dark, sizeof(int));

            // Clicking X ends the whole program
            Closing += (_, _) =>
            {
                if (_trayIcon != null)
                {
                    _trayIcon.Visible = false;
                    _trayIcon.Dispose();
                }
                Environment.Exit(0);
            };
        }
    }
}