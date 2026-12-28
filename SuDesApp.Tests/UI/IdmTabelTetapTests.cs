using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace SuDesApp.Tests.UI;

/// <summary>
/// Kontrak tata letak tabel rincian: kepala kolom harus tetap di luar
/// ScrollViewer baris supaya tidak ikut terangkat saat 55 baris digulir.
/// Uji ini membaca XAML langsung — bukan piksel — sehingga perubahan yang
/// memasukkan kembali kepala ke dalam scroller gagal sebelum dirilis.
/// </summary>
public sealed class IdmTabelTetapTests
{
    private static readonly XNamespace _x =
        "http://schemas.microsoft.com/winfx/2006/xaml";

    [Fact]
    public void Kepala_kolom_berada_di_luar_scroller_baris()
    {
        var xaml = XDocument.Load(Path.Combine(
            CariAkarRepo(), "SuDesApp.Wpf", "Views", "IdmView.xaml"));

        var slot = Cari(xaml, "RincianTabelSlot");
        var kepala = Cari(xaml, "KepalaTabelIdm");
        var baris = Cari(xaml, "BarisTabelIdm");

        // Keduanya tetap satu slot: kepala dan baris tidak boleh terpisah
        // ke kartu lain yang membuat lebarnya tidak lagi sejajar.
        Assert.Contains(kepala, slot.Descendants());
        Assert.Contains(baris, slot.Descendants());

        // Inti kontrak: kepala bukan turunan scroller baris, dan berada
        // sebelum scroller itu di dokumen.
        Assert.DoesNotContain(kepala, baris.Descendants());
        var urutan = xaml.Descendants().ToList();
        Assert.True(urutan.IndexOf(kepala) < urutan.IndexOf(baris),
            "Kepala tabel harus muncul sebelum ScrollViewer baris.");

        // Scroller baris tetap dibatasi dan hanya menggulir vertikal;
        // gulir mendatar tetap milik scroller luar.
        Assert.Equal("400", (string?)baris.Attribute("MaxHeight"));
        Assert.Equal("Visible", (string?)baris.Attribute("VerticalScrollBarVisibility"));
        Assert.Equal("Disabled", (string?)baris.Attribute("HorizontalScrollBarVisibility"));
    }

    private static XElement Cari(XDocument xaml, string nama) =>
        xaml.Descendants().Single(e => (string?)e.Attribute(_x + "Name") == nama);

    private static string CariAkarRepo()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "SuDesApp.slnx")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException(
            "Repo tidak ditemukan dari " + AppContext.BaseDirectory);
    }
}
