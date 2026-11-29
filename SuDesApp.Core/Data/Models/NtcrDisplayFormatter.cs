using System;
using System.Collections.Generic;
using System.Linq;

namespace SuDesApp.Data.Models
{
    /// <summary>
    /// Proyeksi teks NTCR yang sama untuk layar, ekspor, dan PDF register. Alamat
    /// istri menggabungkan kecamatan/kabupaten dari DetailJson supaya tidak lagi
    /// hanya menampilkan "Jl. Melati" saat kecamatan/kabupaten belum masuk kolom
    /// alamat.
    /// </summary>
    public static class NtcrDisplayFormatter
    {
        public static string CalonIstri(NtcrData? ntcr)
            => string.IsNullOrWhiteSpace(ntcr?.NamaIstri) ? "-" : ntcr!.NamaIstri!.Trim();

        public static string AlamatIstri(NtcrData? ntcr)
        {
            if (ntcr == null) return "-";
            return Gabung(ntcr.AlamatIstri, ntcr.KecamatanIstri, ntcr.KabupatenIstri);
        }

        public static string Tujuan(NtcrData? ntcr)
        {
            if (ntcr == null) return "-";

            var numpang = Gabung(ntcr.DesaNumpang, ntcr.KecamatanNumpang, ntcr.KabupatenNumpang);
            if (numpang != "-") return numpang;

            if (!string.IsNullOrWhiteSpace(ntcr.TujuanKua)) return ntcr.TujuanKua!.Trim();
            if (!string.IsNullOrWhiteSpace(ntcr.PengadilanAgama)) return ntcr.PengadilanAgama!.Trim();
            return "-";
        }

        private static string Gabung(params string?[] bagian)
        {
            var hasil = new List<string>();
            foreach (var bagianBersih in bagian
                         .Select(b => b?.Trim())
                         .Where(b => !string.IsNullOrWhiteSpace(b))
                         .Select(b => b!))
            {
                if (!hasil.Any(h => h.Contains(bagianBersih, StringComparison.OrdinalIgnoreCase)))
                {
                    hasil.Add(bagianBersih);
                }
            }

            return hasil.Count == 0 ? "-" : string.Join(", ", hasil);
        }
    }
}
