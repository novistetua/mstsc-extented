using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using RdpClientPro.Models;
using RdpClientPro.Services;

namespace RdpClientPro.Views
{
    /// <summary>
    /// Переиспользуемый набор вкладок с настройками подключения (адреса, учётные данные,
    /// прокси, экран, локальные ресурсы, запуск программы, быстродействие, дополнительно).
    /// Используется и для "быстрого подключения" в MainWindow, и внутри диалога
    /// редактирования записи адресной книги.
    /// </summary>
    public partial class ConnectionOptionsControl : UserControl
    {
        private readonly ObservableCollection<EndpointEntry> _endpoints = new ObservableCollection<EndpointEntry>();
        private bool _rebuildingProxyChoices;

        /// <summary>Выбранный для подключения прокси изменился (в т.ч. при загрузке записи).</summary>
        public event EventHandler SelectedProxyChanged;

        public ConnectionOptionsControl()
        {
            InitializeComponent();
            EndpointsGrid.ItemsSource = _endpoints;

            ProxyAuthCheck.Checked += (_, __) => UpdateProxyFieldsEnabled();
            ProxyAuthCheck.Unchecked += (_, __) => UpdateProxyFieldsEnabled();
            ProxyChoiceCombo.SelectionChanged += (_, __) =>
            {
                if (!_rebuildingProxyChoices) SelectedProxyChanged?.Invoke(this, EventArgs.Empty);
            };

            RefreshProxyChoices();
            RefreshProxyList();

            // Список прокси общий для всего приложения: подписываемся, пока элемент на экране.
            Loaded += (_, __) =>
            {
                ProxyRepository.Changed -= OnProxyRepositoryChanged;
                ProxyRepository.Changed += OnProxyRepositoryChanged;
                RefreshProxyList();
                RefreshProxyChoices();
            };
            Unloaded += (_, __) => ProxyRepository.Changed -= OnProxyRepositoryChanged;
        }

        /// <summary>Id выбранного общего прокси; пустая строка — напрямую.</summary>
        public string SelectedProxyId
        {
            get => ProxyChoiceCombo.SelectedValue as string ?? string.Empty;
            set
            {
                var id = value ?? string.Empty;
                if (ProxyChoiceCombo.SelectedValue != null && SelectedProxyId == id) return;
                ProxyChoiceCombo.SelectedValue = id;
                if (ProxyChoiceCombo.SelectedIndex < 0 && ProxyChoiceCombo.Items.Count > 0)
                    ProxyChoiceCombo.SelectedIndex = 0;
            }
        }

        private void OnProxyRepositoryChanged(object sender, EventArgs e)
        {
            RefreshProxyList();
            RefreshProxyChoices();
        }

        private void RefreshProxyChoices()
        {
            var before = SelectedProxyId;
            _rebuildingProxyChoices = true;
            try
            {
                ProxyChoiceCombo.ItemsSource = ProxyRepository.BuildChoices();
                ProxyChoiceCombo.SelectedValue = before;
                if (ProxyChoiceCombo.SelectedIndex < 0) ProxyChoiceCombo.SelectedIndex = 0; // прокси удалили → напрямую
            }
            finally
            {
                _rebuildingProxyChoices = false;
            }

            if (SelectedProxyId != before) SelectedProxyChanged?.Invoke(this, EventArgs.Empty);
        }

        private void RefreshProxyList()
        {
            var selectedId = (ProxyListBox.SelectedItem as SavedProxy)?.Id;
            var items = ProxyRepository.All.ToList();
            ProxyListBox.ItemsSource = items;
            ProxyListBox.SelectedItem = items.FirstOrDefault(p => p.Id == selectedId);
        }

