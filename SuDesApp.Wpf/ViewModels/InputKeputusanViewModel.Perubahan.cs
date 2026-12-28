using System;
using System.Linq;
using System.Threading.Tasks;
using SuDesApp.Wpf.Mvvm;

namespace SuDesApp.Wpf.ViewModels
{
    public partial class InputKeputusanViewModel : ObservableObject, IJudulHalaman
    {
        private string[]? _keadaanAwal;

        /// <summary>
        /// Snapshot isian yang sudah dianggap titik awal. Satu-satunya tempat
        /// daftar keadaan form didefinisikan, supaya pencatatan dan pembandingan
        /// tidak bisa menyimpang saat ada kolom/halaman baru.
        /// </summary>
        private string[] KeadaanSekarang() =>
            new[]
            {
                _jenisKeputusan, Nomor ?? string.Empty, Tanggal ?? string.Empty,
                Tentang ?? string.Empty, Keterangan ?? string.Empty,
                _storedFileName ?? string.Empty, _wordFilePath ?? string.Empty, _pdfFilePath ?? string.Empty
            }
            .Concat(HalamanNaskah.Select(h => h.Judul + "\u001F" + h.Isi))
            .ToArray();

        /// <summary>Simpan keadaan awal setelah form selesai diisi (bukan saat konstruksi).</summary>
        private void CatatKeadaanAwal() => _keadaanAwal = KeadaanSekarang();

        /// <summary>Apakah ada isian/naskah/berkas yang berubah sejak form dibuka.</summary>
        private bool AdaPerubahan() =>
            _keadaanAwal != null && !_keadaanAwal.SequenceEqual(KeadaanSekarang());

        /// <summary>Tutup form, tetapi tanyakan dulu bila ada perubahan yang belum disimpan.</summary>
        private async Task CancelAsync()
        {
            if (_isBusy)
            {
                await _messageService.ShowInfoAsync("Tunggu sebentar — data sedang disimpan.");
                return;
            }

            if (AdaPerubahan())
            {
                bool buang = await _messageService.ShowConfirmationAsync(
                    "Buang perubahan?",
                    "Isian, naskah, atau berkas yang belum disimpan akan hilang. Tetap tutup formulir?");
                if (!buang) return;
            }

            RequestClose?.Invoke();
        }
    }
}
