using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using SuDesApp.ControlSurat;
using SuDesApp.Data.Models;
using SuDesApp.Data.Repositories;
using Xunit;

namespace SuDesApp.Tests.Configuration;

/// <summary>
/// Kode Kemendagri kabupaten/kota harus ikut tersimpan lewat <see cref="SettingsManager"/>,
/// jalur yang dipakai tombol Simpan Pengaturan Surat. Dulu kolom ini tidak pernah ditulis
/// dari halaman, sehingga aturan penomoran per daerah kembali ke bawaan setelah restart.
/// </summary>
public sealed class SimpanKodeKabupatenTests
{
    [Fact]
    public async Task Kode_kabupaten_ikut_disimpan_dan_bisa_dibaca_ulang()
    {
        string tmp = Path.Combine(Path.GetTempPath(), "sudes-kode-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmp);
        try
        {
            string conn = "Data Source=" + Path.Combine(tmp, "desa.db").Replace('\\', '/');
            using (var db = new SqliteConnection(conn))
            {
                await db.OpenAsync();
                using var buat = db.CreateCommand();
                buat.CommandText = "CREATE TABLE InfoDesa (NamaDesa TEXT, Kecamatan TEXT, Kabupaten TEXT, JenisKabupaten TEXT, KodeKabupaten TEXT, Alamat TEXT, Kodepos TEXT, KepalaDesa TEXT, SekretarisDesa TEXT, Email TEXT, NamaCamat TEXT, NipCamat TEXT, GolCamat TEXT, JenisLembaga TEXT, NipKepalaDesa TEXT)";
                await buat.ExecuteNonQueryAsync();
            }

            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["AppConfig:databaseConnectionString"] = conn,
                })
                .Build();
            var pengaturan = new SettingsManager(new DesaRepoKosong(), new AppConfig(config));

            // Simpan pertama (INSERT) membawa kode kabupaten.
            await pengaturan.SaveSettingsAsync(BuatDesa("3214"));
            Assert.Equal("3214", await BacaKodeKabupatenAsync(conn));

            // Simpan berikutnya (UPDATE) dengan kode kosong menulis NULL: kabupaten diisi
            // manual tanpa kode yang dikenal, jadi tidak boleh tetap memakai kode lama.
            await pengaturan.SaveSettingsAsync(BuatDesa(null));
            Assert.Null(await BacaKodeKabupatenAsync(conn));
        }
        finally
        {
            // Lepaskan koneksi yang masih dipool agar berkas database bisa dihapus (Windows).
            SqliteConnection.ClearAllPools();
            Directory.Delete(tmp, recursive: true);
        }
    }

    private static DesaData BuatDesa(string? kodeKabupaten) => new()
    {
        NamaDesa = "Sumberjaya",
        Kecamatan = "Telukjambe Timur",
        Kabupaten = "Karawang",
        JenisKabupaten = "Kabupaten",
        KodeKabupaten = kodeKabupaten,
        JenisLembaga = "Desa",
        Alamat = "Jl. Raya Sumberjaya No. 1",
        Kodepos = "41362",
        KepalaDesa = "Suryana",
        SekretarisDesa = "Aminah",
        GolCamat = "Pengatur (II/c)",
    };

    private static async Task<string?> BacaKodeKabupatenAsync(string conn)
    {
        using var db = new SqliteConnection(conn);
        await db.OpenAsync();
        using var baca = db.CreateCommand();
        baca.CommandText = "SELECT KodeKabupaten FROM InfoDesa LIMIT 1";
        return (await baca.ExecuteScalarAsync()) as string;
    }

    /// <summary>Repositori kosong: SaveSettingsAsync hanya memerlukan pembersihan cache.</summary>
    private sealed class DesaRepoKosong : IDesaRepository
    {
        public Task InitializeAsync() => Task.CompletedTask;

        public Task<DesaData> GetInfoDesaAsync(System.Threading.CancellationToken cancellationToken = default) =>
            Task.FromResult(new DesaData());

        public Task UpdateInfoDesaAsync(DesaData desaData) => Task.CompletedTask;

        public Task SaveInfoDesaAsync(DesaData desaData) => Task.CompletedTask;

        public Task<DesaData> GetInfoDesaFromCacheAsync() => Task.FromResult(new DesaData());

        public Task InvalidateCacheAsync() => Task.CompletedTask;
    }
}
