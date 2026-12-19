using System;
using System.IO;

namespace RdpClientPro.Services
{
    /// <summary>
    /// Программа полностью портативная: адресная книга и настройки хранятся в подпапке
    /// рядом с exe (а не в %AppData%), чтобы всю папку можно было носить на флешке и
    /// переносить между компьютерами без потери данных.
    /// </summary>
    public static class AppPaths
    {
        public static string DataDirectory
        {
            get
            {
                var dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        public static string AddressBookFile => Path.Combine(DataDirectory, "addressbook.json");

        public static string SettingsFile => Path.Combine(DataDirectory, "settings.json");

        public static string ProxiesFile => Path.Combine(DataDirectory, "proxies.json");

        public static string CrashLogFile => Path.Combine(DataDirectory, "crash.log");
    }
}
