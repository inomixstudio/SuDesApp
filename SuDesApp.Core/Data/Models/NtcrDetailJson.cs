using System.Text.Json;

namespace SuDesApp.Data.Models
{
    /// <summary>
    /// Satu-satunya tempat serialisasi/deserialisasi DetailJson NTCR. Dipakai
    /// handler simpan dan query register supaya field khusus blanko (tujuan KUA,
    /// numpang nikah, kecamatan/kabupaten istri) tidak lagi hanya hidup di satu
    /// jalur baca.
    /// </summary>
    public static class NtcrDetailJson
    {
        private sealed class Detail
        {
            public string? KewarganegaraanIstri { get; set; }
            public string? PihakDiterangkanN1 { get; set; }
            public string? TujuanKua { get; set; }
            public string? HariTanggalJamAkad { get; set; }
            public string? TempatAkad { get; set; }
            public string? TanggalPenetapanIsbat { get; set; }
            public string? PengadilanAgama { get; set; }
            public string? LampiranTambahan { get; set; }
            public string? TanggalDiterima { get; set; }
            public string? PihakAnakIzinOrtu { get; set; }
            public string? PihakMeninggal { get; set; }
            public string? TanggalMeninggal { get; set; }
            public string? TempatMeninggal { get; set; }
            public string? DesaNumpang { get; set; }
            public string? KecamatanNumpang { get; set; }
            public string? KabupatenNumpang { get; set; }
            public string? KecamatanIstri { get; set; }
            public string? KabupatenIstri { get; set; }
            public NtcrOrangTua? AyahCalonSuami { get; set; }
            public NtcrOrangTua? IbuCalonSuami { get; set; }
            public NtcrOrangTua? AyahCalonIstri { get; set; }
            public NtcrOrangTua? IbuCalonIstri { get; set; }
        }

        public static string Serialize(NtcrData ntcr)
        {
            if (ntcr == null) return string.Empty;

            var detail = new Detail
            {
                KewarganegaraanIstri = ntcr.KewarganegaraanIstri,
                PihakDiterangkanN1 = ntcr.PihakDiterangkanN1,
                TujuanKua = ntcr.TujuanKua,
                HariTanggalJamAkad = ntcr.HariTanggalJamAkad,
                TempatAkad = ntcr.TempatAkad,
                TanggalPenetapanIsbat = ntcr.TanggalPenetapanIsbat,
                PengadilanAgama = ntcr.PengadilanAgama,
                LampiranTambahan = ntcr.LampiranTambahan,
                TanggalDiterima = ntcr.TanggalDiterima,
                PihakAnakIzinOrtu = ntcr.PihakAnakIzinOrtu,
                PihakMeninggal = ntcr.PihakMeninggal,
                TanggalMeninggal = ntcr.TanggalMeninggal,
                TempatMeninggal = ntcr.TempatMeninggal,
                DesaNumpang = ntcr.DesaNumpang,
                KecamatanNumpang = ntcr.KecamatanNumpang,
                KabupatenNumpang = ntcr.KabupatenNumpang,
                KecamatanIstri = ntcr.KecamatanIstri,
                KabupatenIstri = ntcr.KabupatenIstri,
                AyahCalonSuami = Kosong(ntcr.AyahCalonSuami) ? null : ntcr.AyahCalonSuami!.Clone(),
                IbuCalonSuami = Kosong(ntcr.IbuCalonSuami) ? null : ntcr.IbuCalonSuami!.Clone(),
                AyahCalonIstri = Kosong(ntcr.AyahCalonIstri) ? null : ntcr.AyahCalonIstri!.Clone(),
                IbuCalonIstri = Kosong(ntcr.IbuCalonIstri) ? null : ntcr.IbuCalonIstri!.Clone()
            };

            return JsonSerializer.Serialize(detail);
        }

