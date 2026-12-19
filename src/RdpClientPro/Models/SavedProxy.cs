using System;
using Newtonsoft.Json;

namespace RdpClientPro.Models
{
    /// <summary>
    /// Общий (сохранённый) прокси — один из набора, доступного всем подключениям. Это НЕ цепочка:
    /// каждое подключение идёт либо напрямую, либо через один выбранный прокси.
    /// Пароль, как и везде, хранится только зашифрованным (DPAPI, CurrentUser).
    /// </summary>
    public class SavedProxy : ProxySettings
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");

        public string Name { get; set; } = string.Empty;

        /// <summary>Название + параметры, для выпадающих списков.</summary>
        [JsonIgnore]
        public string DisplayName =>
            $"{(string.IsNullOrWhiteSpace(Name) ? Type.ToString() : Name)} — {Type} {Host}:{Port}";

        public SavedProxy CloneSaved() => (SavedProxy)MemberwiseClone();

        /// <summary>Копия параметров как обычный ProxySettings (для ConnectionEntry.Proxy / туннеля).</summary>
        public ProxySettings ToSettings() => new ProxySettings
        {
            Type = Type,
            Host = Host,
            Port = Port,
            RequiresAuthentication = RequiresAuthentication,
            Username = Username,
            ProtectedPassword = ProtectedPassword,
        };
    }

    /// <summary>Пункт выпадающего списка выбора прокси ("Напрямую" имеет пустой Id).</summary>
    public class ProxyChoice
    {
        public string Id { get; set; } = string.Empty;
        public string Display { get; set; } = string.Empty;
    }
}
