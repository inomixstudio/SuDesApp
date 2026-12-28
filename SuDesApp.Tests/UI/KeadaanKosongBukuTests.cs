using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using SuDesApp.Data.Models;
using SuDesApp.Data.Repositories;
using SuDesApp.Services;
using SuDesApp.Utilities;
using SuDesApp.Wpf.Controls;
using SuDesApp.Wpf.ViewModels;
using SuDesApp.Wpf.Views;
using Xunit;

namespace SuDesApp.Tests.UI
{
    /// <summary>
    /// Keadaan kosong halaman Buku SK / Peraturan dan flyout notifikasi.
    ///
    /// Dulu halaman arsip yang benar-benar kosong menyuruh pengguna "mengubah kata
    /// kunci atau memilih tahun lain" — saran yang mustahil dijalankan karena belum
    /// ada data sama sekali. Flyout notifikasi kosong hanya menampilkan satu baris
    /// teks tanpa menjelaskan notifikasi apa yang akan muncul di sana.
    /// </summary>
    public sealed class KeadaanKosongBukuTests
    {
        [Fact]
        public async Task Arsip_kosong_mengajak_menambah_bukan_mengubah_filter()
        {
            var vm = BuatViewModel();

            await vm.SetJenisAsync("SK");

            Assert.False(vm.HasRows);
            Assert.True(vm.ArsipMasihKosong);
            Assert.False(vm.FilterTidakMenemukan);
            Assert.Equal("Belum ada data keputusan", vm.EmptyStateJudul);
            Assert.Contains("Klik Tambah", vm.EmptyStatePesan, StringComparison.Ordinal);
            Assert.DoesNotContain("kata kunci", vm.EmptyStatePesan, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task Filter_tanpa_hasil_menawarkan_bersihkan_dan_memulihkan_baris()
        {
            var vm = BuatViewModel(new[] { Baris("01/SK/2026", new DateTime(2026, 1, 5), "Penetapan RT") });
            await vm.SetJenisAsync("SK");
            Assert.True(vm.HasRows);

            vm.SearchText = "tidak-ada-yang-cocok";

            Assert.False(vm.HasRows);
            Assert.False(vm.ArsipMasihKosong);
            Assert.True(vm.FilterTidakMenemukan);
            Assert.Equal("Tidak ada data yang cocok", vm.EmptyStateJudul);
            Assert.Contains("Bersihkan filter", vm.EmptyStatePesan, StringComparison.Ordinal);

            vm.BersihkanFilterCommand.Execute(null);

            Assert.Equal(string.Empty, vm.SearchText);
            Assert.True(vm.HasRows);
        }

        [Fact]
        public async Task Halaman_meneruskan_pesan_dan_aksi_kosong_dari_view_model()
        {
            var vm = BuatViewModel();
            await vm.SetJenisAsync("SK");

            UtasWpf.Jalankan(() =>
            {
                UtasWpf.PastikanAplikasi();

                var halaman = new KeputusanView { DataContext = vm };
                halaman.Measure(new Size(1200, 900));
                halaman.Arrange(new Rect(0, 0, 1200, 900));
                halaman.UpdateLayout();

                var kosong = CariAnak<EmptyStateView>(halaman);

                Assert.NotNull(kosong);
                Assert.Same(vm, kosong!.DataContext);

                // Binding bisa tertunda sampai dispatcher memproses prioritas DataBind;
                // paksa target agar uji membaca nilai yang benar-benar akan tampil.
                BindingOperations.GetBindingExpression(kosong, EmptyStateView.PesanProperty)?.UpdateTarget();
                Assert.Equal(vm.EmptyStatePesan, kosong.Pesan);

                var aksi = Assert.IsType<StackPanel>(kosong.Aksi);
                var tombol = aksi.Children.OfType<Button>().ToDictionary(b => b.Content?.ToString() ?? string.Empty);
                foreach (var b in tombol.Values)
                {
                    BindingOperations.GetBindingExpression(b, UIElement.VisibilityProperty)?.UpdateTarget();
                }

                Assert.Equal(Visibility.Visible, tombol["Tambah"].Visibility);
                Assert.Equal(Visibility.Collapsed, tombol["Bersihkan filter"].Visibility);
            });
        }

        [Fact]
        public void Flyout_notifikasi_kosong_menjelaskan_apa_yang_akan_muncul()
        {
            string xaml = File.ReadAllText(Path.Combine(CariAkarRepo(), "SuDesApp.Wpf", "MainWindow.xaml"), Encoding.UTF8);

            Assert.Contains("Judul=\"Belum ada notifikasi\"", xaml, StringComparison.Ordinal);
            Assert.Contains("Ikon=\"{x:Static u:IkonMenu.Lonceng}\"", xaml, StringComparison.Ordinal);
            Assert.Contains("Binding=\"{Binding Notifications.Items.Count}\" Value=\"0\"", xaml, StringComparison.Ordinal);
            Assert.Contains("kegagalan cetak akan muncul di sini", xaml, StringComparison.Ordinal);
            Assert.DoesNotContain("Text=\"Tidak ada notifikasi\"", xaml, StringComparison.Ordinal);
        }

        private static DataKeputusan Baris(string nomor, DateTime tanggal, string tentang) => new()
        {
            IdBarisExcel = 1,
            JenisKeputusan = "SK",
            Nomor = nomor,
            Tanggal = tanggal,
            Tentang = tentang,
            Keterangan = string.Empty
        };

        private static KeputusanViewModel BuatViewModel(IEnumerable<DataKeputusan>? data = null)
        {
            var layanan = new ServiceCollection();
            layanan.AddLogging();
            var provider = layanan.BuildServiceProvider();
            var navigasi = new NavigationService(provider, NullLogger<NavigationService>.Instance);

            return new KeputusanViewModel(
                new ArsipPalsu(data ?? Array.Empty<DataKeputusan>()),
                new DesaPalsu(),
                navigasi,
                new PesanPalsu(),
                (_, _, _) => null!,
                (_, _, _) => null!,
                NullLogger<KeputusanViewModel>.Instance);
        }

        private static T? CariAnak<T>(DependencyObject induk) where T : DependencyObject
        {
            foreach (object anak in LogicalTreeHelper.GetChildren(induk))
            {
                if (anak is T cocok) return cocok;
                if (anak is DependencyObject nyata && CariAnak<T>(nyata) is { } dalam) return dalam;
            }

            return null;
        }

        private static string CariAkarRepo()
        {
            DirectoryInfo? dir = new(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "SuDesApp.slnx")))
            {
                dir = dir.Parent;
            }

            return dir?.FullName ?? throw new InvalidOperationException("Repo tidak ditemukan.");
        }

