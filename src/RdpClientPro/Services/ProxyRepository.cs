using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using RdpClientPro.Models;

namespace RdpClientPro.Services
{
    /// <summary>
    /// Общий список сохранённых прокси (Data\proxies.json рядом с exe, как и остальные данные).
    /// Один экземпляр на всё приложение: окно подключения, вкладка «Прокси» и выпадающий список
    /// рядом с кнопкой «Подключиться» показывают один и тот же список и обновляются по событию Changed.
    /// </summary>
    public static class ProxyRepository
    {
        private static List<SavedProxy> _items;

        public static event EventHandler Changed;

        public static IReadOnlyList<SavedProxy> All
        {
            get
            {
                EnsureLoaded();
                return _items;
            }
        }

        public static SavedProxy Find(string id) =>
            string.IsNullOrEmpty(id) ? null : All.FirstOrDefault(p => p.Id == id);

        public static void Add(SavedProxy proxy)
        {
            EnsureLoaded();
            _items.Add(proxy);
            SaveAndNotify();
        }

        public static void Update(SavedProxy proxy)
        {
            EnsureLoaded();
            var idx = _items.FindIndex(p => p.Id == proxy.Id);
            if (idx < 0) _items.Add(proxy); else _items[idx] = proxy;
            SaveAndNotify();
        }

        public static void Remove(string id)
        {
            EnsureLoaded();
            if (_items.RemoveAll(p => p.Id == id) > 0) SaveAndNotify();
        }

        /// <summary>
        /// Прокси, которым пользуется подключение: выбранный общий (по Id), а если его уже удалили —
        /// собственная копия параметров в записи (ConnectionEntry.Proxy). null/выключенный = напрямую.
        /// </summary>
        public static ProxySettings Resolve(ConnectionEntry entry)
        {
            var saved = Find(entry?.ProxyId);
            if (saved != null) return saved.ToSettings();
            return entry?.Proxy;
        }

        /// <summary>
        /// Записи, созданные до появления общих прокси, хранят параметры прокси внутри себя.
        /// Находит равный общий прокси или создаёт новый, чтобы запись можно было показать в списке.
        /// </summary>
        public static SavedProxy FindOrCreateFromLegacy(ProxySettings legacy)
        {
            var existing = All.FirstOrDefault(p =>
                p.Type == legacy.Type &&
                p.Port == legacy.Port &&
                string.Equals(p.Host, legacy.Host, StringComparison.OrdinalIgnoreCase) &&
                p.RequiresAuthentication == legacy.RequiresAuthentication &&
                string.Equals(p.Username ?? "", legacy.Username ?? "", StringComparison.Ordinal));
            if (existing != null) return existing;

            var created = new SavedProxy
            {
                Name = $"{legacy.Type} {legacy.Host}:{legacy.Port}",
                Type = legacy.Type,
                Host = legacy.Host,
                Port = legacy.Port,
                RequiresAuthentication = legacy.RequiresAuthentication,
                Username = legacy.Username,
                ProtectedPassword = legacy.ProtectedPassword,
            };
            Add(created);
            return created;
        }

        public static List<ProxyChoice> BuildChoices()
        {
            var list = new List<ProxyChoice> { new ProxyChoice { Id = string.Empty, Display = "Напрямую (без прокси)" } };
            list.AddRange(All.Select(p => new ProxyChoice { Id = p.Id, Display = p.DisplayName }));
            return list;
        }

        private static void EnsureLoaded()
        {
            if (_items != null) return;
            _items = new List<SavedProxy>();
            try
            {
                var path = AppPaths.ProxiesFile;
                if (File.Exists(path))
                    _items = JsonConvert.DeserializeObject<List<SavedProxy>>(File.ReadAllText(path)) ?? new List<SavedProxy>();
            }
            catch
            {
                // Повреждённый файл — не роняем программу, начинаем с пустого списка.
                _items = new List<SavedProxy>();
            }
        }

        private static void SaveAndNotify()
        {
            try
            {
                var path = AppPaths.ProxiesFile;
                var tmp = path + ".tmp";
                File.WriteAllText(tmp, JsonConvert.SerializeObject(_items, Formatting.Indented));
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
            }
            catch
            {
                // Не удалось записать на диск — список остаётся в памяти до конца работы программы.
            }
            Changed?.Invoke(null, EventArgs.Empty);
        }
    }
}
