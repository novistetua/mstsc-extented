using System;
using System.IO;
using Newtonsoft.Json;
using RdpClientPro.Models;

namespace RdpClientPro.Services
{
    public class AppSettingsStore
    {
        private readonly string _path = AppPaths.SettingsFile;

        public AppSettings Load()
        {
            if (!File.Exists(_path)) return new AppSettings();
            try
            {
                var json = File.ReadAllText(_path);
                return JsonConvert.DeserializeObject<AppSettings>(json) ?? new AppSettings();
            }
            catch
            {
                return new AppSettings();
            }
        }

        public void Save(AppSettings settings)
        {
            try
            {
                var json = JsonConvert.SerializeObject(settings, Formatting.Indented);
                var tmp = _path + ".tmp";
                File.WriteAllText(tmp, json);
                if (File.Exists(_path)) File.Delete(_path);
                File.Move(tmp, _path);
            }
            catch
            {
                // настройки окна — не критично, если не сохранились в этот раз
            }
        }
    }
}
