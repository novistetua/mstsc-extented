using System;

namespace RdpClientPro.Models
{
    /// <summary>
    /// Один из нескольких возможных адресов одного и того же удалённого сервера
    /// (например внешний адрес, VPN-адрес, адрес из другого офиса и т.п.).
    /// </summary>
    public class EndpointEntry
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");

        /// <summary>Понятное имя адреса, например "Офис (VPN)" или "Внешний IP".</summary>
        public string Label { get; set; } = string.Empty;

        public string Host { get; set; } = string.Empty;

        public int Port { get; set; } = 3389;

        /// <summary>Используется режимом автоматического выбора: ниже = приоритетнее.</summary>
        public int Priority { get; set; }

        /// <summary>Отметка, что именно этот адрес выбирается вручную по умолчанию.</summary>
        public bool IsDefault { get; set; }

        public override string ToString()
        {
            var label = string.IsNullOrWhiteSpace(Label) ? Host : Label;
            return $"{label} ({Host}:{Port})";
        }

        public EndpointEntry Clone() => (EndpointEntry)MemberwiseClone();
    }
}
