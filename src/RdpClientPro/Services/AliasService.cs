using System;
using System.Linq;
using RdpClientPro.Models;

namespace RdpClientPro.Services
{
    /// <summary>
    /// Разбор алиасов — как из аргументов командной строки (CMD), так и из адресной
    /// строки самого клиента. Поддерживаемые формы:
    ///   RdpClientPro.exe office
    ///   RdpClientPro.exe alias:office
    ///   RdpClientPro.exe /alias:office
    ///   rdpx://office                (через зарегистрированную схему, см. Setup)
    /// Если переданное значение не совпало ни с одним алиасом — трактуем его как
    /// обычный адрес/имя хоста (как делает mstsc.exe с /v:).
    /// </summary>
    public static class AliasService
    {
        public static ConnectionEntry Resolve(AddressBook book, string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return null;

            var value = input.Trim();

            foreach (var prefix in new[] { "rdpx://", "alias:", "/alias:" })
            {
                if (value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    value = value.Substring(prefix.Length).TrimEnd('/');
                    break;
                }
            }

            return book.Connections.FirstOrDefault(c =>
                !string.IsNullOrWhiteSpace(c.Alias) &&
                string.Equals(c.Alias, value, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Пытается достать "голый" текст алиаса/адреса из произвольного аргумента командной строки.
        /// </summary>
        public static string ExtractRawTarget(string arg)
        {
            if (string.IsNullOrWhiteSpace(arg)) return string.Empty;
            var value = arg.Trim();
            foreach (var prefix in new[] { "rdpx://", "alias:", "/alias:", "/v:" })
            {
                if (value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return value.Substring(prefix.Length).TrimEnd('/');
            }
            return value;
        }
    }
}
