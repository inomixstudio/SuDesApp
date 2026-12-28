using System;
using System.IO;
using Microsoft.Extensions.Logging.Abstractions;
using SuDesApp.Wpf.Services;
using Xunit;

namespace SuDesApp.Tests.UI;

public sealed class RiwayatNotifikasiStoreTests : IDisposable
{
    private readonly string _folder = Path.Combine(
        Path.GetTempPath(), "sudes-riwayat-" + Guid.NewGuid().ToString("N"));

    private string Jalur => Path.Combine(_folder, "riwayat-notifikasi.json");

    public RiwayatNotifikasiStoreTests()
    {
        Directory.CreateDirectory(_folder);
    }

    [Fact]
    public void Menyimpan_dan_memuat_kembali_seluruh_medan()
    {
        var waktu = new DateTime(2026, 11, 29, 10, 30, 15, DateTimeKind.Local);
        var item = new NotificationItem(
            NotificationType.Error,
            "Surat ditahan",
            "Baris pertama\nBaris kedua",
            "pembaruan",
            actions: null,
            createdAt: waktu)
        {
            IsRead = true
        };

        Store().Simpan(new[] { item });

        var hasil = Store().Muat();

        var dibaca = Assert.Single(hasil);
        Assert.Equal(NotificationType.Error, dibaca.Type);
        Assert.Equal("Surat ditahan", dibaca.Title);
        Assert.Equal("Baris pertama\nBaris kedua", dibaca.Message);
        Assert.Equal("pembaruan", dibaca.TujuanMenu);
        Assert.Equal(waktu, dibaca.CreatedAt);
        Assert.True(dibaca.IsRead);
        Assert.False(dibaca.HasActions);
    }

    [Fact]
    public void SimpanUlang_mengganti_isi_lama_bukan_menumpuk()
    {
        Store().Simpan(new[]
        {
            new NotificationItem(NotificationType.Info, "Lama", "isi"),
            new NotificationItem(NotificationType.Info, "Lebih lama", "isi")
        });

        Store().Simpan(new[] { new NotificationItem(NotificationType.Success, "Baru", "isi") });

        var hasil = Store().Muat();
        var satu = Assert.Single(hasil);
        Assert.Equal("Baru", satu.Title);
        Assert.Equal(NotificationType.Success, satu.Type);
    }

    [Fact]
    public void Berkas_rusak_dianggap_kosong_tanpa_melempar()
    {
        File.WriteAllText(Jalur, "{ ini bukan json");

        Assert.Empty(Store().Muat());
    }

    [Fact]
    public void Berkas_belum_ada_menghasilkan_daftar_kosong()
    {
        Assert.Empty(Store().Muat());
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch
        {
            // Folder sementara yang tertinggal tidak memengaruhi uji lain.
        }
    }

    private RiwayatNotifikasiStore Store() =>
        new(Jalur, NullLogger<RiwayatNotifikasiStore>.Instance);
}
