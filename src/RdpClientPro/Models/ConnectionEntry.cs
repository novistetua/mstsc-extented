using System;
using System.Collections.Generic;
using System.Linq;

namespace RdpClientPro.Models
{
    /// <summary>
    /// Запись адресной книги: один логический "сервер", у которого может быть
    /// несколько физических адресов (Endpoints).
    /// </summary>
    public class ConnectionEntry
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");

        public string Name { get; set; } = string.Empty;

        public string Group { get; set; } = string.Empty;

        /// <summary>
        /// Короткий алиас для вызова из командной строки / адресной строки клиента,
        /// например "office" → RdpClientPro.exe alias:office
        /// </summary>
        public string Alias { get; set; } = string.Empty;

        public List<EndpointEntry> Endpoints { get; set; } = new List<EndpointEntry>();

        public EndpointSelectionMode SelectionMode { get; set; } = EndpointSelectionMode.Manual;

        public string Username { get; set; } = string.Empty;

        public string Domain { get; set; } = string.Empty;

        /// <summary>Пароль, защищённый DPAPI (Base64, CurrentUser). Может быть пуст — тогда спросит при подключении.</summary>
        public string ProtectedPassword { get; set; } = string.Empty;

        /// <summary>
        /// Id выбранного общего прокси (см. ProxyRepository). Пусто — напрямую. Если такого прокси
        /// уже нет в списке, используется собственная копия параметров в Proxy.
        /// </summary>
        public string ProxyId { get; set; } = string.Empty;

        public ProxySettings Proxy { get; set; } = new ProxySettings();

        public AdvancedRdpSettings Advanced { get; set; } = new AdvancedRdpSettings();

        /// <summary>Помечает записи, сымпортированные автоматически из mstsc, чтобы отличать их в UI.</summary>
        public string ImportedFrom { get; set; } = string.Empty;

        public DateTime Created { get; set; } = DateTime.UtcNow;
        public DateTime? LastConnected { get; set; }

        public EndpointEntry GetDefaultEndpoint()
        {
            if (Endpoints.Count == 0) return null;
            return Endpoints.FirstOrDefault(e => e.IsDefault)
                   ?? Endpoints.OrderBy(e => e.Priority).First();
        }

        public override string ToString() => string.IsNullOrWhiteSpace(Name) ? Alias : Name;

        public ConnectionEntry Clone()
        {
            var clone = (ConnectionEntry)MemberwiseClone();
            clone.Endpoints = Endpoints.Select(e => e.Clone()).ToList();
            clone.Proxy = Proxy.Clone();
            clone.Advanced = Advanced.Clone();
            return clone;
        }
    }
}
