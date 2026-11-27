using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using SuDesApp.ControlSurat;
using SuDesApp.Data.Models;
using SuDesApp.Data.Repositories;
using SuDesApp.Utilities;
using SuDesApp.Wilayah;
using SuDesApp.Wpf.ViewModels;
using Xunit;

namespace SuDesApp.Tests.UI
{
    /// <summary>
    /// Jalur pembukaan halaman Pengaturan Surat.
    ///
    /// <para>
    /// Halaman ini hanya berarti setelah datanya dimuat: isian, pratinjau kop, lencana
    /// bagian, ukuran kertas, dan logo semuanya diisi oleh <c>DibukaAsync()</c> lewat
    /// <c>LoadAsync()</c>. <see cref="SetelanViewModel"/> terdaftar transien, jadi
    /// <c>GetRequiredService&lt;SetelanViewModel&gt;()</c> di tempat lain menghasilkan
    /// form KOSONG yang Simpan-nya bisa ditekan — satu ketikan lalu Simpan menimpa
    /// kecamatan, kabupaten, alamat, dan pejabat desa menjadi kosong. Itu pernah terjadi
    /// pada tombol "Atur di Pengaturan Surat" (Formulir) dan "Buka Pengaturan Surat
    /// bagian Data Desa" (Pratinjau PDF).
    /// </para>
    ///
    /// <para>
    /// Uji ini membaca berkas sumber, bukan membangun halaman: memuat
    /// <c>SetelanView</c> butuh sumber daya aplikasi pada utas STA, dan berbagi
    /// <c>Application</c> antar-utas membuat kuas <c>Freezable</c> gagal dipakai
    /// lintas utas (lihat <see cref="PratinjauSetelanTinggiTests"/>).
    /// </para>
    /// </summary>
    public sealed class PengaturanSuratJalurTests
    {
        /// <summary>
        /// Data wilayah asli dipakai dua uji pencocokan; dimuat sekali (Lazy) dan
        /// hanya dibaca, jadi aman dipakai bersama.
        /// </summary>
        private static readonly WilayahDataStore DataWilayahAsli = new(
            NullLogger<WilayahDataStore>.Instance);

