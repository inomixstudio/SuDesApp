using System;
using System.Collections.Generic;
using System.Windows;

namespace SuDesApp.Wpf.Themes
{
    /// <summary>
    /// SATU daftar urutan ResourceDictionary dasar aplikasi.
    ///
    /// App.xaml menyalin urutan ini (BAML tidak bisa memanggil C#), dan
    /// <c>TemaKonsistenTests.DaftarKamusDiApp_SamaDenganPemuatanTema</c>
    /// membandingkan keduanya: menambah kamus di satu tempat tanpa yang lain
    /// membuat build uji gagal. Itulah gunanya — bukan sebagai pemuat bersama.
    ///
    /// Bahaya yang dijaga nyata: ketika palet warna ditambahkan ke App.xaml,
    /// harness uji pernah tetap memuat daftar lamanya sehingga uji melihat tema
    /// "setengah jadi" — sebagian kunci warna tidak ada dan bagian yang seharusnya
    /// ikut tema tampil dengan warna bawaan WPF, tanpa galat apa pun.
    ///
    /// Urutan penting:
    ///   1. PaletTetap — warna yang sengaja tidak mengikuti tema;
    ///   2. ThemeStyles — gaya; memakai StaticResource ke palet;
    ///   3. tema bawaan — warna yang mengikuti tema;
    ///   4. kamus gaya bersama (notifikasi, navigasi, catatan rilis).
    ///
    /// Satu-satunya pemanggil kode adalah <see cref="Alamat"/>: layanan tema
    /// membentuk pack URI berkas tema aktif lewat dia, sah dari aplikasi maupun
    /// dari proses uji.
    /// </summary>
    public static class PemuatanTema
    {
        public const string Palet = "Themes/PaletTetap.xaml";
        public const string Styles = "Themes/ThemeStyles.xaml";
        public const string TemaBawaan = "Themes/GreenTheme.xaml";
        public const string NotifikasiInline = "Themes/NotifikasiInline.xaml";
        public const string NavKiri = "Themes/NavKiri.xaml";
        public const string KartuCatatanRilis = "Themes/KartuCatatanRilis.xaml";

        /// <summary>Kamus dasar, dalam urutan pemuatan yang benar.</summary>
        public static IReadOnlyList<string> BerkasDasar { get; } = new[]
        {
            Palet, Styles, TemaBawaan, NotifikasiInline, NavKiri, KartuCatatanRilis,
        };

        /// <summary>Alamat pack absolut — sah dari aplikasi maupun dari proses uji.</summary>
        public static Uri Alamat(string sumber) =>
            new("pack://application:,,,/SuDesApp;component/" + sumber, UriKind.Absolute);
    }
}
