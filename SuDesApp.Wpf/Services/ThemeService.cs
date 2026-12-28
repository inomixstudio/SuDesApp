using System;
using System.IO;
using System.Windows;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using SuDesApp.Wpf.Themes;

namespace SuDesApp.Wpf.Services
{
    /// <summary>
    /// Pengatur tema WPF. Mendukung sebelas tema warna (lihat
    /// <see cref="ThemeCatalog"/>) plus **Auto** yang mengikuti mode terang/gelap
    /// Windows — termasuk saat mode itu berubah ketika aplikasi berjalan.
    /// Menukar ResourceDictionary warna tema global (styles tetap di
    /// Themes/ThemeStyles.xaml) dan menyimpan pilihan ke
    /// %APPDATA%\SuDesApp\theme.config: berkas sebaris yang bisa dibaca jendela
    /// splash sebelum layanan mana pun dibuat.
    ///
    /// Kelas ini adalah SATU-SATUNYA pemilik "tema yang sedang dipilih";
    /// pemilih tema di sidebar hanya memproyeksikannya (lewat
    /// <see cref="TemaBerubah"/>) dan tidak menyimpan salinan keadaan sendiri.
    /// </summary>
    public class ThemeService : IDisposable
    {
        public const string Auto = ThemeCatalog.Auto;

        /// <summary>Tema default — hijau segar khas desa, terang dan profesional.</summary>
        public const string DefaultTheme = ThemeCatalog.DefaultTheme;

        private readonly ILogger<ThemeService> _logger;
        private readonly string? _jalurConfigUji;
        private readonly Func<bool>? _pembacaModeGelapUji;
        private string _current = DefaultTheme;
        private bool _isApplying = false;
        private bool _memantauSistem = false;

        /// <summary>Dinyalakan setelah tema benar-benar diterapkan ke ResourceDictionary
        /// aplikasi. Dipakai jendela untuk memperbarui ikonnya agar ikut warna tema, dan
        /// pemilih sidebar untuk memindahkan tanda centang.</summary>
        public event Action? TemaBerubah;

        public ThemeService(ILogger<ThemeService> logger)
            : this(logger, null, null)
        {
        }

        /// <summary>
        /// Seam uji: berkas preferensi dan pembaca mode gelap Windows bisa diganti.
        /// Tanpa ini, penjaga perilaku menu tema menulis ke theme.config milik
        /// pengguna sungguhan — uji yang mengubah preferensi orang bukan penjaga.
        /// </summary>
        internal ThemeService(
            ILogger<ThemeService> logger,
            string? jalurConfig,
            Func<bool>? pembacaModeGelap)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _jalurConfigUji = jalurConfig;
            _pembacaModeGelapUji = pembacaModeGelap;
            Restore();
        }

        public string Current => _current;

        /// <summary>Daftar tema yang tersedia.</summary>
        public static string[] GetAvailableThemes() => ThemeCatalog.GetAvailableThemes();

        /// <summary>Nama tampilan tema.</summary>
        public static string GetDisplayName(string theme) => ThemeCatalog.GetDisplayName(theme);

        /// <summary>Deskripsi tema untuk tooltip dan bantuan aksesibilitas.</summary>
        public static string GetDescription(string theme) => ThemeCatalog.GetDescription(theme);

        /// <summary>Nama aksesibilitas tombol pilihan tema.</summary>
        public static string GetAccessibilityName(string theme) => ThemeCatalog.GetAccessibilityName(theme);

        /// <summary>Selesaikan tema "Auto" mengikuti mode terang/gelap Windows.</summary>
        public static string ResolveEffective(string theme) => ResolveEffective(theme, IsSystemDarkMode);

        internal static string ResolveEffective(string theme, Func<bool> pembacaModeGelap)
        {
            if (!Auto.Equals(theme, StringComparison.OrdinalIgnoreCase))
            {
                return theme;
            }
            return pembacaModeGelap() ? ThemeCatalog.Dark : ThemeCatalog.Light;
        }

