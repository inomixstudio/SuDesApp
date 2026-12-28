using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace SuDesApp.Wpf.Services
{
    /// <summary>
    /// Riwayat notifikasi di <c>%LOCALAPPDATA%/SuDesApp/riwayat-notifikasi.json</c>.
    /// Isinya sengaja kecil: jenis, judul, isi, waktu, tujuan, dan status baca. Tombol
    /// tindakan (mis. "Instal Sekarang") tidak bisa dipulihkan dari JSON, jadi
    /// <see cref="NotificationService"/> tidak menyimpan item yang memilikinya —
    /// lebih baik hilang dari riwayat daripada menjadi baris tanpa tombol yang berfungsi.
    /// </summary>
    public sealed class RiwayatNotifikasiStore
    {
        private readonly string _path;
        private readonly ILogger<RiwayatNotifikasiStore>? _logger;
        private readonly object _kunci = new();

        public RiwayatNotifikasiStore(ILogger<RiwayatNotifikasiStore> logger)
            : this(LokasiBawaan(), logger)
        {
        }

        /// <summary>Jalur eksplisit dipakai uji; produksi memakai <see cref="LokasiBawaan"/>.</summary>
        public RiwayatNotifikasiStore(string path, ILogger<RiwayatNotifikasiStore> logger)
        {
            _path = string.IsNullOrWhiteSpace(path)
                ? throw new ArgumentException("Jalur riwayat notifikasi tidak boleh kosong.", nameof(path))
                : path;
            _logger = logger;
        }

        private static string LokasiBawaan() =>
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SuDesApp",
                "riwayat-notifikasi.json");

        public IReadOnlyList<NotificationItem> Muat()
        {
            lock (_kunci)
            {
                try
                {
                    if (!File.Exists(_path)) return Array.Empty<NotificationItem>();

                    string json = File.ReadAllText(_path, Encoding.UTF8);
                    var catatan = JsonSerializer.Deserialize<List<Catatan>>(json);
                    if (catatan == null) return Array.Empty<NotificationItem>();

                    var hasil = new List<NotificationItem>(catatan.Count);
                    foreach (var c in catatan)
                    {
                        if (c == null || string.IsNullOrWhiteSpace(c.Judul)) continue;

                        var item = new NotificationItem(
                            Jenis(c.Jenis),
                            c.Judul!,
                            c.Isi ?? string.Empty,
                            c.Tujuan,
                            actions: null,
                            createdAt: c.Dibuat == default ? DateTime.Now : c.Dibuat)
                        {
                            IsRead = c.Dibaca
                        };
                        hasil.Add(item);
                    }

                    return hasil;
                }
                catch (Exception ex)
                {
                    // Riwayat bersifat bantuan; berkas rusak tidak boleh menghalangi lonceng.
                    _logger?.LogWarning(ex, "Riwayat notifikasi tidak dapat dibaca; dimulai dari kosong.");
                    return Array.Empty<NotificationItem>();
                }
            }
        }

        public void Simpan(IEnumerable<NotificationItem> item)
        {
            if (item == null) return;

            lock (_kunci)
            {
                string sementara = _path + ".tmp";
                try
                {
                    var catatan = new List<Catatan>();
                    foreach (var i in item)
                    {
                        if (i == null) continue;
                        catatan.Add(new Catatan
                        {
                            Jenis = i.Type.ToString(),
                            Judul = i.Title,
                            Isi = i.Message,
                            Dibuat = i.CreatedAt,
                            Tujuan = i.TujuanMenu,
                            Dibaca = i.IsRead
                        });
                    }

                    string? folder = Path.GetDirectoryName(_path);
                    if (!string.IsNullOrEmpty(folder))
                    {
                        Directory.CreateDirectory(folder);
                    }

                    File.WriteAllText(sementara, JsonSerializer.Serialize(catatan), Encoding.UTF8);
                    File.Move(sementara, _path, overwrite: true);
                }
                catch (Exception ex)
                {
                    _logger?.LogWarning(ex, "Riwayat notifikasi gagal disimpan.");
                    try
                    {
                        if (File.Exists(sementara)) File.Delete(sementara);
                    }
                    catch
                    {
                        // Berkas sementara yang tertinggal tidak berbahaya.
                    }
                }
            }
        }

        private static NotificationType Jenis(string? nilai) =>
            Enum.TryParse<NotificationType>(nilai, ignoreCase: true, out var jenis)
                ? jenis
                : NotificationType.Info;

        private sealed class Catatan
        {
            public string? Jenis { get; set; }
            public string? Judul { get; set; }
            public string? Isi { get; set; }
            public DateTime Dibuat { get; set; }
            public string? Tujuan { get; set; }
            public bool Dibaca { get; set; }
        }
    }
}
