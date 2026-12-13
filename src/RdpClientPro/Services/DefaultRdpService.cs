using System;
using System.IO;
using RdpClientPro.Models;

namespace RdpClientPro.Services
{
    /// <summary>
    /// Штатный mstsc.exe после каждого подключения обновляет файл
    /// %USERPROFILE%\Documents\Default.rdp — туда он пишет последние использованные
    /// настройки экрана/ресурсов (это тот же файл, который открывается, если просто
    /// запустить mstsc.exe без параметров и нажать "Show Options"). Берём его как
    /// отправную точку для НОВЫХ (ещё не сохранённых в нашей адресной книге)
    /// подключений — так "быстрое подключение" по умолчанию ведёт себя как привычный
    /// mstsc, а не как придуманные нами дефолты.
    /// </summary>
    public static class DefaultRdpService
    {
        public static string DefaultRdpPath =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Default.rdp");

        public static AdvancedRdpSettings LoadDefaultsOrNull()
        {
            try
            {
                if (!File.Exists(DefaultRdpPath)) return null;
                var raw = RdpFileParser.ParseRaw(DefaultRdpPath);
                if (raw.Count == 0) return null;

                var temp = RdpFileParser.ToConnectionEntry(raw, "Default.rdp", "mstsc Default.rdp");
                return temp.Advanced;
            }
            catch
            {
                // Файла нет, он повреждён, либо недоступен — просто работаем со своими дефолтами.
                return null;
            }
        }

        /// <summary>Логин/домен из Default.rdp, если там есть (mstsc их тоже туда пишет).</summary>
        public static (string Username, string Domain) LoadLastCredentialsOrEmpty()
        {
            try
            {
                if (!File.Exists(DefaultRdpPath)) return (string.Empty, string.Empty);
                var raw = RdpFileParser.ParseRaw(DefaultRdpPath);
                raw.TryGetValue("username", out var username);
                raw.TryGetValue("domain", out var domain);
                return (username ?? string.Empty, domain ?? string.Empty);
            }
            catch
            {
                return (string.Empty, string.Empty);
            }
        }
    }
}
