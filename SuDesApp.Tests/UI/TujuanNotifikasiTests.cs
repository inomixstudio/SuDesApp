using System.Collections.Generic;
using System.Threading.Tasks;
using SuDesApp.Wpf.Services;
using SuDesApp.Wpf.ViewModels;
using Xunit;

namespace SuDesApp.Tests.UI;

/// <summary>
/// Pemetaan tujuan notifikasi lonceng — jalur yang dipakai
/// <c>MainWindowViewModel.BukaTujuanNotifikasiAsync</c>. Kunci yang tidak dikenal
/// dulu membuat baris bisa diklik tanpa membuka halaman (kasus "sinkron-android"):
/// klik menutup flyout lalu tidak terjadi apa pun.
/// </summary>
public sealed class TujuanNotifikasiTests
{
    [Theory]
    [InlineData("pembaruan")]
    [InlineData("pengaturan-surat")]
    [InlineData("idm")]
    [InlineData("sinkron-android")]
    public async Task Setiap_kunci_membuka_halaman_yang_sama_dengan_menunya(string kunci)
    {
        var dipanggil = new List<string>();

        await TujuanNotifikasi.BukaAsync(
            new NotificationItem(NotificationType.Info, "Judul", "Isi", kunci),
            () => Catat(dipanggil, "pembaruan"),
            () => Catat(dipanggil, "pengaturan-surat"),
            () => Catat(dipanggil, "idm"),
            () => Catat(dipanggil, "sinkron-android"));

        Assert.Equal(new[] { kunci }, dipanggil);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("tidak-dikenal")]
    public async Task Tanpa_tujuan_tidak_menjalankan_navigasi(string? kunci)
    {
        var dipanggil = new List<string>();

        await TujuanNotifikasi.BukaAsync(
            new NotificationItem(NotificationType.Info, "Judul", "Isi", kunci),
            () => Catat(dipanggil, "pembaruan"),
            () => Catat(dipanggil, "pengaturan-surat"),
            () => Catat(dipanggil, "idm"),
            () => Catat(dipanggil, "sinkron-android"));

        Assert.Empty(dipanggil);
    }

    private static Task Catat(ICollection<string> daftar, string nama)
    {
        daftar.Add(nama);
        return Task.CompletedTask;
    }
}
