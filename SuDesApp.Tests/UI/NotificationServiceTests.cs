using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Extensions.Logging.Abstractions;
using SuDesApp.Wpf.Services;
using Xunit;

namespace SuDesApp.Tests.UI;

public class NotificationServiceTests
{
    [Fact]
    public void TambahMenaruhItemTerbaruDiAtasDanMenambahUnread()
    {
        UtasWpf.Jalankan(() =>
        {
            UtasWpf.PastikanAplikasi();
            using var layanan = Layanan();

            layanan.Info("Lama", "pesan lama");
            layanan.Warning("Baru", "pesan baru");

            Assert.Equal(2, layanan.Items.Count);
            Assert.Equal("Baru", layanan.Items[0].Title);
            Assert.Equal(2, layanan.UnreadCount);
        });
    }

    [Fact]
    public void DaftarDibatasiLimaPuluhDanUnreadTetapKonsisten()
    {
        UtasWpf.Jalankan(() =>
        {
            UtasWpf.PastikanAplikasi();
            using var layanan = Layanan();

            for (int i = 0; i < 55; i++)
            {
                layanan.Info("Notifikasi " + i, "isi");
            }

            Assert.Equal(50, layanan.Items.Count);
            Assert.Equal("Notifikasi 54", layanan.Items[0].Title);
            Assert.Equal("Notifikasi 5", layanan.Items[^1].Title);
            Assert.Equal(50, layanan.UnreadCount);
        });
    }

    [Fact]
    public void HapusDanClearMemperbaruiUnreadDanDaftar()
    {
        UtasWpf.Jalankan(() =>
        {
            UtasWpf.PastikanAplikasi();
            using var layanan = Layanan();
            layanan.Info("Satu", "isi");
            layanan.Info("Dua", "isi");

            layanan.Hapus(layanan.Items[0]);

            Assert.Single(layanan.Items);
            Assert.Equal(1, layanan.UnreadCount);

            layanan.Clear();

            Assert.Empty(layanan.Items);
            Assert.Equal(0, layanan.UnreadCount);
        });
    }

    [Fact]
    public void NotificationAddedDibangkitkanSaatItemMasuk()
    {
        UtasWpf.Jalankan(() =>
        {
            UtasWpf.PastikanAplikasi();
            using var layanan = Layanan();
            NotificationItem? diterima = null;
            layanan.NotificationAdded += (_, item) => diterima = item;

            layanan.Warning("Peringatan", "isi");

            Assert.NotNull(diterima);
            Assert.Equal("Peringatan", diterima!.Title);
            Assert.Same(layanan.Items[0], diterima);
        });
    }

    [Fact]
    public void Nama_aksesibel_lonceng_memuat_jumlah_belum_dibaca()
    {
        UtasWpf.Jalankan(() =>
        {
            UtasWpf.PastikanAplikasi();
            using var layanan = Layanan();
            var perubahan = new List<string?>();
            layanan.PropertyChanged += (_, e) => perubahan.Add(e.PropertyName);

            Assert.Equal("Notifikasi, tidak ada yang belum dibaca", layanan.NamaAksesibelLonceng);

            layanan.Info("Satu", "isi");
            Assert.Equal("Notifikasi, 1 belum dibaca", layanan.NamaAksesibelLonceng);

            layanan.Warning("Dua", "isi");
            Assert.Equal("Notifikasi, 2 belum dibaca", layanan.NamaAksesibelLonceng);

            layanan.TandaiDibacaBanyak(new[] { layanan.Items[0] });
            Assert.Equal("Notifikasi, 1 belum dibaca", layanan.NamaAksesibelLonceng);
            Assert.Contains(nameof(NotificationService.NamaAksesibelLonceng), perubahan);
        });
    }

    [Fact]
    public void TandaiDibacaBanyak_menandai_semua_baris_dalam_satu_panggilan()
    {
        UtasWpf.Jalankan(() =>
        {
            UtasWpf.PastikanAplikasi();
            using var layanan = Layanan();
            layanan.Info("Satu", "isi");
            layanan.Info("Dua", "isi");
            layanan.Info("Tiga", "isi");

            layanan.TandaiDibacaBanyak(new[] { layanan.Items[0], layanan.Items[2] });

            Assert.Equal(1, layanan.UnreadCount);
            Assert.True(layanan.Items[0].IsRead);
            Assert.False(layanan.Items[1].IsRead);
            Assert.True(layanan.Items[2].IsRead);
        });
    }

