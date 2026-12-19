using System;
using System.Globalization;

namespace RdpClientPro.Services
{
    /// <summary>
    /// Разбор и нормализация адреса вида "хост" или "хост:порт".
    ///
    /// Правило сравнения адресов: порт по умолчанию (3389) считается "отсутствием порта".
    ///   111.222.123.147        и 111.222.123.147:3389  — ОДИН адрес;
    ///   111.222.123.147:3400   и 111.222.123.147       — РАЗНЫЕ адреса;
    ///   myrdp.adress.domain    и myrdp.adress.domain:3389 — ОДИН адрес.
    /// Регистр в имени хоста не учитывается.
    /// </summary>
    public static class HostAddress
    {
        public const int DefaultPort = 3389;

        /// <summary>
        /// Разбирает текст в хост и порт. Поддерживает "host", "host:port", "[ipv6]:port"
        /// и голый IPv6 без порта ("fe80::1"). Возвращает false, если адрес пуст или порт некорректен.
        /// </summary>
        public static bool TryParse(string input, out string host, out int port)
        {
            host = string.Empty;
            port = DefaultPort;

            var value = (input ?? string.Empty).Trim();
            if (value.Length == 0) return false;

            // [IPv6]:порт
            if (value.StartsWith("[", StringComparison.Ordinal))
            {
                var close = value.IndexOf(']');
                if (close < 0) return false;

                host = value.Substring(1, close - 1).Trim();
                if (host.Length == 0) return false;

                var rest = value.Substring(close + 1).Trim();
                if (rest.Length == 0) return true;
                if (rest[0] != ':') return false;
                return TryParsePort(rest.Substring(1), out port);
            }

            var firstColon = value.IndexOf(':');
            if (firstColon < 0)
            {
                host = value;
                return true;
            }

            // Больше одного двоеточия без скобок — это IPv6 без порта.
            if (firstColon != value.LastIndexOf(':'))
            {
                host = value;
                return true;
            }

            host = value.Substring(0, firstColon).Trim();
            if (host.Length == 0) return false;

            var portText = value.Substring(firstColon + 1).Trim();
            if (portText.Length == 0) return true; // "host:" — считаем как порт по умолчанию
            return TryParsePort(portText, out port);
        }

        /// <summary>Каноническая запись: порт 3389 не пишется, хост в нижнем регистре.</summary>
        public static string Format(string host, int port)
        {
            var h = (host ?? string.Empty).Trim().ToLowerInvariant();
            if (port <= 0 || port == DefaultPort) return h;
            return h.Contains(":") ? "[" + h + "]:" + port.ToString(CultureInfo.InvariantCulture)
                                   : h + ":" + port.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Разбирает и сразу приводит к канонической записи. false — если адрес некорректен.</summary>
        public static bool TryNormalize(string input, out string canonical)
        {
            if (TryParse(input, out var host, out var port))
            {
                canonical = Format(host, port);
                return true;
            }
            canonical = string.Empty;
            return false;
        }

        public static bool SameAddress(string hostA, int portA, string hostB, int portB) =>
            string.Equals(Format(hostA, portA), Format(hostB, portB), StringComparison.Ordinal);

        private static bool TryParsePort(string text, out int port)
        {
            if (int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out port) &&
                port >= 1 && port <= 65535)
                return true;

            port = DefaultPort;
            return false;
        }
    }
}
