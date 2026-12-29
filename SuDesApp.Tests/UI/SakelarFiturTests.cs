using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using Microsoft.Extensions.Logging.Abstractions;
using SuDesApp.Configuration;
using SuDesApp.Services;
using SuDesApp.Wpf.Services;
using SuDesApp.Wpf.ViewModels;
using Xunit;

namespace SuDesApp.Tests.UI
{
    /// <summary>
    /// Sakelar fitur produk (<see cref="KonfigurasiFitur"/>): fitur yang
    /// dimatikan tidak boleh ditawarkan di sidebar, tidak boleh dibuka
    /// rutenya, dan gerbang lisensi tidak boleh mengunci apa pun saat
    /// aktivasi lisensi dimatikan.
    ///
    /// <para>
    /// Semua assertion mengikuti nilai sakelar yang berlaku saat uji jalan —
    /// jadi kalau suatu fitur nanti diaktifkan lagi (sakelarnya dibalik),
    /// guard ini otomatis berubah menjadi "fitur harus terlihat kembali"
    /// tanpa perlu menyunting berkas ini. Kondisi sekarang (Desember 2026):
    /// aplikasi gratis penuh — lisensi, sinkron Android, dan IDM nonaktif.
    /// </para>
    /// </summary>
    public sealed class SakelarFiturTests : IDisposable
    {
        private readonly string _folder;
        private readonly List<ThemeService> _layananTema = new();

        public SakelarFiturTests()
        {
            _folder = Path.Combine(Path.GetTempPath(), "sudes-sakelar-fitur-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
        }

        public void Dispose()
        {
            // ThemeService berlangganan SystemEvents — jangan ditinggal hidup.
            foreach (var layanan in _layananTema) layanan.Dispose();
            try { Directory.Delete(_folder, recursive: true); }
            catch (IOException) { /* sampah uji, bukan keadaan yang dipertahankan */ }
            catch (UnauthorizedAccessException) { /* idem */ }
        }

        private AppConfig BuatConfig()
        {
            string berkas = Path.Combine(_folder, "config.json");
            File.WriteAllText(berkas, """
            {
              "AppConfig": {
                "databaseConnectionString": "Data Source=:memory:",
                "updateCheckUrl": null
              }
            }
            """);
            return new AppConfig(berkas);
        }

        private static IEnumerable<string> RouteDari(IEnumerable<NavItem> items)
        {
            foreach (var item in items)
            {
                if (!string.IsNullOrEmpty(item.Route)) yield return item.Route;
                foreach (var rute in RouteDari(item.Children)) yield return rute;
            }
        }

        /// <summary>
        /// Sidebar tidak menawarkan fitur yang sakelarnya mati. Rute lama dari
        /// notifikasi tetap tertutup lewat gerbang di Show*Async (satu pintu
        /// yang sama), jadi mencabut tombol saja tidak cukup untuk diuji di
        /// sini — yang dijaga uji ini: menu yang terlihat = fitur yang aktif.
        /// </summary>
        [Fact]
        public void Sidebar_hanya_menawarkan_fitur_yang_aktif()
        {
            UtasWpf.Jalankan(() =>
            {
                UtasWpf.PastikanAplikasi();
                var tema = new ThemeService(
                    NullLogger<ThemeService>.Instance,
                    Path.Combine(_folder, "theme.config"),
                    () => false);
                _layananTema.Add(tema);

                var menu = new FeatureNavigationViewModel(
                    _ => () => { },
                    new FormulirMenuService(BuatConfig(), NullLogger<FormulirMenuService>.Instance),
                    tema);

                var rute = RouteDari(menu.MenuItems).ToList();

                // Menu inti tetap ada — sakelar tidak boleh mengosongkan sidebar.
                Assert.Contains("register-surat", rute);

                if (!KonfigurasiFitur.LisensiAktif)
                {
                    Assert.DoesNotContain("langganan", rute);
                    Assert.DoesNotContain("pusat-administrasi", rute);
                }
                else
                {
                    Assert.Contains("langganan", rute);
                }

                if (!KonfigurasiFitur.SinkronAndroidAktif)
                    Assert.DoesNotContain("sinkron-android", rute);
                else
                    Assert.Contains("sinkron-android", rute);

                if (!KonfigurasiFitur.IdmAktif)
                    Assert.DoesNotContain("idm", rute);
                else
                    Assert.Contains("idm", rute);
            });
        }

        /// <summary>
        /// Gerbang lisensi mati total saat sakelar produk off: keadaan Demo
        /// (bawaan penjaga yang tidak pernah disegarkan) tidak lagi mengunci
        /// fitur — ini yang membuat aplikasi gratis penuh bisa dipakai tanpa
        /// pernah aktivasi. Bawaan properti tetap false, jadi perilaku Core
        /// dan seluruh uji lisensi lama tidak berubah.
        /// </summary>
        [Fact]
        public void GerbangLisensiNonaktif_tidak_mengunci_fitur()
        {
            var lisensi = new LisensiManager(NullLogger<LisensiManager>.Instance, new HttpClient());
            var penjaga = new PenjagaLisensi(lisensi, new TrialLokal(), NullLogger<PenjagaLisensi>.Instance);

            // Bawaan sakelar: Demo mengunci — perilaku lama utuh untuk uji Core.
            Assert.True(penjaga.Terkunci);
            Assert.False(penjaga.BolehCetakPdf());

            // Sakelar produk off (seperti yang diisi App.Layanan saat
            // KonfigurasiFitur.LisensiAktif = false): tidak ada yang terkunci.
            penjaga.GerbangDinonaktifkan = true;
            Assert.False(penjaga.Terkunci);
            Assert.True(penjaga.BolehCetakPdf());
            Assert.True(penjaga.BolehEksporExcel);
            Assert.True(penjaga.BolehSinkron);
        }

        /// <summary>
        /// Halaman Tentang tidak menawarkan langganan/sinkron/IDM yang sakelarnya
        /// mati, dan tetap menawarkannya saat sakelar dinyalakan kembali.
        /// </summary>
        [Fact]
        public void Tentang_mengikuti_sakelar_fitur()
        {
            UtasWpf.Jalankan(() =>
            {
                UtasWpf.PastikanAplikasi();
                var vm = new AboutViewModel(NullLogger<AboutViewModel>.Instance);

                Assert.Equal(
                    KonfigurasiFitur.LisensiAktif,
                    vm.DeskripsiSingkat.Contains("Berlangganan", StringComparison.OrdinalIgnoreCase));
                Assert.Equal(
                    KonfigurasiFitur.LisensiAktif,
                    vm.DeskripsiLengkap.Contains("berlangganan", StringComparison.OrdinalIgnoreCase));

                var adaKelompokLangganan = vm.FiturKelompok.Any(k => k.Judul == "Langganan");
                Assert.Equal(KonfigurasiFitur.LisensiAktif, adaKelompokLangganan);

                // Fitur inti tetap tercantum berapa pun posisi sakelarnya.
                Assert.NotEmpty(vm.Features);
            });
        }
    }
}