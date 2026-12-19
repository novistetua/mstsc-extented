using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using RdpClientPro.Models;
using RdpClientPro.Services;

namespace RdpClientPro.Views
{
    public class ConnectRequestedEventArgs : EventArgs
    {
        public ConnectionEntry Entry { get; set; }
        public bool OpenInNewWindow { get; set; }
    }

    public partial class AddressBookPanel : UserControl
    {
        private readonly AddressBookStore _store = new AddressBookStore();
        private AddressBook _book = new AddressBook();

        public event EventHandler<ConnectRequestedEventArgs> ConnectRequested;

        /// <summary>
        /// Запрос "подставить запись в главное окно" (двойной клик / пункт контекстного меню):
        /// адрес и все параметры переносятся в адресную строку и панель параметров, но
        /// подключение не запускается — пользователь жмёт «Подключиться» сам.
        /// </summary>
        public event EventHandler<ConnectRequestedEventArgs> FillRequested;

        /// <summary>
        /// Запись выбрана в списке (мышью или стрелками). Главное окно показывает её данные
        /// как предпросмотр — без подключения и без закрытия панели.
        /// </summary>
        public event EventHandler<ConnectRequestedEventArgs> EntrySelected;

        public AddressBookPanel()
        {
            InitializeComponent();
            Loaded += (_, __) => Reload();
        }

        public void Reload()
        {
            _book = _store.Load();
            Render(SearchBox.Text);
        }

        private void Render(string filter)
        {
            ConnectionsTree.Items.Clear();
            filter = (filter ?? string.Empty).Trim();

            var groups = _book.Connections
                .Where(c => string.IsNullOrEmpty(filter) ||
                            (c.Name ?? "").IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                            (c.Alias ?? "").IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                            c.Endpoints.Any(e => e.Host.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0))
                .GroupBy(c => string.IsNullOrWhiteSpace(c.Group) ? "Без группы" : c.Group)
                .OrderBy(g => g.Key);

            foreach (var group in groups)
            {
                var groupNode = new TreeViewItem { Header = group.Key, FontWeight = FontWeights.SemiBold };
                foreach (var entry in group.OrderBy(c => c.Name))
                {
                    var header = string.IsNullOrWhiteSpace(entry.Alias) ? entry.Name : $"{entry.Name}  [{entry.Alias}]";
                    var itemNode = new TreeViewItem { Header = header, Tag = entry, FontWeight = FontWeights.Normal };
                    groupNode.Items.Add(itemNode);
                }
                ConnectionsTree.Items.Add(groupNode);
            }
        }

        private void ConnectionsTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
        {
            var entry = (e.NewValue as TreeViewItem)?.Tag as ConnectionEntry;
            if (entry == null)
            {
                SelectionInfoText.Text = "Выберите запись, чтобы увидеть сохранённые данные.";
                return;
            }

            SelectionInfoText.Text = BuildInfoText(entry);
            EntrySelected?.Invoke(this, new ConnectRequestedEventArgs { Entry = entry });
        }

        /// <summary>Краткая сводка записи. Пароль никогда не показывается — только факт, что он сохранён.</summary>
        private static string BuildInfoText(ConnectionEntry entry)
        {
            var user = string.IsNullOrWhiteSpace(entry.Username)
                ? "—"
                : (string.IsNullOrWhiteSpace(entry.Domain) ? entry.Username : entry.Domain + "\\" + entry.Username);
            var password = string.IsNullOrEmpty(entry.ProtectedPassword)
                ? "не сохранён"
                : "\uD83D\uDD12 сохранён (скрыт)";

            var lines = new System.Collections.Generic.List<string>
            {
                "Логин: " + user,
                "Пароль: " + password,
            };

            if (entry.Endpoints.Count > 0)
                lines.Add("Адрес: " + string.Join(", ", entry.Endpoints.Select(ep => HostAddress.Format(ep.Host, ep.Port))));

            var savedProxy = ProxyRepository.Find(entry.ProxyId);
            if (savedProxy != null)
                lines.Add("Прокси: " + savedProxy.DisplayName);
            else if (entry.Proxy != null && entry.Proxy.IsEnabled)
                lines.Add("Прокси: " + entry.Proxy.Type + " " + entry.Proxy.Host + ":" + entry.Proxy.Port);

            return string.Join("\n", lines);
        }

