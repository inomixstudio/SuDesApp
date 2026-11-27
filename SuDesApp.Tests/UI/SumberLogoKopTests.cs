using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using SuDesApp.ControlSurat;
using SuDesApp.Data.Models;
using SuDesApp.Data.Repositories;
using SuDesApp.Utilities;
using SuDesApp.Wilayah;
using SuDesApp.Wpf.ViewModels;
using Xunit;

namespace SuDesApp.Tests.UI;

/// <summary>
/// Tombol "Pakai Logo Bawaan" harus benar-benar mengembalikan logo kop ke logo
/// bawaan aplikasi, termasuk saat sumber yang aktif lambang kabupaten. Dulu
/// sumber tidak ikut dikembalikan, sehingga jalur efektif tetap lambang kabupaten
/// dan tombolnya tidak mengubah apa pun pada pratinjau maupun surat.
/// </summary>
[Collection("PreferensiBersama")]
public sealed class SumberLogoKopTests : IDisposable
{
    private readonly string _folder;

    public SumberLogoKopTests()
    {
        _folder = Path.Combine(Path.GetTempPath(), "sudes-logo-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
        // Tombol menulis sumber logo dan jalur logo ke preferensi aplikasi — arahkan
        // ke berkas sementara supaya preferensi pengguna yang sesungguhnya tidak
        // berubah (dan logo unggahannya tidak ikut terhapus).
        AppPreferenceStore.LokasiOverride = () => Path.Combine(_folder, "prefs.json");
    }

    public void Dispose()
    {
        AppPreferenceStore.LokasiOverride = null;

        try
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
        }
        catch
        {
            // Folder sementara — kegagalan menghapus tidak menggagalkan uji.
        }
    }

    [Fact]
    public async Task Pakai_logo_bawaan_mengembalikan_sumber_ke_bawaan()
    {
        var vm = BuatSetelan();

        // Keadaan awal: sumber logo yang aktif lambang kabupaten.
        PengaturanCetak.SetKodeLogoKabupaten("3215");
        PengaturanCetak.SetSumberLogo(PengaturanCetak.SumberLogo.LambangKabupaten);
        Assert.True(vm.SumberLogoKabupaten);

        vm.PakaiLogoBawaanCommand.Execute(null);
        for (int i = 0; i < 40 && PengaturanCetak.GetSumberLogo() != PengaturanCetak.SumberLogo.Bawaan; i++)
        {
            await Task.Delay(25);
        }

        Assert.Equal(PengaturanCetak.SumberLogo.Bawaan, PengaturanCetak.GetSumberLogo());
        Assert.False(vm.SumberLogoKabupaten);
    }

    /// <summary>
    /// Keterangan asal logo harus menyebut lambang kabupaten yang benar-benar tampil.
    /// Dulu keterangannya hanya membedakan "logo Anda" dan "logo bawaan", sehingga
    /// lambang kabupaten dilaporkan sebagai logo bawaan — dan sebaliknya logo Anda
    /// tetap disebut saat justru lambang kabupaten yang menutupinya di kop.
    /// </summary>
    [Fact]
    public async Task Keterangan_logo_menyebut_lambang_kabupaten_yang_aktif()
    {
        // Butuh berkas lambang yang benar-benar ada, jadi penunjuk folder
        // lambang kabupaten ditimpa di sini. Kelas ini berjalan pada koleksi
        // PreferensiBersama (DisableParallelization) sehingga tidak berebut
        // static dengan uji koleksi LambangKabupaten yang memakai penunjuk sama.
        // Gambarnya PNG 1x1 yang SAH: render pratinjau kop ikut mendekode logo
        // di utas latar, dan berkas rusak yang masuk dekoder gambar bisa
        // menjatuhkan seluruh proses uji.
        string folderLambang = Path.Combine(_folder, "LogosKabupaten");
        Directory.CreateDirectory(folderLambang);
        byte[] png = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==");
        File.WriteAllBytes(Path.Combine(folderLambang, "32.15.png"), png);
        LogoKabupaten.FolderOverride = folderLambang;
        LogoKabupaten.FolderCacheOverride = Path.Combine(_folder, "cache-lambang");
        try
        {
            PengaturanCetak.SetKodeLogoKabupaten("32.15");
            PengaturanCetak.SetSumberLogo(PengaturanCetak.SumberLogo.LambangKabupaten);

            var vm = BuatSetelan();
            await vm.DibukaAsync();

            Assert.Contains("lambang kabupaten", vm.KeteranganLogo, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("logo bawaan aplikasi", vm.KeteranganLogo, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("lambang", vm.PratinjauInfoKertas, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("lambang", vm.Bagian[3].Lencana, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            LogoKabupaten.FolderOverride = null;
            LogoKabupaten.FolderCacheOverride = null;
        }
    }

    private SetelanViewModel BuatSetelan()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AppConfig:databaseConnectionString"] = "Data Source=" + Path.Combine(_folder, "desa.db"),
                ["AppConfig:templateFolder"] = Path.Combine(_folder, "Templates"),
                ["AppConfig:tempPdfFolder"] = Path.Combine(_folder, "TempPDF"),
                ["AppConfig:pdfOutputPath"] = Path.Combine(_folder, "Output"),
            })
            .Build();

        var layanan = new ServiceCollection();
        layanan.AddSingleton(sp => new NavigationService(
            sp, NullLogger<NavigationService>.Instance));
        var provider = layanan.BuildServiceProvider();

        return new SetelanViewModel(
            new SettingsManager(new DesaRepoKosong(), new AppConfig(config)),
            new PesanPalsu(),
            NullLogger<SetelanViewModel>.Instance,
            provider.GetRequiredService<NavigationService>(),
            new WilayahDataStore(
                NullLogger<WilayahDataStore>.Instance,
                Path.Combine(_folder, "sudes-tiada.tsv.gz")));
    }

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

    private sealed class PesanPalsu : IMessageService
    {
        public Task ShowMessageAsync(string message, string title, AppMessageButton buttons, AppMessageIcon icon) =>
            Task.CompletedTask;
        public Task ShowErrorAsync(string message) => Task.CompletedTask;
        public Task ShowWarningAsync(string message) => Task.CompletedTask;
        public Task ShowInfoAsync(string message) => Task.CompletedTask;
        public Task<bool> ShowConfirmationAsync(string title, string message) => Task.FromResult(true);
    }
}
