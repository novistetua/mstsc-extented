using System;
using System.Linq;
using System.Windows;
using RdpClientPro.Models;
using RdpClientPro.Services;
using RdpClientPro.Views;

namespace RdpClientPro
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            if (e.Args.Length > 0)
            {
                HandleCommandLine(e.Args);
            }
        }

        /// <summary>
        /// Разбор запуска из CMD:
        ///   RdpClientPro.exe office                — найти алиас "office" и подключиться,
        ///                                             если не найден — трактовать как адрес
        ///   RdpClientPro.exe alias:office
        ///   RdpClientPro.exe /v:192.168.1.10        — как у mstsc.exe, прямой адрес
        /// MainWindow (адресная книга) при этом тоже открывается — так привычнее, чем
        /// "выстрелил и исчез".
        /// </summary>
        private void HandleCommandLine(string[] args)
        {
            var target = AliasService.ExtractRawTarget(args[0]);
            if (string.IsNullOrWhiteSpace(target)) return;

            var store = new AddressBookStore();
            var book = store.Load();

            var entry = AliasService.Resolve(book, args[0]);
            if (entry == null)
            {
                // Не нашли алиас — подключаемся как к обычному адресу, по аналогии с /v: в mstsc.
                entry = new ConnectionEntry { Name = target };
                var host = target;
                int port = 3389;
                if (host.Contains(":"))
                {
                    var parts = host.Split(':');
                    host = parts[0];
                    int.TryParse(parts[1], out port);
                }
                entry.Endpoints.Add(new EndpointEntry { Host = host, Port = port, IsDefault = true });
            }

            this.Dispatcher.InvokeAsync(() =>
            {
                var session = new RdpSessionWindow(entry);
                session.Show();
            });
        }
    }
}
