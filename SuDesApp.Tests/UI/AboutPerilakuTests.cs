using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.Logging.Abstractions;
using SuDesApp.Wpf.ViewModels;
using SuDesApp.Wpf.Views;
using SuDesApp.Wpf.Views.About;
using Xunit;

namespace SuDesApp.Tests.UI
{
    /// <summary>
    /// Perilaku halaman Tentang yang tidak terlihat dari uji teks: satu sumber
    /// pilihan bagian, gulir yang kembali ke atas, layout sempit, dan uptime
    /// yang mengikuti usia proses.
    /// </summary>
    public sealed class AboutPerilakuTests
    {
        private static AboutViewModel Buat() =>
            new(NullLogger<AboutViewModel>.Instance);

        [Fact]
        public void Memilih_bagian_menjaga_satu_bagian_aktif_dan_satu_penanda()
        {
            var vm = Buat();
            var fitur = vm.Bagian.Single(b => b.Kunci == "Fitur");

            vm.BagianAktif = fitur;

            Assert.Same(fitur, vm.BagianAktif);
            Assert.True(fitur.IsTerpilih);
            Assert.Single(vm.Bagian, b => b.IsTerpilih);
        }

        [Fact]
        public void Pindah_bagian_mengembalikan_gulir_isi_ke_atas()
        {
            UtasWpf.Jalankan(() =>
            {
                UtasWpf.PastikanAplikasi();

                var vm = Buat();
                var view = new AboutView { Width = 1000, Height = 800, DataContext = vm };
                view.Measure(new Size(1000, 800));
                view.Arrange(new Rect(0, 0, 1000, 800));
                view.UpdateLayout();

                var gulir = Assert.IsType<ScrollViewer>(view.FindName("KontenScroll"));
                Assert.False(view.Sempit);
                var kartu = Assert.IsType<System.Windows.Controls.Primitives.UniformGrid>(
                    CariAnak(view, "KartuDetail"));
                Assert.Equal(2, kartu.Columns);

                vm.BagianAktif = vm.Bagian.Single(b => b.Kunci == "Fitur");
                view.UpdateLayout();
                Assert.True(gulir.ScrollableHeight > 0, "Isi Fitur harus cukup panjang untuk digulir.");

                gulir.ScrollToEnd();
                view.UpdateLayout();
                Assert.True(gulir.VerticalOffset > 0, "Prasyarat uji: isi sempat digulir.");

                vm.BagianAktif = vm.Bagian.Single(b => b.Kunci == "TerimaKasih");
                view.UpdateLayout();

                Assert.Equal(0d, gulir.VerticalOffset, 3);
            });
        }

        [Fact]
        public void Pada_lebar_sempit_nav_diganti_pemilih_yang_terlihat()
        {
            UtasWpf.Jalankan(() =>
            {
                UtasWpf.PastikanAplikasi();

                var view = new AboutView { Width = 600, Height = 700, DataContext = Buat() };
                view.Measure(new Size(600, 700));
                view.Arrange(new Rect(0, 0, 600, 700));
                view.UpdateLayout();

                var nav = Assert.IsType<Border>(view.FindName("NavPanel"));
                var pemilih = Assert.IsType<ComboBox>(view.FindName("PemilihBagianSempit"));
                var daftar = Assert.IsType<ListBox>(view.FindName("DaftarBagian"));

                Assert.Equal(Visibility.Collapsed, nav.Visibility);
                Assert.Equal(Visibility.Visible, pemilih.Visibility);
                Assert.True(daftar.Focusable, "Nav harus bisa menerima fokus keyboard.");
                Assert.True(view.Sempit);
                var kartu = Assert.IsType<System.Windows.Controls.Primitives.UniformGrid>(
                    CariAnak(view, "KartuDetail"));
                Assert.Equal(1, kartu.Columns);
            });
        }

