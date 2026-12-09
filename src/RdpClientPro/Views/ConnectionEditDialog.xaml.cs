using System.Linq;
using System.Windows;
using RdpClientPro.Models;
using RdpClientPro.Services;

namespace RdpClientPro.Views
{
    public partial class ConnectionEditDialog : Window
    {
        private readonly ConnectionEntry _original;
        private readonly AddressBookStore _store = new AddressBookStore();

        public ConnectionEntry Result { get; private set; }

        public ConnectionEditDialog(ConnectionEntry entry)
        {
            InitializeComponent();
            _original = entry;

            NameBox.Text = entry.Name;
            GroupBox.Text = entry.Group;
            AliasBox.Text = entry.Alias;

            var plainPassword = SecretProtector.Unprotect(entry.ProtectedPassword);
            var plainProxyPassword = SecretProtector.Unprotect(entry.Proxy?.ProtectedPassword);
            OptionsControl.LoadEntry(entry, plainPassword, plainProxyPassword);
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            var alias = AliasBox.Text.Trim();
            var book = _store.Load();
            if (_store.AliasExists(book, alias, _original.Id))
            {
                ErrorText.Text = "Такой алиас уже используется другой записью.";
                return;
            }

            var entry = _original.Clone();
            entry.Name = string.IsNullOrWhiteSpace(NameBox.Text) ? "Без названия" : NameBox.Text.Trim();
            entry.Group = GroupBox.Text.Trim();
            entry.Alias = alias;

            OptionsControl.ApplyTo(entry, out var plainPassword, out var plainProxyPassword);

            if (entry.Endpoints.Count == 0)
            {
                ErrorText.Text = "Добавьте хотя бы один адрес на вкладке «Адреса».";
                return;
            }

            entry.ProtectedPassword = string.IsNullOrEmpty(plainPassword) ? string.Empty : SecretProtector.Protect(plainPassword);
            if (entry.Proxy != null)
            {
                entry.Proxy.ProtectedPassword = string.IsNullOrEmpty(plainProxyPassword)
                    ? string.Empty
                    : SecretProtector.Protect(plainProxyPassword);
            }

            Result = entry;
            DialogResult = true;
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }
    }
}
