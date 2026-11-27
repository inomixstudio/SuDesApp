using System;
using System.IO;
using System.Text;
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

        private static string CariAkarRepo()
        {
            DirectoryInfo? dir = new(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "SuDesApp.slnx"))) dir = dir.Parent;
            return dir?.FullName ?? throw new InvalidOperationException("Repo tidak ditemukan.");
        }
    }
}
