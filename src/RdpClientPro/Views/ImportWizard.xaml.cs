using System.Collections.Generic;
using System.Linq;
using System.Windows;
using RdpClientPro.Models;
using RdpClientPro.Services;

namespace RdpClientPro.Views
{
    public partial class ImportWizard : Window
    {
        private List<ImportCandidate> _candidates = new List<ImportCandidate>();

        public List<ConnectionEntry> SelectedEntries { get; private set; } = new List<ConnectionEntry>();

        public ImportWizard()
        {
            InitializeComponent();
            Rescan();
        }

        private void Rescan()
        {
            _candidates = MstscImportService.ScanAll(includeMru: true, includeCredentials: true, includeRdpFiles: true);
            CandidatesList.ItemsSource = _candidates;
        }

        private void Rescan_Click(object sender, RoutedEventArgs e) => Rescan();

        private void SelectAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var c in _candidates) c.Selected = true;
            CandidatesList.Items.Refresh();
        }

        private void SelectNone_Click(object sender, RoutedEventArgs e)
        {
            foreach (var c in _candidates) c.Selected = false;
            CandidatesList.Items.Refresh();
        }

        private void Import_Click(object sender, RoutedEventArgs e)
        {
            SelectedEntries = _candidates.Where(c => c.Selected).Select(c => c.Entry).ToList();
            DialogResult = true;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }
    }
}
