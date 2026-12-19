using System;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using AxMSTSCLib;
using RdpClientPro.Models;
using RdpClientPro.Services;

namespace RdpClientPro.Views
{
    /// <summary>
    /// Окно одной RDP-сессии. Встраивает настоящий RDP ActiveX-контрол (тот же, что
    /// использует сам mstsc.exe), поэтому картинка удалённого рабочего стола визуально
    /// идентична штатному клиенту — отличается только оформление рамки окна/панели сверху.
    /// </summary>
    public partial class RdpSessionWindow : Window
    {
        private readonly ConnectionEntry _entry;
        private AxMsRdpClient9NotSafeForScripting _rdp;
        private ProxyTunnel _tunnel;
        private bool _isFullScreen;

        public RdpSessionWindow(ConnectionEntry entry)
        {
            InitializeComponent();
            _entry = entry;
            TitleText.Text = $"{entry.Name} — подключение...";
            Title = entry.Name;

            Loaded += async (_, __) =>
            {
                ApplyInitialScreenMode();
                await ConnectFlowAsync();
            };
        }

        /// <summary>
        /// Режим «Окно» (по умолчанию) — окно подгоняется под заданное разрешение рабочего стола
        /// (1366x768 по умолчанию), «Полный экран» — окно сразу разворачивается на весь экран.
        /// </summary>
        private void ApplyInitialScreenMode()
        {
            var a = _entry.Advanced ?? new AdvancedRdpSettings();
            if (a.ScreenMode == ScreenModeOption.FullScreen)
            {
                SetFullScreen(true);
                return;
            }

            try
            {
                UpdateLayout();
                var source = PresentationSource.FromVisual(this);
                var scaleX = source?.CompositionTarget?.TransformFromDevice.M11 ?? 1.0;
                var scaleY = source?.CompositionTarget?.TransformFromDevice.M22 ?? 1.0;

                var extraW = a.DesktopWidth * scaleX - RdpHost.ActualWidth;
                var extraH = a.DesktopHeight * scaleY - RdpHost.ActualHeight;

                var area = SystemParameters.WorkArea;
                Width = Math.Max(MinWidth, Math.Min(Width + extraW, area.Width));
                Height = Math.Max(MinHeight, Math.Min(Height + extraH, area.Height));
                Left = area.Left + (area.Width - Width) / 2;
                Top = area.Top + (area.Height - Height) / 2;
            }
            catch
            {
                // Подгонка размера — косметика: при любой ошибке остаётся размер окна по умолчанию.
            }
        }

        private async System.Threading.Tasks.Task ConnectFlowAsync()
        {
            try
            {
                var endpoint = await ResolveEndpointAsync();
                if (endpoint == null)
                {
                    SetStatus("Не удалось выбрать адрес подключения (ни один сервер не ответил).");
                    return;
                }

                var resolved = RdpLauncher.PrepareConnection(_entry, endpoint);
                _tunnel = resolved.Tunnel;

                CreateAndConnect(resolved.Server, resolved.Port, endpoint.Host);
            }
            catch (Exception ex)
            {
                SetStatus("Ошибка подготовки подключения: " + ex.Message);
            }
        }

        private async System.Threading.Tasks.Task<EndpointEntry> ResolveEndpointAsync()
        {
            if (_entry.Endpoints.Count == 0) return null;
            if (_entry.Endpoints.Count == 1) return _entry.Endpoints[0];

            if (_entry.SelectionMode == EndpointSelectionMode.Manual)
            {
                var picker = new EndpointPickerDialog(_entry.Endpoints) { Owner = this };
                return picker.ShowDialog() == true ? picker.SelectedEndpoint : null;
            }

            var progress = new Progress<string>(SetStatus);
            return await EndpointSelector.ResolveAsync(_entry, progress);
        }