        public void LoadEntry(ConnectionEntry entry, string plainPassword, string plainProxyPassword)
        {
            _endpoints.Clear();
            foreach (var ep in entry.Endpoints) _endpoints.Add(ep.Clone());

            SelectComboTag(SelectionModeCombo, entry.SelectionMode.ToString());

            DomainBox.Text = entry.Domain;
            UsernameBox.Text = entry.Username;
            PasswordBox.Password = plainPassword ?? string.Empty;

            // Прокси: выбираем общий по Id. Старые записи хранили параметры прокси внутри себя —
            // для них находим (или создаём) такой же общий прокси, чтобы он появился в списке.
            var proxyId = entry.ProxyId ?? string.Empty;
            if (ProxyRepository.Find(proxyId) == null)
            {
                proxyId = entry.Proxy != null && entry.Proxy.IsEnabled
                    ? ProxyRepository.FindOrCreateFromLegacy(entry.Proxy).Id
                    : string.Empty;
            }
            RefreshProxyChoices();
            SelectedProxyId = proxyId;

            var a = entry.Advanced ?? new AdvancedRdpSettings();
            SelectComboTag(ScreenModeCombo, a.ScreenMode.ToString());
            MultiMonCheck.IsChecked = a.UseMultiMonitor;
            SelectedMonitorsBox.Text = a.SelectedMonitors;
            SmartSizingCheck.IsChecked = a.SmartSizing;
            DynamicResolutionCheck.IsChecked = a.DynamicResolution;
            WidthBox.Text = a.DesktopWidth.ToString();
            HeightBox.Text = a.DesktopHeight.ToString();
            SelectComboIndexByContent(ColorDepthCombo, a.ColorDepth.ToString());

            ClipboardCheck.IsChecked = a.RedirectClipboard;
            PrintersCheck.IsChecked = a.RedirectPrinters;
            SmartCardsCheck.IsChecked = a.RedirectSmartCards;
            PortsCheck.IsChecked = a.RedirectPorts;
            PnpCheck.IsChecked = a.RedirectPnpDevices;
            DevicesBox.Text = a.DevicesToRedirect;
            DrivesCheck.IsChecked = a.RedirectDrives;
            DrivesBox.Text = a.DrivesToRedirect;
            WebAuthnCheck.IsChecked = a.RedirectWebAuthn;
            AudioModeCombo.SelectedIndex = (int)a.AudioPlaybackMode;
            AudioCaptureCombo.SelectedIndex = (int)a.AudioCapture;

            AlternateShellBox.Text = a.AlternateShell;
            ShellWorkingDirBox.Text = a.ShellWorkingDirectory;

            NetworkAutoDetectCheck.IsChecked = a.NetworkAutoDetect;
            CompressionCheck.IsChecked = a.EnableCompression;
            BitmapCachingCheck.IsChecked = a.BitmapCaching;
            DesktopBackgroundCheck.IsChecked = a.DesktopBackground;
            FontSmoothingCheck.IsChecked = a.FontSmoothing;
            DesktopCompositionCheck.IsChecked = a.DesktopComposition;
            WindowDragCheck.IsChecked = a.WindowContentsWhileDragging;
            AnimationsCheck.IsChecked = a.Animations;
            ThemesCheck.IsChecked = a.Themes;
            AutoReconnectCheck.IsChecked = a.AutoReconnectionEnabled;

            AdminSessionCheck.IsChecked = a.ConnectToAdminSession;
            PublicModeCheck.IsChecked = a.PublicMode;
            GatewayCheck.IsChecked = a.UseGateway;
            GatewayHostBox.Text = a.GatewayHostname;
            GatewayUsageCombo.SelectedIndex = (int)a.GatewayUsage;
            LoadBalanceInfoBox.Text = a.LoadBalanceInfo;
            AuthLevelCombo.SelectedIndex = a.AuthenticationLevel;
            CredSspCheck.IsChecked = a.EnableCredSspSupport;
            RawExtraLinesBox.Text = string.Join("\n", a.RawExtraLines);
        }

