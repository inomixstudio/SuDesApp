using System.IO;
using SuDesApp.Data.Models;

namespace SuDesApp.Wpf.ViewModels
{
    /// <summary>Proyeksi satu baris buku SK / Peraturan; tidak berubah setelah dibuat.</summary>
    public sealed class KeputusanRow
    {
        public KeputusanRow(DataKeputusan data, int no, bool berkasTersedia)
        {
            Data = data;
            No = no;
            BerkasTersedia = berkasTersedia;
        }

        public DataKeputusan Data { get; }
        public int No { get; }
        public int IdBaris => Data.IdBarisExcel;
        public string Nomor => Data.Nomor;
        public string Tanggal => Data.Tanggal.ToString("dd-MM-yyyy");
        public string Tentang => Data.Tentang;
        public string Keterangan => Data.Keterangan;
        public string FileWord => Data.FileWord!;

        /// <summary>Ekstensi berkas lampiran tanpa titik (mis. DOCX / PDF), atau kosong.</summary>
        public string? EkstensiFile =>
            string.IsNullOrWhiteSpace(FileWord) ? null : Path.GetExtension(FileWord).TrimStart('.').ToUpperInvariant();

        /// <summary>Ada nama berkas lampiran pada data arsip, termasuk bila berkasnya hilang.</summary>
        public bool PunyaLampiran => !string.IsNullOrWhiteSpace(FileWord);

        /// <summary>Berkas lampiran benar-benar ada di folder arsip.</summary>
        public bool BerkasTersedia { get; }

        /// <summary>Tercatat punya lampiran, tetapi berkasnya tidak ditemukan.</summary>
        public bool BerkasHilang => PunyaLampiran && !BerkasTersedia;

        /// <summary>Nama baris untuk pembaca layar, bukan nama kelas VM.</summary>
        public string RingkasanBaris => $"{Nomor} — {Tentang} ({Tanggal})";
    }
}
