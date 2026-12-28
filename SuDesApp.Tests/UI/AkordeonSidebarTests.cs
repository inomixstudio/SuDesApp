using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using SuDesApp.Wpf;
using Xunit;

namespace SuDesApp.Tests.UI
{
    /// <summary>
    /// Akordeon sidebar menu dipakai kode-behind: <c>AnimasikanAccordion</c> mencari
    /// <c>AccordionContent</c> di pohon visual sebelum menyetel tinggi dan visibilitasnya.
    /// ContentPresenter yang <c>Collapsed</c> tidak pernah mewujudkan isinya, jadi
    /// tanpa setter <c>IsExpanded</c> → <c>ExpandSite</c> Visible seluruh pencarian itu
    /// batal dan daftar anak tidak pernah muncul — gejalanya persis "akordeon terbuka
    /// tapi kosong", dan itulah yang terjadi saat trigger ini sempat dihapus.
    /// </summary>
    public sealed class AkordeonSidebarTests
    {
        [Fact]
        public void Templat_menampilkan_isi_saat_akordeon_terbuka()
        {
            string xaml = File.ReadAllText(Path.Combine(
                CariAkarRepo(), "SuDesApp.Wpf", "MainWindow.xaml"), Encoding.UTF8);

            const string kunci = "<DataTemplate x:Key=\"AccordionTemplate\">";
            int mulai = xaml.IndexOf(kunci, StringComparison.Ordinal);
            Assert.True(mulai >= 0, "AccordionTemplate tidak ditemukan di MainWindow.xaml.");
            int akhir = xaml.IndexOf("</DataTemplate>", mulai, StringComparison.Ordinal);
            Assert.True(akhir > mulai, "AccordionTemplate tidak ditutup dengan benar.");
            string templat = xaml.Substring(mulai, akhir - mulai);

            Assert.Contains("x:Name=\"ExpandSite\"", templat, StringComparison.Ordinal);
            Assert.Contains("x:Name=\"AccordionContent\"", templat, StringComparison.Ordinal);
            // Host mulai tersembunyi; isinya baru diwujudkan begitu host terlihat,
            // dan itulah satu-satunya jalan agar kode-behind bisa menemukannya.
            Assert.Contains(
                "<ContentPresenter x:Name=\"ExpandSite\" Visibility=\"Collapsed\"/>",
                templat, StringComparison.Ordinal);

            const string trigger = "<Trigger Property=\"IsExpanded\" Value=\"True\">";
            int mulaiTrigger = templat.IndexOf(trigger, StringComparison.Ordinal);
            Assert.True(mulaiTrigger >= 0, "Trigger IsExpanded pada templat akordeon hilang.");
            int akhirTrigger = templat.IndexOf("</Trigger>", mulaiTrigger, StringComparison.Ordinal);
            string isiTrigger = templat.Substring(mulaiTrigger, akhirTrigger - mulaiTrigger);

            Assert.Contains(
                "<Setter TargetName=\"ExpandSite\" Property=\"Visibility\" Value=\"Visible\"/>",
                isiTrigger, StringComparison.Ordinal);
        }

        [Fact]
        public void IsiGrup_yangTerpotongDiBawahViewport_ikutDigulir()
        {
            // Skenario nyata: header grup sudah mepet di tepi bawah viewport,
            // lalu akordeon dibuka dan isinya tumbuh ke bawah — keluar layar.
            // Tanpa koreksi ini membuka menu Tema di posisi alaminya tampak seperti
            // tidak terjadi apa-apa.
            UtasWpf.Jalankan(() =>
            {
                UtasWpf.PastikanAplikasi();

                var isi = new StackPanel { Height = 0 };
                var grup = new Expander
                {
                    Header = new Border { Height = 40 },
                    Content = isi,
                    IsExpanded = true,
                };
                var tumpukan = new StackPanel();
                tumpukan.Children.Add(new Border { Height = 260 });
                tumpukan.Children.Add(grup);
                var scroll = new ScrollViewer
                {
                    Width = 200,
                    Height = 300,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    Content = tumpukan,
                };

                // Diatur manual, tanpa Window: uji tidak boleh menampilkan jendela
                // yang berkedip di layar pengguna.
                scroll.Measure(new Size(200, 300));
                scroll.Arrange(new Rect(0, 0, 200, 300));
                scroll.UpdateLayout();

                // "Buka" grup: isinya baru sekarang punya tinggi.
                isi.Height = 200;
                scroll.UpdateLayout();

                Assert.True(isi.TransformToVisual(scroll).Transform(new Point(0, isi.ActualHeight)).Y
                    > scroll.ViewportHeight, "prasyarat: isi harus terpotong di bawah viewport");

                double dbgAtas = grup.TransformToVisual(scroll).Transform(new Point(0, 0)).Y;

                MainWindow.GulirIsiKeDalamView(grup, isi);
                scroll.UpdateLayout();

                double bawah = isi.TransformToVisual(scroll).Transform(new Point(0, isi.ActualHeight)).Y;
                Assert.True(bawah <= scroll.ViewportHeight + 1d,
                    $"isi masih terpotong: bawah={bawah:F0} viewport={scroll.ViewportHeight:F0} atas={dbgAtas:F0} offset={scroll.VerticalOffset:F0} scrollable={scroll.ScrollableHeight:F0}");
                Assert.True(grup.TransformToVisual(scroll).Transform(new Point(0, 0)).Y >= -1d,
                    "header grup terdorong keluar dari atas viewport");
            });
        }

