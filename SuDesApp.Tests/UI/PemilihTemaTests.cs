using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using Microsoft.Extensions.Logging.Abstractions;
using SuDesApp.Utilities;
using SuDesApp.Wpf.Services;
using SuDesApp.Wpf.ViewModels;
using Xunit;

namespace SuDesApp.Tests.UI
{
    /// <summary>
    /// Perilaku menu <c>Tema</c> di sidebar — bukan hanya isi katalognya.
    ///
    /// <para>
    /// <see cref="TemaKonsistenTests"/> menjaga berkas tema dan aturan warna,
    /// tetapi tidak ada satu pun uji yang mengklik baris tema. Regresi yang
    /// benar-benar dilihat pengguna lolos diam-diam: centang yang tinggal di baris
    /// lama, preferensi "dark" yang diam-diam menerapkan tema lain, swatch
    /// "Otomatis" yang sama persis dengan "Terang", dan pilihan yang gagal
    /// disimpan tanpa pernah diberitahukan.
    /// </para>
    ///
    /// <para>
    /// Semua uji memakai <see cref="ThemeService"/> dengan berkas config dan
    /// pembaca mode gelap Windows palsu, jadi tidak ada yang menulis ke
    /// <c>%APPDATA%\SuDesApp\theme.config</c> milik pengguna sungguhan.
    /// </para>
    /// </summary>
    public sealed class PemilihTemaTests : IDisposable
    {
        private readonly string _folder;
        private readonly string _jalurConfig;
        private readonly List<ThemeService> _layaran = new();