        /// <summary>
        /// Terapkan DetailJson tanpa menjatuhkan seluruh baris register bila isinya
        /// rusak. Pemanggil mencatat <paramref name="error"/> sebagai peringatan.
        /// </summary>
        public static bool TryApply(NtcrData ntcr, string? detailJson, out string? error)
        {
            error = null;
            if (ntcr == null)
            {
                error = "Objek NTCR kosong.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(detailJson)) return true;

            try
            {
                var detail = JsonSerializer.Deserialize<Detail>(detailJson);
                if (detail == null)
                {
                    error = "DetailJson NTCR tidak berisi objek.";
                    return false;
                }

                ntcr.KewarganegaraanIstri = detail.KewarganegaraanIstri ?? ntcr.KewarganegaraanIstri;
                ntcr.PihakDiterangkanN1 = detail.PihakDiterangkanN1 ?? ntcr.PihakDiterangkanN1;
                ntcr.TujuanKua = detail.TujuanKua ?? ntcr.TujuanKua;
                ntcr.HariTanggalJamAkad = detail.HariTanggalJamAkad ?? ntcr.HariTanggalJamAkad;
                ntcr.TempatAkad = detail.TempatAkad ?? ntcr.TempatAkad;
                ntcr.TanggalPenetapanIsbat = detail.TanggalPenetapanIsbat ?? ntcr.TanggalPenetapanIsbat;
                ntcr.PengadilanAgama = detail.PengadilanAgama ?? ntcr.PengadilanAgama;
                ntcr.LampiranTambahan = detail.LampiranTambahan ?? ntcr.LampiranTambahan;
                ntcr.TanggalDiterima = detail.TanggalDiterima ?? ntcr.TanggalDiterima;
                ntcr.PihakAnakIzinOrtu = detail.PihakAnakIzinOrtu ?? ntcr.PihakAnakIzinOrtu;
                ntcr.PihakMeninggal = detail.PihakMeninggal ?? ntcr.PihakMeninggal;
                ntcr.TanggalMeninggal = detail.TanggalMeninggal ?? ntcr.TanggalMeninggal;
                ntcr.TempatMeninggal = detail.TempatMeninggal ?? ntcr.TempatMeninggal;
                ntcr.DesaNumpang = detail.DesaNumpang ?? ntcr.DesaNumpang;
                ntcr.KecamatanNumpang = detail.KecamatanNumpang ?? ntcr.KecamatanNumpang;
                ntcr.KabupatenNumpang = detail.KabupatenNumpang ?? ntcr.KabupatenNumpang;
                ntcr.KecamatanIstri = detail.KecamatanIstri ?? ntcr.KecamatanIstri;
                ntcr.KabupatenIstri = detail.KabupatenIstri ?? ntcr.KabupatenIstri;

                // DetailJson lama belum tentu memuat blok orang tua. Jangan kosongkan
                // data yang sudah terpasang hanya karena kuncinya tidak ada.
                if (!Kosong(detail.AyahCalonSuami))
                    (ntcr.AyahCalonSuami ??= new NtcrOrangTua()).CopyFrom(detail.AyahCalonSuami!);
                if (!Kosong(detail.IbuCalonSuami))
                    (ntcr.IbuCalonSuami ??= new NtcrOrangTua()).CopyFrom(detail.IbuCalonSuami!);
                if (!Kosong(detail.AyahCalonIstri))
                    (ntcr.AyahCalonIstri ??= new NtcrOrangTua()).CopyFrom(detail.AyahCalonIstri!);
                if (!Kosong(detail.IbuCalonIstri))
                    (ntcr.IbuCalonIstri ??= new NtcrOrangTua()).CopyFrom(detail.IbuCalonIstri!);
                return true;
            }
            catch (JsonException ex)
            {
                error = ex.Message;
                return false;
            }
        }

        /// <summary>
        /// Blok orang tua tanpa identitas nyata. DetailJson lama dapat berisi objek
        /// kosong; objek seperti itu tidak boleh mengosongkan nama dari kolom lama.
        /// </summary>
        private static bool Kosong(NtcrOrangTua? orang)
            => orang == null ||
               (string.IsNullOrWhiteSpace(orang.Nama) &&
                string.IsNullOrWhiteSpace(orang.BinBinti) &&
                string.IsNullOrWhiteSpace(orang.Nik) &&
                string.IsNullOrWhiteSpace(orang.TempatLahir) &&
                string.IsNullOrWhiteSpace(orang.TanggalLahir) &&
                string.IsNullOrWhiteSpace(orang.Agama) &&
                string.IsNullOrWhiteSpace(orang.Pekerjaan) &&
                string.IsNullOrWhiteSpace(orang.Alamat));
    }
}
