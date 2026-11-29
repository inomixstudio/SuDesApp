using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SuDesApp.Configuration;
using SuDesApp.ControlSurat;
using SuDesApp.Data.Models;
using SuDesApp.Data.Repositories;
using SuDesApp.Utilities;
using SuDesApp.Wpf.Services;

namespace SuDesApp.Wpf.ViewModels
{
    /// <summary>
    /// Baris Register NTCR: kolom surat umum ditambah data pasangan calon
    /// pengantin yang hanya relevan untuk blanko NTCR (N1–N8).
    /// </summary>
    public class NtcrDisplayModel : SuratDisplayModel
    {
        /// <summary>Nama calon istri (pihak kedua) atau "-".</summary>
        public string CalonIstriDisplay { get; set; } = "-";

        /// <summary>Alamat/asal calon istri atau "-".</summary>
        public string AlamatIstriDisplay { get; set; } = "-";

        /// <summary>
        /// Tujuan surat: KUA/PPN tujuan (N2/N3), Pengadilan Agama (isbat), atau
        /// desa/kecamatan numpang nikah (N8). "-" bila blanko tidak bertujuan.
        /// </summary>
        public string TujuanDisplay { get; set; } = "-";
    }

    /// <summary>
    /// Register NTCR: buku register khusus blanko persyaratan pernikahan desa
    /// (N1–N8). Terpisah dari <see cref="RegisterSuratViewModel"/> — punya judul,
    /// daftar filter, kolom, dan nama berkas sendiri, sehingga register surat
    /// desa umum tidak perlu lagi memuat kolom calon mempelai.
    ///
    /// Logika bersama (pencarian, filter, paging, statistik, aksi surat) tetap
    /// dipakai lewat kelas dasar; yang berbeda cukup di-override di sini.
    /// </summary>
    public class RegisterNtcrViewModel : RegisterSuratViewModel
    {
        private const string GroupNtcrFilterValue = "GROUP_NTCR";
        private const string DisplayNameSemuaNtcr = "Semua Blanko NTCR";

        public RegisterNtcrViewModel(
            IUnitOfWork unitOfWork,
            ILoggerFactory loggerFactory,
            SettingsManager settingsManager,
            AppConfig appConfig,
            FileService fileService,
            IMessageService messageService,
            IServiceProvider serviceProvider,
            NavigationService navigation,
            Func<string, string, int?, PdfPreviewViewModel> previewFactory,
            PdfPrintService pdfPrintService,
            IPeringatanDataDesaContoh? peringatan = null,
            SuDesApp.Services.PenjagaLisensi? penjaga = null)
            : base(
                unitOfWork,
                loggerFactory,
                settingsManager,
                appConfig,
                fileService,
                messageService,
                serviceProvider,
                navigation,
                previewFactory,
                pdfPrintService,
                peringatan,
                penjaga)
        {
        }

        public override string PageTitle => "Register NTCR";

        protected override string RegisterFileBaseName => "RegisterNtcr";

        /// <summary>Register ini memang berisi NTCR, jadi tidak ada jenis yang disembunyikan.</summary>
        protected override IReadOnlyList<string>? ExcludedJenisNames => null;

        protected override SuratDisplayModel NewDisplayModel() => new NtcrDisplayModel();

        /// <summary>
        /// Pilihan jenis surat: satu grup "Semua Blanko NTCR" (menampilkan N1–N8
        /// sekaligus) atau satu blanko tertentu. Label blanko diambil dari
        /// <see cref="NtcrKatalog"/> supaya sama dengan menu dan hasil cetak.
        /// </summary>
        protected override async Task<List<FilterItem>> BuildJenisFilterItemsAsync()
        {
            var items = new List<FilterItem>
            {
                new FilterItem { DisplayName = DisplayNameSemuaNtcr, FilterValue = GroupNtcrFilterValue }
            };

            Dictionary<string, string> displayNames;
            try
            {
                displayNames = await _unitOfWork.JenisSuratRepository.GetJenisSuratDisplayNamesAsync();
            }
            catch (Exception ex)
            {
                // Gagal membaca label tidak boleh membuat filter jatuh ke "semua
                // jenis surat" — register ini tetap harus hanya menampilkan NTCR.
                _logger.LogWarning(ex, "Gagal memuat label blanko NTCR; memakai grup semua blanko");
                return items;
            }

            foreach (var blanko in NtcrKatalog.Semua)
            {
                // Hanya blanko yang benar-benar terdaftar di database yang ditawarkan.
                if (!displayNames.Keys.Any(k => string.Equals(k, blanko.NamaJenis, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                items.Add(new FilterItem
                {
                    DisplayName = blanko.Judul,
                    FilterValue = blanko.NamaJenis.ToUpperInvariant()
                });
            }

            return items;
        }

        protected override void FillDisplayModelExtras(SuratDisplayModel model, SuratData surat)
        {
            if (model is not NtcrDisplayModel row)
            {
                return;
            }

            var ntcr = surat.Ntcr;
            row.CalonIstriDisplay = NtcrDisplayFormatter.CalonIstri(ntcr);
            row.AlamatIstriDisplay = NtcrDisplayFormatter.AlamatIstri(ntcr);
            row.TujuanDisplay = NtcrDisplayFormatter.Tujuan(ntcr);
        }

        private static readonly string[] HeaderEksporNtcr = { "Calon Istri", "Alamat Calon Istri", "Tujuan" };

        protected override IReadOnlyList<string> ExportExtraHeaders => HeaderEksporNtcr;

        protected override IReadOnlyList<string> ExportExtraValues(SuratData surat)
        {
            var ntcr = surat.Ntcr;
            return new[]
            {
                NtcrDisplayFormatter.CalonIstri(ntcr),
                NtcrDisplayFormatter.AlamatIstri(ntcr),
                NtcrDisplayFormatter.Tujuan(ntcr)
            };
        }

        protected override object CreateRegisterForReturn() =>
            _navigation.BukaHalaman().GetRequiredService<RegisterNtcrViewModel>();
    }
}