        public PemilihTemaTests()
        {
            _folder = Path.Combine(Path.GetTempPath(), "sudes-pemilih-tema-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
            _jalurConfig = Path.Combine(_folder, "theme.config");
        }

        public void Dispose()
        {
            // Layanan yang berlangganan SystemEvents tidak boleh ditinggal hidup:
            // handler tetap menunjuk layanan yang sudah dibuang.
            foreach (var layanan in _layaran) layanan.Dispose();
            try { Directory.Delete(_folder, recursive: true); }
            catch (IOException) { /* sampah uji, bukan keadaan yang harus dipertahankan */ }
            catch (UnauthorizedAccessException) { /* idem */ }
        }

        private ThemeService BuatLayanan(Func<bool>? modeGelap = null, string? jalurConfig = null)
        {
            var layanan = new ThemeService(
                NullLogger<ThemeService>.Instance,
                jalurConfig ?? _jalurConfig,
                modeGelap ?? (() => false));
            _layaran.Add(layanan);
            return layanan;
        }

        /// <summary>Baris-baris menu Tema, dalam urutan yang ditampilkan sidebar.</summary>
        private List<NavItem> BarisTema(ThemeService layanan, IMessageService? pesan = null)
        {
            var menu = new FeatureNavigationViewModel(
                _ => () => { },
                new FormulirMenuService(BuatConfig(), NullLogger<FormulirMenuService>.Instance),
                layanan,
                pesan);

            return menu.MenuItems
                .Where(i => i.IsAccordion && i.Title == "Tema")
                .SelectMany(i => i.Children)
                .ToList();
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

        /// <summary>
        /// Jalankan di utas WPF bersama dan kembalikan kamus tema ke bawaan,
        /// karena Application dipakai bersama antar kelas uji.
        /// </summary>
        private void Jalankan(Action aksi) => UtasWpf.Jalankan(() =>
        {
            UtasWpf.PastikanAplikasi();
            try
            {
                aksi();
            }
            finally
            {
                BuatLayanan().Apply(ThemeService.DefaultTheme);
                File.Delete(_jalurConfig);
            }
        });

        private static string SumberTemaAktif()
        {
            var kamus = Application.Current.Resources.MergedDictionaries
                .FirstOrDefault(d => d.Source is not null
                    && d.Source.OriginalString.EndsWith("Theme.xaml", StringComparison.OrdinalIgnoreCase));
            return kamus?.Source?.OriginalString ?? string.Empty;
        }

        [Fact]
        public void SetiapTemaKatalogPunyaSatuBarisMenu()
        {
            Jalankan(() =>
            {
                var baris = BarisTema(BuatLayanan());
                var katalog = ThemeService.GetAvailableThemes();

                Assert.Equal(katalog.Length, baris.Count);
                Assert.Equal(ThemeService.DefaultTheme, baris[0].TemaId);
                Assert.All(baris, b =>
                {
                    Assert.False(string.IsNullOrWhiteSpace(b.Title));
                    Assert.False(string.IsNullOrWhiteSpace(b.Description));
                    Assert.StartsWith("Tema ", b.AccessibilityName, StringComparison.Ordinal);
                });
            });
        }

        [Fact]
        public void SwatchSetiapBarisBerbedaTermasukOtomatis()
        {
            // Dua baris dengan titik warna identik membuat pengguna memilih tanpa
            // tahu bedanya, dan "Otomatis" tidak diwakili warna tema mana pun.
            Jalankan(() =>
            {
                var baris = BarisTema(BuatLayanan());
                Assert.All(baris, b => Assert.NotNull(b.SwatchBrush));

                var otomatis = baris.Single(b => b.TemaId == ThemeService.Auto);
                Assert.IsType<LinearGradientBrush>(otomatis.SwatchBrush);

                var warnaLain = baris
                    .Where(b => b.SwatchBrush is SolidColorBrush)
                    .Select(b => ((SolidColorBrush)b.SwatchBrush!).Color)
                    .ToList();
                Assert.Equal(warnaLain.Count, warnaLain.Distinct().Count());
                Assert.DoesNotContain(otomatis.SwatchBrush, baris.Where(b => b != otomatis).Select(b => b.SwatchBrush));
            });
        }

        [Fact]
        public void KlikBarisTema_MenerapkanKamusDanMemindahkanPenanda()
        {
            Jalankan(() =>
            {
                var layanan = BuatLayanan();
                var baris = BarisTema(layanan);
                Assert.Equal(ThemeService.DefaultTheme, baris.Single(b => b.IsTemaAktif).TemaId);

                baris.Single(b => b.TemaId == "Orbit").Action!.Execute(null);

                Assert.Equal("Orbit", layanan.Current);
                Assert.Contains("OrbitTheme.xaml", SumberTemaAktif(), StringComparison.Ordinal);
                Assert.Equal(1, baris.Count(b => b.IsTemaAktif));
                Assert.Equal("Orbit", baris.Single(b => b.IsTemaAktif).TemaId);
                Assert.Equal("Orbit", File.ReadAllText(_jalurConfig).Trim());
            });
        }

        [Fact]
        public void EjaanLainPadaConfigTetapMenerapkanTemaYangDiminta()
        {
            // Berkas preferensi lama dapat menyimpan ejaan dengan kapitalisasi berbeda.
            Jalankan(() =>
            {
                File.WriteAllText(_jalurConfig, "dark");
                var layanan = BuatLayanan();
                var baris = BarisTema(layanan);

                Assert.Equal("Dark", layanan.Current);
                Assert.Contains("DarkTheme.xaml", SumberTemaAktif(), StringComparison.Ordinal);
                Assert.Equal("Dark", baris.Single(b => b.IsTemaAktif).TemaId);
            });
        }

        [Fact]
        public void PenandaIkutPerubahanTemaDariJalanLain()
        {
            // Pemilik keadaan adalah ThemeService. Kalau layanan yang mengganti
            // tema (pemantauan Windows, pemulihan), centang harus ikut — bukan
            // tinggal di baris yang terakhir diklik.
            Jalankan(() =>
            {
                var layanan = BuatLayanan();
                var baris = BarisTema(layanan);

                layanan.Apply("Ember");

                Assert.Equal("Ember", baris.Single(b => b.IsTemaAktif).TemaId);
            });
        }

        [Fact]
        public void StatusAksesibilitasHanyaUntukBarisAktif()
        {
            // Centang hanya terlihat oleh mata. Tanpa status ini pembaca layar
            // mendengar dua belas tombol "Tema X" yang identik.
            Jalankan(() =>
            {
                var layanan = BuatLayanan();
                var baris = BarisTema(layanan);

                baris.Single(b => b.TemaId == "Kanagawa").Action!.Execute(null);

                Assert.Equal("aktif", baris.Single(b => b.TemaId == "Kanagawa").StatusAksesibilitas);
                Assert.All(baris.Where(b => b.TemaId != "Kanagawa"),
                    b => Assert.Equal(string.Empty, b.StatusAksesibilitas));
            });
        }

        [Fact]
        public void AutoMengikutiModeGelapWindowsSaatDipilih()
        {
            Jalankan(() =>
            {
                var layanan = BuatLayanan(modeGelap: () => true);

                layanan.Apply(ThemeService.Auto);

                Assert.Equal(ThemeService.Auto, layanan.Current);
                Assert.Contains("DarkTheme.xaml", SumberTemaAktif(), StringComparison.Ordinal);
            });
        }

        [Fact]
        public void AutoIkutBerubahKetikaWindowsBerpindahMode()
        {
            // Baris "Otomatis" menjanjikan "Mengikuti mode terang atau gelap
            // Windows". Janji itu harus ditepati juga ketika Windows berpindah
            // mode saat aplikasi berjalan, bukan hanya pada saat diklik.
            Jalankan(() =>
            {
                var gelap = true;
                var layanan = BuatLayanan(() => gelap);
                var baris = BarisTema(layanan);
                layanan.Apply(ThemeService.Auto);

                gelap = false;
                layanan.PerbaruiDariSistem();

                Assert.Contains("LightTheme.xaml", SumberTemaAktif(), StringComparison.Ordinal);
                Assert.Equal(ThemeService.Auto, layanan.Current);
                Assert.Equal("aktif", baris.Single(b => b.TemaId == ThemeService.Auto).StatusAksesibilitas);

                // Denyut yang tidak mengubah apa pun tidak boleh mengocok kamus.
                var sumber = SumberTemaAktif();
                layanan.PerbaruiDariSistem();
                Assert.Equal(sumber, SumberTemaAktif());
            });
        }

        [Fact]
        public void GagalMenyimpanPilihan_DilaporkanKePengguna()
        {
            // Tanpa pesan ini pengguna hanya melihat centang baru dan mengira
            // pilihannya tersimpan, padahal tema kembali saat aplikasi dibuka.
            Jalankan(() =>
            {
                // Jalur simpan di bawah sebuah berkas: folder tidak bisa dibuat.
                File.WriteAllText(_jalurConfig, "Green");
                var layanan = BuatLayanan(jalurConfig: Path.Combine(_jalurConfig, "theme.config"));
                var pesan = new PerekamPesan();
                var baris = BarisTema(layanan, pesan);

                baris.Single(b => b.TemaId == "Blue").Action!.Execute(null);

                Assert.Contains("gagal disimpan", pesan.Peringatan ?? string.Empty, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("BlueTheme.xaml", SumberTemaAktif(), StringComparison.Ordinal);
            });
        }

        /// <summary>Merekam peringatan yang ditampilkan menu, tanpa dialog sungguhan.</summary>
        private sealed class PerekamPesan : IMessageService
        {
            public string? Peringatan { get; private set; }

            public Task ShowWarningAsync(string message)
            {
                Peringatan = message;
                return Task.CompletedTask;
            }

            public Task ShowErrorAsync(string message) => Task.CompletedTask;
            public Task ShowInfoAsync(string message) => Task.CompletedTask;
            public Task<bool> ShowConfirmationAsync(string title, string message) => Task.FromResult(false);

            public Task ShowMessageAsync(string message, string title, AppMessageButton buttons, AppMessageIcon icon) =>
                Task.CompletedTask;
        }
    }
}
