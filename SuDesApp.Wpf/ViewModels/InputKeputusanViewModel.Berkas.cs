using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using SuDesApp.Utilities;
using SuDesApp.Wpf.Mvvm;

namespace SuDesApp.Wpf.ViewModels
{
    public partial class InputKeputusanViewModel : ObservableObject, IJudulHalaman
    {
        /// <summary>
        /// Memilih berkas lampiran. Word (.docx/.doc) dibaca untuk isi otomatis — berkas
        /// .doc lama dikonversi otomatis lebih dulu; PDF hanya dilampirkan — isinya tidak
        /// dibaca, pengguna diingatkan mengisi formulir secara manual.
        /// </summary>
        private async Task PickFileAsync()
        {
            try
            {
                var dlg = new OpenFileDialog
                {
                    Title = "Pilih berkas Word atau PDF",
                    Filter = "Dokumen Word / PDF|*.docx;*.doc;*.pdf|Word (.docx)|*.docx|Word 97-2003 (.doc)|*.doc|PDF (.pdf)|*.pdf"
                };
                if (dlg.ShowDialog() != true) return;

                if (string.Equals(Path.GetExtension(dlg.FileName), ".pdf", StringComparison.OrdinalIgnoreCase))
                {
                    // PDF: lampirkan saja, jangan dibaca isinya.
                    _pdfFilePath = dlg.FileName;
                    _wordFilePath = string.Empty;
                    UpdateFileState();

                    if (NaskahMenjadiBerkasArsip)
                    {
                        await PeringatkanLampiranDiabaikanAsync();
                    }
                    else
                    {
                        await _messageService.ShowInfoAsync(
                            "Berkas PDF dipilih.\n\nIsi formulir (Nomor, Tanggal, Tentang, Keterangan) diisi manual ya — aplikasi tidak membaca isi berkas PDF.\n\nBerkas akan tersalin ke arsip saat data disimpan.");
                    }
                    return;
                }

                // Word: lampirkan lalu isi otomatis.
                _wordFilePath = dlg.FileName;
                _pdfFilePath = string.Empty;
                UpdateFileState();

                // Auto-isi otomatis setelah berkas dipilih.
                await FillFromWordAsync();

                if (NaskahMenjadiBerkasArsip)
                {
                    await PeringatkanLampiranDiabaikanAsync();
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Gagal memilih berkas lampiran");
                await _messageService.ShowErrorAsync("Gagal membuka berkas: " + ex.Message);
            }
        }

        private void UpdateFileState()
        {
            OnPropertyChanged(nameof(WordFileDisplay));
            OnPropertyChanged(nameof(HasStoredOrPickedFile));
            ((AsyncRelayCommand)OpenWordFileCommand).RaiseCanExecuteChanged();
        }

        /// <summary>Peringatan yang sama untuk Word dan PDF saat naskah sudah menang.</summary>
        private Task PeringatkanLampiranDiabaikanAsync() => _messageService.ShowWarningAsync(
            "Berkas dipilih, tetapi naskah halaman sudah berisi.\n\nSaat disimpan, aplikasi menerbitkan PDF dari naskah halaman; berkas ini tidak disalin ke arsip.\n\nKosongkan halaman naskah bila ingin memakai berkas ini.");

        /// <summary>Membuka berkas yang baru dipilih atau yang tersimpan di arsip.</summary>
        private async Task OpenAttachedFileAsync()
        {
            string? target = null;
            if (!string.IsNullOrWhiteSpace(_wordFilePath)) target = _wordFilePath;
            else if (!string.IsNullOrWhiteSpace(_pdfFilePath)) target = _pdfFilePath;
            else if (!string.IsNullOrWhiteSpace(_storedFileName)) target = _repository.ResolveWordFullPath(_storedFileName);

            if (string.IsNullOrWhiteSpace(target) || !File.Exists(target))
            {
                await _messageService.ShowWarningAsync("Berkas tidak ditemukan.");
                return;
            }

            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = target,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Gagal membuka berkas: {Path}", target);
                await _messageService.ShowErrorAsync("Gagal membuka berkas: " + ex.Message);
            }
        }

