using System.Windows;
using System.Windows.Threading;

namespace Tester
{
    public partial class EndpointWindow : Window
    {
        private readonly MainWindow controller;
        private readonly Endpoint endpoint;
        private readonly DispatcherTimer traffic = new();
        private readonly uint[] targets;
        internal bool AllowClose { get; set; }
        internal bool AutoReply => Reply.IsChecked == true;

        internal EndpointWindow(MainWindow controller, Endpoint endpoint, ushort port)
        {
            this.controller = controller;
            this.endpoint = endpoint;
            InitializeComponent();
            Title = $"{endpoint.Name} — {endpoint.Address}:{port}";
            Heading.Text = Title;
            bool host = endpoint.Ip == Endpoint.Host;
            targets = host ? Enumerable.Range(1, 6).Select(i => Endpoint.BaseIp + (uint)i).ToArray() : new[] { Endpoint.Host };
            if (host)
            {
                Destination.Items.Add("All clients");
            }
            foreach (uint target in targets)
            {
                Destination.Items.Add(Endpoint.Format(target));
            }
            Destination.SelectedIndex = 0;
            HostControls.Visibility = host ? Visibility.Visible : Visibility.Collapsed;
            traffic.Tick += (_, _) => SendAutomatic();
            Closing += (_, e) =>
            {
                if (!AllowClose)
                {
                    e.Cancel = true;
                    Hide();
                }
                else
                {
                    traffic.Stop();
                }
            };
            RefreshCounters();
        }

        private void Send_Click(object sender, RoutedEventArgs e)
        {
            string message = string.IsNullOrWhiteSpace(Message.Text) ? SentenceGenerator.Next() : Message.Text;
            int index = Destination.SelectedIndex;
            if (endpoint.Ip == Endpoint.Host && index == 0)
            {
                foreach (uint target in targets)
                {
                    controller.Request(endpoint, target, message);
                }
            }
            else if (index >= 0)
            {
                controller.Request(endpoint, targets[index - (endpoint.Ip == Endpoint.Host ? 1 : 0)], message);
            }
        }

        private void Traffic_Changed(object sender, RoutedEventArgs e)
        {
            if (Interval == null)
            {
                return;
            }
            traffic.Stop();
            Interval.IsEnabled = true;
            if (Automatic.IsChecked != true)
            {
                return;
            }
            if (!int.TryParse(Interval.Text, out int ms) || ms < 50 || ms > 60000)
            {
                Write("Interval must be 50–60000 ms.");
                Automatic.IsChecked = false;
                return;
            }
            Interval.IsEnabled = false;
            traffic.Interval = TimeSpan.FromMilliseconds(ms);
            traffic.Start();
        }

        private void SendAutomatic()
        {
            if (RandomTarget.IsChecked == true)
            {
                controller.Request(endpoint, targets[Random.Shared.Next(targets.Length)], SentenceGenerator.Next());
                return;
            }
            foreach (uint target in targets)
            {
                controller.Request(endpoint, target, SentenceGenerator.Next());
            }
        }

        private void Clear_Click(object sender, RoutedEventArgs e) => Log.Clear();

        internal void RefreshCounters()
        {
            Counters.Text = $"Sent: {endpoint.Sent:N0}     Received: {endpoint.Received:N0}";
        }

        internal void Write(string message)
        {
            if (Log.Text.Length > 150000)
            {
                Log.Clear();
            }
            Log.AppendText($"{DateTime.Now:HH:mm:ss.fff} {message}\r\n");
            Log.ScrollToEnd();
            RefreshCounters();
        }
    }
}