        /// <summary>
        /// Baca tema tersimpan dari config TANPA menyentuh ResourceDictionary
        /// aplikasi. Dipakai jendela splash yang tampil sebelum ResourceDictionary
        /// tema dimuat, agar warnanya langsung sesuai pilihan pengguna.
        /// Nilai dikembalikan dalam ejaan katalog (lihat <see cref="ThemeCatalog.Canonical"/>).
        /// </summary>
        internal static string BacaTemaTersimpan() => BacaTemaTersimpan(JalurConfig);

        internal static string BacaTemaTersimpan(string jalur)
        {
            try
            {
                if (File.Exists(jalur))
                {
                    string saved = File.ReadAllText(jalur).Trim();
                    return ThemeCatalog.Canonical(saved);
                }
            }
            catch (Exception ex)
            {
                // Berkas preferensi rusak/tidak terbaca bukan kegagalan aplikasi:
                // jatuh ke tema default, tetapi tetap tinggalkan jejak diagnosis.
                System.Diagnostics.Debug.WriteLine("Tema tersimpan tidak terbaca: " + ex.Message);
            }
            return DefaultTheme;
        }

        /// <summary>URI ResourceDictionary sebuah tema (sudah melalui ResolveEffective bila perlu).</summary>
        internal static Uri UriTema(string theme) =>
            PemuatanTema.Alamat($"Themes/{ThemeCatalog.ResourceName(theme)}Theme.xaml");