        private async Task FillFromWordAsync()
        {
            if (!HasWordFile) return;
            IsLoadingWord = true;
            try
            {
                var content = await _wordReader.ReadAsync(_wordFilePath);
                var fields = WordTextParser.ExtractKeputusanFields(content.FullText, content.Paragraphs);

                // Deteksi jenis dokumen dari isi berkas
                var detectedType = WordTextParser.DetectDocumentType(content.FullText);

                // Saat mengisi PERDES dari jenis lain, dokumen Word yang ternyata
                // PERDES dibatalkan agar formulir tetap memakai naskah halaman.
                // Saat sudah berada di alur PERDES, berkas tetap boleh dipilih,
                // tetapi hanya dipakai bila naskah halaman masih kosong.
                if (string.Equals(detectedType, "PERDES", StringComparison.OrdinalIgnoreCase) && !IsPerdes)
                {
                    _wordFilePath = string.Empty;
                    UpdateFileState();
                    await _messageService.ShowWarningAsync(
                        "Berkas ini terdeteksi Peraturan Desa.\n\n" +
                        "Peraturan Desa disusun sebagai halaman naskah di menu PERDES, bukan sebagai lampiran Word. " +
                        "Buka tab PERDES lalu sunting halaman naskahnya.");
                    return;
                }

                if (!string.Equals(detectedType, _jenisKeputusan, StringComparison.OrdinalIgnoreCase) && detectedType != "Unknown")
                {
                    // Tawarkan opsi memindahkan formulir (dan data yang sedang diedit)
                    // ke arsip jenis yang benar, tanpa memilih ulang berkas.
                    bool pindah = await _messageService.ShowConfirmationAsync(
                        "Jenis Berkas Tidak Sesuai",
                        $"Berkas terdeteksi {LabelJenis(detectedType)}, sedangkan formulir ini untuk {LabelJenis(_jenisKeputusan)}.\n\n" +
                        $"Pindahkan formulir ke arsip {LabelJenis(detectedType)} dan lanjutkan dengan berkas ini?\n\n" +
                        $"Pilih \"Tidak\" untuk membatalkan pemilihan berkas.");

                    if (pindah)
                    {
                        // Pindahkan formulir ke arsip jenis yang benar; berkas tetap dipakai.
                        _jenisKeputusan = detectedType.ToUpperInvariant();
                        Title = (_editData != null ? "Edit " : "Input ") + LabelJenis(_jenisKeputusan);
                        OnPropertyChanged(nameof(IsPerdes));
                        OnPropertyChanged(nameof(IsBukanPerdes));
                        OnPropertyChanged(nameof(NaskahMenjadiBerkasArsip));
                        // Lanjut ke pengisian otomatis di bawah dengan jenis yang baru.
                    }
                    else
                    {
                        var msg = $"Pemilihan berkas dibatalkan.\n\n" +
                                  $"Silakan gunakan menu yang sesuai:\n" +
                                  $"- Surat Keputusan (SK)  -> Jenis \"SK\"\n" +
                                  $"- Peraturan Desa        -> Jenis \"Perdes\"\n" +
                                  $"- Keputusan Kepala Desa -> Jenis \"Perkades\"\n\n" +
                                  $"Atau pilih ulang berkas untuk melanjutkan di formulir ini.";
                        await _messageService.ShowWarningAsync(msg);

                        // Batalkan pemilihan file - bersihkan path dan UI
                        _wordFilePath = string.Empty;
                        UpdateFileState();
                        return; // Hentikan pengisian otomatis
                    }
                }

                bool changed = false;
                if (!string.IsNullOrWhiteSpace(fields.Nomor) && string.IsNullOrWhiteSpace(Nomor))
                {
                    Nomor = fields.Nomor; changed = true;
                }
                if (!string.IsNullOrWhiteSpace(fields.TanggalDdMmYyyy) && string.IsNullOrWhiteSpace(Tanggal))
                {
                    Tanggal = fields.TanggalDdMmYyyy; changed = true;
                }
                if (!string.IsNullOrWhiteSpace(fields.Tentang) && string.IsNullOrWhiteSpace(Tentang))
                {
                    Tentang = fields.Tentang; changed = true;
                }
                if (!string.IsNullOrWhiteSpace(fields.Keterangan) && string.IsNullOrWhiteSpace(Keterangan))
                {
                    Keterangan = fields.Keterangan; changed = true;
                }

                if (changed)
                    await _messageService.ShowInfoAsync("Formulir diisi otomatis dari berkas Word. Periksa dan koreksi jika diperlukan.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Gagal membaca/mengisi dari berkas Word");
                await _messageService.ShowErrorAsync(
                    "Tidak dapat membaca berkas Word. Pastikan berkas tidak rusak dan tidak sedang dibuka di aplikasi lain.\n\n" +
                    "Berkas .doc (Word lama) dikonversi otomatis memakai Microsoft Word; pastikan Microsoft Word terpasang di komputer ini.\n\n" +
                    ex.Message);
            }
            finally
            {
                IsLoadingWord = false;
            }
        }


    }
}
