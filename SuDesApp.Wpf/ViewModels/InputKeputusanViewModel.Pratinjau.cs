using System;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Extensions.Logging;
using SuDesApp.Data.Models;
using SuDesApp.GeneratorPdf;
using SuDesApp.Wpf.Mvvm;
using SuDesApp.Wpf.Services;

namespace SuDesApp.Wpf.ViewModels
{
    public partial class InputKeputusanViewModel : ObservableObject, IJudulHalaman
    {
        /// <summary>
        /// Pratinjau naskah yang sedang disunting di jendela terpisah, sehingga
        /// isian formulir dan halaman naskah tidak hilang saat pratinjau ditutup.
        /// </summary>
        private async Task PratinjauNaskahAsync()
        {
            if (!HasNaskah)
            {
                await _messageService.ShowInfoAsync("Isi minimal satu halaman naskah sebelum membuka pratinjau.");
                return;
            }

            try
            {
                var desa = await _desaRepository.GetInfoDesaAsync().ConfigureAwait(true) ?? new DesaData();
                DateTime tanggal = ParseDate(Tanggal) ?? DateTime.Today;
                byte[] pdf = new NaskahPerdesGenerator(desa, AmbilNaskah(), Nomor, tanggal).Buat();

                string path = await PratinjauPdf
                    .SimpanAsync(_folderPdfSementara, pdf, "Pratinjau_Perdes")
                    .ConfigureAwait(true);

                TampilkanPratinjau(path);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Gagal membuat pratinjau naskah Perdes");
                await _messageService.ShowErrorAsync("Pratinjau naskah gagal dibuat: " + ex.Message);
            }
        }

        private void TampilkanPratinjau(string path)
        {
            Window? jendela = null;
            var preview = _previewFactory(
                $"Pratinjau Naskah {LabelJenis(_jenisKeputusan)}", path, () => jendela?.Close());
            jendela = new Window
            {
                Title = preview.Title,
                Content = new SuDesApp.Wpf.Views.PdfPreviewView { DataContext = preview },
                Owner = Application.Current?.MainWindow,
                Width = 1100,
                Height = 860,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ShowInTaskbar = false
            };
            jendela.ShowDialog();
        }

    }
}
