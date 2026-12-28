using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using SuDesApp;
using SuDesApp.Configuration;
using SuDesApp.Data.Models;
using SuDesApp.Data.Repositories;
using SuDesApp.Services;
using SuDesApp.Utilities;
using SuDesApp.Wpf.Input;
using SuDesApp.Wpf.Services;
using SuDesApp.Wpf.ViewModels;
using Xunit;

namespace SuDesApp.Tests.UI;

public sealed class MenuNtcrTests
{
    [Fact]
    public void Menu_ntcr_mendaftarkan_route_semua_blanko_paket_dan_register()
    {
        UtasWpf.Jalankan(() =>
        {
            UtasWpf.PastikanAplikasi();
            using var sandbox = new Sandbox();
            using var tema = new ThemeService(
                NullLogger<ThemeService>.Instance,
                Path.Combine(sandbox.Folder, "theme.config"),
                () => false);
            var routeDipanggil = new List<string>();
            var menu = new FeatureNavigationViewModel(
                route => () => routeDipanggil.Add(route),
                new FormulirMenuService(sandbox.Config, NullLogger<FormulirMenuService>.Instance),
                tema);

            var grup = Assert.Single(menu.MenuItems, i => i.IsAccordion && i.Title == "NTCR");
            var routeDiharapkan = new[] { "ntcr-paket" }
                .Concat(NtcrKatalog.Semua.Select(b => "surat:" + b.NamaJenis))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var seluruhRoute = routeDiharapkan.Append("register-ntcr")
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var register = Assert.Single(menu.MenuItems, item => item.Route == "register-ntcr");
            Assert.Equal(routeDiharapkan, grup.Children.Select(i => i.Route).ToHashSet(StringComparer.OrdinalIgnoreCase));
            Assert.All(grup.Children, item => Assert.NotNull(item.Action));
            Assert.NotNull(register.Action);

            foreach (var item in grup.Children) item.Action!.Execute(null);
            register.Action!.Execute(null);
            Assert.Equal(seluruhRoute, routeDipanggil.ToHashSet(StringComparer.OrdinalIgnoreCase));
        });
    }

    [Theory]
    [InlineData(SuratConstants.NTCR_N1, "NIK *", "Agama *", "Pekerjaan *")]
    [InlineData(SuratConstants.NTCR_N8, "NIK", "Agama", "Pekerjaan")]
    public void Label_identitas_istri_mencerminkan_kewajiban_jenis_blanko(
        string jenis, string labelNik, string labelAgama, string labelPekerjaan)
    {
        using var sandbox = new Sandbox();
        using var unitOfWork = new UnitOfWorkPalsu();
        var vm = new NtcrInputViewModel(
            NullLogger<NtcrInputViewModel>.Instance,
            sandbox.Config,
            unitOfWork,
            new PesanPalsu())
        {
            NamaJenis = jenis
        };

        Assert.Equal(labelNik, vm.LabelNikIstri);
        Assert.Equal(labelAgama, vm.LabelAgamaIstri);
        Assert.Equal(labelPekerjaan, vm.LabelPekerjaanIstri);
    }

    [Fact]
    public async Task Menyunting_ntcr_mempertahankan_isian_lama_yang_tidak_ada_di_form()
    {
        using var sandbox = new Sandbox();
        using var unitOfWork = new UnitOfWorkPalsu();
        var vm = new NtcrInputViewModel(
            NullLogger<NtcrInputViewModel>.Instance,
            sandbox.Config,
            unitOfWork,
            new PesanPalsu())
        {
            NamaJenis = SuratConstants.NTCR_N4,
            KeteranganTemuan = "Temuan lama"
        };
        var surat = new SuratData
        {
            Ntcr = new NtcrData
            {
                ID_CalonIstri = 7,
                LampiranTambahan = "Lampiran lama",
                KeteranganTemuan = "Temuan lama"
            }
        };

        await vm.CollectDataAsync(surat, ModeSimpan.Draft);

        Assert.Equal(7, surat.Ntcr!.ID_CalonIstri);
        Assert.Equal("Lampiran lama", surat.Ntcr.LampiranTambahan);
        Assert.Equal("Temuan lama", surat.Ntcr.KeteranganTemuan);
    }

    [Fact]
    public void Perubahan_jenis_blanko_memberi_tahu_perubahan_label_identitas()
    {
        using var sandbox = new Sandbox();
        using var unitOfWork = new UnitOfWorkPalsu();
        var vm = new NtcrInputViewModel(
            NullLogger<NtcrInputViewModel>.Instance,
            sandbox.Config,
            unitOfWork,
            new PesanPalsu())
        {
            NamaJenis = SuratConstants.NTCR_N1
        };
        var berubah = new List<string?>();
        vm.PropertyChanged += (_, e) => berubah.Add(e.PropertyName);

        vm.NamaJenis = SuratConstants.NTCR_N8;

        Assert.Contains(nameof(vm.LabelNikIstri), berubah);
        Assert.Contains(nameof(vm.LabelAgamaIstri), berubah);
        Assert.Contains(nameof(vm.LabelPekerjaanIstri), berubah);
    }

