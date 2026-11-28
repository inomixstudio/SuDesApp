using System.Data;
using System.Reflection;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using SuDesApp.Configuration;
using SuDesApp.Data.Models;
using SuDesApp.Data.Repositories;
using SuDesApp.Services;
using Xunit;

namespace SuDesApp.Tests.Surat;

/// <summary>
/// Kontrak simpan surat yang pernah rusak diam-diam: pilihan "simpan sebagai
/// DRAFT" dari dialog Batal justru menerbitkan surat berstatus Active. Uji ini
/// mengunci mode sebagai permintaan pengguna, bukan tebakan kelengkapan.
/// </summary>
public sealed class AlurSimpanSuratTests
{
    [Fact]
    public async Task SimpanBaru_mode_draft_tetap_draft_walau_isian_lengkap()
    {
        var repo = RepoSuratPalsu.Buat(out var state);
        var layanan = Layanan(repo);
        var surat = SuratLengkap();

        var hasil = await layanan.SimpanBaruAsync(surat, ModeSimpan.Draft, _ => Task.CompletedTask);

        Assert.Equal("Draft", hasil.Status);
        Assert.Equal("Draft", surat.Status);
        Assert.Single(state.Tersimpan);
        Assert.Equal("Draft", state.Tersimpan[0].Status);
        Assert.True(hasil.Lengkap);
    }

    [Fact]
    public async Task SimpanBaru_mode_aktif_tetap_aktif_saat_isian_lengkap()
    {
        var repo = RepoSuratPalsu.Buat(out var state);
        var layanan = Layanan(repo);
        var surat = SuratLengkap();

        var hasil = await layanan.SimpanBaruAsync(surat, ModeSimpan.Aktif, _ => Task.CompletedTask);

        Assert.Equal("Active", hasil.Status);
        Assert.Equal("Active", state.Tersimpan[0].Status);
    }

    [Fact]
    public async Task SimpanBaru_mode_aktif_menolak_isian_yang_belum_lengkap()
    {
        var repo = RepoSuratPalsu.Buat(out var state);
        var layanan = Layanan(repo);
        var surat = new SuratData { Status = "Draft", NamaJenis = SuratConstants.SKTM };

        await Assert.ThrowsAsync<System.ComponentModel.DataAnnotations.ValidationException>(
            () => layanan.SimpanBaruAsync(surat, ModeSimpan.Aktif, _ => Task.CompletedTask));

        Assert.Empty(state.Tersimpan);
    }

    [Fact]
    public async Task Perbarui_draft_lengkap_tetap_draft()
    {
        var repo = RepoSuratPalsu.Buat(out _);
        var layanan = Layanan(repo);
        var surat = SuratLengkap();
        surat.ID_Surat = 7;
        surat.Status = "Draft";

        var hasil = await layanan.PerbaruiAsync(surat, _ => Task.CompletedTask);

        Assert.Equal("Draft", hasil.Status);
        Assert.Equal("Draft", surat.Status);
    }

    [Fact]
    public async Task UkurKekurangan_tidak_mengubah_status_surat()
    {
        var surat = new SuratData { Status = "Draft", TanggalSurat = System.DateTime.Today };

        var kekurangan = await surat.UkurKekuranganAsync();

        Assert.Contains("Nomor surat wajib diisi.", kekurangan);
        Assert.Equal("Draft", surat.Status);
    }

    [Fact]
    public async Task UkurKekurangan_melaporkan_alamat_warga_yang_kosong()
    {
        var surat = new SuratData
        {
            NomorSurat = "465/001/Ds/2026",
            TanggalSurat = System.DateTime.Today,
            NamaJenis = SuratConstants.SKTM,
            Status = "Draft",
            Warga = new WargaData { Nama = "Budi", Dusun = string.Empty }
        };

        var kekurangan = await surat.UkurKekuranganAsync();

        Assert.Contains("Dusun/Jalan tidak boleh kosong.", kekurangan);
    }

    [Fact]
    public void Warga_tanpa_nik_hanya_melaporkan_nik_sekali()
    {
        var warga = new WargaData { Nama = "Budi" };

        Assert.False(warga.IsValid(out var errors));
        Assert.Single(errors, e => e == "NIK tidak boleh kosong");
    }

    private static SuratSaveService Layanan(ISuratRepository repo) =>
        new(new UnitOfWorkPalsu(repo), NullLogger<SuratSaveService>.Instance);

    private static SuratData SuratLengkap() => new()
    {
        NomorSurat = "465/001/Ds/2026",
        TanggalSurat = System.DateTime.Today,
        NamaJenis = SuratConstants.SKTM,
        Status = "Draft",
        Warga = new WargaData { Nama = "Budi", Dusun = "Jalan Uji" }
    };

    /// <summary>Repository hanya untuk dua operasi yang dipakai layanan simpan.</summary>
    public class RepoSuratPalsu : DispatchProxy
    {
        public System.Collections.Generic.List<SuratData> Tersimpan { get; } = new();

        public static ISuratRepository Buat(out RepoSuratPalsu state)
        {
            var repo = DispatchProxy.Create<ISuratRepository, RepoSuratPalsu>();
            state = (RepoSuratPalsu)(object)repo;
            return repo;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            switch (targetMethod?.Name)
            {
                case nameof(ISuratRepository.AddSuratAsync):
                    Tersimpan.Add((SuratData)args![0]!);
                    return Task.FromResult(1);
                case nameof(ISuratRepository.UpdateAsync):
                    return Task.FromResult(true);
                default:
                    throw new System.NotSupportedException(
                        "Repo palsu belum menangani " + targetMethod?.Name);
            }
        }
    }

    private sealed class UnitOfWorkPalsu : IUnitOfWork
    {
        public UnitOfWorkPalsu(ISuratRepository surat) => SuratRepository = surat;

        public IDesaRepository DesaRepository => throw new System.NotSupportedException();
        public IWargaRepository WargaRepository => throw new System.NotSupportedException();
        public ISuratRepository SuratRepository { get; }
        public IJenisSuratRepository JenisSuratRepository => throw new System.NotSupportedException();
        public IIzinOrtuRepository IzinOrtuRepository => throw new System.NotSupportedException();
        public Task BeginTransactionAsync() => Task.CompletedTask;
        public Task CommitTransactionAsync() => Task.CompletedTask;
        public Task RollbackTransactionAsync() => Task.CompletedTask;
        public Task<T> ExecuteInTransactionAsync<T>(System.Func<Task<T>> operation) => operation();
        public Task ExecuteInTransactionAsync(System.Func<Task> operation) => operation();
        public IDbTransaction? CurrentTransaction => null;
        public SqliteConnection Connection => throw new System.NotSupportedException();
        public bool HasActiveTransaction => false;
        public void Dispose() { }
    }
}