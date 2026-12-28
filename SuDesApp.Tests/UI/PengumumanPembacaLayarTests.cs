using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using SuDesApp.Wpf.Services;
using Xunit;

namespace SuDesApp.Tests.UI;

/// <summary>
/// Pengumuman pembaca layar untuk lonceng notifikasi. Atribut
/// <c>AutomationProperties.LiveSetting</c> hanya label; yang membuat pembaca layar
/// berbunyi adalah event UIA <see cref="AutomationEvents.LiveRegionChanged"/> pada
/// peer elemen wilayah live. Uji ini memastikan event itu benar-benar dinaikkan
/// pada peer yang membawa teks dan tingkat kepentingan yang dimaksud.
/// </summary>
public sealed class PengumumanPembacaLayarTests
{
    [Fact]
    public void Umumkan_menaikkan_live_region_pada_peer_elemen()
    {
        UtasWpf.Jalankan(() =>
        {
            UtasWpf.PastikanAplikasi();
            var wilayah = new TextBlock { Text = "Notifikasi baru. Surat sudah diterbitkan." };
            AutomationProperties.SetLiveSetting(wilayah, AutomationLiveSetting.Polite);

            AutomationPeer? terkirim = null;
            var pengumuman = new PengumumanPembacaLayar(
                elemen => UIElementAutomationPeer.CreatePeerForElement(elemen),
                peer => terkirim = peer);

            pengumuman.Umumkan(wilayah);

            Assert.NotNull(terkirim);
            Assert.Equal("Notifikasi baru. Surat sudah diterbitkan.", terkirim!.GetName());
            Assert.Equal(AutomationLiveSetting.Polite, terkirim.GetLiveSetting());
        });
    }

    [Fact]
    public void Toast_kritis_memakai_tingkat_assertive()
    {
        UtasWpf.Jalankan(() =>
        {
            UtasWpf.PastikanAplikasi();
            var judulToast = new TextBlock { Text = "Pembaruan gagal dipasang. Coba lagi." };
            AutomationProperties.SetLiveSetting(judulToast, AutomationLiveSetting.Assertive);

            AutomationPeer? terkirim = null;
            var pengumuman = new PengumumanPembacaLayar(
                elemen => UIElementAutomationPeer.CreatePeerForElement(elemen),
                peer => terkirim = peer);

            pengumuman.Umumkan(judulToast);

            Assert.NotNull(terkirim);
            Assert.Equal(AutomationLiveSetting.Assertive, terkirim!.GetLiveSetting());
            Assert.Contains("Pembaruan gagal", terkirim.GetName(), System.StringComparison.Ordinal);
        });
    }

    [Fact]
    public void Teks_menggabungkan_judul_dan_isi_tanpa_titik_menggantung()
    {
        Assert.Equal(
            "Sinkron otomatis. 2 surat masuk ke register desktop.",
            PengumumanPembacaLayar.Teks(new NotificationItem(
                NotificationType.Success, "Sinkron otomatis", "2 surat masuk ke register desktop.")));

        Assert.Equal(
            "Sinkron otomatis",
            PengumumanPembacaLayar.Teks(new NotificationItem(
                NotificationType.Success, "Sinkron otomatis", "   ")));
    }

    [Fact]
    public void Tanpa_peer_tidak_menaikkan_event()
    {
        UtasWpf.Jalankan(() =>
        {
            int jumlah = 0;
            var pengumuman = new PengumumanPembacaLayar(_ => null, _ => jumlah++);

            pengumuman.Umumkan(null);
            pengumuman.Umumkan(new TextBlock());

            Assert.Equal(0, jumlah);
        });
    }

    [Fact]
    public void Jalur_produksi_tidak_melempar_tanpa_klien_uia()
    {
        UtasWpf.Jalankan(() =>
        {
            UtasWpf.PastikanAplikasi();
            var wilayah = new TextBlock { Text = "Notifikasi baru" };
            AutomationProperties.SetLiveSetting(wilayah, AutomationLiveSetting.Polite);

            // Tanpa klien UIA yang mendengarkan, RaiseAutomationEvent harus aman
            // (tidak melempar) — aplikasi tetap jalan walau pembaca layar mati.
            new PengumumanPembacaLayar().Umumkan(wilayah);
        });
    }
}
