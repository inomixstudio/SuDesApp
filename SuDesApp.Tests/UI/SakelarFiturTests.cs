using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using SuDesApp.Configuration;
using SuDesApp.Data.Repositories;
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

        /// <summary>
        /// Halaman Dokumentasi tidak mencantumkan panduan fitur yang sakelarnya
        /// mati ("Sumber resmi 2025" = dokumentasi Indeks Desa/IDM), sementara
        /// kelompok struktural lain tetap ada dan utuh. InitializeAsync ikut
        /// dijalankan: ia menyusun ulang daftar kelompok dan dulu mengaksesnya
        /// dengan INDEKS keras (kelompok[2]) — saat sakelar IDM off menghapus
        /// satu kelompok di depan, posisi bergeser dan pencarian lewat nama inilah
        /// yang menjaga kelompok "Panduan & referensi"/"Kebijakan" tidak saling
        /// tertimpa.
        /// </summary>
        [Fact]
        public async Task Dokumentasi_tidak_mencantumkan_panduan_fitur_yang_dimatikan()
        {
            var provider = new ServiceCollection().BuildServiceProvider();
            var vm = new DokumentasiViewModel(
                NullLogger<DokumentasiViewModel>.Instance,
                new NavigationService(provider, NullLogger<NavigationService>.Instance),
                new UnitOfWorkPalsu(),
                (_, _) => throw new NotSupportedException(),
                (_, _, _) => throw new NotSupportedException());

            // Konstruksi: panduan fitur dibekukan tidak ditawarkan; yang struktural tetap.
            Assert.Equal(
                KonfigurasiFitur.IdmAktif,
                vm.Kelompok.Any(k => k.Nama == "Sumber resmi 2025"));
            Assert.Contains(vm.Kelompok, k => k.Nama == "Panduan & referensi");
            Assert.Contains(vm.Kelompok, k => k.Nama == "Kebijakan");

            // InitializeAsync: DesaRepository stub melempar di dalam try/catch VM
            // (kabupaten null → tanpa regulasi lokal), lalu daftar kelompok
            // disusun ulang — tidak boleh ada kelompok yang tertimpa atau hilang.
            await vm.InitializeAsync();

            var panduan = vm.Kelompok.First(k => k.Nama == "Panduan & referensi");
            Assert.Contains(panduan.Dokumen, d => d.JalurRelatif == "api-desa.md");
            Assert.Contains(vm.Kelompok, k => k.Nama == "Kebijakan");
            Assert.Contains(vm.Kelompok, k => k.Nama == "Dasar regulasi");
            Assert.Equal(
                KonfigurasiFitur.IdmAktif,
                vm.Kelompok.Any(k => k.Nama == "Sumber resmi 2025"));
        }

        /// <summary>
        /// Lonceng: entri riwayat LAMA yang tujuannya termasuk fitur dimatikan
        /// tidak ikut dimuat (dan tidak menggelembungkan badge belum-dibaca),
        /// sementara entri fitur aktif tetap tampil. Penambahan saat jalan ke
        /// tujuan nonaktif ditolak di sumber — kalau tidak, lonceng menampilkan
        /// baris yang diklik tidak melakukan apa-apa (gerbang rutenya sudah
        /// tertutup) dan badge-nya berbohong.
        /// </summary>
        [Fact]
        public void Lonceng_menyaring_notifikasi_fitur_yang_dimatikan()
        {
            UtasWpf.Jalankan(() =>
            {
                UtasWpf.PastikanAplikasi();

                string jalurRiwayat = Path.Combine(_folder, "riwayat-notifikasi.json");
                File.WriteAllText(jalurRiwayat, """
                [
                  { "Jenis": "Info", "Judul": "Data IDM baru", "Isi": "Tahun baru tersedia.", "Dibuat": "2026-12-01T08:00:00", "Tujuan": "idm", "Dibaca": false },
                  { "Jenis": "Info", "Judul": "Pembaruan tersedia", "Isi": "Versi baru.", "Dibuat": "2026-12-02T08:00:00", "Tujuan": "pembaruan", "Dibaca": true }
                ]
                """);
                var store = new RiwayatNotifikasiStore(jalurRiwayat, NullLogger<RiwayatNotifikasiStore>.Instance);
                using var layanan = new NotificationService(NullLogger<NotificationService>.Instance, store);

                Assert.Equal(
                    KonfigurasiFitur.IdmAktif,
                    layanan.Items.Any(i => i.TujuanMenu == "idm"));
                Assert.Contains(layanan.Items, i => i.TujuanMenu == "pembaruan");

                // Badge tidak berbohong: entri IDM belum dibaca — kalau tersaring,
                // ia tidak dihitung.
                Assert.Equal(KonfigurasiFitur.IdmAktif ? 1 : 0, layanan.UnreadCount);

                // Saat jalan: pengirim ke tujuan nonaktif ditolak di sumber.
                layanan.Add(NotificationType.Info, "IDM lagi", "Seharusnya tidak muncul.", "idm");
                Assert.Equal(
                    KonfigurasiFitur.IdmAktif,
                    layanan.Items.Any(i => i.TujuanMenu == "idm"));
            });
        }

        /// <summary>
        /// Stub IUnitOfWork — semua anggota melempar. VM hanya menyimpannya;
        /// InitializeAsync menelan galat repo lewat try/catch-nya sendiri, dan
        /// factory halaman tidak pernah dipanggil selama uji ini.
        /// </summary>
        private sealed class UnitOfWorkPalsu : IUnitOfWork
        {
            public IDesaRepository DesaRepository => throw new NotSupportedException();
            public IWargaRepository WargaRepository => throw new NotSupportedException();
            public ISuratRepository SuratRepository => throw new NotSupportedException();
            public IJenisSuratRepository JenisSuratRepository => throw new NotSupportedException();
            public IIzinOrtuRepository IzinOrtuRepository => throw new NotSupportedException();
            public Task BeginTransactionAsync() => throw new NotSupportedException();
            public Task CommitTransactionAsync() => throw new NotSupportedException();
            public Task RollbackTransactionAsync() => throw new NotSupportedException();
            public Task<T> ExecuteInTransactionAsync<T>(Func<Task<T>> operation) => throw new NotSupportedException();
            public Task ExecuteInTransactionAsync(Func<Task> operation) => throw new NotSupportedException();
            public System.Data.IDbTransaction? CurrentTransaction => null;
            public SqliteConnection Connection { get; } = new("Data Source=:memory:");
            public bool HasActiveTransaction => false;
            public void Dispose() => Connection.Dispose();
        }
    }
}