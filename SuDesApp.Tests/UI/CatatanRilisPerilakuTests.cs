using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.Logging.Abstractions;
using SuDesApp.Wpf.ViewModels;
using SuDesApp.Wpf.Views;
using Xunit;

namespace SuDesApp.Tests.UI
{
    /// <summary>
    /// Perilaku halaman Catatan Rilis yang tidak terlihat dari uji bentuk teks:
    /// batch 3→43, badge TERBARU, dan posisi gulir saat halaman yang di-cache dibuka
    /// kembali dengan ViewModel baru.
    /// </summary>
    public sealed class CatatanRilisPerilakuTests
    {
        private static CatatanRilisViewModel Buat()
            => new(NullLogger<CatatanRilisViewModel>.Instance);

        [Fact]
        public void Batch_dimulai_tiga_dan_berhenti_di_empat_puluh_tiga()
        {
            var vm = Buat();
            var total = vm.SemuaVersi.Count;
            Assert.True(total > 3);
            Assert.Equal(3, vm.Entries.Count);
            Assert.Equal(total - 3, vm.SisaVersi);
            Assert.True(vm.AdaSisaVersi);
            Assert.Equal($"Menampilkan 3 dari {total} versi — yang terbaru di atas.", vm.RingkasanRiwayat);

            while (vm.AdaSisaVersi)
            {
                vm.MuatVersiLamaCommand.Execute(null);
            }

            Assert.Equal(total, vm.Entries.Count);
            Assert.Equal(0, vm.SisaVersi);
            Assert.False(vm.AdaSisaVersi);
            Assert.False(vm.MuatVersiLamaCommand.CanExecute(null));
            Assert.Equal($"Menampilkan {total} dari {total} versi — yang terbaru di atas.", vm.RingkasanRiwayat);
        }

        [Fact]
        public void Hanya_kartu_teratas_yang_terbaru()
        {
            var vm = Buat();
            Assert.Single(vm.SemuaVersi, e => e.IsLatest);
            Assert.True(vm.SemuaVersi[0].IsLatest);
            Assert.All(vm.SemuaVersi.Skip(1), e => Assert.False(e.IsLatest));
        }

        [Fact]
        public void Halaman_yang_di_cache_kembali_ke_atas_saat_VM_baru()
        {
            UtasWpf.Jalankan(() =>
            {
                UtasWpf.PastikanAplikasi();

                var view = new CatatanRilisView { Width = 1000, Height = 800 };
                var vm = Buat();
                view.DataContext = vm;
                view.Measure(new Size(1000, 800));
                view.Arrange(new Rect(0, 0, 1000, 800));
                view.UpdateLayout();

                var daftar = Assert.IsType<ScrollViewer>(view.FindName("DaftarVersi"));
                while (vm.AdaSisaVersi)
                {
                    vm.MuatVersiLamaCommand.Execute(null);
                }

                view.UpdateLayout();
                Assert.True(daftar.ScrollableHeight > 0, "Isi 43 kartu harus bisa digulir.");

                daftar.ScrollToEnd();
                view.UpdateLayout();
                Assert.True(daftar.VerticalOffset > 0, "Prasyarat uji: halaman sempat digulir.");

                // Inilah pemakaian nyata: MainWindow memakai ulang instance view,
                // lalu memasang ViewModel baru yang hanya memuat tiga kartu.
                view.DataContext = Buat();
                view.UpdateLayout();

                Assert.Equal(0d, daftar.VerticalOffset, 3);
            });
        }

        [Fact]
        public void Halaman_tidak_menduplikasi_identitas_atau_menawarkan_klik_palsu()
        {
            var akar = CariAkarRepo();
            var view = File.ReadAllText(Path.Combine(akar, "SuDesApp.Wpf", "Views", "CatatanRilisView.xaml"));
            var tema = File.ReadAllText(Path.Combine(akar, "SuDesApp.Wpf", "Themes", "KartuCatatanRilis.xaml"));

            Assert.DoesNotContain("VersionFooter", view, StringComparison.Ordinal);
            Assert.Contains("IkonMenu.CatatanRilis", view, StringComparison.Ordinal);
            Assert.DoesNotContain("IkonMenu.Pembaruan", view, StringComparison.Ordinal);

            var kartu = tema.Substring(
                tema.IndexOf("<Style x:Key=\"KartuVersi\"", StringComparison.Ordinal),
                tema.IndexOf("</Style>", tema.IndexOf("<Style x:Key=\"KartuVersi\"", StringComparison.Ordinal), StringComparison.Ordinal)
                    - tema.IndexOf("<Style x:Key=\"KartuVersi\"", StringComparison.Ordinal));
            Assert.DoesNotContain("Cursor", kartu, StringComparison.Ordinal);
            Assert.DoesNotContain("KartuHalus", kartu, StringComparison.Ordinal);
            Assert.DoesNotContain("BayanganKartuInteraktif", kartu, StringComparison.Ordinal);
        }

        private static string CariAkarRepo()
        {
            var folder = new DirectoryInfo(AppContext.BaseDirectory);
            while (folder is not null)
            {
                if (File.Exists(Path.Combine(folder.FullName, "SuDesApp.slnx"))) return folder.FullName;
                folder = folder.Parent;
            }
            throw new InvalidOperationException("Folder repo tidak ditemukan dari " + AppContext.BaseDirectory);
        }
    }
}
