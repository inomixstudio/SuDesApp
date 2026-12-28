using System.Collections.Generic;
using System.Windows;
using SuDesApp.Wpf.Services;
using Xunit;

namespace SuDesApp.Tests.UI;

public sealed class NotifikasiTerlihatTests
{
    [Fact]
    public void Hanya_baris_yang_beririsan_dengan_viewport_yang_dipilih()
    {
        var atas = new NotificationItem(NotificationType.Info, "Di atas", "isi");
        var terlihatAtas = new NotificationItem(NotificationType.Info, "Terpotong atas", "isi");
        var terlihatPenuh = new NotificationItem(NotificationType.Info, "Tengah", "isi");
        var terlihatBawah = new NotificationItem(NotificationType.Info, "Terpotong bawah", "isi");
        var bawah = new NotificationItem(NotificationType.Info, "Di bawah", "isi");

        var kandidat = new List<(NotificationItem Item, Rect Kotak)>
        {
            (atas, new Rect(0, -80, 300, 60)),          // seluruhnya di atas
            (terlihatAtas, new Rect(0, -10, 300, 40)),  // beririsan di tepi atas
            (terlihatPenuh, new Rect(0, 60, 300, 50)),  // penuh
            (terlihatBawah, new Rect(0, 280, 300, 60)), // beririsan di tepi bawah
            (bawah, new Rect(0, 380, 300, 60))          // seluruhnya di bawah
        };

        var hasil = NotifikasiTerlihat.Pilih(kandidat, tinggiViewport: 300);

        Assert.Equal(new[] { "Terpotong atas", "Tengah", "Terpotong bawah" },
            hasil.ConvertAll(i => i.Title));
    }

    [Fact]
    public void Viewport_belum_terukur_tidak_menandai_apa_pun()
    {
        var item = new NotificationItem(NotificationType.Info, "Satu", "isi");

        Assert.Empty(NotifikasiTerlihat.Pilih(
            new List<(NotificationItem Item, Rect Kotak)> { (item, new Rect(0, 0, 300, 40)) },
            tinggiViewport: 0));
    }
}