        private void CreateAndConnect(string server, int port, string displayHost)
        {
            _rdp = new AxMsRdpClient9NotSafeForScripting();
            ((System.ComponentModel.ISupportInitialize)_rdp).BeginInit();

            // Подписываемся на события ДО того, как контрол получит родительское окно:
            // RdpHost (WindowsFormsHost) к этому моменту уже имеет свой HWND (мы здесь
            // вызваны из Loaded самого окна), поэтому присвоение RdpHost.Child = _rdp
            // может СИНХРОННО создать нативный handle контрола и сразу поднять
            // HandleCreated — если подписаться на событие позже (как было раньше),
            // оно просто пролетает мимо, Connect() никогда не вызывается, и окно
            // вечно висит на "подключение...". Поэтому: сначала обработчики, потом
            // парентинг, а сам Connect() вызываем безусловно через Dispatcher сразу
            // после EndInit(), не полагаясь на HandleCreated вообще.
            _rdp.OnConnecting += (s, e) => SetStatus("Устанавливаю соединение...");
            _rdp.OnConnected += (s, e) => SetStatus("Соединение установлено, аутентификация...");
            _rdp.OnLoginComplete += (s, e) =>
            {
                SetStatus("Подключено к " + displayHost);
                Dispatcher.Invoke(() => StatusOverlay.Visibility = Visibility.Collapsed);
            };
            _rdp.OnDisconnected += (s, e) =>
            {
                var reason = e.discReason;
                SetStatus($"Отключено (код {reason}).");
                Dispatcher.Invoke(() => StatusOverlay.Visibility = Visibility.Visible);
            };
            _rdp.OnFatalError += (s, e) => SetStatus("Критическая ошибка RDP: код " + e.errorCode);
            _rdp.OnWarning += (s, e) => SetStatus("Предупреждение RDP: код " + e.warningCode);

            RdpHost.Child = _rdp;
            ((System.ComponentModel.ISupportInitialize)_rdp).EndInit();

            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, (Action)(() => Connect(server, port)));
        }

