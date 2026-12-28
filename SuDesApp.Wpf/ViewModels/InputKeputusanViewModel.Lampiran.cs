using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using SuDesApp.Data.Models;
using SuDesApp.GeneratorPdf;
using SuDesApp.Wpf.Mvvm;

namespace SuDesApp.Wpf.ViewModels
{
    public partial class InputKeputusanViewModel : ObservableObject, IJudulHalaman
    {
        /// <summary>Ada berkas baru (Word/PDF) yang belum tersalin ke arsip.</summary>
        private bool HasNewAttachment => !string.IsNullOrWhiteSpace(_wordFilePath) || !string.IsNullOrWhiteSpace(_pdfFilePath);

        /// <summary>Menyalin berkas Word/PDF ke folder penyimpanan dan memperbarui kolom FileWord.</summary>
        private async Task SaveAttachmentAsync(DataKeputusan item)
        {
            string sourcePath = !string.IsNullOrWhiteSpace(_wordFilePath) ? _wordFilePath : _pdfFilePath;
            string ext = Path.GetExtension(sourcePath);
            var (fileName, destPath) = _repository.ResolveWordStorage(item.IdBarisExcel, item.JenisKeputusan, item.Nomor, ext);
            var oldPath = string.IsNullOrWhiteSpace(item.FileWord) ? null : _repository.ResolveWordFullPath(item.FileWord);

            // Ganti berkas hanya setelah salinan selesai; kegagalan tidak
            // menghilangkan lampiran lama.
            await GantiBerkasArsipAsync(destPath, sementara =>
                _fileService.CopyFileAsync(sourcePath, sementara, overwrite: true));

            item.FileWord = fileName;
            await _repository.UpdateAsync(item); // persist kolom FileWord

            if (oldPath != null && !string.Equals(oldPath, destPath, StringComparison.OrdinalIgnoreCase))
            {
                try { File.Delete(oldPath); }
                catch (Exception ex) { _logger.LogWarning(ex, "Berkas lampiran lama tidak dapat dihapus: {Path}", oldPath); }
            }

            _storedFileName = fileName;
            _wordFilePath = string.Empty;
            _pdfFilePath = string.Empty;
        }

        /// <summary>
        /// Tulis PDF naskah ke arsip, simpan sumber naskah di sampingnya, lalu
        /// perbarui kolom FileWord. Berkas lama (termasuk Word) dibersihkan bila
        /// jalurnya berbeda.
        /// </summary>
        private async Task SaveNaskahPdfAsync(DataKeputusan item, byte[] pdf, string? berkasLama)
        {
            var (fileName, destPath) = _repository.ResolveWordStorage(
                item.IdBarisExcel, item.JenisKeputusan, item.Nomor, ".pdf");
            var oldPath = string.IsNullOrWhiteSpace(berkasLama)
                ? null
                : _repository.ResolveWordFullPath(berkasLama);

            _fileService.EnsureDirectoryExists(Path.GetDirectoryName(destPath) ?? destPath);
            await GantiBerkasArsipAsync(destPath, sementara => File.WriteAllBytesAsync(sementara, pdf));

            item.FileWord = fileName;
            await _repository.UpdateAsync(item); // persist kolom FileWord
            NaskahPerdesStore.Simpan(destPath, AmbilNaskah());
            _storedFileName = fileName;

            if (oldPath != null && !string.Equals(oldPath, destPath, StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    File.Delete(oldPath);
                    NaskahPerdesStore.Hapus(oldPath);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Berkas Perdes lama tidak dapat dihapus: {Path}", oldPath);
                }
            }
        }

        /// <summary>
        /// Satu jalur penulisan arsip: tulis ke berkas sementara di folder yang
        /// sama, lalu ganti tujuan. Kegagalan tidak merusak berkas lama.
        /// </summary>
        private async Task GantiBerkasArsipAsync(string destPath, Func<string, Task> tulis)
        {
            string tempPath = destPath + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                await tulis(tempPath);
                File.Move(tempPath, destPath, overwrite: true);
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    try { File.Delete(tempPath); }
                    catch (Exception ex) { _logger.LogWarning(ex, "Berkas sementara gagal dihapus: {Path}", tempPath); }
                }
            }
        }
    }
}
