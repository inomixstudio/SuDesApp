using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SuDesApp.Wpf.ViewModels;

namespace SuDesApp.Wpf.Views
{
    public partial class RegisterSuratView : UserControl
    {
        public RegisterSuratView()
        {
            InitializeComponent();
        }

        public RegisterSuratView(RegisterSuratViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }

        private void TabelRegister_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (sender is ListBox tabel &&
                tabel.SelectedItem is SuratDisplayModel model &&
                DataContext is RegisterSuratViewModel vm)
            {
                vm.DoubleClickCommand.Execute(model);
            }
        }

        private void TabelRegister_ContextMenuOpening(object sender, ContextMenuEventArgs e)
        {
            if (DataContext is RegisterSuratViewModel vm &&
                e.OriginalSource is DependencyObject source)
            {
                var row = FindAncestor<ListBoxItem>(source);
                if (row?.DataContext is SuratDisplayModel model)
                {
                    vm.SelectedSurat = model;
                    AturMenuUntukBaris(row, model);
                }
            }
        }

        /// <summary>
        /// Sembunyikan aksi status yang mustahil: mengubah ke status yang sedang
        /// dipakai, atau status apa pun pada surat yang sudah dibatalkan. Aksi
        /// dokumen (pratinjau/edit/cetak) dimatikan lewat binding di XAML; hanya
        /// perbandingan status ini yang butuh kode karena Tag tidak bisa
        /// dibandingkan langsung dengan DataContext baris.
        /// </summary>
        internal static void AturMenuUntukBaris(ListBoxItem row, SuratDisplayModel model)
        {
            if (row.ContextMenu is not { } menu) return;

            foreach (var item in menu.Items.OfType<MenuItem>())
            {
                if (item.Tag is not string status ||
                    status is not ("Active" or "Draft" or "Cancelled"))
                {
                    continue;
                }

                item.Visibility = model.Dibatalkan ||
                    string.Equals(status, model.Status, StringComparison.OrdinalIgnoreCase)
                    ? Visibility.Collapsed
                    : Visibility.Visible;
            }
        }

        private static T? FindAncestor<T>(DependencyObject current) where T : DependencyObject
        {
            while (current != null)
            {
                current = System.Windows.Media.VisualTreeHelper.GetParent(current);
                if (current is T match)
                {
                    return match;
                }
            }
            return null;
        }

        private void FilterComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (DataContext is RegisterSuratViewModel vm)
            {
                vm.FilterChangeCommand.Execute(null);
            }
        }

        private void DateFilter_Checked(object sender, RoutedEventArgs e)
        {
            if (DataContext is RegisterSuratViewModel vm)
            {
                vm.DateFilterToggleCommand.Execute(null);
            }
        }

        private void DateFilter_Unchecked(object sender, RoutedEventArgs e)
        {
            if (DataContext is RegisterSuratViewModel vm)
            {
                vm.DateFilterToggleCommand.Execute(null);
            }
        }

        /// <summary>
        /// Isian tanggal filter berupa kotak teks (dd-mm-yyyy), jadi pemeriksaan
        /// dan muat ulang dilakukan saat operator meninggalkan kotaknya.
        /// </summary>
        private void TanggalFilter_LostFocus(object sender, RoutedEventArgs e)
        {
            if (DataContext is RegisterSuratViewModel vm)
            {
                vm.DateChangeCommand.Execute(null);
            }
        }

        private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (DataContext is RegisterSuratViewModel vm)
            {
                vm.SearchTextChangedCommand.Execute(null);
            }
        }

    }
}