        /// <summary>Переносит значения из UI обратно в entry. Возвращает введённые пароли открытым текстом.</summary>
        public void ApplyTo(ConnectionEntry entry, out string plainPassword, out string plainProxyPassword)
        {
            entry.Endpoints = _endpoints.ToList();
            entry.SelectionMode = ParseEnum(SelectionModeCombo, EndpointSelectionMode.Manual);

            entry.Domain = DomainBox.Text.Trim();
            entry.Username = UsernameBox.Text.Trim();
            plainPassword = PasswordBox.Password;

            // Запись хранит Id выбранного общего прокси и на всякий случай свою копию параметров
            // (если общий прокси потом удалят, подключение продолжит работать через неё).
            var savedProxy = ProxyRepository.Find(SelectedProxyId);
            entry.ProxyId = savedProxy?.Id ?? string.Empty;
            entry.Proxy = savedProxy != null ? savedProxy.ToSettings() : new ProxySettings();
            plainProxyPassword = savedProxy != null ? SecretProtector.Unprotect(savedProxy.ProtectedPassword) : string.Empty;

            var a = entry.Advanced ?? new AdvancedRdpSettings();
            entry.Advanced = a;
            a.ScreenMode = ParseEnum(ScreenModeCombo, ScreenModeOption.FullScreen);
            a.UseMultiMonitor = MultiMonCheck.IsChecked == true;
            a.SelectedMonitors = SelectedMonitorsBox.Text.Trim();
            a.SmartSizing = SmartSizingCheck.IsChecked == true;
            a.DynamicResolution = DynamicResolutionCheck.IsChecked == true;
            a.DesktopWidth = ParseIntOr(WidthBox.Text, 1920);
            a.DesktopHeight = ParseIntOr(HeightBox.Text, 1080);
            a.ColorDepth = ParseIntOr((ColorDepthCombo.SelectedItem as ComboBoxItem)?.Content as string, 32);

            a.RedirectClipboard = ClipboardCheck.IsChecked == true;
            a.RedirectPrinters = PrintersCheck.IsChecked == true;
            a.RedirectSmartCards = SmartCardsCheck.IsChecked == true;
            a.RedirectPorts = PortsCheck.IsChecked == true;
            a.RedirectPnpDevices = PnpCheck.IsChecked == true;
            a.DevicesToRedirect = DevicesBox.Text.Trim();
            a.RedirectDrives = DrivesCheck.IsChecked == true;
            a.DrivesToRedirect = DrivesBox.Text.Trim();
            a.RedirectWebAuthn = WebAuthnCheck.IsChecked == true;
            a.AudioPlaybackMode = (AudioMode)AudioModeCombo.SelectedIndex;
            a.AudioCapture = (AudioCaptureMode)AudioCaptureCombo.SelectedIndex;

            a.AlternateShell = AlternateShellBox.Text.Trim();
            a.ShellWorkingDirectory = ShellWorkingDirBox.Text.Trim();

            a.NetworkAutoDetect = NetworkAutoDetectCheck.IsChecked == true;
            a.EnableCompression = CompressionCheck.IsChecked == true;
            a.BitmapCaching = BitmapCachingCheck.IsChecked == true;
            a.DesktopBackground = DesktopBackgroundCheck.IsChecked == true;
            a.FontSmoothing = FontSmoothingCheck.IsChecked == true;
            a.DesktopComposition = DesktopCompositionCheck.IsChecked == true;
            a.WindowContentsWhileDragging = WindowDragCheck.IsChecked == true;
            a.Animations = AnimationsCheck.IsChecked == true;
            a.Themes = ThemesCheck.IsChecked == true;
            a.AutoReconnectionEnabled = AutoReconnectCheck.IsChecked == true;

            a.ConnectToAdminSession = AdminSessionCheck.IsChecked == true;
            a.PublicMode = PublicModeCheck.IsChecked == true;
            a.UseGateway = GatewayCheck.IsChecked == true;
            a.GatewayHostname = GatewayHostBox.Text.Trim();
            a.GatewayUsage = (GatewayUsageMethod)GatewayUsageCombo.SelectedIndex;
            a.LoadBalanceInfo = LoadBalanceInfoBox.Text.Trim();
            a.AuthenticationLevel = AuthLevelCombo.SelectedIndex;
            a.EnableCredSspSupport = CredSspCheck.IsChecked == true;
            a.RawExtraLines = RawExtraLinesBox.Text
                .Split(new[] { '\r', '\n' }, System.StringSplitOptions.RemoveEmptyEntries)
                .Select(l => l.Trim())
                .Where(l => l.Length > 0)
                .ToList();
        }

        private void UpdateProxyFieldsEnabled()
        {
            var auth = ProxyAuthCheck.IsChecked == true;
            ProxyUsernameBox.IsEnabled = auth;
            ProxyPasswordBox.IsEnabled = auth;
        }

        // ───────────── Редактор общих прокси ─────────────

        private void ProxyListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            FillProxyEditor(ProxyListBox.SelectedItem as SavedProxy);
        }

        private void FillProxyEditor(SavedProxy p)
        {
            ProxyEditorStatus.Text = string.Empty;
            ProxyEditorPanel.IsEnabled = p != null;
            if (p == null)
            {
                ProxyNameBox.Text = string.Empty;
                ProxyHostBox.Text = string.Empty;
                ProxyPortBox.Text = string.Empty;
                ProxyAuthCheck.IsChecked = false;
                ProxyUsernameBox.Text = string.Empty;
                ProxyPasswordBox.Password = string.Empty;
                UpdateProxyFieldsEnabled();
                return;
            }

            ProxyNameBox.Text = p.Name;
            SelectComboTag(ProxyTypeCombo, p.Type.ToString());
            ProxyHostBox.Text = p.Host;
            ProxyPortBox.Text = p.Port.ToString();
            ProxyAuthCheck.IsChecked = p.RequiresAuthentication;
            ProxyUsernameBox.Text = p.Username;
            ProxyPasswordBox.Password = SecretProtector.Unprotect(p.ProtectedPassword);
            UpdateProxyFieldsEnabled();
        }

