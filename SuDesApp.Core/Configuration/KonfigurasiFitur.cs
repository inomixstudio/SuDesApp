namespace SuDesApp.Configuration
{
    /// <summary>
    /// Sakelar fitur tingkat PRODUK — satu tempat untuk mematikan fitur di
    /// seluruh aplikasi tanpa membongkar kodenya. Fitur yang dimatikan tetap
    /// utuh di basis kode (halaman, rute, layanan latar, dan gerbangnya);
    /// aplikasi hanya tidak menawarkannya dan tidak menjalankannya.
    ///
    /// <para>
    /// Keputusan produk Desember 2026: SuDesApp dipakai sebagai aplikasi
    /// gratis — aktivasi lisensi, sinkron Android, dan menu IDM dimatikan atas
    /// permintaan pemilik produk. Untuk mengaktifkan kembali sebuah fitur:
    /// balikkan nilainya di sini, jalankan test gerbangnya
    /// (<c>dotnet test --filter "FullyQualifiedName~SakelarFitur"</c>), dan
    /// untuk lisensi ikuti juga catatan di <c>docs/langganan-dan-lisensi.md</c>
    /// (pemanggilan startup di App.Startup.cs termasuk zona terkunci).
    /// </para>
    /// </summary>
    public static class KonfigurasiFitur
    {
        /// <summary>
        /// Aktivasi lisensi/langganan. <c>false</c> = aplikasi gratis penuh:
        /// tidak ada menu Aktivasi Lisensi, chip status, popup trial, server
        /// lisensi lokal, denyut sambungan, maupun pemeriksaan lisensi di
        /// latar belakang; gerbang fitur tidak pernah mengunci
        /// (lihat <c>PenjagaLisensi.GerbangDinonaktifkan</c>).
        /// </summary>
        public static bool LisensiAktif { get; set; } = false;

        /// <summary>
        /// Sinkron Android via Supabase. <c>false</c> = tidak ada menu Sinkron
        /// Android, pemantau perangkat/impor otomatis, penerbitan kop &amp;
        /// skema, maupun chip status Android di status bar.
        /// </summary>
        public static bool SinkronAndroidAktif { get; set; } = false;

        /// <summary>
        /// Menu "Indeks Desa &amp; IDM", pemantau data IDM tahun baru, dan teks
        /// status IDM di status bar. <c>false</c> = fitur IDM tidak ditawarkan.
        /// </summary>
        public static bool IdmAktif { get; set; } = false;
    }
}