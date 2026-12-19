using System.Collections.Generic;

namespace RdpClientPro.Models
{
    /// <summary>
    /// Состояние главного окна и мелкие пользовательские настройки, которые нужно
    /// помнить между запусками (портативно, в Data\settings.json рядом с exe).
    /// </summary>
    public class AppSettings
    {
        public double WindowWidth { get; set; } = 820;
        public double WindowHeight { get; set; } = 640;
        public double? WindowLeft { get; set; }
        public double? WindowTop { get; set; }
        public bool WindowMaximized { get; set; }

        public string LastAddressText { get; set; } = string.Empty;

        /// <summary>
        /// История введённых вручную адресов ("хост" или "хост:порт", порт 3389 не пишется),
        /// самые свежие — первыми. Адреса с разными портами хранятся как разные записи.
        /// </summary>
        public List<string> AddressHistory { get; set; } = new List<string>();
    }
}
