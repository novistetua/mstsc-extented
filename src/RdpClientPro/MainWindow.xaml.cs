using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using RdpClientPro.Models;
using RdpClientPro.Services;
using RdpClientPro.Views;

namespace RdpClientPro
{
    public partial class MainWindow : Window
    {
        private const int MaxAddressHistory = 50;

        private readonly AddressBookStore _store = new AddressBookStore();
        private readonly AppSettingsStore _settingsStore = new AppSettingsStore();
        private bool _addressBookOpen;

        // Элементы выпадающего списка адреса: сначала история введённых адресов (с портами),
        // затем алиасы/имена из адресной книги. Фильтруется через ICollectionView.
        private readonly ObservableCollection<string> _addressItems = new ObservableCollection<string>();
        private readonly List<string> _history = new List<string>();
        private ICollectionView _addressView;
        private bool _suppressFilter;

        public MainWindow()
        {
            InitializeComponent();
            VersionText.Text = GetVersionText();
            LoadAddressSuggestions();
            SeedQuickOptionsFromDefaultRdp();
            RestoreWindowState();
        }

        /// <summary>Версия из InformationalVersion ("1.2.3+sha" → "v1.2.3"), запасной вариант — версия сборки.</summary>
        private static string GetVersionText()
        {
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                var info = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
                var version = !string.IsNullOrWhiteSpace(info)
                    ? info.Split('+')[0].Trim()
                    : asm.GetName().Version?.ToString(3);
                return string.IsNullOrWhiteSpace(version) ? string.Empty : "v" + version;
            }
            catch
            {
                return string.Empty;
            }
        }

        // ───────────────────────── Адресная строка: история, порты, фильтр ─────────────────────────

        private void LoadAddressSuggestions()
        {
            // История хранится в settings.json; при загрузке приводим всё к канонической записи
            // и убираем дубликаты (например, "host" и "host:3389" — это один адрес).
            var settings = _settingsStore.Load();
            _history.Clear();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var raw in settings.AddressHistory ?? new List<string>())
            {
                if (HostAddress.TryNormalize(raw, out var canonical) && seen.Add(canonical))
                    _history.Add(canonical);
            }
            if (_history.Count > MaxAddressHistory)
                _history.RemoveRange(MaxAddressHistory, _history.Count - MaxAddressHistory);

            RebuildAddressItems();
            AddressComboBox.ItemsSource = _addressItems;
            _addressView = CollectionViewSource.GetDefaultView(_addressItems);

