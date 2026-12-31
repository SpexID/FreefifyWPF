using System;
using System.Linq;
using System.Windows;

namespace Freefify
{
    public partial class QueueWindow : Window
    {
        public QueueWindow()
        {
            InitializeComponent();
            AudioService.QueueChanged += Refresh;
            Closed += (_, _) => AudioService.QueueChanged -= Refresh;
            Refresh();
        }

        private void Refresh()
        {
            var queue = AudioService.GetQueue();
            QueueList.ItemsSource = queue;
            HeaderText.Text = $"Queue ({queue.Count})";
            EmptyText.Visibility = queue.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private static int IndexOf(Song song) => AudioService.GetQueue().ToList().IndexOf(song);

        private void OnUpClicked(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement { Tag: Song song })
                AudioService.MoveQueueUp(IndexOf(song));
        }

        private void OnDownClicked(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement { Tag: Song song })
                AudioService.MoveQueueDown(IndexOf(song));
        }

        private void OnRemoveClicked(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement { Tag: Song song })
                AudioService.RemoveFromQueue(song);
        }

        private void OnClearClicked(object sender, RoutedEventArgs e) => AudioService.ClearQueue();
    }
}