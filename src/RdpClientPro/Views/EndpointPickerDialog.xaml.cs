using System.Collections.Generic;
using System.Windows;
using RdpClientPro.Models;

namespace RdpClientPro.Views
{
    public partial class EndpointPickerDialog : Window
    {
        public EndpointEntry SelectedEndpoint { get; private set; }

        public EndpointPickerDialog(List<EndpointEntry> endpoints)
        {
            InitializeComponent();
            EndpointsList.ItemsSource = endpoints;
            var def = endpoints.Find(e => e.IsDefault);
            EndpointsList.SelectedItem = def ?? (endpoints.Count > 0 ? endpoints[0] : null);
        }

        private void Connect_Click(object sender, RoutedEventArgs e)
        {
            SelectedEndpoint = EndpointsList.SelectedItem as EndpointEntry;
            if (SelectedEndpoint == null) return;
            DialogResult = true;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }
    }
}