        private ConnectionEntry GetSelectedEntry() =>
            (ConnectionsTree.SelectedItem as TreeViewItem)?.Tag as ConnectionEntry;

        /// <summary>Правый клик сначала выделяет запись под курсором — иначе меню работало бы с прежним выделением.</summary>
        private void ConnectionsTree_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
        {
            var source = e.OriginalSource as DependencyObject;
            while (source != null && !(source is TreeViewItem))
                source = System.Windows.Media.VisualTreeHelper.GetParent(source);

            if (source is TreeViewItem item) item.IsSelected = true;
        }

        private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => Render(SearchBox.Text);

        private void ConnectionsTree_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            var entry = GetSelectedEntry();
            if (entry != null)
                FillRequested?.Invoke(this, new ConnectRequestedEventArgs { Entry = entry });
        }

        private void ContextFill_Click(object sender, RoutedEventArgs e)
        {
            var entry = GetSelectedEntry();
            if (entry != null)
                FillRequested?.Invoke(this, new ConnectRequestedEventArgs { Entry = entry });
        }

        private void AddButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new ConnectionEditDialog(new ConnectionEntry { Name = "Новое подключение" })
            {
                Owner = Window.GetWindow(this)
            };
            if (dialog.ShowDialog() == true)
            {
                _book.Connections.Add(dialog.Result);
                _store.Save(_book);
                Reload();
            }
        }

        private void ImportButton_Click(object sender, RoutedEventArgs e)
        {
            var wizard = new ImportWizard { Owner = Window.GetWindow(this) };
            if (wizard.ShowDialog() == true && wizard.SelectedEntries.Count > 0)
            {
                _book.Connections.AddRange(wizard.SelectedEntries);
                _store.Save(_book);
                Reload();
            }
        }

        private void ContextConnect_Click(object sender, RoutedEventArgs e)
        {
            var entry = GetSelectedEntry();
            if (entry != null) ConnectRequested?.Invoke(this, new ConnectRequestedEventArgs { Entry = entry, OpenInNewWindow = false });
        }

        private void ContextConnectNewWindow_Click(object sender, RoutedEventArgs e)
        {
            var entry = GetSelectedEntry();
            if (entry != null) ConnectRequested?.Invoke(this, new ConnectRequestedEventArgs { Entry = entry, OpenInNewWindow = true });
        }

        private void ContextEdit_Click(object sender, RoutedEventArgs e)
        {
            var entry = GetSelectedEntry();
            if (entry == null) return;

            var dialog = new ConnectionEditDialog(entry) { Owner = Window.GetWindow(this) };
            if (dialog.ShowDialog() == true)
            {
                var idx = _book.Connections.FindIndex(c => c.Id == entry.Id);
                if (idx >= 0) _book.Connections[idx] = dialog.Result;
                _store.Save(_book);
                Reload();
            }
        }

        private void ContextDuplicate_Click(object sender, RoutedEventArgs e)
        {
            var entry = GetSelectedEntry();
            if (entry == null) return;

            var copy = entry.Clone();
            copy.Id = Guid.NewGuid().ToString("N");
            copy.Name = entry.Name + " (копия)";
            copy.Alias = string.Empty;
            _book.Connections.Add(copy);
            _store.Save(_book);
            Reload();
        }

        private void ContextCopyAlias_Click(object sender, RoutedEventArgs e)
        {
            var entry = GetSelectedEntry();
            if (entry == null) return;

            var text = string.IsNullOrWhiteSpace(entry.Alias) ? entry.Name : $"alias:{entry.Alias}";
            try { Clipboard.SetText(text); } catch { /* буфер обмена может быть занят другим процессом */ }
        }

        private void ContextDelete_Click(object sender, RoutedEventArgs e)
        {
            var entry = GetSelectedEntry();
            if (entry == null) return;

            var result = MessageBox.Show(Window.GetWindow(this), $"Удалить «{entry.Name}» из адресной книги?",
                "Подтверждение", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (result != MessageBoxResult.Yes) return;

            _book.Connections.RemoveAll(c => c.Id == entry.Id);
            _store.Save(_book);
            Reload();
        }
    }
}
