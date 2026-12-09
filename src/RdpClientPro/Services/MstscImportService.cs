using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using RdpClientPro.Models;

namespace RdpClientPro.Services
{
    public class ImportCandidate
    {
        public string Source { get; set; } = string.Empty; // "MRU" | "Credential Manager" | "RDP-файл"
        public string DisplayName { get; set; } = string.Empty;
        public string Detail { get; set; } = string.Empty;
        public ConnectionEntry Entry { get; set; }
        public bool Selected { get; set; } = true;
    }

    /// <summary>
    /// Импорт того, что уже "знает" штатный mstsc.exe о текущем пользователе:
    ///  - MRU-список последних подключений (реестр);
    ///  - сохранённые сервера с подсказкой логина (реестр);
    ///  - сохранённые учётные данные Credential Manager (TERMSRV/host) — читаются
    ///    через официальный Windows API CredEnumerate для ТЕКУЩЕГО пользователя,
    ///    так же, как это делает сам mstsc.exe при повторном подключении;
    ///  - файлы *.rdp в типовых папках пользователя.
    /// Никакого извлечения чужих секретов или обхода защиты Windows здесь нет.
    /// </summary>
    public static class MstscImportService
    {
        private const string ServersKey = @"Software\Microsoft\Terminal Server Client\Servers";
        private const string DefaultKey = @"Software\Microsoft\Terminal Server Client\Default";

        public static List<ImportCandidate> ScanAll(bool includeMru, bool includeCredentials, bool includeRdpFiles)
        {
            var result = new List<ImportCandidate>();
            if (includeMru) result.AddRange(ScanMru());
            if (includeCredentials) result.AddRange(ScanCredentialManager());
            if (includeRdpFiles) result.AddRange(ScanRdpFiles());
            return result;
        }

        // ---------- MRU / сохранённые сервера ----------

        public static List<ImportCandidate> ScanMru()
        {
            var list = new List<ImportCandidate>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                using (var serversKey = Registry.CurrentUser.OpenSubKey(ServersKey))
                {
                    if (serversKey != null)
                    {
                        foreach (var hostKeyName in serversKey.GetSubKeyNames())
                        {
                            using (var hostKey = serversKey.OpenSubKey(hostKeyName))
                            {
                                var usernameHint = hostKey?.GetValue("UsernameHint") as string ?? string.Empty;
                                if (!seen.Add(hostKeyName)) continue;

                                var entry = new ConnectionEntry
                                {
                                    Name = hostKeyName,
                                    Username = usernameHint,
                                    ImportedFrom = "mstsc: сохранённые сервера",
                                };
                                entry.Endpoints.Add(new EndpointEntry { Label = "Импортировано", Host = hostKeyName, Port = 3389, IsDefault = true });

                                list.Add(new ImportCandidate
                                {
                                    Source = "Сохранённые сервера mstsc",
                                    DisplayName = hostKeyName,
                                    Detail = string.IsNullOrEmpty(usernameHint) ? "без логина" : $"логин: {usernameHint}",
                                    Entry = entry,
                                });
                            }
                        }
                    }
                }
            }
            catch (Exception) { /* реестр недоступен — просто ничего не находим */ }

            try
            {
                using (var defaultKey = Registry.CurrentUser.OpenSubKey(DefaultKey))
                {
                    if (defaultKey != null)
                    {
                        for (int i = 0; i < 10; i++)
                        {
                            var val = defaultKey.GetValue("MRU" + i) as string;
                            if (string.IsNullOrWhiteSpace(val)) continue;

                            var host = val.Trim();
                            if (!seen.Add(host)) continue;

                            var entry = new ConnectionEntry
                            {
                                Name = host,
                                ImportedFrom = "mstsc: MRU",
                            };
                            entry.Endpoints.Add(new EndpointEntry { Label = "Импортировано", Host = host, Port = 3389, IsDefault = true });

                            list.Add(new ImportCandidate
                            {
                                Source = "Последние подключения (MRU)",
                                DisplayName = host,
                                Detail = $"MRU{i}",
                                Entry = entry,
                            });
                        }
                    }
                }
            }
            catch (Exception) { /* ignore */ }

            return list;
        }

        // ---------- Credential Manager (TERMSRV/*) ----------

