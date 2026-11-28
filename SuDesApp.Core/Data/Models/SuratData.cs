using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SuDesApp.Data.Repositories;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SuDesApp.Data.Models
{
    public class SuratData
    {
        private readonly ILogger<SuratData> _logger;
        private ISuratRepository _suratRepository;
        private IWargaRepository _wargaRepository;
        private IDesaRepository _desaRepository;
        private IJenisSuratRepository _jenisSuratRepository;

        public int ID_Surat { get; set; }

        // Diberi nilai bawaan agar tidak pernah null — diisi ulang lewat konstruktor/InitializeSubmodels.
        private string _namaJenis = string.Empty;
        [Required]
        public string NamaJenis
        {
            get => _namaJenis;
            set
            {
                _namaJenis = value;
                // Sinkronkan enum Jenis otomatis agar objek hasil pemetaan Dapper /
                // object initializer (yang tidak memanggil SetJenisFromNamaJenis)
                // tidak diam-diam memiliki Jenis default (Kematian).
                if (!string.IsNullOrWhiteSpace(value) && TryMapNamaJenisToEnum(value, out var jenis))
                {
                    Jenis = jenis;
                }
            }
        }
        [Required] public int ID_Jenis { get; set; }
        [Required] public string? NomorSurat { get; set; }
        [Required] public DateTime TanggalSurat { get; set; }
        public string? Keterangan { get; set; }
        public string? Keperluan { get; set; }
        public string? KodeJenis { get; set; }
        public string? AdditionalData { get; set; }

        /// <summary>
        /// Kunci idempotensi impor antrean (§ sinkron Android): `client_uuid`
        /// yang dikirim Android sekali per surat (null untuk surat buatan desktop).
        /// Ditulis ke kolom IdAntreanSinkron supaya impor ulang tidak dobel.
        /// </summary>
        public string? IdAntreanSinkron { get; set; }

        // KOLOM STATUS BARU
        public string? Status { get; set; } = "Draft"; // Draft, Active, Cancelled

        // =====================================================================
        // Alur persetujuan & keaslian surat (opsional per surat — lihat
        // StatusPersetujuanSurat). Kolom tersimpan di tabel Surat; surat yang
        // tidak memakai alur membiarkan nilainya null sehingga perilaku lama
        // (cetak langsung tanpa alur) tidak berubah sama sekali.
        // =====================================================================

        /// <summary>Status alur: DIAJUKAN/DIVERIFIKASI/TERBIT/DITOLAK, atau null = tanpa alur.</summary>
        public string? StatusPersetujuan { get; set; }

        /// <summary>Siapa yang memverifikasi (Sekdes/pejabat).</summary>
        public string? VerifikasiOleh { get; set; }

        /// <summary>Kapan diverifikasi.</summary>
        public DateTime? VerifikasiPada { get; set; }

        /// <summary>Siapa yang menandatangani (Kades).</summary>
        public string? DitandatanganiOleh { get; set; }

        /// <summary>Kapan ditandatangani.</summary>
        public DateTime? DitandatanganiPada { get; set; }

        /// <summary>Catatan alur (alasan penolakan, dsb.).</summary>
        public string? CatatanPersetujuan { get; set; }

        /// <summary>Nama berkas scan surat bertanda tangan (di folder SuratScan).</summary>
        public string? FileScanSurat { get; set; }

        /// <summary>Jumlah cetakan yang tercatat (label SALINAN pada cetakan kedua dst.).</summary>
        public int JumlahCetak { get; set; }

        /// <summary>Kode verifikasi keaslian ("SD-XXXX-XXXX"); dibuat saat surat terbit.</summary>
        public string? KodeVerifikasi { get; set; }

        /// <summary>Cap dokumen (SHA-256 data inti) untuk deteksi perubahan setelah terbit.</summary>
        public string? HashVerifikasi { get; set; }

        // =====================================================================
        // Properti turunan (tidak tersimpan di database) untuk tampilan dan
        // penjagaan alur di lapisan layanan/antarmuka.
        // =====================================================================

        /// <summary>True bila surat pernah/sedang melewati alur persetujuan (status alur terisi).</summary>
        public bool LewatPersetujuan => !string.IsNullOrWhiteSpace(StatusPersetujuan);

        /// <summary>True bila berkas scan surat bertanda tangan sudah dilampirkan.</summary>
        public bool PunyaScanSurat => !string.IsNullOrWhiteSpace(FileScanSurat);

        /// <summary>Kalimat status persetujuan siap tampil (bentuk panjang, untuk register/detail).</summary>
        public string StatusPersetujuanTampil => StatusPersetujuanSurat.Tampilan(StatusPersetujuan);

        // TIMESTAMP KOLOM BARU
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime UpdatedAt { get; set; } = DateTime.Now;

        // Ijin Tinggal Sementara
        public string? DusunTujuan { get; set; }
        public string? DesaTujuan { get; set; }
        public string? KecTujuan { get; set; }
        public string? KabTujuan { get; set; }

        // Ijin Tinggal Sementara — Penanggung Jawab di alamat tujuan
        public string? NikPenanggungJawab { get; set; }
        public string? NamaPenanggungJawab { get; set; }
        public string? TglLahirPenanggungJawab { get; set; }
        public string? PekerjaanPenanggungJawab { get; set; }


        // MODEL PROPERTIES YANG DIUPDATE
        public WargaData? Warga { get; set; }
        public KematianData? Kematian { get; set; }
        public SKUData? SKU { get; set; }
        public SKTMData? SKTM { get; set; } // BARU: Model SKTM terpisah
        public PenghasilanData? Penghasilan { get; set; } // Terisi dari AdditionalData oleh formulir/penyimpan
        public IzinOrtuData? IzinOrtu { get; set; }
        public IjinTinggalData? IjinTinggal { get; set; } // BARU: Model IjinTinggal

        /// <summary>Surat Keterangan Pindah: alamat tujuan pindah (opsional per jenis surat).</summary>
        public string? AlamatTujuanPindah { get; set; }

        /// <summary>Surat Keterangan Pindah: alasan pindah.</summary>
        public string? AlasanPindah { get; set; }

        /// <summary>Izin Keramaian: jenis kegiatan yang diajukan.</summary>
        public string? JenisKegiatan { get; set; }

        /// <summary>Izin Keramaian: tanggal pelaksanaan (format UI dd-MM-yyyy).</summary>
        public string? TanggalKegiatan { get; set; }

        /// <summary>Izin Keramaian: lokasi/tempat pelaksanaan kegiatan.</summary>
        public string? LokasiKegiatan { get; set; }
        public NtcrData? Ntcr { get; set; } // BARU: Model NTCR (persyaratan pernikahan N1-N4)
        public GarapanData? Garapan { get; set; }
        public Instansi? Instansi { get; set; }
        public DesaData? Desa { get; set; }
        public KenalLahirData? KenalLahir { get; set; }
        public BedaNamaData? BedaNama { get; set; }
        public AhliWaris? AhliWaris { get; set; }
        public AhliWarisData? AhliWarisData { get; set; }
        public JenisSuratEnum Jenis { get; set; }
        public JenisSuratKelas? JenisSurat { get; set; }

        // Diberi nilai bawaan agar tidak pernah null; diisi ulang lewat InitializeSubmodels.
        public List<GarapanData> RincianGarapans { get; set; } = new();
        public string? PejabatPenandatangan { get; set; }
        public string? NamaPejabatPenandatangan { get; set; }
        public WargaData? WargaKK { get; set; }
        public string? DataSource1 { get; set; }
        public string? DataSource2 { get; set; }

        public enum JenisSuratEnum
        {
            Kematian,
            SKU,
            IzinOrtu,
            Garapan,
            SKTM,
            SuratWarga,
            Instansi,
            BedaNama,
            KenalLahir,
            AhliWaris,
            IjinTinggal, // BARU
            RekeningKoran, // surat keluar desa ke bank (bukan surat warga)
            TemplateSurat, // surat dari Template Surat buatan pengguna sendiri
            Ntcr // BARU: NTCR (persyaratan pernikahan N1-N4)
        }

        public SuratData() : this(null, null, null, null) { }

        /// <summary>
        /// Repository tidak ikut dipetakan Dapper. Tanpa ini, surat yang dibaca
        /// ulang dari database hanya bisa divalidasi dasar (nomor/tanggal),
        /// sehingga edit dan penerbitan draft lolos dari pemeriksaan warga.
        /// </summary>
        internal void LampirkanRepositori(
            ISuratRepository suratRepository,
            IWargaRepository wargaRepository,
            IDesaRepository desaRepository,
            IJenisSuratRepository jenisSuratRepository)
        {
            _suratRepository ??= suratRepository;
            _wargaRepository ??= wargaRepository;
            _desaRepository ??= desaRepository;
            _jenisSuratRepository ??= jenisSuratRepository;
        }

        public SuratData(
            ISuratRepository? suratRepository = null,
            IWargaRepository? wargaRepository = null,
            IDesaRepository? desaRepository = null,
            IJenisSuratRepository? jenisSuratRepository = null,
            ILogger<SuratData>? logger = null)
        {
            _logger = logger ?? NullLogger<SuratData>.Instance;
            _suratRepository = suratRepository!;
            _wargaRepository = wargaRepository!;
            _desaRepository = desaRepository!;
            _jenisSuratRepository = jenisSuratRepository!;

            InitializeSubmodels();
        }

        public SuratData(
            int idSurat, int idJenis, string namaJenis, string nomorSurat, DateTime tanggalSurat,
            string keterangan, int idWarga, string? kodeJenis = null,
            ISuratRepository? suratRepository = null, IWargaRepository? wargaRepository = null,
            IDesaRepository? desaRepository = null, IJenisSuratRepository? jenisSuratRepository = null,
            ILogger<SuratData>? logger = null)
            : this(suratRepository, wargaRepository, desaRepository, jenisSuratRepository, logger)
        {
            ID_Surat = idSurat;
            ID_Jenis = idJenis;
            NamaJenis = namaJenis;
            NomorSurat = nomorSurat;
            TanggalSurat = tanggalSurat;
            Keterangan = keterangan ?? string.Empty;
            KodeJenis = kodeJenis;
            Warga = new WargaData { ID_Warga = idWarga };
            SetJenisFromNamaJenis(namaJenis);
        }

        public SuratData(
            string namaJenis, string nomorSurat, string tanggalSurat, string keterangan, int idWarga,
            string? kodeJenis = null, ISuratRepository? suratRepository = null, IWargaRepository? wargaRepository = null,
            IDesaRepository? desaRepository = null, IJenisSuratRepository? jenisSuratRepository = null,
            ILogger<SuratData>? logger = null)
            : this(suratRepository, wargaRepository, desaRepository, jenisSuratRepository, logger)
        {
            NamaJenis = namaJenis;
            NomorSurat = nomorSurat;
            Keterangan = keterangan ?? string.Empty;
            KodeJenis = kodeJenis;
            Warga = new WargaData { ID_Warga = idWarga };
            SetJenisFromNamaJenis(namaJenis);

            if (!DateTime.TryParse(tanggalSurat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
            {
                _logger.LogWarning("Format tanggal surat tidak valid: {TanggalSurat}", tanggalSurat);
                throw new ArgumentException("Format tanggal surat tidak valid.");
            }
            TanggalSurat = parsedDate;
        }

        private void InitializeSubmodels()
        {
            Warga = new WargaData();
            Kematian = new KematianData
            {
                WargaMeninggal = new WargaData(),
                WargaPelapor = new WargaData()
            };
            SKU = new SKUData();
            SKTM = new SKTMData(); // BARU
            IzinOrtu = new IzinOrtuData();
            IjinTinggal = new IjinTinggalData(); // BARU
            Ntcr = new NtcrData(); // BARU
            Garapan = new GarapanData();
            RincianGarapans = new List<GarapanData>();
            Instansi = new Instansi();
            KenalLahir = new KenalLahirData();
            AhliWarisData = new AhliWarisData();
            BedaNama = new BedaNamaData();
            Desa = new DesaData();
            JenisSurat = new JenisSuratKelas();
        }

        public void SetJenisFromNamaJenis(string namaJenis)
        {
            if (string.IsNullOrWhiteSpace(namaJenis))
            {
                _logger.LogWarning("NamaJenis kosong di SetJenisFromNamaJenis");
                throw new ArgumentException("Nama jenis surat tidak boleh kosong.", nameof(namaJenis));
            }

            if (!TryMapNamaJenisToEnum(namaJenis, out var jenis))
            {
                throw new ArgumentException($"Nama jenis surat '{namaJenis}' tidak valid.");
            }

            Jenis = jenis;
            _logger.LogDebug("Jenis set: {Jenis} untuk NamaJenis: {NamaJenis}", Jenis, namaJenis);
        }

        private static bool TryMapNamaJenisToEnum(string namaJenis, out JenisSuratEnum jenis)
        {
            switch (namaJenis.ToUpperInvariant())
            {
                case SuratConstants.KEMATIAN: jenis = JenisSuratEnum.Kematian; return true;
                case SuratConstants.SKU: jenis = JenisSuratEnum.SKU; return true;
                case SuratConstants.IZIN_ORTU: jenis = JenisSuratEnum.IzinOrtu; return true;
                case SuratConstants.GARAPAN_SAWAH: jenis = JenisSuratEnum.Garapan; return true;
                case SuratConstants.SKTM: jenis = JenisSuratEnum.SKTM; return true;
                case SuratConstants.INSTANSI: jenis = JenisSuratEnum.Instansi; return true;
                case SuratConstants.DOMISILI_WARGA: jenis = JenisSuratEnum.SuratWarga; return true;
                case SuratConstants.SKD_UMUM: jenis = JenisSuratEnum.SuratWarga; return true;
                case SuratConstants.PENGANTAR_SKCK: jenis = JenisSuratEnum.SuratWarga; return true;
                case SuratConstants.PENGANTAR_ADMINDUK: jenis = JenisSuratEnum.SuratWarga; return true;
                case SuratConstants.SK_PINDAH: jenis = JenisSuratEnum.SuratWarga; return true;
                case SuratConstants.SK_TIDAK_PUNYA_RUMAH: jenis = JenisSuratEnum.SuratWarga; return true;
                case SuratConstants.IZIN_KERAMAIAN: jenis = JenisSuratEnum.SuratWarga; return true;
                case SuratConstants.BEDANAMA: jenis = JenisSuratEnum.BedaNama; return true;
                case SuratConstants.KENAL_LAHIR: jenis = JenisSuratEnum.KenalLahir; return true;
                case SuratConstants.AHLI_WARIS: jenis = JenisSuratEnum.AhliWaris; return true;
                case SuratConstants.IJIN_TINGGAL: jenis = JenisSuratEnum.IjinTinggal; return true; // BARU
                case SuratConstants.REKENING_KORAN: jenis = JenisSuratEnum.RekeningKoran; return true;
                case SuratConstants.TEMPLATE_SURAT: jenis = JenisSuratEnum.TemplateSurat; return true;
                case SuratConstants.NTCR_N1: jenis = JenisSuratEnum.Ntcr; return true; // BARU
                case SuratConstants.NTCR_N2: jenis = JenisSuratEnum.Ntcr; return true; // BARU
                case SuratConstants.NTCR_N3: jenis = JenisSuratEnum.Ntcr; return true; // BARU
                case SuratConstants.NTCR_N4: jenis = JenisSuratEnum.Ntcr; return true; // BARU
                case SuratConstants.NTCR_N5: jenis = JenisSuratEnum.Ntcr; return true; // BARU
                case SuratConstants.NTCR_N6: jenis = JenisSuratEnum.Ntcr; return true; // BARU
                case SuratConstants.NTCR_N8: jenis = JenisSuratEnum.Ntcr; return true; // BARU
                default: jenis = default; return false;
            }
        }

        public async Task<IEnumerable<string>> ValidateAsync()
        {
            try
            {
                return await ValidateCoreAsync();
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Error during validation, continuing with save operation");
                return new List<string>();
            }
        }

        /// <summary>
        /// Ukur kelengkapan surat seolah-olah akan diterbitkan — TANPA mengubah
        /// status objek. Satu-satunya cara mengukur: validator melewati
        /// pemeriksaan ketat untuk Draft, jadi pengukuran tidak boleh bergantung
        /// pada status yang kebetulan sedang dipakai.
        ///
        /// Kegagalan pengukuran sengaja dibiarkan naik ke pemanggil: gerbang
        /// penerbitan tidak boleh menganggap surat "lengkap" hanya karena
        /// validasi gagal dijalankan.
        ///
        /// Dipakai <c>SuratSaveService</c> dan Register Surat — jangan menyalin
        /// trik "set Active lalu kembalikan" di pemanggil baru.
        /// </summary>
        public async Task<List<string>> UkurKekuranganAsync()
        {
            var kekurangan = (await ValidateCoreAsync(paksaLengkap: true)).ToList();

            // Alamat warga diperiksa form saat menyimpan aktif, tetapi validator
            // inti tidak mewajibkan Dusun. Tanpa baris ini draft yang alamatnya
            // kosong bisa diterbitkan lewat menu status, melewati aturan form.
            // Surat instansi/kematian memakai warga dummy, dan template/rekening
            // tidak memakai alamat warga, jadi ketiganya dikecualikan.
            if (Warga != null &&
                string.IsNullOrWhiteSpace(Warga.Dusun) &&
                NamaJenis is not (SuratConstants.INSTANSI
                    or SuratConstants.KEMATIAN
                    or SuratConstants.TEMPLATE_SURAT
                    or SuratConstants.REKENING_KORAN))
            {
                kekurangan.Add("Dusun/Jalan tidak boleh kosong.");
            }

            return kekurangan;
        }

        private async Task<IEnumerable<string>> ValidateCoreAsync(bool paksaLengkap = false)
        {
            if (_wargaRepository == null || _desaRepository == null)
            {
                _logger?.LogWarning("Repository dependencies are null. Skipping full validation.");
                var basicErrors = new List<string>();

                if (string.IsNullOrWhiteSpace(NomorSurat))
                    basicErrors.Add("Nomor surat wajib diisi.");

                if (TanggalSurat == default)
                    basicErrors.Add("Tanggal surat wajib diisi.");

                return basicErrors;
            }

            var validator = new SuratDataValidator(this, _logger, _wargaRepository, _desaRepository);
            return await validator.ValidateAsync(paksaLengkap);
        }

        public static bool IsValidNamaJenis(string namaJenis)
        {
            return !string.IsNullOrWhiteSpace(namaJenis) &&
                   SuratConstants.ValidJenisSurat.Contains(namaJenis, StringComparer.OrdinalIgnoreCase);
        }


        public async Task EnsureDesaDataLoadedAsync(IDesaRepository? desaRepository = null)
        {
            // Cek apakah data desa sudah valid
            var desa = Desa;
            if (IsDesaDataValid(desa!) && desa != null && !string.IsNullOrWhiteSpace(desa.Alamat))
            {
                _logger.LogDebug("Data desa sudah valid.");
                return;
            }

            if (desaRepository == null)
            {
                _logger.LogError("IDesaRepository tidak tersedia");
                // Jangan throw exception, buat data default
                Desa = CreateDefaultDesaData();
                return;
            }

            try
            {
                var loadedDesa = await desaRepository.GetInfoDesaAsync();
                if (loadedDesa != null && IsDesaDataValid(loadedDesa))
                {
                    Desa = loadedDesa;
                    _logger.LogDebug("Data desa berhasil dimuat.");
                }
                else
                {
                    _logger.LogWarning("Data desa dari database tidak valid, menggunakan data default");
                    Desa = CreateDefaultDesaData();
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Gagal memuat data desa, menggunakan data default");
                Desa = CreateDefaultDesaData();
            }
        }

        // Method helper untuk membuat data desa default.
        // Pejabat Kecamatan dibiarkan kosong (boleh tidak diisi pengguna).
        private DesaData CreateDefaultDesaData()
        {
            return new DesaData
            {
                NamaDesa = DesaContoh.NamaDesa,
                Kecamatan = DesaContoh.Kecamatan,
                Kabupaten = DesaContoh.Kabupaten,
                Alamat = DesaContoh.Alamat,
                Kodepos = DesaContoh.Kodepos,
                KepalaDesa = DesaContoh.KepalaDesa,
                SekretarisDesa = DesaContoh.SekretarisDesa,
                NamaCamat = string.Empty,
                NipCamat = string.Empty,
                GolCamat = string.Empty
            };
        }

        // Perbaikan method IsDesaDataValid
        public bool IsDesaDataValid(DesaData desa)
        {
            if (desa == null)
            {
                _logger.LogWarning("DesaData null");
                return false;
            }

            var requiredFields = new Dictionary<string, string>
            {
                { nameof(desa.NamaDesa), desa.NamaDesa! },
                { nameof(desa.Kecamatan), desa.Kecamatan! },
                { nameof(desa.Kabupaten), desa.Kabupaten! },
                { nameof(desa.KepalaDesa), desa.KepalaDesa! }
            };

            var missingFields = requiredFields
                .Where(f => string.IsNullOrWhiteSpace(f.Value))
                .Select(f => f.Key)
                .ToList();

            if (missingFields.Any())
            {
                _logger.LogWarning("Data desa tidak lengkap: MissingFields={MissingFields}",
                    string.Join(", ", missingFields));
                return false;
            }

            return true;
        }
    }
    public class JenisSuratKelas
    {
        public int ID_Jenis { get; set; }
        public string? KodeJenis { get; set; }
        public string? NamaJenis { get; set; }
        public string? Deskripsi { get; set; } // KOLOM BARU
        public bool IsActive { get; set; } = true; // KOLOM BARU
    }

    /// <summary>
    /// Satu baris surat yang sudah terbit, cukup untuk memeriksa keutuhan
    /// penomoran (deret wajib mulai dari 001, tidak ada nomor ganda/hilang,
    /// tahun pada nomor harus sama dengan tahun tanggal terbit).
    /// </summary>
    public class BarisNomorTerbit
    {
        public int ID_Surat { get; set; }
        public string? NomorSurat { get; set; }
        public string? TanggalSurat { get; set; }
        public string? NamaJenis { get; set; }
    }

    /// <summary>
    /// Satu baris untuk arsip register tahunan: data surat ditambah nama/NIK
    /// warga tujuan, dipakai untuk mencetak register dan ekspor Excel.
    /// </summary>
    public class BarisRegisterSurat
    {
        public int ID_Surat { get; set; }
        public string? NomorSurat { get; set; }
        public string? TanggalSurat { get; set; }
        public string? Keperluan { get; set; }
        public string? Keterangan { get; set; }
        public string? NamaJenis { get; set; }
        public string? NamaWarga { get; set; }
        public string? NikWarga { get; set; }
    }

    // ==============================================
    // WARGA DATA (UPDATED)
    // ==============================================
    public class WargaData
    {
        // Properties yang sudah ada tetap sama...
        public bool IsForInstansi { get; set; } = false;
        public bool IsForKematian { get; set; } = false;

        [Required]
        public int ID_Warga { get; set; }

        [Required]
        [StringLength(16, MinimumLength = 16)]
        public string? NIK { get; set; }

        [Required]
        [StringLength(100)]
        public string? Nama { get; set; }

        [StringLength(100)]
        public string? TempatLahir { get; set; }
        public string? TanggalLahir { get; set; }
        public string? JenisKelamin { get; set; }
        public string? Agama { get; set; }
        public string? StatusPerkawinan { get; set; }

        /// <summary>
        /// Kedudukan dalam keluarga (mis. "Kepala Keluarga", "Istri", "Anak")
        /// sesuai kolom Kartu Keluarga; dipakai halaman Data Warga &amp; ekspor.
        /// </summary>
        [StringLength(30)]
        public string? StatusKeluarga { get; set; }

        [StringLength(100)]
        public string? Pekerjaan { get; set; }

        [StringLength(100)]
        public string? Dusun { get; set; }

        [StringLength(10)]
        public string? RT { get; set; }

        [StringLength(10)]
        public string? RW { get; set; }

        /// <summary>
        /// Status warga (lihat <see cref="StatusWargaTipe"/>), mis. "AKTIF",
        /// "BARU", "PINDAH", atau "MENINGGAL".
        /// </summary>
        [StringLength(20)]
        public string? StatusWarga { get; set; }

        [Required]
        [StringLength(100)]
        public string? Desa { get; set; }

        [Required]
        [StringLength(100)]
        public string? Kecamatan { get; set; }

        [Required]
        [StringLength(100)]
        public string? Kabupaten { get; set; }

        public string? AlamatLengkap { get; set; }

        // LEGACY COMPATIBILITY: Alamat property for legacy code
        public string Alamat 
        { 
            get => AlamatLengkap!; 
            set => AlamatLengkap = value; 
        }

        [StringLength(100)]
        public string? Pendidikan { get; set; }

        /// <summary>
        /// Golongan darah (A/B/AB/O). Dipakai lampiran SK perangkat desa yang
        /// meminta data pribadi warga, dan impor data warga.
        /// </summary>
        [StringLength(5)]
        public string? GolonganDarah { get; set; }

        /// <summary>
        /// Nomor telepon/HP. Dipakai lampiran SK perangkat desa dan impor warga.
        /// </summary>
        [StringLength(20)]
        public string? NomorHP { get; set; }

        /// <summary>Nama ayah warga (data orang tua untuk impor &amp; lampiran).</summary>
        [StringLength(100)]
        public string? NamaAyah { get; set; }

        /// <summary>Nama ibu warga (data orang tua untuk impor &amp; lampiran).</summary>
        [StringLength(100)]
        public string? NamaIbu { get; set; }

        /// <summary>
        /// Nomor Kartu Keluarga warga. Satu KK bisa menaungi beberapa baris warga,
        /// jadi nomornya tersimpan pada baris warga (lihat KartuKeluargaData).
        /// </summary>
        [StringLength(16)]
        public string? NoKK { get; set; }

        /// <summary>
        /// Detail alamat bebas (nama jalan dan sebagainya) di luar susunan
        /// dusun/desa/kecamatan/kabupaten; dipakai impor data warga.
        /// </summary>
        [StringLength(300)]
        public string? AlamatDetail { get; set; }

        /// <summary>Tanggal perubahan status terakhir (pindah/meninggal, ISO yyyy-MM-dd).</summary>
        [StringLength(10)]
        public string? TanggalStatus { get; set; }

        /// <summary>Keterangan bebas tentang warga (catatan operator/impor).</summary>
        public string? KeteranganWarga { get; set; }

        [StringLength(100)]
        public string? Kewarganegaraan { get; set; }
        public string? NamaJenis { get; set; }

        // TIMESTAMP KOLOM BARU
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime UpdatedAt { get; set; } = DateTime.Now;

        public bool IsWargaMeninggal { get; set; }
        public bool IsWargaPelapor { get; set; }

        // LEGACY COMPATIBILITY: lowercase property names
public bool isForInstansi
        {
            get => IsForInstansi;
            set => IsForInstansi = value;
        }
        public bool isForKematian
        {
            get => IsForKematian;
            set => IsForKematian = value;
        }

        // Constructors dan methods tetap sama...
        public WargaData() { }

        public WargaData(WargaData otherWarga)
        {
            if (otherWarga == null) return;
            ID_Warga = otherWarga.ID_Warga;
            NIK = otherWarga.NIK;
            Nama = otherWarga.Nama;
            TempatLahir = otherWarga.TempatLahir;
            TanggalLahir = otherWarga.TanggalLahir;
            JenisKelamin = otherWarga.JenisKelamin;
            Agama = otherWarga.Agama;
            StatusPerkawinan = otherWarga.StatusPerkawinan;
            Pekerjaan = otherWarga.Pekerjaan;
            Dusun = otherWarga.Dusun;
            Desa = otherWarga.Desa;
            Kecamatan = otherWarga.Kecamatan;
            Kabupaten = otherWarga.Kabupaten;
            Pendidikan = otherWarga.Pendidikan;
            Kewarganegaraan = otherWarga.Kewarganegaraan;
            NamaJenis = otherWarga.NamaJenis;
            IsForInstansi = otherWarga.IsForInstansi;
            IsForKematian = otherWarga.IsForKematian;
            CreatedAt = otherWarga.CreatedAt;
            UpdatedAt = otherWarga.UpdatedAt;
        }

        // Method IsValid tetap sama...
        public bool IsValid(out List<string> errors)
        {
            errors = new List<string>();

            // Validasi NIK - wajib dan harus 16 digit
            if (string.IsNullOrWhiteSpace(NIK))
            {
                errors.Add("NIK tidak boleh kosong");
            }
            else if (NIK.Length != 16 || !NIK.All(char.IsDigit))
            {
                errors.Add($"NIK harus 16 digit angka (saat ini: {NIK.Length} karakter)");
            }

            // Validasi nama - wajib dan minimal 2 karakter
            if (string.IsNullOrWhiteSpace(Nama))
            {
                errors.Add("Nama tidak boleh kosong");
            }
            else if (Nama.Trim().Length < 2)
            {
                errors.Add("Nama minimal 2 karakter");
            }

            // Validasi berbeda untuk warga meninggal vs pelapor
            if (IsWargaMeninggal)
            {
                if (string.IsNullOrWhiteSpace(Nama))
                    errors.Add("Nama warga meninggal wajib diisi");
            }
            else if (IsWargaPelapor)
            {
                if (string.IsNullOrWhiteSpace(NIK) || NIK.Length != 16)
                    errors.Add("NIK pelapor harus 16 digit");

                if (string.IsNullOrWhiteSpace(Nama))
                    errors.Add("Nama pelapor wajib diisi");
            }

            // Jika untuk kematian, hanya validasi dasar
            if (IsForKematian)
            {
                return errors.Count == 0;
            }

            // Jika untuk instansi, validasi khusus
            if (IsForInstansi)
            {
                if (string.IsNullOrWhiteSpace(NIK))
                {
                    errors.Add("NIK wajib diisi untuk surat instansi");
                }
                return errors.Count == 0;
            }

            // Validasi standar untuk warga biasa
            if (string.IsNullOrWhiteSpace(TempatLahir))
                errors.Add("Tempat lahir tidak boleh kosong");

            if (string.IsNullOrWhiteSpace(TanggalLahir))
                errors.Add("Tanggal lahir tidak boleh kosong");

            if (string.IsNullOrWhiteSpace(JenisKelamin))
                errors.Add("Jenis kelamin tidak boleh kosong");

            if (string.IsNullOrWhiteSpace(Desa))
                errors.Add("Desa tidak boleh kosong");

            if (string.IsNullOrWhiteSpace(Kecamatan))
                errors.Add("Kecamatan tidak boleh kosong");

            if (string.IsNullOrWhiteSpace(Kabupaten))
                errors.Add("Kabupaten tidak boleh kosong");

            // Validasi khusus berdasarkan jenis surat
            if (!string.IsNullOrWhiteSpace(NamaJenis))
            {
                switch (NamaJenis.ToUpperInvariant())
                {
                    case SuratConstants.BEDANAMA:
                        if (string.IsNullOrWhiteSpace(Agama))
                            errors.Add("Agama wajib diisi untuk surat Beda Nama");
                        if (string.IsNullOrWhiteSpace(StatusPerkawinan))
                            errors.Add("Status perkawinan wajib diisi untuk surat Beda Nama");
                        break;

                    case SuratConstants.GARAPAN_SAWAH:
                        if (string.IsNullOrWhiteSpace(Agama))
                            errors.Add("Agama wajib diisi");
                        break;

                    default:
                        if (string.IsNullOrWhiteSpace(Agama))
                            errors.Add("Agama tidak boleh kosong");
                        if (string.IsNullOrWhiteSpace(StatusPerkawinan))
                            errors.Add("Status perkawinan tidak boleh kosong");
                        break;
                }
            }
            else
            {
                if (string.IsNullOrWhiteSpace(Agama))
                    errors.Add("Agama tidak boleh kosong");
                if (string.IsNullOrWhiteSpace(StatusPerkawinan))
                    errors.Add("Status perkawinan tidak boleh kosong");
            }

            return errors.Count == 0;
        }

        public bool IsValid()
        {
            var errors = new List<string>();
            return IsValid(out errors);
        }
    }

    // ==============================================
    // KEMATIAN DATA (UPDATED)
    // ==============================================
    public class KematianData
    {
        public int ID_Surat { get; set; }

        [Required]
        public int ID_Warga_Meninggal { get; set; }

        [Required]
        public int ID_Warga_Pelapor { get; set; }

        public string? NIKPelapor { get; set; }
        public string? NamaPelapor { get; set; }
        public string? AgamaPelapor { get; set; }
        public string? UmurPelapor { get; set; }
        public string? PekerjaanPelapor { get; set; }
        public string? AlamatPelapor { get; set; }
        public string? TanggalKematian { get; set; }
        public string? HariKematian { get; set; }
        public string? PukulKematian { get; set; }

        [Required]
        public string? PenyebabKematian { get; set; }

        // KOLOM BARU
        public string? TempatKematian { get; set; }

        [Required]
        public string? HubunganPelapor { get; set; }

        // Data tambahan untuk tampilan (tidak disimpan di database)
        public WargaData? WargaMeninggal { get; set; }
        public WargaData? WargaPelapor { get; set; }

        public bool IsValid()
        {
            return !string.IsNullOrWhiteSpace(PenyebabKematian) &&
                   !string.IsNullOrWhiteSpace(HubunganPelapor) &&
                   !string.IsNullOrWhiteSpace(NamaPelapor);
        }
    }

    // ==============================================
    // SKU DATA (UPDATED)
    // ==============================================
    public class SKUData
    {
        [Required]
        [StringLength(100)]
        public string? BidangUsaha { get; set; }

        [Required]
        public int SejakTahun { get; set; }

        public string? LokasiUsaha { get; set; }

        public bool IsValid()
        {
            return !string.IsNullOrWhiteSpace(BidangUsaha) &&
                   SejakTahun > 1900 &&
                   SejakTahun <= DateTime.Now.Year;
        }
    }


    // ==============================================
    // SKTM DATA (BARU - TERPISAH)
    // ==============================================
    public class SKTMData
    {
        public string? KeteranganKemiskinan { get; set; }

        // KOLOM BARU
        public decimal? PenghasilanPerBulan { get; set; }

        // KOLOM BARU
        public int? JumlahTanggungan { get; set; }

        public bool IsValid()
        {
            return !string.IsNullOrWhiteSpace(KeteranganKemiskinan);
        }
    }

    // ==============================================
    // PENGHASILAN DATA — surat keterangan penghasilan.
    // Disimpan sebagai JSON pada kolom AdditionalData tabel Surat — kolom itu
    // sudah ditulis otomatis oleh insert/update SuratRepository, jadi tanpa
    // tabel dan handler baru.
    // ==============================================
    public class PenghasilanData
    {
        /// <summary>Pekerjaan atau usaha sumber penghasilan pemohon.</summary>
        public string? PekerjaanUsaha { get; set; }

        /// <summary>Perkiraan penghasilan per bulan (teks bebas, mis. "Rp1.500.000").</summary>
        public string? PenghasilanPerBulan { get; set; }

        /// <summary>Jumlah anggota keluarga yang ditanggung (teks bebas, mis. "3").</summary>
        public string? JumlahTanggungan { get; set; }

        public bool IsValid()
        {
            return !string.IsNullOrWhiteSpace(PekerjaanUsaha) &&
                   !string.IsNullOrWhiteSpace(PenghasilanPerBulan);
        }

        public static PenghasilanData? DariJson(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                return JsonSerializer.Deserialize<PenghasilanData>(json);
            }
            catch (JsonException)
            {
                // JSON rusak diperlakukan sebagai kosong, bukan galat keras —
                // surat tetap harus bisa dibuka dan diperbaiki.
                return null;
            }
        }

        public string KeJson() => JsonSerializer.Serialize(this,
            new JsonSerializerOptions { WriteIndented = false, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull });
    }

    // ==============================================
    // IJIN TINGGAL DATA (BARU)
    // ==============================================
    public class IjinTinggalData
    {
        public int ID_Penjamin { get; set; }

        public string? AlamatAsal { get; set; }

        public DateTime? TanggalMulai { get; set; }
        public DateTime? TanggalSelesai { get; set; }

        public string? TujuanTinggal { get; set; }

        public bool IsValid()
        {
            return !string.IsNullOrWhiteSpace(AlamatAsal) &&
                   !string.IsNullOrWhiteSpace(TujuanTinggal) &&
                   (TanggalSelesai == null || TanggalMulai == null || TanggalSelesai >= TanggalMulai);
        }
    }

    // ==============================================
    // NTCR DATA — Model N1..N6
    // Blanko persyaratan pendaftaran pernikahan sesuai
    // Keputusan Dirjen Bimas Islam No. 473 Tahun 2020:
    //   N1 Surat Pengantar Nikah      N2 Permohonan Kehendak Nikah
    //   N3 Permohonan Pencatatan Isbat N4 Persetujuan Calon Pengantin
    //   N5 Surat Izin Orang Tua        N6 Ket. Kematian Suami/Istri
    // Data calon suami (pemohon) ada di WargaData; calon istri, orang tua,
    // dan kolom khusus tiap blanko ada di sini.
    // ==============================================
    public class NtcrData
    {
        public int ID_CalonIstri { get; set; }

        // ===== Calon istri (pihak kedua) =====
        public string? NikIstri { get; set; }
        public string? NamaIstri { get; set; }
        public string? TempatLahirIstri { get; set; }
        public string? TanggalLahirIstri { get; set; }
        public string? AgamaIstri { get; set; }
        public string? PekerjaanIstri { get; set; }
        public string? AlamatIstri { get; set; }

        /// <summary>Status perkawinan calon istri ("Belum Kawin", "Kawin", …).</summary>
        public string? StatusPerkawinanIstri { get; set; }

        /// <summary>Kewarganegaraan calon istri (blanko N1, N4, N5).</summary>
        public string? KewarganegaraanIstri { get; set; } = "WNI";

        // ===== Kolom khusus tiap model blanko =====

        /// <summary>N1: pihak yang diterangkan — "Suami" (pemohon) atau "Istri".</summary>
        public string? PihakDiterangkanN1 { get; set; } = "Suami";

        /// <summary>N2/N3: KUA/PPN LN tujuan surat ("Kecamatan …").</summary>
        public string? TujuanKua { get; set; }

        /// <summary>N2: hari, tanggal, dan jam rencana akad nikah.</summary>
        public string? HariTanggalJamAkad { get; set; }

        /// <summary>N2: tempat akad nikah.</summary>
        public string? TempatAkad { get; set; }

        /// <summary>N3: tanggal penetapan/pengesahan Pengadilan Agama.</summary>
        public string? TanggalPenetapanIsbat { get; set; }

        /// <summary>N3: Pengadilan Agama yang menetapkan isbat.</summary>
        public string? PengadilanAgama { get; set; }

        /// <summary>
        /// N2/N3: butir lampiran tambahan (satu per baris) di luar daftar baku.
        /// Disimpan hanya untuk kompatibilitas data lama — tidak dicetak lagi karena
        /// butir lampiran di luar daftar baku dibiarkan titik-titik agar diisi tangan.
        /// </summary>
        public string? LampiranTambahan { get; set; }

        /// <summary>N2/N3: tanggal berkas diterima KUA (diisi petugas KUA).</summary>
        public string? TanggalDiterima { get; set; }

        /// <summary>N5: anak kami yang diberi izin — "Suami" atau "Istri".</summary>
        public string? PihakAnakIzinOrtu { get; set; } = "Suami";

        /// <summary>N6: pihak yang meninggal — "Suami" atau "Istri".</summary>
        public string? PihakMeninggal { get; set; } = "Suami";

        /// <summary>N6: tanggal meninggal dunia.</summary>
        public string? TanggalMeninggal { get; set; }

        /// <summary>N6: tempat meninggal dunia.</summary>
        public string? TempatMeninggal { get; set; }

        // ===== Surat Numpang Nikah (N8) =====

        /// <summary>N8: desa/kelurahan tempat akan melangsungkan akad nikah (numpang nikah).</summary>
        public string? DesaNumpang { get; set; }

        /// <summary>N8: kecamatan tempat numpang nikah.</summary>
        public string? KecamatanNumpang { get; set; }

        /// <summary>N8: kabupaten/kota tempat numpang nikah.</summary>
        public string? KabupatenNumpang { get; set; }

        /// <summary>N8: kecamatan tempat tinggal calon istri (baris tersendiri pada surat).</summary>
        public string? KecamatanIstri { get; set; }

        /// <summary>N8: kabupaten/kota tempat tinggal calon istri.</summary>
        public string? KabupatenIstri { get; set; }

        // ===== Data orang tua/wali (identitas lengkap ala blanko N1 & N5) =====
        public NtcrOrangTua? AyahCalonSuami { get; set; } = new NtcrOrangTua();
        public NtcrOrangTua? IbuCalonSuami { get; set; } = new NtcrOrangTua();
        public NtcrOrangTua? AyahCalonIstri { get; set; } = new NtcrOrangTua();
        public NtcrOrangTua? IbuCalonIstri { get; set; } = new NtcrOrangTua();

        // ===== Warisan skema lama (tetap disimpan agar surat lama tidak kehilangan data) =====

        /// <summary>Kolom temuan surat N2 versi lama (dasar keterangan janda/duda).</summary>
        public string? KeteranganTemuan { get; set; }

        /// <summary>Tujuan surat versi lama (kini memakai <see cref="TujuanKua"/>).</summary>
        public string? TujuanSurat { get; set; }

        // === Nama orang tua tetap dapat diakses lewat properti lama (kolom DB lama) ===
        // Nullability mengikuti NtcrOrangTua.Nama (string?) — kolom DB lama memang boleh kosong.
        public string? NamaAyahCalonSuami { get => AyahCalonSuami?.Nama; set { AyahCalonSuami ??= new NtcrOrangTua(); AyahCalonSuami.Nama = value; } }
        public string? NamaIbuCalonSuami { get => IbuCalonSuami?.Nama; set { IbuCalonSuami ??= new NtcrOrangTua(); IbuCalonSuami.Nama = value; } }
        public string? NamaAyahCalonIstri { get => AyahCalonIstri?.Nama; set { AyahCalonIstri ??= new NtcrOrangTua(); AyahCalonIstri.Nama = value; } }
        public string? NamaIbuCalonIstri { get => IbuCalonIstri?.Nama; set { IbuCalonIstri ??= new NtcrOrangTua(); IbuCalonIstri.Nama = value; } }

        public bool IsValid()
        {
            return !string.IsNullOrWhiteSpace(NamaIstri) ||
                   !string.IsNullOrWhiteSpace(NamaAyahCalonSuami) ||
                   !string.IsNullOrWhiteSpace(NamaAyahCalonIstri);
        }
    }

    /// <summary>
    /// Identitas satu orang tua/wali calon mempelai pada blanko NTCR.
    /// Dipakai di N1 (orang tua pihak yang diterangkan), N5 (ayah &amp; ibu/wali
    /// yang memberi izin), dan N6 (identitas kedua pihak).
    /// </summary>
    public class NtcrOrangTua : INotifyPropertyChanged
    {
        private string? _nama;
        private string? _binBinti;
        private string? _nik;
        private string? _tempatLahir;
        private string? _tanggalLahir;
        private string _kewarganegaraan = "WNI";
        private string? _agama;
        private string? _pekerjaan;
        private string? _alamat;

        // Kolom identitas boleh kosong di blanko (null), kecuali Kewarganegaraan yang berbawaan "WNI".
        public string? Nama { get => _nama; set { _nama = value; OnPropertyChanged(nameof(Nama)); } }

        /// <summary>Bin (untuk ayah) atau Binti (untuk ibu) — nama ayah orang tersebut.</summary>
        public string? BinBinti { get => _binBinti; set { _binBinti = value; OnPropertyChanged(nameof(BinBinti)); } }

        public string? Nik { get => _nik; set { _nik = value; OnPropertyChanged(nameof(Nik)); } }
        public string? TempatLahir { get => _tempatLahir; set { _tempatLahir = value; OnPropertyChanged(nameof(TempatLahir)); } }
        public string? TanggalLahir { get => _tanggalLahir; set { _tanggalLahir = value; OnPropertyChanged(nameof(TanggalLahir)); } }
        public string Kewarganegaraan { get => _kewarganegaraan; set { _kewarganegaraan = value; OnPropertyChanged(nameof(Kewarganegaraan)); } }
        public string? Agama { get => _agama; set { _agama = value; OnPropertyChanged(nameof(Agama)); } }
        public string? Pekerjaan { get => _pekerjaan; set { _pekerjaan = value; OnPropertyChanged(nameof(Pekerjaan)); } }
        public string? Alamat { get => _alamat; set { _alamat = value; OnPropertyChanged(nameof(Alamat)); } }

        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged(string nama) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nama));

        public NtcrOrangTua Clone() => new()
        {
            Nama = Nama,
            BinBinti = BinBinti,
            Nik = Nik,
            TempatLahir = TempatLahir,
            TanggalLahir = TanggalLahir,
            Kewarganegaraan = Kewarganegaraan,
            Agama = Agama,
            Pekerjaan = Pekerjaan,
            Alamat = Alamat
        };

        /// <summary>Salin isi dari objek lain (dipakai VM saat memuat/mengosongkan form).</summary>
        public void CopyFrom(NtcrOrangTua lain)
        {
            if (lain == null) return;
            Nama = lain.Nama;
            BinBinti = lain.BinBinti;
            Nik = lain.Nik;
            TempatLahir = lain.TempatLahir;
            TanggalLahir = lain.TanggalLahir;
            Kewarganegaraan = lain.Kewarganegaraan;
            Agama = lain.Agama;
            Pekerjaan = lain.Pekerjaan;
            Alamat = lain.Alamat;
        }
    }

    // ==============================================
    // IZIN ORTU DATA (UPDATED)
    // ==============================================
    public class IzinOrtuData
    {
        [Required]
        public int ID_Surat { get; set; }

        [Required]
        public int ID_Anak { get; set; }

        // LEGACY COMPATIBILITY: ID_Warga_Anak property
        public int ID_Warga_Anak
        {
            get => ID_Anak;
            set => ID_Anak = value;
        }

        [Required]
        [StringLength(100)]
        public string? NegaraTujuan { get; set; }

        [StringLength(100)]
        public string? NamaPT { get; set; }

        // Data anak untuk tampilan (tidak disimpan di database)
        public string? NamaAnak { get; set; }
        public string? NIKAnak { get; set; }
        public string? TempatLahirAnak { get; set; }
        public string? TanggalLahirAnak { get; set; }
        public string? JenisKelaminAnak { get; set; }
        public string? AgamaAnak { get; set; }
        public string? StatusPerkawinanAnak { get; set; }
        public string? AlamatAnak { get; set; }
        public string? PekerjaanAnak { get; set; }
    }

    // ==============================================
    // INSTANSI (UPDATED)
    // ==============================================
    public class Instansi
    {
        [Required]
        [StringLength(100)]
        public string? NamaInstansi { get; set; }

        [Required]
        [StringLength(200)]
        public string? AlamatInstansi { get; set; }

        // KOLOM BARU
        public string? PimpinanInstansi { get; set; }

        /// <summary>Nomor SK / izin usaha terbit (opsional).</summary>
        public string? NomorSkIzinUsaha { get; set; }

        /// <summary>NIK ketua/pimpinan instansi (opsional, 16 digit).</summary>
        public string? NikPimpinan { get; set; }


             public bool IsValid()
             {
                 return !string.IsNullOrWhiteSpace(NamaInstansi) &&
                        !string.IsNullOrWhiteSpace(AlamatInstansi);
             }
         }

        // ==============================================
        // BEDA NAMA DATA (UPDATED)
        // ==============================================
    public class BedaNamaData
    {
        [Required]
        public int ID_Warga { get; set; }

        [Required]
        public string? SumberDataKoreksi { get; set; }

        [Required]
        public string? SumberDataKeliru { get; set; }

        // KOLOM BARU
        public string? AlasanPerbedaan { get; set; }

        // Data tambahan untuk tampilan
        public WargaData? Warga { get; set; }

        // Warga kedua (perbandingan data), disimpan denormalized
        public string? NIK2 { get; set; }
        public string? Nama2 { get; set; }
        public string? TempatLahir2 { get; set; }
        public string? TanggalLahir2 { get; set; }
        public string? JenisKelamin2 { get; set; }
        public string? Dusun2 { get; set; }
        public string? Desa2 { get; set; }
        public string? Kecamatan2 { get; set; }
        public string? Kabupaten2 { get; set; }

        public bool IsValid()
        {
            return ID_Warga > 0 ||
                   !string.IsNullOrWhiteSpace(NIK2) ||
                   !string.IsNullOrWhiteSpace(SumberDataKoreksi) ||
                   !string.IsNullOrWhiteSpace(SumberDataKeliru);
        }
    }

    public class GarapanData
    {
        public int ID_GarapanItem { get; set; }

        [Required]
        public double Luas { get; set; }

        [Required]
        [StringLength(200)]
        public string? Lokasi { get; set; }

        [Required]
        [StringLength(100)]
        public string? PemilikTanah { get; set; }

        [StringLength(50)]
        public string? NomorPersil { get; set; }

        [Required]
        [StringLength(50)]
        public string? KeteranganGarapan { get; set; }

        public bool IsValid()
        {
            return Luas > 0 &&
                   !string.IsNullOrWhiteSpace(Lokasi) &&
                   !string.IsNullOrWhiteSpace(PemilikTanah) &&
                   !string.IsNullOrWhiteSpace(KeteranganGarapan);
        }
    }

    public class DesaData
    {
        [Required]
        public string? NamaDesa { get; set; }
        [Required]
        public string? Kecamatan { get; set; }
        [Required]
        public string? Kabupaten { get; set; }

        /// <summary>
        /// Jenis wilayah tingkat kabupaten/kota: “Kabupaten” atau “Kota”. Boleh kosong
        /// untuk data desa lama yang belum pernah memilih wilayahnya dari daftar.
        ///
        /// Diisi dari pilihan berjenjang pada halaman Pengaturan Surat, dan dipakai
        /// generator surat untuk memilih kata yang benar pada baris identitas —
        /// “PEMERINTAH KOTA BANDUNG”, bukan selalu “PEMERINTAH KABUPATEN …”.
        /// </summary>
        [StringLength(20)]
        public string? JenisKabupaten { get; set; }

        /// <summary>
        /// Kode Kemendagri tingkat kabupaten/kota (mis. "32.15" untuk Kabupaten
        /// Karawang). Diisi dari pilihan berjenjang pada halaman Pengaturan Surat
        /// dan dipakai untuk mencari lambang kabupaten pada kop surat secara
        /// deterministik — tanpa mengandalkan pencocokan nama yang bisa ambigu
        /// (mis. Kabupaten Bandung vs Kota Bandung).
        /// </summary>
        [StringLength(10)]
        public string? KodeKabupaten { get; set; }

        [Required]
        public string? Alamat { get; set; }
        [Required]
        public string? Kodepos { get; set; }
        /// <summary>
        /// Surel (email) kantor desa — <b>opsional</b>: boleh diisi, boleh dikosongkan.
        /// Bila diisi, surel ikut dicetak pada baris alamat kop surat dengan warna biru
        /// supaya mudah dikenali (lihat <c>KopSurat.BarisSurel</c>).
        /// </summary>
        [StringLength(100)]
        public string? Email { get; set; }

        [Required]
        public string? KepalaDesa { get; set; }
        [Required]
        public string? SekretarisDesa { get; set; }

        /// <summary>
        /// NIP pejabat penandatangan tingkat desa/kelurahan — <b>opsional</b>, hanya
        /// diisi bila wilayah berjenis <see cref="JenisLembaga">Kelurahan</see>.
        /// NIP ini dicetak di bawah nama pejabat pada blok tanda tangan surat;
        /// Kepala Desa (non-ASN) tidak memakai NIP.
        /// </summary>
        [StringLength(30)]
        public string? NipKepalaDesa { get; set; }

        /// <summary>
        /// Jenis lembaga pemerintahan desa/seluruh surat: “Desa” atau “Kelurahan”.
        /// Boleh kosong pada data lama — dianggap “Desa”. Menentukan kata identifies
        /// pada kop (“PEMERINTAH DESA …” / “KELURAHAN …”), kalimat badan surat
        /// (“warga Desa/Kelurahan …”), serta jabatan penandatangan
        /// (“Kepala Desa …” / “Lurah …”) di SuratGeneratorBase.
        /// </summary>
        [StringLength(20)]
        public string? JenisLembaga { get; set; }

        public string? NamaCamat { get; set; }
        public string? NipCamat { get; set; }
        public string? GolCamat { get; set; }
    }
}
