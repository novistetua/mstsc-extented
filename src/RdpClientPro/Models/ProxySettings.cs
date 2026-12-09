namespace RdpClientPro.Models
{
    /// <summary>
    /// Настройки SOCKS5/HTTP-прокси для туннелирования RDP-соединения.
    /// Пароль хранится на диске только в зашифрованном (DPAPI, CurrentUser) виде —
    /// см. Services.SecretProtector.
    /// </summary>
    public class ProxySettings
    {
        public ProxyType Type { get; set; } = ProxyType.None;

        public string Host { get; set; } = string.Empty;

        public int Port { get; set; } = 1080;

        public bool RequiresAuthentication { get; set; }

        public string Username { get; set; } = string.Empty;

        /// <summary>Пароль, защищённый DPAPI (Base64). Пусто, если RequiresAuthentication = false.</summary>
        public string ProtectedPassword { get; set; } = string.Empty;

        public bool IsEnabled => Type != ProxyType.None && !string.IsNullOrWhiteSpace(Host);

        public ProxySettings Clone() => (ProxySettings)MemberwiseClone();
    }
}