    [Fact]
    public void Riwayat_dan_status_baca_bertahan_setelah_layanan_dibuat_ulang()
    {
        UtasWpf.Jalankan(() =>
        {
            UtasWpf.PastikanAplikasi();
            string folder = Path.Combine(Path.GetTempPath(), "sudes-riwayat-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string jalur = Path.Combine(folder, "riwayat.json");

            try
            {
                using (var pertama = new NotificationService(
                    NullLogger<NotificationService>.Instance, Store(jalur)))
                {
                    pertama.Info("Satu", "isi satu", "pengaturan-surat");
                    pertama.Warning("Dua", "isi dua");
                    pertama.TandaiDibacaBanyak(new[] { pertama.Items[0] });

                    Assert.Equal(1, pertama.UnreadCount);
                }

                using var kedua = new NotificationService(
                    NullLogger<NotificationService>.Instance, Store(jalur));

                Assert.Equal(2, kedua.Items.Count);
                Assert.Equal("Dua", kedua.Items[0].Title);
                Assert.Equal(NotificationType.Warning, kedua.Items[0].Type);
                Assert.True(kedua.Items[0].IsRead);
                Assert.Equal("Satu", kedua.Items[1].Title);
                Assert.Equal("pengaturan-surat", kedua.Items[1].TujuanMenu);
                Assert.False(kedua.Items[1].IsRead);
                Assert.Equal(1, kedua.UnreadCount);
            }
            finally
            {
                try
                {
                    Directory.Delete(folder, recursive: true);
                }
                catch
                {
                    // Folder sementara yang tertinggal tidak memengaruhi uji lain.
                }
            }
        });
    }

    [Fact]
    public void Penghapusan_item_juga_bertahan_setelah_layanan_dibuat_ulang()
    {
        UtasWpf.Jalankan(() =>
        {
            UtasWpf.PastikanAplikasi();
            string folder = Path.Combine(Path.GetTempPath(), "sudes-riwayat-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string jalur = Path.Combine(folder, "riwayat.json");

            try
            {
                using (var pertama = new NotificationService(
                    NullLogger<NotificationService>.Instance, Store(jalur)))
                {
                    pertama.Info("Tetap", "isi");
                    pertama.Info("Dihapus", "isi");
                    pertama.Hapus(pertama.Items[0]);
                }

                using var kedua = new NotificationService(
                    NullLogger<NotificationService>.Instance, Store(jalur));

                var satu = Assert.Single(kedua.Items);
                Assert.Equal("Tetap", satu.Title);
                Assert.Equal(1, kedua.UnreadCount);
            }
            finally
            {
                try
                {
                    Directory.Delete(folder, recursive: true);
                }
                catch
                {
                    // Folder sementara yang tertinggal tidak memengaruhi uji lain.
                }
            }
        });
    }

    [Fact]
    public void HapusPesanLama_membuang_semua_duplikat_dan_menyesuaikan_badge()
    {
        UtasWpf.Jalankan(() =>
        {
            UtasWpf.PastikanAplikasi();
            using var layanan = Layanan();
            layanan.Warning("Data desa masih contoh", "isi lama");
            layanan.Warning("Data desa masih contoh", "isi baru");
            layanan.Info("Tetap", "isi");

            int jumlah = layanan.HapusPesanLama("Data desa masih contoh");

            Assert.Equal(2, jumlah);
            var satu = Assert.Single(layanan.Items);
            Assert.Equal("Tetap", satu.Title);
            Assert.Equal(1, layanan.UnreadCount);
        });
    }

    [Fact]
    public void Riwayat_tidak_menyimpan_notifikasi_yang_punya_tombol_tindakan()
    {
        UtasWpf.Jalankan(() =>
        {
            UtasWpf.PastikanAplikasi();
            string folder = Path.Combine(Path.GetTempPath(), "sudes-riwayat-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string jalur = Path.Combine(folder, "riwayat.json");

            try
            {
                using (var pertama = new NotificationService(
                    NullLogger<NotificationService>.Instance, Store(jalur)))
                {
                    pertama.Info("Tetap", "isi");
                    pertama.Success(
                        "Pembaruan siap dipasang",
                        "Pembaruan sudah terunduh.",
                        "pembaruan",
                        new[] { new NotificationAction("Instal Sekarang", () => { }) });
                }

                using var kedua = new NotificationService(
                    NullLogger<NotificationService>.Instance, Store(jalur));

                var satu = Assert.Single(kedua.Items);
                Assert.Equal("Tetap", satu.Title);
                Assert.False(satu.HasActions);
            }
            finally
            {
                try
                {
                    Directory.Delete(folder, recursive: true);
                }
                catch
                {
                    // Folder sementara yang tertinggal tidak memengaruhi uji lain.
                }
            }
        });
    }

    [Fact]
    public void Item_mengekspos_jenis_waktu_dan_status_baca_untuk_pembaca_layar()
    {
        var item = new NotificationItem(NotificationType.Warning, "Surat ditahan", "isi");
        var perubahan = new List<string?>();
        item.PropertyChanged += (_, e) => perubahan.Add(e.PropertyName);

        Assert.StartsWith("Peringatan, Surat ditahan, ", item.NamaAksesibel);
        Assert.EndsWith(", Belum dibaca", item.NamaAksesibel);
        Assert.Equal("Belum dibaca", item.StatusAksesibel);

        item.IsRead = true;

        Assert.Equal("Sudah dibaca", item.StatusAksesibel);
        Assert.Contains("Sudah dibaca", item.NamaAksesibel);
        Assert.Contains(nameof(NotificationItem.StatusAksesibel), perubahan);
        Assert.Contains(nameof(NotificationItem.NamaAksesibel), perubahan);
    }

    private static RiwayatNotifikasiStore Store(string jalur) =>
        new(jalur, NullLogger<RiwayatNotifikasiStore>.Instance);

    private static NotificationService Layanan() =>
        new(NullLogger<NotificationService>.Instance);
}
