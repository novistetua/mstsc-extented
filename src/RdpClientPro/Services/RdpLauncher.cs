using System;
using System.Diagnostics;
using System.IO;
using RdpClientPro.Models;

namespace RdpClientPro.Services
{
    public class ResolvedConnection
    {
        public string Server { get; set; }
        public int Port { get; set; }
        public ProxyTunnel Tunnel { get; set; }
        public EndpointEntry Endpoint { get; set; }
    }

    /// <summary>
    /// Готовит параметры подключения: если задан прокси — поднимает локальный туннель
    /// и возвращает адрес localhost, иначе — адрес сервера как есть.
    /// </summary>
    public static class RdpLauncher
    {
        public static ResolvedConnection PrepareConnection(ConnectionEntry entry, EndpointEntry endpoint)
        {
            var result = new ResolvedConnection { Endpoint = endpoint };

            var proxy = ProxyRepository.Resolve(entry);
            if (proxy != null && proxy.IsEnabled)
            {
                var tunnel = new ProxyTunnel(proxy, endpoint.Host, endpoint.Port);
                tunnel.Start();
                result.Tunnel = tunnel;
                result.Server = "127.0.0.1";
                result.Port = tunnel.LocalPort;
            }
            else
            {
                result.Server = endpoint.Host;
                result.Port = endpoint.Port;
            }

            return result;
        }

        /// <summary>
        /// Режим совместимости: сгенерировать .rdp-файл и открыть его штатным mstsc.exe.
        /// Пароль во внешний mstsc передаётся не через файл, а через временную запись
        /// в Credential Manager (cmdkey) — так его не нужно хранить в .rdp в открытом виде.
        /// Внимание: прокси (SOCKS5/HTTP) в этом режиме не поддерживается — mstsc.exe
        /// не умеет ходить через прокси, прокси работает только во встроенном режиме.
        /// </summary>
        public static void LaunchExternalMstsc(ConnectionEntry entry, EndpointEntry endpoint, string plainPassword)
        {
            bool credentialStored = false;
            try
            {
                if (!string.IsNullOrEmpty(plainPassword))
                {
                    var target = $"TERMSRV/{endpoint.Host}";
                    var user = string.IsNullOrWhiteSpace(entry.Domain) ? entry.Username : $"{entry.Domain}\\{entry.Username}";
                    RunCmdKey($"/generic:{target} /user:{user} /pass:{plainPassword}");
                    credentialStored = true;
                }

                var rdpContent = RdpFileParser.BuildRdpFileContent(entry, endpoint);
                var tempFile = Path.Combine(Path.GetTempPath(), $"rdpclientpro-{Guid.NewGuid():N}.rdp");
                File.WriteAllText(tempFile, rdpContent);

                var psi = new ProcessStartInfo("mstsc.exe", $"\"{tempFile}\"")
                {
                    UseShellExecute = true,
                };
                var process = Process.Start(psi);

                // Подчищаем временный .rdp-файл и сохранённую учётку после завершения mstsc,
                // в отдельном потоке, чтобы не блокировать UI.
                if (process != null)
                {
                    var hostForCleanup = endpoint.Host;
                    System.Threading.Tasks.Task.Run(() =>
                    {
                        try { process.WaitForExit(); } catch { }
                        try { File.Delete(tempFile); } catch { }
                        if (credentialStored)
                        {
                            try { RunCmdKey($"/delete:TERMSRV/{hostForCleanup}"); } catch { }
                        }
                    });
                }
            }
            catch
            {
                if (credentialStored)
                {
                    try { RunCmdKey($"/delete:TERMSRV/{endpoint.Host}"); } catch { }
                }
                throw;
            }
        }

        private static void RunCmdKey(string arguments)
        {
            var psi = new ProcessStartInfo("cmdkey.exe", arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            using (var p = Process.Start(psi))
            {
                p.WaitForExit(5000);
            }
        }
    }
}