        [Fact]
        public void Chip_teknologi_tanpa_tautan_tidak_menawarkan_aksi()
        {
            var internalChip = new TeknologiItem("x", "SudesPdf", "Pembuat PDF", "");
            var chipBertautan = new TeknologiItem("x", "WPF", "Antarmuka", "https://learn.microsoft.com/dotnet/desktop/wpf/");

            Assert.False(internalChip.Bertautan);
            Assert.True(chipBertautan.Bertautan);

            UtasWpf.Jalankan(() =>
            {
                UtasWpf.PastikanAplikasi();
                var style = (Style)new BagianTeknologiView().FindResource("ChipTeknologi");
                var chip = new Border { DataContext = internalChip, Style = style };

                Assert.Equal(System.Windows.Input.Cursors.Arrow, chip.Cursor);
                Assert.Null(chip.ToolTip);

                chip.DataContext = chipBertautan;
                Assert.Equal(System.Windows.Input.Cursors.Hand, chip.Cursor);
                Assert.Equal(chipBertautan.Url, chip.ToolTip);

                chip.DataContext = internalChip;
                Assert.Equal(System.Windows.Input.Cursors.Arrow, chip.Cursor);
                Assert.Null(chip.ToolTip);
            });

            var akar = CariAkarRepo();
            var xaml = File.ReadAllText(Path.Combine(akar, "SuDesApp.Wpf", "Views", "About", "BagianTeknologiView.xaml"));
            var gaya = File.ReadAllText(Path.Combine(akar, "SuDesApp.Wpf", "Views", "About", "AboutStyles.xaml"));

            Assert.Contains("chip tanpa tautan hanya keterangan", xaml, StringComparison.Ordinal);
            Assert.DoesNotContain("ToolTip=\"{Binding Url}\"", xaml, StringComparison.Ordinal);
            Assert.Contains("Binding=\"{Binding Bertautan}\"", gaya, StringComparison.Ordinal);
        }

        [Fact]
        public void Uptime_tidak_kembali_ke_nol_saat_halaman_dibuka_ulang()
        {
            _ = Buat();
            Thread.Sleep(1100);
            var vmBaru = Buat();

            Assert.NotEqual("0 detik", vmBaru.Uptime);
        }

        [Fact]
        public void Pada_lebar_sempit_semua_bagian_tidak_meluber_horizontal()
        {
            UtasWpf.Jalankan(() =>
            {
                UtasWpf.PastikanAplikasi();

                var vm = Buat();
                var view = new AboutView { Width = 600, Height = 800, DataContext = vm };
                view.Measure(new Size(600, 800));
                view.Arrange(new Rect(0, 0, 600, 800));
                view.UpdateLayout();

                var gulir = Assert.IsType<ScrollViewer>(view.FindName("KontenScroll"));
                foreach (var bagian in vm.Bagian)
                {
                    vm.BagianAktif = bagian;
                    view.UpdateLayout();

                    Assert.True(
                        gulir.ScrollableWidth <= 1,
                        $"Bagian {bagian.Label} meluber {gulir.ScrollableWidth:0.#} px " +
                        $"(extent {gulir.ExtentWidth:0.#}, viewport {gulir.ViewportWidth:0.#}).");
                }
            });
        }

        [Fact]
        public void Navigasi_memakai_ListBox_bukan_klik_mouse_saja()
        {
            var akar = CariAkarRepo();
            var xaml = File.ReadAllText(Path.Combine(akar, "SuDesApp.Wpf", "Views", "AboutView.xaml"));

            Assert.Contains("<ListBox x:Name=\"DaftarBagian\"", xaml, StringComparison.Ordinal);
            Assert.Contains("SelectedItem=\"{Binding BagianAktif, Mode=TwoWay}\"", xaml, StringComparison.Ordinal);
            Assert.Contains("x:Name=\"KontenScroll\"", xaml, StringComparison.Ordinal);
            Assert.DoesNotContain("NavBagian_MouseLeftButtonUp", xaml, StringComparison.Ordinal);
        }

        private static FrameworkElement? CariAnak(DependencyObject akar, string nama)
        {
            var jumlah = System.Windows.Media.VisualTreeHelper.GetChildrenCount(akar);
            for (var i = 0; i < jumlah; i++)
            {
                var anak = System.Windows.Media.VisualTreeHelper.GetChild(akar, i);
                if (anak is FrameworkElement fe)
                {
                    if (fe.Name == nama) return fe;
                    var ketemu = CariAnak(fe, nama);
                    if (ketemu is not null) return ketemu;
                }
            }
            return null;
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
