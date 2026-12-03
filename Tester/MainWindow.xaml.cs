using System.Text;
using System.Windows;
using System.Windows.Threading;

namespace Tester
{
    public partial class MainWindow : Window
    {
        internal const uint BaseIp = 0xC0A80200; // 192.168.2.0
        internal const uint Host = BaseIp + 251; // FB
        private readonly List<Endpoint> active = new();
        private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(15) };
        private readonly byte[] buffer = new byte[65507];
        private readonly Dictionary<uint, EndpointWindow> windows = new();
        private ushort port;
        private long sequence;

        public MainWindow()
        {
            InitializeComponent();
            Role.Items.Add("All endpoints");
            Role.Items.Add("Host only");
            for (int i = 1; i <= 6; i++)
            {
                Role.Items.Add($"Client {i} only");
            }

            Role.SelectedIndex = 0;
            timer.Tick += (_, _) => Poll();
            Closing += (_, _) => Stop();
        }

        private void Start_Click(object sender, RoutedEventArgs e)
        {
            Stop();
            if (!ushort.TryParse(PortBox.Text, out port) || port == 0)
            {
                Write("Invalid UDP port.");
                return;
            }
            try
            {
                var ips = new[] { Host }.Concat(Enumerable.Range(1, 6).Select(i => BaseIp + (uint)i)).ToArray();
                foreach (uint ip in Role.SelectedIndex == 0 ? ips : new[] { ips[Role.SelectedIndex - 1] })
                {
                    int error = Native.JollyOpen(ip, port, VirtualMode.IsChecked == true ? 1 : 0, out nuint handle);
                    if (error != 0)
                    {
                        throw new InvalidOperationException($"Bind {Format(ip)}:{port} failed: Winsock {error}");
                    }

                    active.Add(new Endpoint(ip, handle));
                    Write($"Bound {Format(ip)}:{port}");
                }

                Endpoints.ItemsSource = active;
                Endpoints.Items.Refresh();
                VirtualMode.IsEnabled = PortBox.IsEnabled = Role.IsEnabled = StartButton.IsEnabled = false;
                Status.Text = $"Running: {active.Count} endpoint(s)";
                timer.Start();
                foreach (var endpoint in active)
                {
                    var window = new EndpointWindow(this, endpoint, port);
                    windows.Add(endpoint.Ip, window);
                    window.Show();
                }

                Arrange_Click(this, new RoutedEventArgs());
            }
            catch (Exception ex)
            {
                Write(ex.Message);
                Stop();
            }
        }

        private void Stop()
        {
            timer.Stop();
            foreach (var window in windows.Values)
            {
                window.AllowClose = true;
                window.Close();
            }

            windows.Clear();
            foreach (var endpoint in active)
            {
                Native.JollyClose(endpoint.Handle);
            }

            active.Clear();
            Endpoints.ItemsSource = null;
            VirtualMode.IsEnabled = PortBox.IsEnabled = Role.IsEnabled = StartButton.IsEnabled = true;
            Status.Text = "Stopped";
        }

        private void Stop_Click(object sender, RoutedEventArgs e) => Stop();
        private void Clear_Click(object sender, RoutedEventArgs e) => LogBox.Clear();

        private void Arrange_Click(object sender, RoutedEventArgs e)
        {
            var area = SystemParameters.WorkArea;
            int columns = area.Width >= 1400 ? 3 : 2;
            int rows = Math.Max(1, (windows.Count + columns - 1) / columns);
            int index = 0;
            foreach (var window in windows.Values)
            {
                window.WindowState = WindowState.Normal;
                window.Width = Math.Max(window.MinWidth, area.Width / columns);
                window.Height = Math.Max(window.MinHeight, area.Height / rows);
                window.Left = area.Left + (index % columns) * area.Width / columns;
                window.Top = area.Top + (index / columns) * area.Height / rows;
                window.Show();
                window.Activate();
                index++;
            }
        }

        internal void Request(Endpoint endpoint, uint target, string message)
        {
            Send(endpoint, target, port, $"REQ {++sequence} {message}");
        }

        private void Host_Click(object sender, RoutedEventArgs e)
        {
            var host = active.FirstOrDefault(x => x.Ip == Host);
            if (host == null) return;
            for (uint i = 1; i <= 6; i++)
            {
                Send(host, BaseIp + i, port, $"REQ {++sequence}");
            }
        }

        private void Clients_Click(object sender, RoutedEventArgs e)
        {
            foreach (var client in active.Where(x => x.Ip != Host))
            {
                Send(client, Host, port, $"REQ {++sequence}");
            }
        }

        private void Send(Endpoint from, uint to, ushort targetPort, string message)
        {
            byte[] data = Encoding.UTF8.GetBytes(message);
            int error = Native.JollySendTo(from.Handle, to, targetPort, data, data.Length);
            if (error == 0)
            {
                from.Sent++;
                Write($"TX {from.Address} -> {Format(to)}:{targetPort} | {message}");
                if (windows.TryGetValue(from.Ip, out var window))
                {
                    window.Write($"TX → {Format(to)}:{targetPort} | {message}");
                }
            }
            else
            {
                Write($"Send failed: Winsock {error}");
                if (windows.TryGetValue(from.Ip, out var failedWindow))
                {
                    failedWindow.Write($"Send failed: Winsock {error}");
                }
            }

            Endpoints.Items.Refresh();
        }

        private void Poll()
        {
            bool changed = false;
            foreach (var endpoint in active)
            {
                for (int i = 0; i < 32; i++)
                {
                    int error = Native.JollyRecvFrom(endpoint.Handle, buffer, buffer.Length, out int length, out uint source, out ushort sourcePort);
                    if (error == 10035) break;
                    if (error != 0)
                    {
                        Write($"Receive {endpoint.Address}: Winsock {error}");
                        break;
                    }
                    endpoint.Received++;
                    changed = true;
                    string message = Encoding.UTF8.GetString(buffer, 0, length);
                    Write($"RX {Format(source)}:{sourcePort} -> {endpoint.Address} | {message}");
                    windows.TryGetValue(endpoint.Ip, out var window);
                    window?.Write($"RX ← {Format(source)}:{sourcePort} | {message}");
                    if (window?.AutoReply == true && message.StartsWith("REQ ", StringComparison.Ordinal))
                    {
                        string request = message[4..];
                        int separator = request.IndexOf(' ');
                        string id = separator < 0 ? request : request[..separator];
                        Send(endpoint, source, sourcePort, $"ACK {id} {SentenceGenerator.Next()}");
                    }
                }
            }
            if (changed) Endpoints.Items.Refresh();
        }

        private void Write(string message)
        {
            if (LogBox.Text.Length > 150000) LogBox.Clear();
            LogBox.AppendText($"{DateTime.Now:HH:mm:ss.fff} {message}\r\n");
            LogBox.ScrollToEnd();
        }

        internal static string Format(uint ip) => $"{ip >> 24}.{(ip >> 16) & 255}.{(ip >> 8) & 255}.{ip & 255}";
    }
}
