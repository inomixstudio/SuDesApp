using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;
using Microsoft.Extensions.Logging;
using SuDesApp.ControlSurat;
using SuDesApp.Data.Models;
using SuDesApp.GeneratorPdf;
using SuDesApp.Utilities;
using SuDesApp.Wilayah;
using SuDesApp.Wpf.Mvvm;
using SuDesApp.Wpf.Services;

namespace SuDesApp.Wpf.ViewModels
{
    public partial class SetelanViewModel : ObservableObject
    {
        // =================================================================
        // Pengaturan cetak (ukuran kertas & logo kop). Disimpan langsung ke
        // preferensi aplikasi, jadi tidak ikut tombol "Simpan" data desa.
        // =================================================================

        private UkuranKertasSurat _ukuranKertas = UkuranKertasSurat.A4;
        private string _jalurLogo = string.Empty;

        /// <summary>Ukuran kertas A4 (bawaan aplikasi).</summary>
        public bool UkuranKertasA4
        {
            get => _ukuranKertas == UkuranKertasSurat.A4;
            set { if (value) TerapkanUkuranKertas(UkuranKertasSurat.A4); }
        }

        /// <summary>Ukuran kertas F4/Folio (215 x 330 mm — kertas yang dibeli kantor).</summary>
        public bool UkuranKertasF4
        {
            get => _ukuranKertas == UkuranKertasSurat.F4;
            set { if (value) TerapkanUkuranKertas(UkuranKertasSurat.F4); }
        }

        /// <summary>Jalur gambar logo kop yang sedang dipakai (untuk pratinjau).</summary>
        public string JalurLogo
        {
            get => _jalurLogo;
            private set
            {
                if (SetProperty(ref _jalurLogo, value))
                {
                    OnPropertyChanged(nameof(AdaLogo));
                    OnPropertyChanged(nameof(KeteranganLogo));
                }
            }
        }

        public bool AdaLogo => !string.IsNullOrWhiteSpace(_jalurLogo);

        /// <summary>Keterangan asal logo: bawaan aplikasi, pilihan pengguna, atau lambang kabupaten.</summary>
        public string KeteranganLogo
        {
            get
            {
                if (!AdaLogo)
                {
                    return "Belum ada gambar logo — kop surat akan dicetak tanpa logo.";
                }

                return KlasifikasiLogo(_jalurLogo) switch
                {
                    AsalLogoTampil.Unggahan => $"Logo pilihan Anda: {System.IO.Path.GetFileName(_jalurLogo)}",
                    AsalLogoTampil.LambangKabupaten =>
                        $"Lambang kabupaten/kota yang dipakai kop: {System.IO.Path.GetFileName(_jalurLogo)}",
                    _ => "Logo bawaan aplikasi.",
                };
            }
        }

        /// <summary>Asal berkas logo yang benar-benar dipakai kop — lihat <see cref="AsalLogo"/>.</summary>
        internal enum AsalLogoTampil
        {
            /// <summary>Tidak ada gambar sama sekali (kop dicetak tanpa logo).</summary>
            TanpaGambar,

            /// <summary>Logo bawaan aplikasi.</summary>
            Bawaan,

            /// <summary>Logo yang diunggah pengguna sendiri.</summary>
            Unggahan,

            /// <summary>Lambang kabupaten/kota terpilih dari folder LogosKabupaten.</summary>
            LambangKabupaten,
        }

        /// <summary>
        /// Kelaskan berkas logo yang BENAR-BENAR dipakai kop dari jalur efektifnya,
        /// bukan dari kunci preferensi. Dulu keterangannya hanya membedakan "logo Anda"
        /// dan "logo bawaan", sehingga lambang kabupaten yang sedang tampil dilaporkan
        /// sebagai logo bawaan — dan logo Anda tetap disebut saat justru lambang
        /// kabupaten yang menutupinya di kop.
        /// </summary>
        internal static AsalLogoTampil KlasifikasiLogo(string? jalurEfektif)
        {
            if (string.IsNullOrWhiteSpace(jalurEfektif))
            {
                return AsalLogoTampil.TanpaGambar;
            }

            if (SamaBerkas(jalurEfektif, PengaturanCetak.GetJalurLogo()))
            {
                return AsalLogoTampil.Unggahan;
            }

            return SamaBerkas(jalurEfektif, PengaturanCetak.JalurLogoBawaan())
                ? AsalLogoTampil.Bawaan
                : AsalLogoTampil.LambangKabupaten;
        }

        private static bool SamaBerkas(string? a, string? b) =>
            !string.IsNullOrWhiteSpace(a) && !string.IsNullOrWhiteSpace(b) &&
            string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);

        /// <summary>Keterangan asal logo untuk pratinjau dan keterangan ukuran kertas.</summary>
        internal static string AsalLogo(string? jalurEfektif) => KlasifikasiLogo(jalurEfektif) switch
        {
            AsalLogoTampil.Unggahan => $"logo Anda ({System.IO.Path.GetFileName(jalurEfektif)})",
            AsalLogoTampil.Bawaan => "logo bawaan aplikasi",
            AsalLogoTampil.LambangKabupaten => $"lambang kabupaten/kota ({System.IO.Path.GetFileName(jalurEfektif)})",
            _ => "tanpa gambar logo",
        };


    }
}