        public static List<ImportCandidate> ScanCredentialManager()
        {
            var list = new List<ImportCandidate>();
            IntPtr pCredentials = IntPtr.Zero;
            try
            {
                if (!CredEnumerate("TERMSRV/*", 0, out int count, out pCredentials))
                    return list;

                var credPtrs = new IntPtr[count];
                Marshal.Copy(pCredentials, credPtrs, 0, count);

                foreach (var ptr in credPtrs)
                {
                    var cred = Marshal.PtrToStructure<CREDENTIAL>(ptr);
                    var target = cred.TargetName ?? string.Empty;
                    if (!target.StartsWith("TERMSRV/", StringComparison.OrdinalIgnoreCase)) continue;

                    var host = target.Substring("TERMSRV/".Length);
                    var username = cred.UserName ?? string.Empty;

                    var entry = new ConnectionEntry
                    {
                        Name = host,
                        Username = username,
                        ImportedFrom = "Credential Manager",
                    };
                    entry.Endpoints.Add(new EndpointEntry { Label = "Импортировано", Host = host, Port = 3389, IsDefault = true });

                    // Пароль, который CredRead/CredEnumerate вернул для ТЕКУЩЕГО пользователя,
                    // Windows уже расшифровала сама (это официальное поведение API) — далее
                    // храним его зашифрованным уже нашим DPAPI-слоем, не в открытом виде.
                    string password = ExtractPassword(cred);
                    if (!string.IsNullOrEmpty(password))
                        entry.ProtectedPassword = SecretProtector.Protect(password);

                    list.Add(new ImportCandidate
                    {
                        Source = "Сохранённые учётные данные (Credential Manager)",
                        DisplayName = host,
                        Detail = string.IsNullOrEmpty(username) ? "без логина" : $"логин: {username}",
                        Entry = entry,
                    });
                }
            }
            catch (Exception) { /* ignore */ }
            finally
            {
                if (pCredentials != IntPtr.Zero) CredFree(pCredentials);
            }
            return list;
        }

        private static string ExtractPassword(CREDENTIAL cred)
        {
            if (cred.CredentialBlob == IntPtr.Zero || cred.CredentialBlobSize == 0) return string.Empty;
            var bytes = new byte[cred.CredentialBlobSize];
            Marshal.Copy(cred.CredentialBlob, bytes, 0, (int)cred.CredentialBlobSize);
            // CredentialBlob для DOMAIN_PASSWORD / GENERIC хранится как UTF-16LE без завершающего нуля.
            var s = Encoding.Unicode.GetString(bytes);
            return s.TrimEnd('\0');
        }

        // ---------- *.rdp файлы на диске ----------

        public static List<ImportCandidate> ScanRdpFiles()
        {
            var list = new List<ImportCandidate>();
            var folders = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) is string up ? Path.Combine(up, "Downloads") : null,
            }.Where(f => !string.IsNullOrEmpty(f) && Directory.Exists(f));

            foreach (var folder in folders)
            {
                IEnumerable<string> files;
                try { files = Directory.EnumerateFiles(folder, "*.rdp", SearchOption.TopDirectoryOnly); }
                catch { continue; }

                foreach (var file in files)
                {
                    try
                    {
                        var raw = RdpFileParser.ParseRaw(file);
                        var name = Path.GetFileNameWithoutExtension(file);
                        var entry = RdpFileParser.ToConnectionEntry(raw, name, $"Файл: {file}");
                        list.Add(new ImportCandidate
                        {
                            Source = "Файлы *.rdp",
                            DisplayName = name,
                            Detail = file,
                            Entry = entry,
                        });
                    }
                    catch { /* пропускаем битые/нечитаемые файлы */ }
                }
            }
            return list;
        }

        #region Win32 Credential Manager interop

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct CREDENTIAL
        {
            public uint Flags;
            public uint Type;
            public string TargetName;
            public string Comment;
            public long LastWritten;
            public uint CredentialBlobSize;
            public IntPtr CredentialBlob;
            public uint Persist;
            public uint AttributeCount;
            public IntPtr Attributes;
            public string TargetAlias;
            public string UserName;
        }

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CredEnumerate(string filter, int flags, out int count, out IntPtr pCredentials);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern void CredFree(IntPtr buffer);

        #endregion
    }
}
