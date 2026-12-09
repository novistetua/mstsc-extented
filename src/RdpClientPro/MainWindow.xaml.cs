using System.Linq;
using System.Windows;
using System.Windows.Input;
using RdpClientPro.Models;
using RdpClientPro.Services;
using RdpClientPro.Views;

namespace RdpClientPro
{
    public partial class MainWindow : Window
    {
        private readonly AddressBookStore _store = new AddressBookStore();
        private bool _addressBookOpen;

        public MainWindow()
        {
            InitializeComponent();
            LoadAddressSuggestions();
        }

        private void LoadAddressSuggestions()
        {
            var book = _store.Load();
            foreach (var c in book.Connections)
            {
                AddressComboBox.Items.Add(string.IsNullOrWhiteSpace(c.Alias) ? c.Name : c.Alias);
            }
        }

        private void ToggleAddressBookButton_Click(object sender, RoutedEventArgs e)
        {
            _addressBookOpen = !_addressBookOpen;
            AddressBookHost.Width = _addressBookOpen ? 280 : 0;
            if (_addressBookOpen) AddressBookPanel.Reload();
        }

        private void OptionsToggleButton_Click(object sender, RoutedEventArgs e)
        {
            QuickOptionsPanel.Visibility = QuickOptionsPanel.Visibility == Visibility.Visible
                ? Visibility.Collapsed
                : Visibility.Visible;
        }

        private void AddressComboBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) ConnectButton_Click(sender, e);
        }

        private void ConnectButton_Click(object sender, RoutedEventArgs e)
        {
            var text = AddressComboBox.Text?.Trim();
            if (string.IsNullOrWhiteSpace(text))
            {
                StatusText.Text = "Введите адрес или алиас подключения.";
                return;
            }

            var book = _store.Load();
            var entry = AliasService.Resolve(book, text);

            if (entry == null)
            {
                var host = AliasService.ExtractRawTarget(text);
                int port = 3389;
                if (host.Contains(":"))
                {
                    var parts = host.Split(':');
                    host = parts[0];
                    int.TryParse(parts[1], out port);
                }

                entry = new ConnectionEntry { Name = host };
                entry.Endpoints.Add(new EndpointEntry { Host = host, Port = port, IsDefault = true });

                // Переносим настройки из панели быстрого подключения, если она была открыта.
                if (QuickOptionsPanel.Visibility == Visibility.Visible)
                {
                    QuickOptionsControl.ApplyTo(entry, out var plainPassword, out var plainProxyPassword);
                    entry.ProtectedPassword = SecretProtector.Protect(plainPassword);
                    if (entry.Proxy != null) entry.Proxy.ProtectedPassword = SecretProtector.Protect(plainProxyPassword);

                    // ApplyTo() могла перезаписать Endpoints пустым списком, если на вкладке
                    // "Адреса" ничего не добавляли — возвращаем введённый вручную адрес.
                    if (entry.Endpoints.Count == 0)
                        entry.Endpoints.Add(new EndpointEntry { Host = host, Port = port, IsDefault = true });
                }
            }

            StatusText.Text = $"Подключаюсь к {entry.Name}...";
            var session = new RdpSessionWindow(entry);
            session.Show();
        }

        private void AddressBookPanel_ConnectRequested(object sender, ConnectRequestedEventArgs e)
        {
            if (e.Entry == null) return;
            StatusText.Text = $"Подключаюсь к {e.Entry.Name}...";
            var session = new RdpSessionWindow(e.Entry);
            session.Show();
        }
    }
}
