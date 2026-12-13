using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using RdpClientPro.Models;
using RdpClientPro.Services;
using RdpClientPro.Views;

namespace RdpClientPro
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            // Регистрируем ДО base.OnStartup()/показа MainWindow: если что-то упадёт
            // прямо при разборе XAML главного окна (как было с иконкой), это должно
            // показаться пользователю, а не "тихо исчезнуть" без единого окна.
            DispatcherUnhandledException += OnDispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += OnAppDomainUnhandledException;

            base.OnStartup(e);

            if (e.Args.Length > 0)
            {
                HandleCommandLine(e.Args);
            }
        }

        private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            ReportFatalError(e.Exception);
            e.Handled = true; // не даём процессу молча умереть — показали ошибку, живём дальше
        }

        private void OnAppDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            // Это уже фатально (процесс всё равно завершится после обработчика), но хотя бы
            // пользователь увидит, что именно сломалось, и файл с деталями останется на диске.
            ReportFatalError(e.ExceptionObject as Exception);
        }

        private static void ReportFatalError(Exception ex)
        {
            var text = ex?.ToString() ?? "Неизвестная ошибка (объект исключения не передан).";
            try
            {
                var logPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "RdpClientPro", "crash.log");
                Directory.CreateDirectory(Path.GetDirectoryName(logPath));
                File.AppendAllText(logPath, $"\n[{DateTime.Now:yyyy-MM-dd HH:mm:ss}]\n{text}\n");
            }
            catch { /* если даже лог записать не удалось — хотя бы покажем диалог */ }

            try
            {
                MessageBox.Show(
                    "Произошла непредвиденная ошибка:\n\n" + text,
                    "RDP Client Pro — ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            catch { /* совсем ничего не поделать, если даже MessageBox не показать */ }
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
