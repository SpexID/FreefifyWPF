using System;
using System.Windows;
using System.Windows.Threading;

namespace Freefify
{
    public partial class App : System.Windows.Application
    {
        private PlayerWindow? _player;
        private MainWindow? _overlay;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // Surface any unhandled exception instead of silently closing
            DispatcherUnhandledException += (_, args) =>
            {
                System.Windows.MessageBox.Show(
                    $"Unhandled exception:\n\n{args.Exception}",
                    "Freefify — Error",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Error);
                args.Handled = true;
            };

            // Also catch exceptions before the dispatcher is up
            AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            {
                try
                {
                    var log = System.IO.Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                        "Freefify", "crash.log");
                    System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(log)!);
                    System.IO.File.WriteAllText(log, args.ExceptionObject?.ToString() ?? "unknown");
                }
                catch { /* best effort */ }
            };

            ShutdownMode = ShutdownMode.OnExplicitShutdown;

            _overlay = new MainWindow();
            _player = new PlayerWindow();
            _player.AttachOverlay(_overlay);

            _player.Show();
        }
    }
}