        private static string JalurConfig => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "SuDesApp", "theme.config");

        private string JalurConfigTersimpan => _jalurConfigUji ?? JalurConfig;

        private static bool IsSystemDarkMode()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                if (key?.GetValue("AppsUseLightTheme") is int value)
                {
                    return value == 0;
                }
            }
            catch (Exception ex)
            {
                // Registri tidak terbaca: fallback ke tema terang, catat untuk diagnosis.
                System.Diagnostics.Debug.WriteLine("Mode gelap Windows tidak terbaca: " + ex.Message);
            }
            return false;
        }

        /// <summary>Muat tema tersimpan dari file config (dipanggil saat startup).</summary>
        public void Restore() => ApplyCore(BacaTemaTersimpan(JalurConfigTersimpan));

        /// <summary>Terapkan tema lalu simpan ke config. Nilai: Light/Dark/Blue/Green/Pink/Slate/HighContrast/Orbit/Ember/Kanagawa/Blossom/Auto.</summary>
        /// <summary>
        /// Terapkan tema dan simpan pilihannya. Mengembalikan false bila tema
        /// sudah berlaku tetapi GAGAL disimpan — pilihannya tidak bertahan sampai
        /// aplikasi dibuka lagi, dan pemanggil wajib memberi tahu pengguna
        /// (tanpa itu pengguna hanya melihat centang yang menyesatkan).
        /// </summary>
        public bool Apply(string theme)
        {
            var dipilih = ThemeCatalog.Canonical(theme);

            ApplyCore(dipilih);

            try
            {
                var jalur = JalurConfigTersimpan;
                var dir = Path.GetDirectoryName(jalur);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                File.WriteAllText(jalur, _current);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Gagal menyimpan tema");
                return false;
            }
        }

        private void ApplyCore(string theme)
        {
            if (_isApplying) return;
            _isApplying = true;
            try
            {
                // "Auto" berjanji mengikuti Windows, jadi janji itu harus ditepati
                // juga ketika Windows berganti mode saat aplikasi berjalan.
                PasangPemantauanSistem(theme);

                var effective = ResolveEffective(theme, _pembacaModeGelapUji ?? IsSystemDarkMode);
                var targetUri = UriTema(effective);

                var dictionaries = Application.Current?.Resources?.MergedDictionaries;
                if (dictionaries is null)
                {
                    // Belum ada aplikasi (utas splash, proses uji): preferensi tetap
                    // tercatat, kamus akan dipasang saat Restore() berikutnya.
                    _current = theme;
                    return;
                }

                // Kamus warna tema adalah kamus yang berkasnya bernama *Theme.xaml.
                // ThemeStyles.xaml (gaya) dan PaletTetap.xaml (warna yang memang
                // tetap) tidak cocok pola itu, jadi tidak perlu disaring lagi.
                ResourceDictionary? themeDictionary = null;
                foreach (var dict in dictionaries)
                {
                    if (dict.Source is null) continue;
                    if (dict.Source.OriginalString.EndsWith("Theme.xaml", StringComparison.OrdinalIgnoreCase))
                    {
                        themeDictionary = dict;
                        break;
                    }
                }

                // Menukar Source memaksa WPF mengurai ulang BAML kamus itu. Kalau
                // pilihan dan tema efektif keduanya tidak berubah — klik tema yang
                // sudah terpilih, atau denyut preferensi Windows yang tidak
                // menyentuh Auto — tidak ada yang perlu ditukar dan tidak ada
                // alasan membunyikan TemaBerubah. Uri tidak membandingkan nilai
                // lewat operator ==, jadi alamatnya dibandingkan sebagai teks.
                if (_current == theme
                    && themeDictionary is not null
                    && string.Equals(themeDictionary.Source?.OriginalString, targetUri.OriginalString,
                                     StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                if (themeDictionary is null)
                {
                    dictionaries.Add(new ResourceDictionary { Source = targetUri });
                }
                else
                {
                    themeDictionary.Source = targetUri;
                }

                _current = theme;
                _logger.LogInformation("Tema diterapkan: {Theme}", theme);
                TemaBerubah?.Invoke();
            }
            finally
            {
                _isApplying = false;
            }
        }

        /// <summary>
        /// Berlangganan perubahan preferensi Windows hanya bila pilihan pengguna
        /// "Auto". Peristiwa ini datang dari utas pesan SystemEvents, bukan utas UI,
        /// jadi pemakaiannya wajib lewat dispatcher halaman — dan hanya dispatcher
        /// <c>Application.Current</c> yang boleh dipakai (lihat catatan AGENTS.md).
        /// </summary>
        private void PasangPemantauanSistem(string theme)
        {
            bool perlu = Auto.Equals(theme, StringComparison.OrdinalIgnoreCase)
                         && Application.Current is not null;
            if (perlu == _memantauSistem) return;

            try
            {
                if (perlu) SystemEvents.UserPreferenceChanged += Sistem_PreferensiBerubah;
                else SystemEvents.UserPreferenceChanged -= Sistem_PreferensiBerubah;
                _memantauSistem = perlu;
            }
            catch (Exception ex)
            {
                // Tanpa pemantauan tema tetap berlaku sampai aplikasi dibuka lagi:
                // kemunduran yang terlihat, bukan kegagalan.
                _logger.LogWarning(ex, "Pemantauan mode gelap Windows tidak bisa dipasang.");
            }
        }

        private void Sistem_PreferensiBerubah(object? sender, UserPreferenceChangedEventArgs e)
        {
            // Windows melaporkan mode terang/gelap lewat WM_SETTINGCHANGE dengan
            // lParam "ThemeChanged", dan pemetaan .NET ke kategori mana pun bisa
            // berubah antar rilis — jadi jangan menyaring kategori di sini.
            // Yang murah dan tahan lama: baca ulang registri dan biarkan
            // ApplyCore membuang sendiri bila tidak ada yang berubah.
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher is null) return;

            dispatcher.BeginInvoke(new Action(PerbaruiDariSistem));
        }

        /// <summary>
        /// Resolusi ulang tema dari keadaan Windows sekarang. Dipanggil lewat
        /// dispatcher saat SystemEvents mengetuk, dan langsung oleh uji: jalur
        /// "janji Auto ditepati" harus bisa dibuktikan tanpa memalsukan peristiwa
        /// sistem. ApplyCore membuang sendiri bila tidak ada yang berubah.
        /// </summary>
        internal void PerbaruiDariSistem() => ApplyCore(_current);

        public void Dispose()
        {
            if (!_memantauSistem) return;
            SystemEvents.UserPreferenceChanged -= Sistem_PreferensiBerubah;
            _memantauSistem = false;
        }
    }
}
