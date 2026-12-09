using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using RdpClientPro.Models;

namespace RdpClientPro.Services
{
    /// <summary>
    /// Хранит адресную книгу в %AppData%\RdpClientPro\addressbook.json.
    /// Пароли внутри файла уже находятся в виде, защищённом DPAPI (см. SecretProtector) —
    /// сам JSON-файл не содержит пароли в открытом виде.
    /// </summary>
    public class AddressBookStore
    {
        private readonly string _path;

        public AddressBookStore()
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RdpClientPro");
            Directory.CreateDirectory(dir);
            _path = Path.Combine(dir, "addressbook.json");
        }

        public AddressBookStore(string customPath)
        {
            _path = customPath;
        }

        public string FilePath => _path;

        public AddressBook Load()
        {
            if (!File.Exists(_path))
                return new AddressBook();

            try
            {
                var json = File.ReadAllText(_path);
                return JsonConvert.DeserializeObject<AddressBook>(json) ?? new AddressBook();
            }
            catch (Exception)
            {
                // Файл повреждён — не теряем работу пользователя, делаем резервную копию.
                var backup = _path + ".corrupted-" + DateTime.Now.ToString("yyyyMMddHHmmss");
                try { File.Copy(_path, backup, true); } catch { /* ignore */ }
                return new AddressBook();
            }
        }

        public void Save(AddressBook book)
        {
            var json = JsonConvert.SerializeObject(book, Formatting.Indented);
            var tmp = _path + ".tmp";
            File.WriteAllText(tmp, json);
            if (File.Exists(_path)) File.Delete(_path);
            File.Move(tmp, _path);
        }

        public bool AliasExists(AddressBook book, string alias, string excludeId = null)
        {
            if (string.IsNullOrWhiteSpace(alias)) return false;
            return book.Connections.Any(c =>
                !string.Equals(c.Id, excludeId, StringComparison.Ordinal) &&
                string.Equals(c.Alias, alias, StringComparison.OrdinalIgnoreCase));
        }
    }
}
