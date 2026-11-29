using System;
using System.Collections.Generic;
using System.Linq;

namespace SuDesApp.Data.Models
{
    /// <summary>
    /// Aturan isian NTCR yang dipakai form, simpan, aktivasi, dan paket. Sebelumnya
    /// form WPF punya aturan lebih ketat daripada validator Core, sehingga surat bisa
    /// lolos aktivasi/paket dengan isian yang di form sudah ditolak.
    /// </summary>
    public static class NtcrValidationPolicy
    {
        public static IReadOnlyList<string> Validate(string? namaJenis, NtcrData? ntcr)
        {
            var errors = new List<string>();
            var jenis = (namaJenis ?? string.Empty).Trim().ToUpperInvariant();

            // N3 sengaja longgar: blanko isbat jarang dipakai dan lazim diisi tangan
            // di KUA, jadi seluruh isian pasangan boleh kosong.
            if (jenis == SuratConstants.NTCR_N3) return errors;

            if (ntcr == null)
            {
                errors.Add("Data NTCR tidak tersedia.");
                return errors;
            }

            if (string.IsNullOrWhiteSpace(ntcr.NamaIstri))
            {
                errors.Add("Nama calon istri tidak boleh kosong.");
            }

            if (string.IsNullOrWhiteSpace(ntcr.TempatLahirIstri))
            {
                errors.Add("Tempat lahir calon istri tidak boleh kosong.");
            }

            if (string.IsNullOrWhiteSpace(ntcr.TanggalLahirIstri))
            {
                errors.Add("Tanggal lahir calon istri tidak boleh kosong.");
            }

            if (jenis == SuratConstants.NTCR_N8)
            {
                ValidateN8(ntcr, errors);
                return errors;
            }

            ValidateIdentitasIstri(ntcr, errors);

            switch (jenis)
            {
                case SuratConstants.NTCR_N1:
                    ValidateOrangTuaN1(ntcr, errors);
                    break;
                case SuratConstants.NTCR_N2:
                    if (string.IsNullOrWhiteSpace(ntcr.TujuanKua))
                        errors.Add("KUA/PPN tujuan surat tidak boleh kosong (blanko N2).");
                    if (string.IsNullOrWhiteSpace(ntcr.HariTanggalJamAkad))
                        errors.Add("Hari/tanggal/jam akad nikah tidak boleh kosong (blanko N2).");
                    if (string.IsNullOrWhiteSpace(ntcr.TempatAkad))
                        errors.Add("Tempat akad nikah tidak boleh kosong (blanko N2).");
                    break;
                case SuratConstants.NTCR_N5:
                    ValidateOrangTuaN5(ntcr, errors);
                    break;
                case SuratConstants.NTCR_N6:
                    if (string.IsNullOrWhiteSpace(ntcr.TanggalMeninggal))
                        errors.Add("Tanggal meninggal dunia wajib diisi (blanko N6).");
                    if (string.IsNullOrWhiteSpace(ntcr.TempatMeninggal))
                        errors.Add("Tempat meninggal dunia wajib diisi (blanko N6).");
                    break;
            }

            return errors;
        }

        private static void ValidateIdentitasIstri(NtcrData ntcr, List<string> errors)
        {
            var nik = ntcr.NikIstri?.Trim() ?? string.Empty;
            if (nik.Length == 0)
            {
                errors.Add("NIK calon istri tidak boleh kosong.");
            }
            else if (nik.Length != 16 || !nik.All(char.IsDigit))
            {
                errors.Add("NIK calon istri harus 16 digit angka.");
            }

            if (string.IsNullOrWhiteSpace(ntcr.AgamaIstri) ||
                !SuratConstants.ValidAgama.Contains(ntcr.AgamaIstri.Trim(), StringComparer.OrdinalIgnoreCase))
            {
                errors.Add("Agama calon istri harus dipilih dari daftar yang tersedia.");
            }

            if (string.IsNullOrWhiteSpace(ntcr.PekerjaanIstri))
            {
                errors.Add("Pekerjaan calon istri tidak boleh kosong.");
            }
        }

        private static void ValidateN8(NtcrData ntcr, List<string> errors)
        {
            if (string.IsNullOrWhiteSpace(ntcr.AlamatIstri))
                errors.Add("Alamat calon istri tidak boleh kosong (blanko N8).");
            if (string.IsNullOrWhiteSpace(ntcr.DesaNumpang))
                errors.Add("Desa/kelurahan tempat numpang nikah tidak boleh kosong (blanko N8).");
            if (string.IsNullOrWhiteSpace(ntcr.KecamatanNumpang))
                errors.Add("Kecamatan tempat numpang nikah tidak boleh kosong (blanko N8).");
            if (string.IsNullOrWhiteSpace(ntcr.KabupatenNumpang))
                errors.Add("Kabupaten/kota tempat numpang nikah tidak boleh kosong (blanko N8).");
        }

        private static void ValidateOrangTuaN1(NtcrData ntcr, List<string> errors)
        {
            bool istri = string.Equals(ntcr.PihakDiterangkanN1, "Istri", StringComparison.OrdinalIgnoreCase);
            var ayah = istri ? ntcr.AyahCalonIstri : ntcr.AyahCalonSuami;
            var ibu = istri ? ntcr.IbuCalonIstri : ntcr.IbuCalonSuami;
            string sebutan = istri ? "calon istri" : "calon suami";

            if (string.IsNullOrWhiteSpace(ayah?.Nama))
                errors.Add($"Nama ayah {sebutan} tidak boleh kosong (blanko N1).");
            if (string.IsNullOrWhiteSpace(ibu?.Nama))
                errors.Add($"Nama ibu {sebutan} tidak boleh kosong (blanko N1).");
        }

        private static void ValidateOrangTuaN5(NtcrData ntcr, List<string> errors)
        {
            bool anak = string.Equals(ntcr.PihakAnakIzinOrtu, "Anak", StringComparison.OrdinalIgnoreCase);
            var ayah = anak ? ntcr.AyahCalonSuami : ntcr.AyahCalonIstri;
            var ibu = anak ? ntcr.IbuCalonSuami : ntcr.IbuCalonIstri;
            string sebutan = anak ? "anak" : "calon mempelai";

            if (string.IsNullOrWhiteSpace(ayah?.Nama))
                errors.Add($"Nama ayah/wali {sebutan} tidak boleh kosong (blanko N5).");
            if (string.IsNullOrWhiteSpace(ibu?.Nama))
                errors.Add($"Nama ibu/wali {sebutan} tidak boleh kosong (blanko N5).");
        }
    }
}
