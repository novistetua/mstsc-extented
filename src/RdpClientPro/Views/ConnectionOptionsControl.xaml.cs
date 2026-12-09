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

        public ConnectionOptionsControl()
        {
            InitializeComponent();
            EndpointsGrid.ItemsSource = _endpoints;
            ProxyTypeCombo.SelectionChanged += (_, __) => UpdateProxyFieldsEnabled();
        }

        public void LoadEntry(ConnectionEntry entry, string plainPassword, string plainProxyPassword)
        {
            _endpoints.Clear();
            foreach (var ep in entry.Endpoints) _endpoints.Add(ep.Clone());

            SelectComboTag(SelectionModeCombo, entry.SelectionMode.ToString());

            DomainBox.Text = entry.Domain;
            UsernameBox.Text = entry.Username;
            PasswordBox.Password = plainPassword ?? string.Empty;

            var proxy = entry.Proxy ?? new ProxySettings();
            SelectComboTag(ProxyTypeCombo, proxy.Type.ToString());
            ProxyHostBox.Text = proxy.Host;
            ProxyPortBox.Text = proxy.Port.ToString();
            ProxyAuthCheck.IsChecked = proxy.RequiresAuthentication;
            ProxyUsernameBox.Text = proxy.Username;
            ProxyPasswordBox.Password = plainProxyPassword ?? string.Empty;
            UpdateProxyFieldsEnabled();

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

            entry.Proxy = entry.Proxy ?? new ProxySettings();
            entry.Proxy.Type = ParseEnum(ProxyTypeCombo, ProxyType.None);
            entry.Proxy.Host = ProxyHostBox.Text.Trim();
            int.TryParse(ProxyPortBox.Text.Trim(), out var proxyPort);
            entry.Proxy.Port = proxyPort == 0 ? 1080 : proxyPort;
            entry.Proxy.RequiresAuthentication = ProxyAuthCheck.IsChecked == true;
            entry.Proxy.Username = ProxyUsernameBox.Text.Trim();
            plainProxyPassword = ProxyPasswordBox.Password;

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
            var enabled = (ProxyTypeCombo.SelectedItem as ComboBoxItem)?.Tag as string != "None";
            ProxyFieldsGrid.IsEnabled = enabled;
            ProxyAuthCheck.IsEnabled = enabled;
            ProxyUsernameBox.IsEnabled = enabled;
            ProxyPasswordBox.IsEnabled = enabled;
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
