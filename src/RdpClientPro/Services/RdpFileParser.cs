using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using RdpClientPro.Models;

namespace RdpClientPro.Services
{
    /// <summary>
    /// Чтение и запись файлов *.rdp (формат "ключ:тип:значение" по одному на строку).
    /// </summary>
    public static class RdpFileParser
    {
        public static Dictionary<string, string> ParseRaw(string filePath)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var rawLine in File.ReadAllLines(filePath, Encoding.Unicode.GetPreamble().SequenceEqual(File.ReadAllBytes(filePath).Take(2)) ? Encoding.Unicode : Encoding.UTF8))
            {
                var line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("//") || line.StartsWith("#")) continue;

                var firstColon = line.IndexOf(':');
                var secondColon = firstColon >= 0 ? line.IndexOf(':', firstColon + 1) : -1;
                if (firstColon < 0 || secondColon < 0) continue;

                var key = line.Substring(0, firstColon).Trim();
                var value = line.Substring(secondColon + 1);
                result[key] = value;
            }
            return result;
        }

        public static ConnectionEntry ToConnectionEntry(Dictionary<string, string> raw, string suggestedName, string importedFrom)
        {
            var entry = new ConnectionEntry
            {
                Name = suggestedName,
                ImportedFrom = importedFrom,
            };

            string host = Get(raw, "full address", string.Empty);
            int port = 3389;
            if (host.Contains(":"))
            {
                var parts = host.Split(':');
                host = parts[0];
                int.TryParse(parts[1], out port);
            }
            if (!string.IsNullOrWhiteSpace(host))
            {
                entry.Endpoints.Add(new EndpointEntry { Label = "Импортировано", Host = host, Port = port, IsDefault = true });
            }

            entry.Username = Get(raw, "username", string.Empty);
            entry.Domain = Get(raw, "domain", string.Empty);

            var adv = entry.Advanced;
            adv.ScreenMode = Get(raw, "screen mode id", "2") == "1" ? ScreenModeOption.Window : ScreenModeOption.FullScreen;
            adv.DesktopWidth = GetInt(raw, "desktopwidth", 1920);
            adv.DesktopHeight = GetInt(raw, "desktopheight", 1080);
            adv.ColorDepth = GetInt(raw, "session bpp", 32);
            adv.UseMultiMonitor = GetInt(raw, "use multimon", 0) == 1;
            adv.SelectedMonitors = Get(raw, "selectedmonitors", string.Empty);
            adv.SmartSizing = GetInt(raw, "smart sizing", 1) == 1;
            adv.DesktopScaleFactor = GetInt(raw, "desktopscalefactor", 100);

            adv.RedirectClipboard = GetInt(raw, "redirectclipboard", 1) == 1;
            adv.RedirectPrinters = GetInt(raw, "redirectprinters", 0) == 1;
            adv.RedirectSmartCards = GetInt(raw, "redirectsmartcards", 0) == 1;
            adv.RedirectPorts = GetInt(raw, "redirectcomports", 0) == 1;
            adv.RedirectDrives = GetInt(raw, "redirectdrives", 0) == 1;
            adv.DrivesToRedirect = Get(raw, "drivestoredirect", string.Empty);
            adv.RedirectPnpDevices = GetInt(raw, "redirectdevices", 0) == 1;
            adv.DevicesToRedirect = Get(raw, "devicestoredirect", string.Empty);
            adv.AudioPlaybackMode = (AudioMode)GetInt(raw, "audiomode", 0);
            adv.AudioCapture = (AudioCaptureMode)GetInt(raw, "audiocapturemode", 0);

            adv.AlternateShell = Get(raw, "alternate shell", string.Empty);
            adv.ShellWorkingDirectory = Get(raw, "shell working directory", string.Empty);

            adv.ConnectionType = GetInt(raw, "connection type", 7);
            adv.NetworkAutoDetect = GetInt(raw, "networkautodetect", 1) == 1;
            adv.BandwidthAutoDetect = GetInt(raw, "bandwidthautodetect", 1) == 1;
            adv.EnableCompression = GetInt(raw, "compression", 1) == 1;
            adv.BitmapCaching = GetInt(raw, "bitmapcachepersistenable", 1) == 1;
            adv.DesktopBackground = GetInt(raw, "disable wallpaper", 1) == 0;
            adv.FontSmoothing = GetInt(raw, "allow font smoothing", 1) == 1;
            adv.DesktopComposition = GetInt(raw, "allow desktop composition", 0) == 1;
            adv.AutoReconnectionEnabled = GetInt(raw, "autoreconnection enabled", 1) == 1;

            adv.ConnectToAdminSession = GetInt(raw, "administrative session", 0) == 1 || GetInt(raw, "connect to console", 0) == 1;
            adv.PublicMode = GetInt(raw, "public mode", 0) == 1;

            adv.UseGateway = GetInt(raw, "gatewayusagemethod", 0) != 0;
            adv.GatewayHostname = Get(raw, "gatewayhostname", string.Empty);
            adv.GatewayUsage = (GatewayUsageMethod)GetInt(raw, "gatewayusagemethod", 0);
            adv.GatewayCredentialsSource = GetInt(raw, "gatewaycredentialssource", 0);
            adv.LoadBalanceInfo = Get(raw, "loadbalanceinfo", string.Empty);
            adv.AuthenticationLevel = GetInt(raw, "authentication level", 2);
            adv.EnableCredSspSupport = GetInt(raw, "enablecredsspsupport", 1) == 1;

            // Всё, что не разобрали явно, но что было в файле — сохраняем как сырые строки,
            // чтобы не терять настройки при импорте/повторном экспорте.
            var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "full address", "username", "domain", "screen mode id", "desktopwidth", "desktopheight",
                "session bpp", "use multimon", "selectedmonitors", "smart sizing", "desktopscalefactor",
                "redirectclipboard", "redirectprinters", "redirectsmartcards", "redirectcomports",
                "redirectdrives", "drivestoredirect", "redirectdevices", "devicestoredirect", "audiomode",
                "audiocapturemode", "alternate shell", "shell working directory", "connection type",
                "networkautodetect", "bandwidthautodetect", "compression", "bitmapcachepersistenable",
                "disable wallpaper", "allow font smoothing", "allow desktop composition",
                "autoreconnection enabled", "administrative session", "connect to console", "public mode",
                "gatewayusagemethod", "gatewayhostname", "gatewaycredentialssource", "loadbalanceinfo",
                "authentication level", "enablecredsspsupport", "password 51",
            };
            foreach (var kvp in raw)
            {
                if (!known.Contains(kvp.Key))
                    adv.RawExtraLines.Add($"{kvp.Key}:s:{kvp.Value}");
            }

            return entry;
        }

        /// <summary>
        /// Строит текст .rdp-файла из записи адресной книги — используется для режима
        /// "внешний mstsc.exe" (fallback) и для экспорта.
        /// </summary>
        /// <summary>
        /// Пароль сюда не включается: для предзаполнения пароля во внешнем mstsc.exe
        /// используется cmdkey (см. Services.RdpLauncher) — это надёжнее самодельной
        /// реализации формата "password 51".
        /// </summary>
        public static string BuildRdpFileContent(ConnectionEntry entry, EndpointEntry endpoint)
        {
            var a = entry.Advanced;
            var sb = new StringBuilder();

            void W(string key, string type, string value) => sb.AppendLine($"{key}:{type}:{value}");

            W("full address", "s", $"{endpoint.Host}:{endpoint.Port}");
            W("username", "s", entry.Username ?? string.Empty);
            if (!string.IsNullOrWhiteSpace(entry.Domain)) W("domain", "s", entry.Domain);

            W("screen mode id", "i", a.ScreenMode == ScreenModeOption.FullScreen ? "2" : "1");
            W("use multimon", "i", a.UseMultiMonitor ? "1" : "0");
            if (!string.IsNullOrWhiteSpace(a.SelectedMonitors)) W("selectedmonitors", "s", a.SelectedMonitors);
            W("desktopwidth", "i", a.DesktopWidth.ToString());
            W("desktopheight", "i", a.DesktopHeight.ToString());
            W("desktopscalefactor", "i", a.DesktopScaleFactor.ToString());
            W("session bpp", "i", a.ColorDepth.ToString());
            W("smart sizing", "i", a.SmartSizing ? "1" : "0");
            W("dynamic resolution", "i", a.DynamicResolution ? "1" : "0");

            W("redirectclipboard", "i", a.RedirectClipboard ? "1" : "0");
            W("redirectprinters", "i", a.RedirectPrinters ? "1" : "0");
            W("redirectsmartcards", "i", a.RedirectSmartCards ? "1" : "0");
            W("redirectcomports", "i", a.RedirectPorts ? "1" : "0");
            W("redirectdrives", "i", a.RedirectDrives ? "1" : "0");
            if (!string.IsNullOrWhiteSpace(a.DrivesToRedirect)) W("drivestoredirect", "s", a.DrivesToRedirect);
            W("redirectdevices", "i", a.RedirectPnpDevices ? "1" : "0");
            if (!string.IsNullOrWhiteSpace(a.DevicesToRedirect)) W("devicestoredirect", "s", a.DevicesToRedirect);
            W("redirectwebauthn", "i", a.RedirectWebAuthn ? "1" : "0");
            W("audiomode", "i", ((int)a.AudioPlaybackMode).ToString());
            W("audiocapturemode", "i", ((int)a.AudioCapture).ToString());

            W("keyboardhook", "i", a.KeyboardHookMode.ToString());

            if (!string.IsNullOrWhiteSpace(a.AlternateShell)) W("alternate shell", "s", a.AlternateShell);
            if (!string.IsNullOrWhiteSpace(a.ShellWorkingDirectory)) W("shell working directory", "s", a.ShellWorkingDirectory);

            W("connection type", "i", a.ConnectionType.ToString());
            W("networkautodetect", "i", a.NetworkAutoDetect ? "1" : "0");
            W("bandwidthautodetect", "i", a.BandwidthAutoDetect ? "1" : "0");
            W("compression", "i", a.EnableCompression ? "1" : "0");
            W("bitmapcachepersistenable", "i", a.BitmapCaching ? "1" : "0");
            W("disable wallpaper", "i", a.DesktopBackground ? "0" : "1");
            W("allow font smoothing", "i", a.FontSmoothing ? "1" : "0");
            W("allow desktop composition", "i", a.DesktopComposition ? "1" : "0");
            W("disable full window drag", "i", a.WindowContentsWhileDragging ? "0" : "1");
            W("disable menu anims", "i", a.Animations ? "0" : "1");
            W("disable themes", "i", a.Themes ? "0" : "1");
            W("autoreconnection enabled", "i", a.AutoReconnectionEnabled ? "1" : "0");

            if (a.ConnectToAdminSession) W("administrative session", "i", "1");
            W("public mode", "i", a.PublicMode ? "1" : "0");
            W("disableremoteappcapscheck", "i", a.DisableRemoteAppCapsCheck ? "1" : "0");

            if (a.UseGateway)
            {
                W("gatewayhostname", "s", a.GatewayHostname);
                W("gatewayusagemethod", "i", ((int)a.GatewayUsage).ToString());
                W("gatewaycredentialssource", "i", a.GatewayCredentialsSource.ToString());
                W("gatewayprofileusagemethod", "i", "1");
            }

            if (!string.IsNullOrWhiteSpace(a.LoadBalanceInfo)) W("loadbalanceinfo", "s", a.LoadBalanceInfo);

            W("authentication level", "i", a.AuthenticationLevel.ToString());
            W("enablecredsspsupport", "i", a.EnableCredSspSupport ? "1" : "0");
            if (a.EnableRdsAadAuth) W("enablerdsaadauth", "i", "1");

            foreach (var rawLine in a.RawExtraLines)
                sb.AppendLine(rawLine);

            return sb.ToString();
        }

        private static string Get(Dictionary<string, string> raw, string key, string def) =>
            raw.TryGetValue(key, out var v) ? v : def;

        private static int GetInt(Dictionary<string, string> raw, string key, int def) =>
            raw.TryGetValue(key, out var v) && int.TryParse(v, out var i) ? i : def;
    }
}