            // Фильтрация по вводимому тексту, пока список раскрыт: ловим TextChanged внутреннего TextBox.
            AddressComboBox.AddHandler(System.Windows.Controls.Primitives.TextBoxBase.TextChangedEvent,
                new TextChangedEventHandler(AddressComboBox_TextChanged));
        }

        private void RebuildAddressItems()
        {
            _addressItems.Clear();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var h in _history)
                if (seen.Add(h)) _addressItems.Add(h);

            foreach (var c in _store.Load().Connections)
            {
                var label = string.IsNullOrWhiteSpace(c.Alias) ? c.Name : c.Alias;
                if (!string.IsNullOrWhiteSpace(label) && seen.Add(label))
                    _addressItems.Add(label);
            }
        }

        /// <summary>
        /// Любое изменение источника/фильтра списка у редактируемого ComboBox может сбросить
        /// набранный текст — запоминаем его и возвращаем на место, не вызывая повторной фильтрации.
        /// </summary>
        private void WithPreservedAddressText(Action action)
        {
            var text = AddressComboBox.Text;
            var wasSuppressed = _suppressFilter;
            _suppressFilter = true;
            try
            {
                action();
                if (AddressComboBox.Text != text) AddressComboBox.Text = text;
            }
            finally
            {
                _suppressFilter = wasSuppressed;
            }
        }

        private void AddressComboBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_suppressFilter || _addressView == null || !AddressComboBox.IsDropDownOpen) return;

            var text = AddressComboBox.Text ?? string.Empty;

            // Текст поменялся из-за выбора пункта стрелками/мышью, а не набором — не фильтруем,
            // иначе список схлопнется до одного выбранного пункта.
            if (AddressComboBox.SelectedItem is string selected &&
                string.Equals(selected, text, StringComparison.Ordinal))
                return;

            ApplyAddressFilter(text);
        }

        private void ApplyAddressFilter(string text)
        {
            var filter = (text ?? string.Empty).Trim();
            var tb = AddressComboBox.Template?.FindName("PART_EditableTextBox", AddressComboBox) as TextBox;
            var caret = tb?.SelectionStart ?? filter.Length;

            WithPreservedAddressText(() =>
            {
                if (filter.Length == 0)
                {
                    _addressView.Filter = null;
                }
                else
                {
                    _addressView.Filter = o =>
                        o is string s && s.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
                }
            });

            if (tb != null)
            {
                tb.SelectionStart = Math.Min(caret, tb.Text.Length);
                tb.SelectionLength = 0;
            }
        }

        private void ResetAddressFilter()
        {
            if (_addressView == null || _addressView.Filter == null) return;
            WithPreservedAddressText(() => _addressView.Filter = null);
        }

        private void AddressComboBox_DropDownOpened(object sender, EventArgs e) => ResetAddressFilter();

        private void AddressComboBox_DropDownClosed(object sender, EventArgs e) => ResetAddressFilter();

        /// <summary>Запоминает адрес (вместе с портом) в начале истории; дубликаты схлопываются.</summary>
        private void RememberAddress(string canonical)
        {
            if (string.IsNullOrWhiteSpace(canonical)) return;

            _history.RemoveAll(h => string.Equals(h, canonical, StringComparison.OrdinalIgnoreCase));
            _history.Insert(0, canonical);
            if (_history.Count > MaxAddressHistory)
                _history.RemoveRange(MaxAddressHistory, _history.Count - MaxAddressHistory);

            WithPreservedAddressText(RebuildAddressItems);
            SaveSettings();
        }

        // ───────────────────────── Настройки окна ─────────────────────────

        /// <summary>
        /// Панель параметров для "быстрого подключения" по умолчанию берёт значения из
        /// Documents\Default.rdp (тот же файл, которым пользуется штатный mstsc.exe) —
        /// так новое подключение без сохранения в адресную книгу ведёт себя привычно.
        /// </summary>
        private void SeedQuickOptionsFromDefaultRdp()
        {
            var template = new ConnectionEntry { Name = "Быстрое подключение" };
            template.Advanced = DefaultRdpService.LoadDefaultsOrNull() ?? template.Advanced;

            var (username, domain) = DefaultRdpService.LoadLastCredentialsOrEmpty();
            template.Username = username;
            template.Domain = domain;

            QuickOptionsControl.LoadEntry(template, plainPassword: string.Empty, plainProxyPassword: string.Empty);
        }

        private void RestoreWindowState()
        {
            var s = _settingsStore.Load();
            if (s.WindowWidth > MinWidth) Width = s.WindowWidth;
            if (s.WindowHeight > MinHeight) Height = s.WindowHeight;
            if (s.WindowLeft.HasValue && s.WindowTop.HasValue)
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = s.WindowLeft.Value;
                Top = s.WindowTop.Value;
            }
            if (s.WindowMaximized) WindowState = WindowState.Maximized;
            if (!string.IsNullOrWhiteSpace(s.LastAddressText)) AddressComboBox.Text = s.LastAddressText;
        }

        private AppSettings BuildSettings() => new AppSettings
        {
            WindowWidth = WindowState == WindowState.Normal ? Width : RestoreBounds.Width,
            WindowHeight = WindowState == WindowState.Normal ? Height : RestoreBounds.Height,
            WindowLeft = WindowState == WindowState.Normal ? Left : RestoreBounds.Left,
            WindowTop = WindowState == WindowState.Normal ? Top : RestoreBounds.Top,
            WindowMaximized = WindowState == WindowState.Maximized,
            LastAddressText = AddressComboBox.Text ?? string.Empty,
            AddressHistory = _history.ToList(),
        };

        private void SaveSettings() => _settingsStore.Save(BuildSettings());

        private void Window_Closing(object sender, CancelEventArgs e) => SaveSettings();

        // ───────────────────────── Адресная книга ─────────────────────────

        private void ToggleAddressBookButton_Click(object sender, RoutedEventArgs e)
        {
            SetAddressBookOpen(!_addressBookOpen);
        }

        private void Scrim_MouseDown(object sender, MouseButtonEventArgs e)
        {
            SetAddressBookOpen(false);
        }

        private void SetAddressBookOpen(bool open)
        {
            _addressBookOpen = open;
            var visibility = open ? Visibility.Visible : Visibility.Collapsed;
            AddressBookHost.Visibility = visibility;
            Scrim.Visibility = visibility;
            ToggleAddressBookButton.IsChecked = open;

            if (open) AddressBookPanel.Reload();
            else WithPreservedAddressText(RebuildAddressItems); // в книге могли добавить/переименовать записи
        }

        /// <summary>
        /// Двойной клик / пункт меню в адресной книге: подставляем адрес (с портом) в адресную
        /// строку и ВСЕ параметры записи (логин, пароль, прокси, экран, ресурсы...) в панель
        /// параметров главного окна. Подключение выполняется отдельно, кнопкой «Подключиться».
        /// </summary>
        private void AddressBookPanel_FillRequested(object sender, ConnectRequestedEventArgs e)
        {
            if (e.Entry == null) return;
            FillFromEntry(e.Entry);
            SetAddressBookOpen(false);
        }

        private void FillFromEntry(ConnectionEntry entry)
        {
            var endpoint = entry.GetDefaultEndpoint();
            string addressText;
            if (endpoint != null && !string.IsNullOrWhiteSpace(endpoint.Host))
                addressText = HostAddress.Format(endpoint.Host, endpoint.Port);
            else
                addressText = string.IsNullOrWhiteSpace(entry.Alias) ? entry.Name : entry.Alias;

            var password = SecretProtector.Unprotect(entry.ProtectedPassword);
            var proxyPassword = entry.Proxy != null
                ? SecretProtector.Unprotect(entry.Proxy.ProtectedPassword)
                : string.Empty;

            QuickOptionsControl.LoadEntry(entry, password, proxyPassword);
            AddressComboBox.Text = addressText;
            StatusText.Text = $"Данные «{entry.Name}» подставлены. Проверьте параметры и нажмите «Подключиться».";
            AddressComboBox.Focus();
        }

        // ───────────────────────── Подключение ─────────────────────────

        private void AddressComboBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) ConnectButton_Click(sender, e);
        }

        private void ConnectButton_Click(object sender, RoutedEventArgs e)
        {
            var text = AddressComboBox.Text?.Trim();
            if (string.IsNullOrWhiteSpace(text))
            {
                StatusText.Text = "Введите адрес или алиас подключения.";
                return;
            }

            var book = _store.Load();
            var entry = AliasService.Resolve(book, text);

            if (entry == null)
            {
                var target = AliasService.ExtractRawTarget(text);
                if (!HostAddress.TryParse(target, out var host, out var port))
                {
                    StatusText.Text = "Некорректный адрес или порт. Формат: хост или хост:порт (порт 1–65535).";
                    return;
                }

                entry = BuildQuickEntry(host, port);

                // Запоминаем адрес вместе с портом. "host" и "host:3389" — один и тот же адрес,
                // "host:3400" — другой (см. HostAddress).
                RememberAddress(HostAddress.Format(host, port));
            }

            StatusText.Text = $"Подключаюсь к {entry.Name}...";
            var session = new RdpSessionWindow(entry);
            session.Show();
        }

        /// <summary>
        /// Собирает запись для "быстрого подключения" из адресной строки и панели параметров.
        /// Введённый в строке адрес главнее списка адресов на вкладке «Адреса»: если он совпадает
        /// с одним из них — используется весь список (он становится адресом по умолчанию, а режим
        /// «спрашивать» заменяется на фиксированный выбор); если не совпадает — подключаемся
        /// только к введённому адресу.
        /// </summary>
        private ConnectionEntry BuildQuickEntry(string host, int port)
        {
            var entry = new ConnectionEntry { Name = HostAddress.Format(host, port) };

            QuickOptionsControl.ApplyTo(entry, out var plainPassword, out var plainProxyPassword);
            entry.ProtectedPassword = SecretProtector.Protect(plainPassword);
            if (entry.Proxy != null) entry.Proxy.ProtectedPassword = SecretProtector.Protect(plainProxyPassword);

            var matching = entry.Endpoints.FirstOrDefault(ep => HostAddress.SameAddress(ep.Host, ep.Port, host, port));
            if (matching != null)
            {
                foreach (var ep in entry.Endpoints) ep.IsDefault = false;
                matching.IsDefault = true;
                if (entry.SelectionMode == EndpointSelectionMode.Manual)
                    entry.SelectionMode = EndpointSelectionMode.FixedDefault;
            }
            else
            {
                entry.Endpoints = new List<EndpointEntry>
                {
                    new EndpointEntry { Host = host, Port = port, IsDefault = true }
                };
            }

            return entry;
        }

        private void AddressBookPanel_ConnectRequested(object sender, ConnectRequestedEventArgs e)
        {
            if (e.Entry == null) return;
            StatusText.Text = $"Подключаюсь к {e.Entry.Name}...";
            var session = new RdpSessionWindow(e.Entry);
            session.Show();
        }
    }
}
