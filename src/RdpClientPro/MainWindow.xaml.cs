using System.ComponentModel;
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
        private readonly AppSettingsStore _settingsStore = new AppSettingsStore();
        private bool _addressBookOpen;

        public MainWindow()
        {
            InitializeComponent();
            LoadAddressSuggestions();
            SeedQuickOptionsFromDefaultRdp();
            RestoreWindowState();
        }

        private void LoadAddressSuggestions()
        {
            var book = _store.Load();
            foreach (var c in book.Connections)
            {
                AddressComboBox.Items.Add(string.IsNullOrWhiteSpace(c.Alias) ? c.Name : c.Alias);
            }
        }

        /// <summary>
        /// Панель параметров для "быстрого подключения" по умолчанию берёт значения из
        /// Documents\Default.rdp (тот же файл, которым пользуется штатный mstsc.exe) —
        /// так новое подключение без сохранения в адресную книгу ведёт себя привычно.
        /// </summary>
        private void SeedQuickOptionsFromDefaultRdp()
        {
            var template = new ConnectionEntry { Name = "Быстрое подключение" };
            template.Advanced = DefaultRdpService.LoadDefaultsOrNull() ?? template.Advanced;

            var (username, domain) = DefaultRdpService.LoadLastCredentialsOrEmpty();
            template.Username = username;
            template.Domain = domain;

            QuickOptionsControl.LoadEntry(template, plainPassword: string.Empty, plainProxyPassword: string.Empty);
        }

        private void RestoreWindowState()
        {
            var s = _settingsStore.Load();
            if (s.WindowWidth > MinWidth) Width = s.WindowWidth;
            if (s.WindowHeight > MinHeight) Height = s.WindowHeight;
            if (s.WindowLeft.HasValue && s.WindowTop.HasValue)
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = s.WindowLeft.Value;
                Top = s.WindowTop.Value;
            }
            if (s.WindowMaximized) WindowState = WindowState.Maximized;
            if (!string.IsNullOrWhiteSpace(s.LastAddressText)) AddressComboBox.Text = s.LastAddressText;
        }

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            var s = new AppSettings
            {
                WindowWidth = WindowState == WindowState.Normal ? Width : RestoreBounds.Width,
                WindowHeight = WindowState == WindowState.Normal ? Height : RestoreBounds.Height,
                WindowLeft = WindowState == WindowState.Normal ? Left : RestoreBounds.Left,
                WindowTop = WindowState == WindowState.Normal ? Top : RestoreBounds.Top,
                WindowMaximized = WindowState == WindowState.Maximized,
                LastAddressText = AddressComboBox.Text ?? string.Empty,
            };
            _settingsStore.Save(s);
        }

        private void ToggleAddressBookButton_Click(object sender, RoutedEventArgs e)
        {
            SetAddressBookOpen(!_addressBookOpen);
        }

        private void Scrim_MouseDown(object sender, MouseButtonEventArgs e)
        {
            SetAddressBookOpen(false);
        }

        private void SetAddressBookOpen(bool open)
        {
            _addressBookOpen = open;
            var visibility = open ? Visibility.Visible : Visibility.Collapsed;
            AddressBookHost.Visibility = visibility;
            Scrim.Visibility = visibility;
            ToggleAddressBookButton.IsChecked = open;
            if (open) AddressBookPanel.Reload();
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

                // Переносим настройки из (всегда видимой) панели параметров.
                QuickOptionsControl.ApplyTo(entry, out var plainPassword, out var plainProxyPassword);
                entry.ProtectedPassword = SecretProtector.Protect(plainPassword);
                if (entry.Proxy != null) entry.Proxy.ProtectedPassword = SecretProtector.Protect(plainProxyPassword);

                // ApplyTo() могла перезаписать Endpoints пустым списком, если на вкладке
                // "Адреса" ничего не добавляли — возвращаем введённый вручную адрес.
                if (entry.Endpoints.Count == 0)
                    entry.Endpoints.Add(new EndpointEntry { Host = host, Port = port, IsDefault = true });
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