        [Fact]
        public void Hanya_jalur_menu_yang_menyelesaikan_SetelanViewModel()
        {
            var akar = CariRootRepo();
            Assert.NotNull(akar);

            var penyalah = new List<string>();
            foreach (string berkas in Directory.EnumerateFiles(
                         Path.Combine(akar!, "SuDesApp.Wpf"), "*.cs", SearchOption.AllDirectories))
            {
                if (berkas.Contains(@"\bin\") || berkas.Contains(@"\obj\")) continue;
                if (!File.ReadAllText(berkas).Contains("GetRequiredService<SetelanViewModel>")) continue;

                penyalah.Add(Path.GetFileName(berkas));
            }

            Assert.Equal(new[] { "MainWindowViewModel.Navigasi.cs" }, penyalah);
        }

        /// <summary>
        /// NavigationService tidak boleh membuka halaman sendiri: ia menyerahkan
        /// permintaannya ke MainWindowViewModel, satu-satunya pemilik ViewModel
        /// bertahan + view cache + <c>DibukaAsync()</c>.
        /// </summary>
        [Fact]
        public void Permintaan_buka_pengaturan_surat_diteruskan_ke_pemilik_halaman()
        {
            var pembangun = new PembangunSetelan();
            var navigasi = BuatNavigasi(pembangun);

            // Penjaga jalur dipasang MainWindowViewModel — disimulasikan di sini.
            int? bagianDiterima = null;
            navigasi.MintaBukaPengaturanSurat += bagian => bagianDiterima = bagian;

            object? tampil = "halaman awal";
            navigasi.CurrentViewChanged += view => tampil = view;

            navigasi.ShowSetelanBagianSurat(2);

            Assert.Equal(2, bagianDiterima);
            Assert.Equal(0, pembangun.Jumlah);
            Assert.Equal("halaman awal", tampil);
        }

        /// <summary>
        /// Bila tidak ada pemilik halaman (window belum siap), navigasi diam:
        /// membuka form kosong jauh lebih berbahaya daripada tetap di halaman lama.
        /// </summary>
        [Fact]
        public void Permintaan_tanpa_penjaga_jalur_tidak_membuka_form_kosong()
        {
            var pembangun = new PembangunSetelan();
            var navigasi = BuatNavigasi(pembangun);

            navigasi.ShowSetelanBagianSurat(0);

            Assert.Equal(0, pembangun.Jumlah);
            Assert.Null(navigasi.CurrentView);
        }

        /// <summary>
        /// Simpan dikunci selama data desa belum dipasang ke isian, bahkan bila
        /// pengguna mengetik. Ini penjaga terakhir: salah jalur pun tidak bisa
        /// menulis separuh data desa ke database.
        /// </summary>
        [Fact]
        public async Task Simpan_bisu_selama_halaman_belum_dimuat()
        {
            var (vm, repo) = BuatSetelan();

            Assert.False(vm.SaveCommand.CanExecute(null));

            // Jalur lama: halaman dibuka tanpa DibukaAsync(), lalu ada satu ketikan.
            vm.NamaDesa = "Sumberjaya Baru";
            Assert.False(vm.SaveCommand.CanExecute(null),
                "Halaman yang datanya belum dimuat menawarkan Simpan — isian lain masih " +
                "kosong sehingga menyimpannya mengosongkan data desa yang sebenarnya.");

            await vm.DibukaAsync();

            // Data tersimpan terpasang: isian sama dengan database, Simpan mati lagi.
            Assert.Equal(repo.DesaTersimpan.NamaDesa, vm.NamaDesa);
            Assert.False(vm.SaveCommand.CanExecute(null));

            // Baru setelah data terpasang, suntingan boleh disimpan.
            vm.KepalaDesa = "Dedi Mulyadi";
            Assert.True(vm.SaveCommand.CanExecute(null));
        }

        /// <summary>
        /// Halaman bertahan: kunjungan kedua tidak membaca ulang dari database dan
        /// tidak menimpa suntingan yang belum disimpan.
        /// </summary>
        [Fact]
        public async Task Dibuka_kedua_tidak_membaca_ulang_dari_database()
        {
            var (vm, repo) = BuatSetelan();

            await vm.DibukaAsync();

            vm.KepalaDesa = "Dedi Mulyadi";
            Assert.True(vm.HasChanges);

            await vm.DibukaAsync();

            Assert.Equal(1, repo.JumlahPembacaan);
            Assert.Equal("Dedi Mulyadi", vm.KepalaDesa);
            Assert.True(vm.SaveCommand.CanExecute(null), "Suntingan belum disimpan tidak boleh hilang karena halaman dibuka ulang.");
        }

        /// <summary>
        /// Jenis lembaga yang tersimpan (Kelurahan) harus tampil saat halaman dibuka, walau
        /// wilayahnya tidak dikenali. Dulu TerapkanDataDesa tidak menyalinnya, sehingga
        /// Simpan diam-diam menurunkan kelurahan menjadi Desa.
        /// </summary>
        [Fact]
        public async Task Jenis_lembaga_tersimpan_tampil_saat_halaman_dibuka()
        {
            var (vm, _) = BuatSetelan(new DesaData
            {
                NamaDesa = "Tanjung Pura",
                Kecamatan = "Kecamatan Fiktif",
                Kabupaten = "Kabupaten Fiktif",
                JenisLembaga = "Kelurahan",
                NipKepalaDesa = "197001012000011001",
            });

            await vm.DibukaAsync();

            Assert.True(vm.LembagaKelurahan);
            Assert.Equal("197001012000011001", vm.NipKepalaDesa);
        }

        /// <summary>Batal mengembalikan pilihan Desa/Kelurahan ke nilai tersimpan, bukan hanya isian teks.</summary>
        [Fact]
        public async Task Batal_mengembalikan_jenis_lembaga_tersimpan()
        {
            var (vm, _) = BuatSetelan(new DesaData
            {
                NamaDesa = "Tanjung Pura",
                Kecamatan = "Kecamatan Fiktif",
                Kabupaten = "Kabupaten Fiktif",
                JenisLembaga = "Kelurahan",
            });
            await vm.DibukaAsync();

            vm.LembagaKelurahan = false;
            vm.CancelCommand.Execute(null);

            Assert.True(vm.LembagaKelurahan);
        }

        /// <summary>
        /// Mode Desa membuang NIP pejabat saat disimpan, sehingga isian NIP yang tidak
        /// valid tidak boleh menghalangi Simpan.
        /// </summary>
        [Fact]
        public async Task NIP_pejabat_desa_tidak_menghalangi_simpan()
        {
            var pesan = new PesanPalsu();
            var (vm, _) = BuatSetelan(new DesaData
            {
                NamaDesa = "Tanjung Pura",
                Kecamatan = "Kecamatan Fiktif",
                Kabupaten = "Kabupaten Fiktif",
                JenisLembaga = "Desa",
                Alamat = "Jl. Raya Tanjung Pura No. 1",
                KepalaDesa = "Suryana",
                SekretarisDesa = "Aminah",
            }, pesan: pesan);
            await vm.DibukaAsync();

            vm.NipKepalaDesa = "12";
            vm.Alamat = "Jl. Raya Tanjung Pura No. 2";
            vm.SaveCommand.Execute(null);
            for (int i = 0; i < 200 && vm.IsLoading; i++) await Task.Delay(50);

            Assert.DoesNotContain(pesan.Peringatan, p => p.Contains("NIP"));
            // Simpan harus benar-benar berhasil, bukan gagal diam-diam.
            Assert.Empty(pesan.Galat);
            // NIP yang tidak tersimpan di Desa tidak boleh membuat form tampak berubah terus.
            Assert.False(vm.HasChanges);
        }

        /// <summary>
        /// Kode Kemendagri kabupaten yang belum tersimpan adalah satu-satunya perubahan
        /// yang dibawa pencocokan wilayah (data sebelum kolom KodeKabupaten ditulis
        /// SettingsManager). Keterangannya menyuruh menekan Simpan, jadi tombolnya harus
        /// menyala — dulu tidak ada yang menghitung ulang HasChanges di jalur ini,
        /// sehingga tombol yang disuruh ditekan mati dan kode daerah tak pernah tersimpan.
        /// </summary>
        [Fact]
        public async Task Kode_daerah_baru_menyalakan_simpan()
        {
            var (vm, _) = BuatSetelan(new DesaData
            {
                NamaDesa = "Karawang Kulon",
                Kecamatan = "Karawang Barat",
                Kabupaten = "Karawang",
                // Jenis wilayah + lembaga sudah sesuai wilayah yang dikenali, jadi yang
                // berubah hanya kode daerahnya.
                JenisKabupaten = "Kabupaten",
                JenisLembaga = "Kelurahan",
                Alamat = "Jl. Raya Karawang Kulon No. 1",
                Kodepos = "41311",
                KepalaDesa = "Suryana",
                SekretarisDesa = "Aminah",
            }, DataWilayahAsli);

            await vm.DibukaAsync();

            Assert.Contains("Simpan", vm.CatatanPilihanWilayah, StringComparison.Ordinal);
            Assert.True(vm.HasChanges, "Kode daerah baru adalah perubahan nyata yang disuruh disimpan.");
            Assert.True(vm.SaveCommand.CanExecute(null));
        }

        /// <summary>
        /// Data lama tanpa kolom JenisLembaga/JenisKabupaten dibaca sebagai "Desa" dan
        /// "" — setara, bukan berbeda. Mengembalikan isian ke nilai tersimpan harus
        /// mematikan Simpan lagi. Dulu perbandingannya mentah ("Desa" ≠ null), sehingga
        /// halaman terus tampak berubah setelah satu ketikan yang dibatalkan sendiri.
        /// </summary>
        [Fact]
        public async Task Isian_yang_dikembalikan_mematikan_simpan_lagi()
        {
            var (vm, _) = BuatSetelan(new DesaData
            {
                NamaDesa = "Tanjung Pura",
                Kecamatan = "Kecamatan Fiktif",
                Kabupaten = "Kabupaten Fiktif",
                Alamat = "Jl. Raya Tanjung Pura No. 1",
                KepalaDesa = "Suryana",
                SekretarisDesa = "Aminah",
                // JenisLembaga, JenisKabupaten, dan NipKepalaDesa sengaja null:
                // bentuk data lama sebelum kolom-kolom itu ada.
            });
            await vm.DibukaAsync();
            Assert.False(vm.HasChanges);

            vm.NamaDesa = "Tanjung Pura Baru";
            Assert.True(vm.HasChanges);

            vm.NamaDesa = "Tanjung Pura";
            Assert.False(vm.HasChanges,
                "Isian sudah dikembalikan ke nilai tersimpan; data lama tanpa kolom baru " +
                "tidak boleh membuat halaman terus tampak berubah.");
        }

        /// <summary>
        /// Muat yang gagal tidak boleh dianggap sudah dimuat: kunjungan berikutnya harus
        /// mencoba membaca data lagi, bukan menampilkan form kosong dengan Simpan terkunci.
        /// </summary>
        [Fact]
        public async Task Muat_yang_gagal_dicoba_lagi_saat_halaman_dibuka_ulang()
        {
            var (vm, repo) = BuatSetelan(new DesaData { NamaDesa = "Tanjung Pura", Kabupaten = "Kabupaten Fiktif" });
            repo.GagalSisa = 1;

            await vm.DibukaAsync();
            Assert.Equal("", vm.NamaDesa);

            await vm.DibukaAsync();

            Assert.Equal(2, repo.JumlahPembacaan);
            Assert.Equal("Tanjung Pura", vm.NamaDesa);
        }

        /// <summary>
        /// Halaman ini mengirim seluruh perubahan keadaan terikat ke "utas halaman"
        /// yang ditangkap saat konstruksi. Di luar aplikasi WPF, sebuah utas bisa saja
        /// SUDAH punya dispatcher yang tidak pernah dipompa: WPF Imaging membuatnya
        /// begitu saja (BitmapSource adalah DispatcherObject → Dispatcher.CurrentDispatcher),
        /// mis. saat render pratinjau kop berjalan di utas kolam yang dipakai ulang
        /// xunit. Meneruskan kerja ke dispatcher mati itu membuat DibukaAsync menggantung
        /// selamanya — uji menggantung lalu test host dihentikan paksa.
        /// </summary>
        [Fact]
        public async Task Halaman_tidak_mengirim_kerja_ke_dispatcher_yang_tidak_dipompa()
        {
            // Tiru keadaan utas yang pernah membuat BitmapSource: dispatcher dibuat
            // WPF di utas ini, lalu tidak pernah dipompa siapa pun.
            var bitmap = System.Windows.Media.Imaging.BitmapSource.Create(
                1, 1, 96, 96, System.Windows.Media.PixelFormats.Bgr32, null, new byte[4], 4);
            bitmap.Freeze();
            Assert.NotNull(System.Windows.Threading.Dispatcher.FromThread(Thread.CurrentThread));

            var (vm, _) = BuatSetelan(new DesaData
            {
                NamaDesa = "Tanjung Pura",
                Kecamatan = "Kecamatan Fiktif",
                Kabupaten = "Kabupaten Fiktif",
            });

            var muat = vm.DibukaAsync();
            var selesai = await Task.WhenAny(muat, Task.Delay(5000));

            Assert.Same(muat, selesai);
        }

        /// <summary>
        /// Data desa lama berjenis kelurahan: pada mode pilih tidak ada pilihan
        /// Desa/Kelurahan di layar (wilayah yang dikenali sudah menetapkannya), jadi
        /// jenis lembaga HARUS ikut pilihan wilayah. Tanpa itu kop selamanya tercetak
        /// "PEMERINTAH DESA …" dengan penandatangan Kepala Desa, dan tidak ada tombol
        /// yang bisa memperbaikinya.
        /// </summary>
        [Fact]
        public async Task KelurahanTersimpan_diisi_dari_pilihan_wilayah()
        {
            var (vm, _) = BuatSetelan(new DesaData
            {
                NamaDesa = "Karawang Kulon",
                Kecamatan = "Karawang Barat",
                Kabupaten = "Karawang",
                Alamat = "Jl. Raya Karawang Kulon No. 1",
                Kodepos = "41311",
                KepalaDesa = "Suryana",
                SekretarisDesa = "Aminah",
            }, DataWilayahAsli);

            await vm.DibukaAsync();

            Assert.True(vm.ModePilihWilayah, "Wilayah tersimpan dikenali — halaman harus membuka mode pilih.");
            Assert.True(vm.LembagaKelurahan, "Kelurahan dikenali dari data wilayah tetapi jenis lembaga tidak ikut terisi.");
            Assert.True(vm.WilayahKabupaten, "Karawang adalah kabupaten — jenis wilayah harus ikut terisi.");
            Assert.Contains("Kelurahan Karawang Kulon", vm.RingkasanPilihanWilayah, StringComparison.Ordinal);

            // Data lama belum menyimpan kode daerah + jenis lembaga: keduanya baru
            // tersimpan setelah pengguna menekan Simpan, jadi tombolnya harus menyala
            // dan keterangannya menyuruh menekan.
            Assert.True(vm.HasChanges);
            Assert.True(vm.SaveCommand.CanExecute(null));
            Assert.Contains("Simpan", vm.CatatanPilihanWilayah, StringComparison.Ordinal);
        }

        /// <summary>
        /// Keterangan "kodepos terisi otomatis dari data wilayah" hanya benar selama
        /// isian masih sama dengan saran. Setelah kolomnya diketik ulang, keterangannya
        /// harus ikut berubah (dulu membekas sampai pilihan wilayah diganti).
        /// </summary>
        [Fact]
        public void InfoKodepos_disegarkan_saat_kolom_diketik()
        {
            var (vm, _) = BuatSetelan();
            var berubah = new List<string?>();
            ((System.ComponentModel.INotifyPropertyChanged)vm).PropertyChanged +=
                (_, e) => berubah.Add(e.PropertyName);

            vm.Kodepos = "12345";

            Assert.Contains(nameof(vm.InfoKodepos), berubah);
            Assert.Equal("5 digit angka — boleh dikosongkan.", vm.InfoKodepos);
        }

        /// <summary>
        /// Keterangan keadaan pilihan wilayah harus terlihat pada KEDUA mode. Dulu
        /// bloknya ada di dalam panel mode pilih, sehingga pesan "data desa tidak
        /// ditemukan di data wilayah bawaan, jadi isian manual dipakai" tidak pernah
        /// sampai ke layar justru pada saat pengguna membutuhkannya.
        /// </summary>
        [Fact]
        public void Keterangan_pilihan_wilayah_dibaca_pengguna_isi_manual()
        {
            string akar = CariRootRepo()!;
            string xaml = File.ReadAllText(
                Path.Combine(akar, "SuDesApp.Wpf", "Views", "SetelanView.xaml"));

            int catatan = xaml.IndexOf("CatatanPilihanWilayah", StringComparison.Ordinal);
            int manual = xaml.IndexOf("{Binding ModeIsiManual, Converter={StaticResource BoolToVis}}", StringComparison.Ordinal);
            Assert.True(catatan > 0 && manual > 0, "Keterangan pilihan wilayah / panel mode manual tidak ditemukan.");
            Assert.True(
                catatan > manual,
                "Keterangan pilihan wilayah masih berada di dalam panel mode pilih — pengguna mode manual tidak membacanya.");
        }

        /// <summary>
        /// Batal harus mengembalikan SELURUH isian — dan memberitahukannya. Halaman
        /// ini bertahan seumur sesi dengan view yang di-cache, sehingga kolom yang
        /// tidak memicu PropertyChanged tetap menampilkan teks yang baru saja dibuang
        /// saat halaman dibuka lagi, lalu ikut tersimpan pada Simpan berikutnya.
        /// </summary>
        [Fact]
        public async Task Batal_mengembalikan_dan_memberitahu_seluruh_isian()
        {
            var (vm, repo) = BuatSetelan();
            await vm.DibukaAsync();

            vm.Alamat = "Jl. Baru Ditulis Ulang";
            vm.KepalaDesa = "Baru";
            vm.Kodepos = "12345";
            vm.GolCamat = "Pembina (IV/a)";
            Assert.True(vm.SaveCommand.CanExecute(null));

            var berubah = new List<string?>();
            ((System.ComponentModel.INotifyPropertyChanged)vm).PropertyChanged +=
                (_, e) => berubah.Add(e.PropertyName);

            vm.CancelCommand.Execute(null);
            for (int i = 0; i < 200 && vm.IsLoading; i++) await Task.Delay(50);

            Assert.Equal(repo.DesaTersimpan.Alamat, vm.Alamat);
            Assert.Equal(repo.DesaTersimpan.KepalaDesa, vm.KepalaDesa);
            Assert.Equal(repo.DesaTersimpan.Kodepos, vm.Kodepos);
            Assert.Equal(repo.DesaTersimpan.GolCamat, vm.GolCamat);
            Assert.False(vm.HasChanges);

            foreach (string kolom in new[] { nameof(vm.Alamat), nameof(vm.KepalaDesa), nameof(vm.Kodepos), nameof(vm.GolCamat) })
            {
                Assert.Contains(kolom, berubah);
            }
        }

        // =================================================================
        // Peranti uji
        // =================================================================

        private static NavigationService BuatNavigasi(PembangunSetelan pembangun)
        {
            var layanan = new ServiceCollection();
            layanan.AddSingleton(sp => new NavigationService(
                sp, NullLogger<NavigationService>.Instance));
            layanan.AddTransient(_ => pembangun.Buat().vm);

            return layanan.BuildServiceProvider().GetRequiredService<NavigationService>();
        }

        /// <summary>Pencacah berapa kali DI membangun <see cref="SetelanViewModel"/>.</summary>
        private sealed class PembangunSetelan
        {
            public int Jumlah { get; private set; }

            public (SetelanViewModel vm, DesaRepoPalsu repo) Buat()
            {
                Jumlah++;
                return BuatSetelan();
            }
        }

        private static (SetelanViewModel vm, DesaRepoPalsu repo) BuatSetelan(
            DesaData? desa = null, WilayahDataStore? wilayah = null, PesanPalsu? pesan = null)
        {
            desa ??= new DesaData
            {
                NamaDesa = "Sumberjaya",
                Kecamatan = "Tempuran",
                Kabupaten = "Karawang",
                JenisKabupaten = "Kabupaten",
                JenisLembaga = "Desa",
                Alamat = "Jl. Raya Sumberjaya No. 1",
                Kodepos = "41362",
                KepalaDesa = "Suryana",
                SekretarisDesa = "Aminah",
                GolCamat = "Pengatur (II/c)",
            };

            var repo = new DesaRepoPalsu(desa);
            var pengaturan = new SettingsManager(repo, BuatKonfigurasi());

            var layanan = new ServiceCollection();
            layanan.AddSingleton(sp => new NavigationService(
                sp, NullLogger<NavigationService>.Instance));
            var provider = layanan.BuildServiceProvider();

            // Bawaan: data wilayah diarahkan ke berkas yang tidak ada — halaman tetap
            // berfungsi (mode isi manual) dan uji tidak membaca ± 90 ribu baris.
            wilayah ??= new WilayahDataStore(
                NullLogger<WilayahDataStore>.Instance,
                Path.Combine(Path.GetTempPath(), "sudes-tiada-" + Guid.NewGuid().ToString("N") + ".tsv.gz"));

            var vm = new SetelanViewModel(
                pengaturan,
                pesan ?? new PesanPalsu(),
                NullLogger<SetelanViewModel>.Instance,
                provider.GetRequiredService<NavigationService>(),
                wilayah);

            return (vm, repo);
        }

        private static AppConfig BuatKonfigurasi()
        {
            string tmp = Path.Combine(Path.GetTempPath(), "sudes-setelan-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            string conn = "Data Source=" + Path.Combine(tmp, "desa.db").Replace('\\', '/');

            // Simpan menulis langsung ke SQLite (repo di sini hanya tiruan), dan SELECT
            // pertamanya membaca tabel InfoDesa — jadi skemanya harus dibuat lebih dulu.
            using (var db = new SqliteConnection(conn))
            {
                db.Open();
                using var buat = db.CreateCommand();
                buat.CommandText = "CREATE TABLE IF NOT EXISTS InfoDesa (NamaDesa TEXT, Kecamatan TEXT, Kabupaten TEXT, JenisKabupaten TEXT, KodeKabupaten TEXT, Alamat TEXT, Kodepos TEXT, KepalaDesa TEXT, SekretarisDesa TEXT, Email TEXT, NamaCamat TEXT, NipCamat TEXT, GolCamat TEXT, JenisLembaga TEXT, NipKepalaDesa TEXT)";
                buat.ExecuteNonQuery();
            }

            string cfg = Path.Combine(tmp, "appsettings.json");
            File.WriteAllText(cfg, $$"""
            {
              "AppConfig": {
                "databaseConnectionString": "{{conn}}",
                "templateFolder": "{{Path.Combine(tmp, "Templates").Replace('\\', '/')}}",
                "tempPdfFolder": "{{Path.Combine(tmp, "TempPDF").Replace('\\', '/')}}",
                "pdfOutputPath": "{{Path.Combine(tmp, "Output").Replace('\\', '/')}}"
              }
            }
            """);

            return new AppConfig(cfg);
        }

        private static string? CariRootRepo()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "SuDesApp.slnx"))) return dir.FullName;
                dir = dir.Parent;
            }