        private sealed class ArsipPalsu : IArsipKeputusanRepository
        {
            private readonly List<DataKeputusan> _data;

            public ArsipPalsu(IEnumerable<DataKeputusan> data) => _data = data.ToList();

            public Task<List<DataKeputusan>> GetAllAsync() => Task.FromResult(_data.ToList());
            public Task<DataKeputusan> AddAsync(DataKeputusan item) => Task.FromResult(item);
            public Task UpdateAsync(DataKeputusan item) => Task.CompletedTask;
            public Task DeleteAsync(int idBarisExcel) => Task.CompletedTask;
            public (string FileName, string FullPath) ResolveWordStorage(int id, string jenisKeputusan, string nomor, string sourceExtension)
                => (string.Empty, string.Empty);
            public string? ResolveWordFullPath(string? fileName) => null;
            public Task<int> ImportFromExcelAsync(string? excelPath = null) => Task.FromResult(0);
        }

        private sealed class DesaPalsu : IDesaRepository
        {
            public Task InitializeAsync() => Task.CompletedTask;
            public Task<DesaData> GetInfoDesaAsync(CancellationToken cancellationToken = default) => Task.FromResult(new DesaData());
            public Task UpdateInfoDesaAsync(DesaData desaData) => Task.CompletedTask;
            public Task SaveInfoDesaAsync(DesaData desaData) => Task.CompletedTask;
            public Task<DesaData> GetInfoDesaFromCacheAsync() => Task.FromResult(new DesaData());
            public Task InvalidateCacheAsync() => Task.CompletedTask;
        }

        private sealed class PesanPalsu : IMessageService
        {
            public Task ShowMessageAsync(string message, string title, AppMessageButton buttons, AppMessageIcon icon) => Task.CompletedTask;
            public Task ShowErrorAsync(string message) => Task.CompletedTask;
            public Task ShowWarningAsync(string message) => Task.CompletedTask;
            public Task ShowInfoAsync(string message) => Task.CompletedTask;
            public Task<bool> ShowConfirmationAsync(string title, string message) => Task.FromResult(false);
        }
    }
}
