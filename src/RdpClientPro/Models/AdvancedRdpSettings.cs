using System.Collections.Generic;

namespace RdpClientPro.Models
{
    public enum ScreenModeOption { Window = 1, FullScreen = 2 }

    public enum GatewayUsageMethod { DoNotUse = 0, Always = 1, IfDirectFails = 2 }

    public enum AudioMode { PlayLocally = 0, PlayOnRemote = 1, DoNotPlay = 2 }

    public enum AudioCaptureMode { DoNotRecord = 0, Record = 1 }

    /// <summary>
    /// Опции, которые обычно встречаются в *.rdp-файлах, но не выведены в UI штатного mstsc.exe
    /// (или спрятаны за "Show Options"). Структурированы там, где это оправдано; то, что сюда
    /// не поместилось, можно добавить вручную через RawExtraLines (ключ:тип:значение, как в .rdp).
    /// </summary>
    public class AdvancedRdpSettings
    {
        // --- Экран ---
        public ScreenModeOption ScreenMode { get; set; } = ScreenModeOption.FullScreen;
        public bool UseMultiMonitor { get; set; }
        public string SelectedMonitors { get; set; } = string.Empty; // "0,1,2" как в .rdp (selectedmonitors)
        public bool SmartSizing { get; set; } = true;
        public bool DynamicResolution { get; set; } = true;
        public int DesktopWidth { get; set; } = 1920;
        public int DesktopHeight { get; set; } = 1080;
        public int ColorDepth { get; set; } = 32; // session bpp
        public int DesktopScaleFactor { get; set; } = 100;

        // --- Локальные ресурсы / перенаправление ---
        public bool RedirectClipboard { get; set; } = true;
        public bool RedirectPrinters { get; set; }
        public bool RedirectSmartCards { get; set; }
        public bool RedirectPorts { get; set; }
        public bool RedirectDrives { get; set; }
        public string DrivesToRedirect { get; set; } = string.Empty; // drivestoredirect, "C:;D:" или "*"
        public bool RedirectPnpDevices { get; set; }
        public string DevicesToRedirect { get; set; } = string.Empty; // devicestoredirect
        public bool RedirectWebAuthn { get; set; } = true; // redirectwebauthn
        public bool RedirectPOSDevices { get; set; }

        public AudioMode AudioPlaybackMode { get; set; } = AudioMode.PlayLocally;
        public AudioCaptureMode AudioCapture { get; set; } = AudioCaptureMode.DoNotRecord;
        public bool RedirectLocationService { get; set; }

        // --- Локальные устройства ввода ---
        public int KeyboardHookMode { get; set; } = 1; // keyboardhook: 0 - локально, 1 - на удалённом ПК, 2 - только в полноэкранном
        public bool ApplyWindowsKeyCombinationsRemotely { get; set; } = true;

        // --- Запуск программы (Alternate shell) ---
        public string AlternateShell { get; set; } = string.Empty;
        public string ShellWorkingDirectory { get; set; } = string.Empty;

        // --- Производительность / Experience ---
        public int ConnectionType { get; set; } = 7; // networkautodetect/connection type, 7 = авто
        public bool NetworkAutoDetect { get; set; } = true;
        public bool BandwidthAutoDetect { get; set; } = true;
        public bool EnableCompression { get; set; } = true;
        public bool BitmapCaching { get; set; } = true;
        public bool DesktopBackground { get; set; }
        public bool FontSmoothing { get; set; } = true;
        public bool DesktopComposition { get; set; }
        public bool WindowContentsWhileDragging { get; set; }
        public bool Animations { get; set; }
        public bool Themes { get; set; } = true;
        public bool AutoReconnectionEnabled { get; set; } = true;
        public int AutoReconnectMaxAttempts { get; set; } = 20;

        // --- Admin / консоль / public mode ---
        public bool ConnectToAdminSession { get; set; } // /admin (console)
        public bool PublicMode { get; set; }
        public bool DisableRemoteAppCapsCheck { get; set; }

        // --- Удалённый шлюз (RD Gateway) ---
        public bool UseGateway { get; set; }
        public string GatewayHostname { get; set; } = string.Empty;
        public GatewayUsageMethod GatewayUsage { get; set; } = GatewayUsageMethod.IfDirectFails;
        public int GatewayCredentialsSource { get; set; } = 0; // 0 = как для RDP, 4 = попросить
        public bool GatewayCredentialsShared { get; set; } = true;

        // --- Балансировка нагрузки / ферма ---
        public string LoadBalanceInfo { get; set; } = string.Empty;

        // --- Безопасность ---
        public int AuthenticationLevel { get; set; } = 2; // authentication level, 2 = предупреждать
        public bool EnableCredSspSupport { get; set; } = true;
        public bool EnableRdsAadAuth { get; set; }

        /// <summary>
        /// Произвольные дополнительные строки в формате .rdp ("ключ:тип:значение"),
        /// которые пишутся как есть в сгенерированный .rdp-файл / применяются к ActiveX,
        /// если для них не нашлось отдельного поля в UI.
        /// </summary>
        public List<string> RawExtraLines { get; set; } = new List<string>();

        public AdvancedRdpSettings Clone()
        {
            var clone = (AdvancedRdpSettings)MemberwiseClone();
            clone.RawExtraLines = new List<string>(RawExtraLines);
            return clone;
        }
    }
}