        private void AddProxy_Click(object sender, RoutedEventArgs e)
        {
            var p = new SavedProxy { Name = "Новый прокси", Type = ProxyType.Socks5, Port = 1080 };
            ProxyRepository.Add(p); // Changed → список обновится
            ProxyListBox.SelectedItem = ProxyListBox.Items.OfType<SavedProxy>().FirstOrDefault(x => x.Id == p.Id);
            ProxyEditorStatus.Text = "Заполните адрес и нажмите «Сохранить прокси».";
        }

        private void RemoveProxy_Click(object sender, RoutedEventArgs e)
        {
            var p = ProxyListBox.SelectedItem as SavedProxy;
            if (p == null) return;

            var answer = MessageBox.Show(Window.GetWindow(this),
                $"Удалить прокси «{p.Name}»?\nПодключения, которые его используют, сохранят свою копию параметров.",
                "Подтверждение", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;

            ProxyRepository.Remove(p.Id);
        }

        private void SaveProxy_Click(object sender, RoutedEventArgs e)
        {
            var current = ProxyListBox.SelectedItem as SavedProxy;
            if (current == null) return;

            var host = ProxyHostBox.Text.Trim();
            if (host.Length == 0)
            {
                ProxyEditorStatus.Text = "Укажите адрес прокси.";
                return;
            }
            if (!int.TryParse(ProxyPortBox.Text.Trim(), out var port) || port < 1 || port > 65535)
            {
                ProxyEditorStatus.Text = "Порт должен быть числом от 1 до 65535.";
                return;
            }

            var p = current.CloneSaved();
            p.Type = ParseEnum(ProxyTypeCombo, ProxyType.Socks5);
            p.Host = host;
            p.Port = port;
            p.Name = string.IsNullOrWhiteSpace(ProxyNameBox.Text) ? $"{p.Type} {host}:{port}" : ProxyNameBox.Text.Trim();
            p.RequiresAuthentication = ProxyAuthCheck.IsChecked == true;
            p.Username = p.RequiresAuthentication ? ProxyUsernameBox.Text.Trim() : string.Empty;
            p.ProtectedPassword = p.RequiresAuthentication ? SecretProtector.Protect(ProxyPasswordBox.Password) : string.Empty;

            ProxyRepository.Update(p); // Changed → список и выпадающие списки обновятся
            ProxyListBox.SelectedItem = ProxyListBox.Items.OfType<SavedProxy>().FirstOrDefault(x => x.Id == p.Id);
            ProxyEditorStatus.Text = "Сохранено.";
        }

        private void AddEndpoint_Click(object sender, RoutedEventArgs e)
        {
            var ep = new EndpointEntry { Label = "Новый адрес", Host = "host.example.com", Port = 3389 };
            if (_endpoints.Count == 0) ep.IsDefault = true;
            _endpoints.Add(ep);
            EndpointsGrid.SelectedItem = ep;
        }

        private void RemoveEndpoint_Click(object sender, RoutedEventArgs e)
        {
            if (EndpointsGrid.SelectedItem is EndpointEntry ep)
                _endpoints.Remove(ep);
        }

        private void MakeDefaultEndpoint_Click(object sender, RoutedEventArgs e)
        {
            if (EndpointsGrid.SelectedItem is EndpointEntry selected)
            {
                foreach (var ep in _endpoints) ep.IsDefault = false;
                selected.IsDefault = true;
                EndpointsGrid.Items.Refresh();
            }
        }

        private static void SelectComboTag(ComboBox combo, string tag)
        {
            foreach (var obj in combo.Items)
            {
                if (obj is ComboBoxItem item && (string)item.Tag == tag)
                {
                    combo.SelectedItem = item;
                    return;
                }
            }
            if (combo.Items.Count > 0) combo.SelectedIndex = 0;
        }

        private static void SelectComboIndexByContent(ComboBox combo, string content)
        {
            foreach (var obj in combo.Items)
            {
                if (obj is ComboBoxItem item && (item.Content as string) == content)
                {
                    combo.SelectedItem = item;
                    return;
                }
            }
            if (combo.Items.Count > 0) combo.SelectedIndex = 0;
        }

        private static TEnum ParseEnum<TEnum>(ComboBox combo, TEnum fallback) where TEnum : struct
        {
            if (combo.SelectedItem is ComboBoxItem item && item.Tag is string tag &&
                System.Enum.TryParse<TEnum>(tag, out var result))
                return result;
            return fallback;
        }

        private static int ParseIntOr(string text, int fallback) =>
            int.TryParse(text, out var v) ? v : fallback;
    }
}