        [Fact]
        public void PenutupanAccordionDiselesaikanTimerTanpaRender()
        {
            UtasWpf.Jalankan(() =>
            {
                UtasWpf.PastikanAplikasi();
                var expander = new Expander { IsExpanded = false };
                var isi = new Border { Visibility = Visibility.Visible, MaxHeight = 12, Opacity = 0.2 };
                var host = new Border { Visibility = Visibility.Visible };
                var geser = new TranslateTransform(0, -6);
                var frame = new DispatcherFrame();
                var batasWaktu = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
                batasWaktu.Tick += (_, _) =>
                {
                    batasWaktu.Stop();
                    frame.Continue = false;
                };
                batasWaktu.Start();

                MainWindow.JadwalkanFinalisasiAccordion(
                    Dispatcher.CurrentDispatcher,
                    TimeSpan.FromMilliseconds(10),
                    () =>
                    {
                        MainWindow.FinalkanAccordion(
                            expander, isi, host, geser, terbuka: false, () => true);
                        frame.Continue = false;
                    });

                Dispatcher.PushFrame(frame);
                batasWaktu.Stop();

                Assert.Equal(Visibility.Collapsed, isi.Visibility);
                Assert.Equal(Visibility.Collapsed, host.Visibility);
                Assert.Equal(double.PositiveInfinity, isi.MaxHeight);
                Assert.Equal(1d, isi.Opacity);
                Assert.Equal(0d, geser.Y);
            });
        }

        [Fact]
        public void FinalisasiPembukaanMemulihkanKeadaanAkhir()
        {
            UtasWpf.Jalankan(() =>
            {
                UtasWpf.PastikanAplikasi();
                var expander = new Expander { IsExpanded = true };
                var isi = new Border { Visibility = Visibility.Visible, MaxHeight = 12, Opacity = 0.2 };
                var host = new Border { Visibility = Visibility.Visible };
                var geser = new TranslateTransform(0, -6);
                MainWindow.FinalkanAccordion(
                    expander, isi, host, geser, terbuka: true, () => true);

                Assert.Equal(Visibility.Visible, isi.Visibility);
                Assert.Equal(Visibility.Visible, host.Visibility);
                Assert.Equal(double.PositiveInfinity, isi.MaxHeight);
                Assert.Equal(1d, isi.Opacity);
                Assert.Equal(0d, geser.Y);
            });
        }

        [Fact]
        public void FinalisasiKedaluwarsaTidakMenimpaArahBaru()
        {
            UtasWpf.Jalankan(() =>
            {
                UtasWpf.PastikanAplikasi();
                var expander = new Expander { IsExpanded = true };
                var isi = new Border { Visibility = Visibility.Visible, MaxHeight = 12, Opacity = 0.2 };
                var host = new Border { Visibility = Visibility.Visible };

                MainWindow.FinalkanAccordion(
                    expander, isi, host, null, terbuka: false, () => true);
                MainWindow.FinalkanAccordion(
                    expander, isi, host, null, terbuka: true, () => false);

                Assert.Equal(Visibility.Visible, isi.Visibility);
                Assert.Equal(Visibility.Visible, host.Visibility);
                Assert.Equal(12d, isi.MaxHeight);
                Assert.Equal(0.2d, isi.Opacity);
            });
        }

        [Theory]
        [InlineData(360, 100, 300, 60)]   // terpotong 60, header masih longgar
        [InlineData(360, 10, 300, 10)]    // header jadi batas: jangan dorong keluar
        [InlineData(300, 100, 300, 0)]    // tidak terpotong → tidak usah geser
        [InlineData(500, 0, 300, 0)]      // header sudah di tepi atas → diam
        public void AturanGeserMenjagaHeaderTetapTerlihat(
            double bawahIsi, double atasGrup, double viewport, double diharapkan)
        {
            Assert.Equal(diharapkan, MainWindow.HitungGeserIsi(bawahIsi, atasGrup, viewport), 3);
        }

        private static string CariAkarRepo()
        {
            DirectoryInfo? dir = new(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "SuDesApp.slnx"))) dir = dir.Parent;
            return dir?.FullName ?? throw new InvalidOperationException("Repo tidak ditemukan.");
        }
    }
}