    [Fact]
    public void Ringkasan_paket_mengalokasikan_nomor_berurutan_per_awalan_bersama()
    {
        var urutanTerakhir = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        const string format = "474.3/{0:D3}/Ds/{2:yyyy}";
        const string kandidat = "474.3/001/Ds/2026";

        var n1 = NtcrPaketViewModel.NomorRingkasan(
            format, kandidat, "N1T", "2026", shared: true, urutanTerakhir);
        var n2 = NtcrPaketViewModel.NomorRingkasan(
            format, kandidat, "N2T", "2026", shared: true, urutanTerakhir);
        var n3 = NtcrPaketViewModel.NomorRingkasan(
            format, kandidat, "N3T", "2026", shared: true, urutanTerakhir);

        Assert.Equal(new[]
        {
            "474.3/001/Ds/2026",
            "474.3/002/Ds/2026",
            "474.3/003/Ds/2026"
        }, new[] { n1, n2, n3 });
    }

    [Fact]
    public void Ringkasan_paket_memisahkan_awalan_dan_tidak_mengubah_deret_sendiri()
    {
        var urutanTerakhir = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        const string kandidat = "474.3/001/Ds/2026";

        var n1 = NtcrPaketViewModel.NomorRingkasan(
            "474.3/{0:D3}/Ds/{2:yyyy}", kandidat, "N1T", "2026", shared: true, urutanTerakhir);
        var n8 = NtcrPaketViewModel.NomorRingkasan(
            "474.2/{0:D3}/Ds/{2:yyyy}", "474.2/001/Ds/2026", "N8T", "2026", shared: true, urutanTerakhir);
        var nomorSendiri = NtcrPaketViewModel.NomorRingkasan(
            "TMPL/{0:D3}/Ds/{2:yyyy}", "TMPL/001/Ds/2026", "TMPL", "2026", shared: false, urutanTerakhir);

        Assert.Equal("474.3/001/Ds/2026", n1);
        Assert.Equal("474.2/001/Ds/2026", n8);
        Assert.Equal("TMPL/001/Ds/2026", nomorSendiri);
    }

    private sealed class Sandbox : IDisposable
    {
        public Sandbox()
        {
            Folder = Path.Combine(Path.GetTempPath(), "sudes-menu-ntcr-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Folder);
            Config = new AppConfig(new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["AppConfig:databaseConnectionString"] = "Data Source=:memory:",
                    ["AppConfig:templateFolder"] = Path.Combine(Folder, "Templates"),
                    ["AppConfig:tempPdfFolder"] = Path.Combine(Folder, "TempPDF"),
                    ["AppConfig:pdfOutputPath"] = Path.Combine(Folder, "Output"),
                    ["AppConfig:fontFolder"] = Path.Combine(Folder, "Fonts"),
                    ["AppConfig:logoPath"] = Path.Combine(Folder, "logo.png"),
                    ["AppConfig:updateCheckUrl"] = ""
                }).Build());
        }

        public string Folder { get; }
        public AppConfig Config { get; }

        public void Dispose()
        {
            try { Directory.Delete(Folder, recursive: true); }
            catch (IOException)
            {
                // Folder sementara mungkin masih dikunci oleh proses Windows setelah uji selesai.
            }
            catch (UnauthorizedAccessException)
            {
                // Folder sementara hanya data uji; kegagalan pembersihan tidak mengubah data aplikasi.
            }
        }
    }

    private sealed class UnitOfWorkPalsu : IUnitOfWork
    {
        public IDesaRepository DesaRepository => throw new NotSupportedException();
        public IWargaRepository WargaRepository => throw new NotSupportedException();
        public ISuratRepository SuratRepository => throw new NotSupportedException();
        public IJenisSuratRepository JenisSuratRepository => throw new NotSupportedException();
        public IIzinOrtuRepository IzinOrtuRepository => throw new NotSupportedException();
        public Task BeginTransactionAsync() => throw new NotSupportedException();
        public Task CommitTransactionAsync() => throw new NotSupportedException();
        public Task RollbackTransactionAsync() => throw new NotSupportedException();
        public Task<T> ExecuteInTransactionAsync<T>(Func<Task<T>> operation) => throw new NotSupportedException();
        public Task ExecuteInTransactionAsync(Func<Task> operation) => throw new NotSupportedException();
        public System.Data.IDbTransaction? CurrentTransaction => null;
        public SqliteConnection Connection { get; } = new("Data Source=:memory:");
        public bool HasActiveTransaction => false;
        public void Dispose() => Connection.Dispose();
    }

    private sealed class PesanPalsu : IMessageService
    {
        public Task ShowMessageAsync(string message, string title, AppMessageButton buttons, AppMessageIcon icon) => Task.CompletedTask;
        public Task ShowErrorAsync(string message) => Task.CompletedTask;
        public Task ShowWarningAsync(string message) => Task.CompletedTask;
        public Task ShowInfoAsync(string message) => Task.CompletedTask;
        public Task<bool> ShowConfirmationAsync(string title, string message) => Task.FromResult(false);
    }
}