            return null;
        }

        private sealed class DesaRepoPalsu : IDesaRepository
        {
            private readonly DesaData _desa;

            public DesaRepoPalsu(DesaData desa) => _desa = desa;

            /// <summary>Berapa kali data desa dibaca dari "database".</summary>
            public int JumlahPembacaan { get; private set; }

            /// <summary>Berapa pembacaan lagi yang gagal (database terkunci) sebelum berhasil.</summary>
            public int GagalSisa { get; set; }

            /// <summary>Nilai yang seharusnya tampil pada isian setelah halaman dimuat.</summary>
            public DesaData DesaTersimpan => _desa;

            public Task InitializeAsync() => Task.CompletedTask;

            public Task<DesaData> GetInfoDesaAsync(CancellationToken cancellationToken = default)
            {
                JumlahPembacaan++;
                if (GagalSisa > 0)
                {
                    GagalSisa--;
                    return Task.FromException<DesaData>(new IOException("database terkunci"));
                }

                return Task.FromResult(Clone(_desa));
            }

            public Task UpdateInfoDesaAsync(DesaData desaData) => Task.CompletedTask;

            public Task SaveInfoDesaAsync(DesaData desaData) => Task.CompletedTask;

            public Task<DesaData> GetInfoDesaFromCacheAsync() => Task.FromResult(Clone(_desa));

            public Task InvalidateCacheAsync() => Task.CompletedTask;

            /// <summary>
            /// Salinan tiap pembacaan — sama seperti repositori asli: halaman
            /// menyimpan snapshot objek yang dibacanya, dan objek bersama akan
            /// membuat perubahan isian terlihat "tersimpan" tanpa Simpan.
            /// </summary>
            private static DesaData Clone(DesaData sumber) => new()
            {
                NamaDesa = sumber.NamaDesa,
                Kecamatan = sumber.Kecamatan,
                Kabupaten = sumber.Kabupaten,
                JenisKabupaten = sumber.JenisKabupaten,
                KodeKabupaten = sumber.KodeKabupaten,
                JenisLembaga = sumber.JenisLembaga,
                Alamat = sumber.Alamat,
                Kodepos = sumber.Kodepos,
                Email = sumber.Email,
                KepalaDesa = sumber.KepalaDesa,
                SekretarisDesa = sumber.SekretarisDesa,
                NamaCamat = sumber.NamaCamat,
                NipCamat = sumber.NipCamat,
                GolCamat = sumber.GolCamat,
                NipKepalaDesa = sumber.NipKepalaDesa,
            };
        }

        private sealed class PesanPalsu : IMessageService
        {
            /// <summary>Pesan peringatan validasi yang diterima halaman.</summary>
            public List<string> Peringatan { get; } = new();

            /// <summary>Pesan galat yang diterima halaman (mis. Simpan yang gagal).</summary>
            public List<string> Galat { get; } = new();

            public Task ShowMessageAsync(string message, string title, AppMessageButton buttons, AppMessageIcon icon) =>
                Task.CompletedTask;
            public Task ShowErrorAsync(string message)
            {
                Galat.Add(message);
                return Task.CompletedTask;
            }
            public Task ShowWarningAsync(string message)
            {
                Peringatan.Add(message);
                return Task.CompletedTask;
            }
            public Task ShowInfoAsync(string message) => Task.CompletedTask;
            public Task<bool> ShowConfirmationAsync(string title, string message) => Task.FromResult(true);
        }
    }
}