        private void Connect(string server, int port)
        {
            var entry = _entry;
            var a = entry.Advanced ?? new AdvancedRdpSettings();

            _rdp.Server = server;
            if (!string.IsNullOrWhiteSpace(entry.Domain)) _rdp.Domain = entry.Domain;
            if (!string.IsNullOrWhiteSpace(entry.Username)) _rdp.UserName = entry.Username;

            _rdp.DesktopWidth = a.DesktopWidth;
            _rdp.DesktopHeight = a.DesktopHeight;
            _rdp.ColorDepth = a.ColorDepth;

            // "Сырой" COM-объект контрола — через него берём AdvancedSettings/TransportSettings/
            // ClearTextPassword по имени (reflection/IDispatch), не завязываясь на то, какая именно
            // версия интерфейса (AdvancedSettings2..9) сгенерирована из mstscax.dll на машине сборки.
            var ocx = _rdp.GetOcx();
            object advanced = ComReflectionHelper.TryGet(ocx, "AdvancedSettings9")
                               ?? ComReflectionHelper.TryGet(ocx, "AdvancedSettings8")
                               ?? ComReflectionHelper.TryGet(ocx, "AdvancedSettings7")
                               ?? ComReflectionHelper.TryGet(ocx, "AdvancedSettings2")
                               ?? ComReflectionHelper.TryGet(ocx, "AdvancedSettings");

            // Порт сервера (отличается от 3389, когда идём через локальный прокси-туннель).
            ComReflectionHelper.TrySet(advanced, "RDPPort", port);
            ComReflectionHelper.TrySet(advanced, "SmartSizing", a.SmartSizing);
            ComReflectionHelper.TrySet(advanced, "Compress", a.EnableCompression);
            ComReflectionHelper.TrySet(advanced, "BitmapPersistence", a.BitmapCaching);
            ComReflectionHelper.TrySet(advanced, "DisplayConnectionBar", false); // своя панель сверху
            ComReflectionHelper.TrySet(advanced, "EnableAutoReconnect", a.AutoReconnectionEnabled);
            ComReflectionHelper.TrySet(advanced, "MaxReconnectAttempts", a.AutoReconnectMaxAttempts);
            ComReflectionHelper.TrySet(advanced, "ConnectToServerConsole", a.ConnectToAdminSession);
            ComReflectionHelper.TrySet(advanced, "PublicMode", a.PublicMode);
            ComReflectionHelper.TrySet(advanced, "NetworkConnectionType", a.ConnectionType);
            ComReflectionHelper.TrySet(advanced, "AuthenticationLevel", a.AuthenticationLevel);
            ComReflectionHelper.TrySet(advanced, "EnableCredSspSupport", a.EnableCredSspSupport);
            ComReflectionHelper.TrySet(advanced, "RedirectDrives", a.RedirectDrives);
            ComReflectionHelper.TrySet(advanced, "RedirectPrinters", a.RedirectPrinters);
            ComReflectionHelper.TrySet(advanced, "RedirectSmartCards", a.RedirectSmartCards);
            ComReflectionHelper.TrySet(advanced, "RedirectPorts", a.RedirectPorts);
            ComReflectionHelper.TrySet(advanced, "RedirectClipboard", a.RedirectClipboard);
            ComReflectionHelper.TrySet(advanced, "RedirectDevices", a.RedirectPnpDevices);
            ComReflectionHelper.TrySet(advanced, "RedirectPOSDevices", a.RedirectPOSDevices);
            ComReflectionHelper.TrySet(advanced, "AudioRedirectionMode", (int)a.AudioPlaybackMode);
            ComReflectionHelper.TrySet(advanced, "AudioCaptureRedirectionMode", (int)a.AudioCapture);
            ComReflectionHelper.TrySet(advanced, "DisableWallpaper", !a.DesktopBackground);
            ComReflectionHelper.TrySet(advanced, "AllowFontSmoothing", a.FontSmoothing);
            ComReflectionHelper.TrySet(advanced, "AllowDesktopComposition", a.DesktopComposition);
            ComReflectionHelper.TrySet(advanced, "DisableFullWindowDrag", !a.WindowContentsWhileDragging);
            ComReflectionHelper.TrySet(advanced, "DisableMenuAnims", !a.Animations);
            ComReflectionHelper.TrySet(advanced, "DisableThemes", !a.Themes);
            ComReflectionHelper.TrySet(advanced, "BandwidthDetection", a.BandwidthAutoDetect);
            ComReflectionHelper.TrySet(advanced, "keyboardHookMode", a.KeyboardHookMode);

            if (!string.IsNullOrWhiteSpace(a.AlternateShell)) ComReflectionHelper.TrySet(advanced, "AlternateShell", a.AlternateShell);
            if (!string.IsNullOrWhiteSpace(a.ShellWorkingDirectory)) ComReflectionHelper.TrySet(advanced, "ShellWorkingDirectory", a.ShellWorkingDirectory);
            if (!string.IsNullOrWhiteSpace(a.DrivesToRedirect)) ComReflectionHelper.TrySet(advanced, "DrivesToRedirect", a.DrivesToRedirect);
            if (!string.IsNullOrWhiteSpace(a.LoadBalanceInfo)) ComReflectionHelper.TrySet(advanced, "LoadBalanceInfo", a.LoadBalanceInfo);

            if (a.UseGateway && !string.IsNullOrWhiteSpace(a.GatewayHostname))
            {
                var tsg = ComReflectionHelper.TryGet(ocx, "TransportSettings")
                          ?? ComReflectionHelper.TryGet(ocx, "TransportSettings2");
                ComReflectionHelper.TrySet(tsg, "GatewayIsSupported", true);
                ComReflectionHelper.TrySet(advanced, "GatewayUsageMethod", (int)a.GatewayUsage);
                ComReflectionHelper.TrySet(advanced, "GatewayHostname", a.GatewayHostname);
                ComReflectionHelper.TrySet(advanced, "GatewayCredsSource", a.GatewayCredentialsSource);
                ComReflectionHelper.TrySet(advanced, "GatewayUseSameCredentials", a.GatewayCredentialsShared);
            }

            if (a.UseMultiMonitor) ComReflectionHelper.TrySet(advanced, "ConnectToAdministerServer", false);

            foreach (var rawLine in a.RawExtraLines)
            {
                var parts = rawLine.Split(new[] { ':' }, 3);
                if (parts.Length == 3)
                    ComReflectionHelper.TrySet(advanced, parts[0], parts[2]);
            }

            // Пароль — через ненаписываемое в скрипты свойство ClearTextPassword,
            // получаем "сырой" COM-объект через GetOcx(), т.к. это свойство не входит
            // в "безопасный для скрипта" интерфейс, которым типизирован AdvancedSettings2.
            var plainPassword = SecretProtector.Unprotect(entry.ProtectedPassword);
            if (!string.IsNullOrEmpty(plainPassword))
            {
                ComReflectionHelper.TrySet(ocx, "ClearTextPassword", plainPassword);
            }

            try
            {
                _rdp.Connect();
            }
            catch (Exception ex)
            {
                SetStatus("Не удалось начать подключение: " + ex.Message);
            }
        }

        private void SetStatus(string text)
        {
            Dispatcher.Invoke(() =>
            {
                StatusBarText.Text = text;
                StatusOverlay.Text = text;
            });
        }

        private void FullScreenButton_Click(object sender, RoutedEventArgs e)
        {
            SetFullScreen(!_isFullScreen);
        }

        private void SetFullScreen(bool fullScreen)
        {
            _isFullScreen = fullScreen;
            if (_isFullScreen)
            {
                WindowStyle = WindowStyle.None;
                WindowState = WindowState.Maximized;
                Topmost = true;
            }
            else
            {
                WindowStyle = WindowStyle.SingleBorderWindow;
                WindowState = WindowState.Normal;
                Topmost = false;
            }
        }

        private void DisconnectButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            try { ComReflectionHelper.TryCall(_rdp, "Disconnect"); } catch { }
            try { _tunnel?.Dispose(); } catch { }
        }
    }
}
