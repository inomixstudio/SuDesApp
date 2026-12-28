using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel.DataAnnotations;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using Microsoft.Extensions.Logging;
using SuDesApp.Configuration;
using SuDesApp.Interfaces;
using SuDesApp.Data.Models;
using SuDesApp.Utilities;
using SuDesApp.Services;
using SuDesApp.Wpf.Input;
using SuDesApp.Wpf.Mvvm;
using Validator = SuDesApp.Utilities.Validator;

namespace SuDesApp.Wpf.Input
{
    /// <summary>
    /// ViewModel dasar untuk form input surat (WPF) — setara BaseSuratInput (WinForms).
    /// Memuat field umum: NIK, Nama, Tempat/Tanggal Lahir, Pekerjaan, Alamat,
    /// Keterangan, serta pejabat penandatangan (Kades/Sekdes).
    /// </summary>
    public abstract class BaseSuratInputViewModel : ObservableObject, ISuratInput
    {
        protected const int NikLength = 16;
        protected const string DateFormatUi = "dd-MM-yyyy";
        protected const string DateFormatDb = "yyyy-MM-dd";

        protected static readonly string[] ValidJenisKelaminOptions = { "Laki-laki", "Perempuan" };
        protected static readonly string[] ValidAgamaOptions = { "Islam", "Kristen", "Katolik", "Hindu", "Buddha", "Konghucu" };
        protected static readonly string[] ValidStatusPerkawinanOptions = { "Belum Kawin", "Kawin", "Cerai Hidup", "Cerai Mati" };
        protected static readonly string[] ValidKewarganegaraanOptions = { "WNI", "WNA" };

        // Field umum (binding dua arah)
        private string _nomorSurat = string.Empty;
        private string _nik = string.Empty;
        private string _nama = string.Empty;
        private string _tempatLahir = string.Empty;
        private string _tanggalLahir = string.Empty;
        private string _pekerjaan = string.Empty;
        private string _pendidikan = string.Empty;
        private string _dusun = string.Empty;
        private string _rt = string.Empty;
        private string _rw = string.Empty;
        private string _desa = string.Empty;
        private string _kecamatan = string.Empty;
        private string _kabupaten = string.Empty;
        private string _keterangan = string.Empty;
        private string _jenisKelamin = string.Empty;
        private string _agama = string.Empty;
        private string _statusPerkawinan = string.Empty;
        private string _kewarganegaraan = string.Empty;
        private bool _isKades = true;
        private bool _nomorSuratEnabled = true;
        private IReadOnlyList<(string Kunci, object? Nilai)>? _keadaanAwal;

        protected readonly ILogger _logger;
        protected readonly AppConfig _appConfig;
        protected readonly IUnitOfWork _unitOfWork;
        protected readonly IMessageService _messageService;
        protected bool _isEditMode;

        protected BaseSuratInputViewModel(
            ILogger logger,
            AppConfig appConfig,
            IUnitOfWork unitOfWork,
            IMessageService messageService)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _appConfig = appConfig ?? throw new ArgumentNullException(nameof(appConfig));
            _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
            _messageService = messageService ?? throw new ArgumentNullException(nameof(messageService));
        }

        // ===== Observable Properties =====
        public string NomorSurat { get => _nomorSurat; set => SetProperty(ref _nomorSurat, value); }
        public bool NomorSuratEnabled { get => _nomorSuratEnabled; set => SetProperty(ref _nomorSuratEnabled, value); }

        /// <summary>Keterangan kotak nomor surat; ditimpa alur yang mengisinya sendiri.</summary>
        public virtual string NomorSuratTooltip => "Nomor surat (otomatis jika dikelola register)";

        public string Nik { get => _nik; set => SetProperty(ref _nik, value); }
        public string Nama { get => _nama; set => SetProperty(ref _nama, value); }
        public string TempatLahir { get => _tempatLahir; set => SetProperty(ref _tempatLahir, value); }
        public string TanggalLahir { get => _tanggalLahir; set => SetProperty(ref _tanggalLahir, value); }
        public string Pekerjaan { get => _pekerjaan; set => SetProperty(ref _pekerjaan, value); }
        public string Pendidikan { get => _pendidikan; set => SetProperty(ref _pendidikan, value); }
        public string Dusun { get => _dusun; set => SetProperty(ref _dusun, value); }

        /// <summary>Nomor RT bagian alamat — kosong bila tidak diisi (opsional).</summary>
        public string Rt { get => _rt; set => SetProperty(ref _rt, value); }

        /// <summary>Nomor RW bagian alamat — kosong bila tidak diisi (opsional).</summary>
        public string Rw { get => _rw; set => SetProperty(ref _rw, value); }

        public string Desa { get => _desa; set => SetProperty(ref _desa, value); }
        public string Kecamatan { get => _kecamatan; set => SetProperty(ref _kecamatan, value); }
        public string Kabupaten { get => _kabupaten; set => SetProperty(ref _kabupaten, value); }
        public string Keterangan { get => _keterangan; set => SetProperty(ref _keterangan, value); }

        public string JenisKelamin
        {
            get => _jenisKelamin;
            set => SetProperty(ref _jenisKelamin, value);
        }
        public string Agama { get => _agama; set => SetProperty(ref _agama, value); }
        public string StatusPerkawinan { get => _statusPerkawinan; set => SetProperty(ref _statusPerkawinan, value); }
        public string Kewarganegaraan { get => _kewarganegaraan; set => SetProperty(ref _kewarganegaraan, value); }

        public bool IsKadesSelected
        {
            get => _isKades;
            set
            {
                if (SetProperty(ref _isKades, value))
                {
                    if (value) { _isSekdes = false; OnPropertyChanged(nameof(IsSekdesSelected)); }
                    OnPropertyChanged(nameof(IsSekdesSelected));
                    OnPropertyChanged(nameof(PejabatLabel));
                }
            }
        }

        private bool _isSekdes;
        public bool IsSekdesSelected
        {
            get => _isSekdes;
            set
            {
                if (SetProperty(ref _isSekdes, value))
                {
                    if (value) { _isKades = false; OnPropertyChanged(nameof(IsKadesSelected)); }
                    OnPropertyChanged(nameof(IsKadesSelected));
                    OnPropertyChanged(nameof(PejabatLabel));
                }
            }
        }

        public string PejabatLabel => IsKadesSelected ? "Kepala Desa" : "Sekretaris Desa";

        /// <summary>Benar bila nilai isian berubah sejak data awal form disiapkan.</summary>
        internal bool AdaPerubahanSejakAwal => _keadaanAwal != null
            && !_keadaanAwal.SequenceEqual(BacaNilaiIsian());

        public IReadOnlyList<string> JenisKelaminOptions => ValidJenisKelaminOptions;
        public IReadOnlyList<string> AgamaOptions => ValidAgamaOptions;
        public IReadOnlyList<string> StatusPerkawinanOptions => ValidStatusPerkawinanOptions;
        public IReadOnlyList<string> KewarganegaraanOptions => ValidKewarganegaraanOptions;

        // ===== Kait untuk alur turunan =====
        protected virtual Task InitializeSpecificAsync() => Task.CompletedTask;
        protected virtual Task FillSpecificDataAsync(SuratData? suratData) => Task.CompletedTask;
        protected virtual Task CollectSpecificDataAsync(SuratData? suratData) => Task.CompletedTask;
        protected virtual void ValidateSpecificFields(List<string> errors) { }

        /// <summary>
        /// Bekukan nilai semua properti skalar yang dapat diedit sesudah isian
        /// bawaan dan nomor surat otomatis siap. Ini mencakup field khusus tiap
        /// jenis surat tanpa duplikasi daftar field di host form.
        /// </summary>
        internal void TangkapKeadaanAwal() => _keadaanAwal = BacaNilaiIsian();

        private IReadOnlyList<(string Kunci, object? Nilai)> BacaNilaiIsian()
        {
            var nilai = new List<(string Kunci, object? Nilai)>();
            var properti = GetType().GetProperties()
                .Where(p => p.CanRead && !p.GetIndexParameters().Any())
                .OrderBy(p => p.Name, StringComparer.Ordinal);

            foreach (var p in properti)
            {
                if (p.SetMethod?.IsPublic == true && JenisNilaiSkalar(p.PropertyType))
                {
                    nilai.Add((p.Name, p.GetValue(this)));
                    continue;
                }

                if (typeof(INotifyCollectionChanged).IsAssignableFrom(p.PropertyType)
                    && p.GetValue(this) is IEnumerable items)
                {
                    var indeks = 0;
                    foreach (var item in items)
                    {
                        var awalan = $"{p.Name}[{indeks++}]";
                        nilai.Add((awalan, item?.GetType()));
                        if (item == null) continue;

                        foreach (var kolom in item.GetType().GetProperties()
                                     .Where(k => k.CanRead && k.SetMethod?.IsPublic == true
                                         && !k.GetIndexParameters().Any() && JenisNilaiSkalar(k.PropertyType))
                                     .OrderBy(k => k.Name, StringComparer.Ordinal))
                        {
                            nilai.Add(($"{awalan}.{kolom.Name}", kolom.GetValue(item)));
                        }
                    }
                }
            }

            return nilai;
        }

        private static bool JenisNilaiSkalar(Type jenis)
        {
            jenis = Nullable.GetUnderlyingType(jenis) ?? jenis;
            return jenis.IsPrimitive || jenis.IsEnum || jenis == typeof(string)
                || jenis == typeof(decimal) || jenis == typeof(DateTime) || jenis == typeof(Guid);
        }

        /// <summary>Dipanggil saat form dibuka (surat baru).</summary>
        public virtual async Task InitializeAsync(CancellationToken cancellationToken = default)
        {
            if (!IsKadesSelected && !IsSekdesSelected) IsKadesSelected = true;
            await InitializeAlamatAsync(cancellationToken);
            await InitializeSpecificAsync();
        }

        protected async Task InitializeAlamatAsync(CancellationToken cancellationToken = default)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(Desa) && !string.IsNullOrWhiteSpace(Kecamatan) && !string.IsNullOrWhiteSpace(Kabupaten))
                    return;

                var desaData = await _unitOfWork.DesaRepository.GetInfoDesaAsync();
                if (desaData == null) return;

                if (string.IsNullOrWhiteSpace(Desa)) Desa = desaData.NamaDesa ?? string.Empty;
                if (string.IsNullOrWhiteSpace(Kecamatan)) Kecamatan = desaData.Kecamatan ?? string.Empty;
                if (string.IsNullOrWhiteSpace(Kabupaten)) Kabupaten = desaData.Kabupaten ?? string.Empty;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Gagal mengisi alamat default: {Message}", ex.Message);
            }
        }

        // ===== ISuratInput =====
        public virtual string GetNIK() => Nik.Trim();
        public virtual string GetNama() => Nama.Trim();
        public virtual string GetTempatLahir() => TempatLahir.Trim();
        public virtual string GetTanggalLahir() => TanggalLahir.Trim();
        public virtual string GetJenisKelamin() => string.IsNullOrWhiteSpace(JenisKelamin) ? "Laki-laki" : JenisKelamin.Trim();
        public virtual string GetAgama() => string.IsNullOrWhiteSpace(Agama) ? "Islam" : Agama.Trim();
        public virtual string GetPekerjaan() => Pekerjaan.Trim();
        public virtual string GetStatusPerkawinan() => string.IsNullOrWhiteSpace(StatusPerkawinan) ? "Kawin" : StatusPerkawinan.Trim();
        public virtual string GetPendidikan() => Pendidikan.Trim();
        public virtual string GetKewarganegaraan() => string.IsNullOrWhiteSpace(Kewarganegaraan) ? "WNI" : Kewarganegaraan.Trim();

        public virtual string GetAlamat() =>
            string.Join(", ", new[]
            {
                CleanComponent(Dusun),
                FormatRtRw(),
                CleanComponent(Desa),
                CleanComponent(Kecamatan),
                CleanComponent(Kabupaten)
            }.Where(p => p.Length > 0));

        /// <summary>Label RT/RW gabungan ("RT 001/RW 002"); kosong bila keduanya kosong.</summary>
        protected string FormatRtRw() => GeneratorPdf.AlamatFormatter.FormatRtRw(Rt, Rw);

        public virtual string GetKeteranganTextBox() => Keterangan.Trim();
        public virtual string GetTanggalSurat() => DateTime.Now.ToString(DateFormatUi);
        public virtual string GetNomorSurat() => NomorSurat.Trim();

        public virtual void SetNomorSurat(string nomorSurat)
        {
            NomorSurat = nomorSurat;
            NomorSuratEnabled = !(_isEditMode && !string.IsNullOrEmpty(nomorSurat));
        }

        public virtual void SetEditMode(bool isEditMode)
        {
            _isEditMode = isEditMode;
            NomorSuratEnabled = !isEditMode;
        }

        public virtual bool ValidateInput(out DateTime tglLahir)
        {
            tglLahir = DateTime.MinValue;
            var errors = new List<string>();

            ValidateBasicFields(errors, out tglLahir);
            ValidateComboBoxFields(errors);
            ValidateAlamatFields(errors);
            ValidateSpecificFields(errors);

            if (tglLahir != DateTime.MinValue)
            {
                if (tglLahir > DateTime.Now)
                    errors.Add("Tanggal lahir tidak boleh di masa depan");
                else if (tglLahir < new DateTime(1900, 1, 1))
                    errors.Add("Tanggal lahir tidak valid (terlalu lampau)");
            }

            if (errors.Count == 0) return true;

            _ = _messageService.ShowErrorAsync(string.Join(Environment.NewLine, errors));
            return false;
        }

        private void ValidateBasicFields(List<string> errors, out DateTime tglLahir)
        {
            tglLahir = DateTime.MinValue;

            if (string.IsNullOrWhiteSpace(Nik))
                errors.Add("NIK tidak boleh kosong");
            else if (!Validator.ValidateNik(Nik.Trim(), out var nikError))
                errors.Add(nikError);

            if (string.IsNullOrWhiteSpace(Nama))
                errors.Add("Nama tidak boleh kosong");
            else if (!Validator.ValidateNama(Nama.Trim(), out var namaError))
                errors.Add(namaError);

            if (string.IsNullOrWhiteSpace(TempatLahir))
                errors.Add("Tempat Lahir tidak boleh kosong");

            if (string.IsNullOrWhiteSpace(TanggalLahir))
                errors.Add("Tanggal Lahir tidak boleh kosong");
            else if (!Validator.ValidateTanggalLahir(TanggalLahir.Trim(), "Tanggal Lahir", out var tglError))
                errors.Add(tglError);
            else if (!DateTime.TryParseExact(TanggalLahir.Trim(), DateFormatUi, CultureInfo.InvariantCulture, DateTimeStyles.None, out tglLahir))
                errors.Add("Format Tanggal Lahir tidak valid (DD-MM-YYYY)");
        }

        private void ValidateComboBoxFields(List<string> errors)
        {
            if (string.IsNullOrWhiteSpace(JenisKelamin))
                errors.Add("Jenis Kelamin harus dipilih");
            else if (!ValidJenisKelaminOptions.Contains(JenisKelamin.Trim(), StringComparer.OrdinalIgnoreCase))
                errors.Add("Jenis Kelamin tidak valid");
        }

        private void ValidateAlamatFields(List<string> errors)
        {
            AddIfEmpty(errors, Dusun, "Dusun/Jalan tidak boleh kosong");
            AddIfEmpty(errors, Desa, "Desa tidak boleh kosong");
            AddIfEmpty(errors, Kecamatan, "Kecamatan tidak boleh kosong");
            AddIfEmpty(errors, Kabupaten, "Kabupaten tidak boleh kosong");
        }

        private static void AddIfEmpty(List<string> errors, string value, string message)
        {
            if (string.IsNullOrWhiteSpace(value)) errors.Add(message);
        }

        // ===== Alur data =====
        public virtual async Task FillDataAsync(SuratData? suratData)
        {
            if (suratData == null)
            {
                ClearControls();
                await InitializeAlamatAsync();
                return;
            }

            SetControlText(ref _nomorSurat, suratData.NomorSurat);

            await FillAlamatAsync(suratData.Warga?.Dusun, suratData.Warga?.Desa,
                suratData.Warga?.Kecamatan, suratData.Warga?.Kabupaten,
                suratData.Warga?.RT, suratData.Warga?.RW);

            Nik = suratData.Warga?.NIK ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(Nik))
            {
                var warga = await _unitOfWork.WargaRepository.GetWargaByNikAsync(Nik);
                if (warga != null) await FillFieldsFromWargaAsync(warga);
                else FillFromSuratData(suratData);
            }
            else
            {
                FillFromSuratData(suratData);
            }

            await FillSpecificDataAsync(suratData);
            OnPropertyChanged(null);
        }

        protected virtual async Task FillAlamatAsync(string? dusun, string? desa, string? kecamatan, string? kabupaten,
            string? rt = null, string? rw = null, CancellationToken cancellationToken = default)
        {
            Dusun = dusun ?? string.Empty;
            Rt = rt ?? string.Empty;
            Rw = rw ?? string.Empty;
            Desa = desa ?? string.Empty;
            Kecamatan = kecamatan ?? string.Empty;
            Kabupaten = kabupaten ?? string.Empty;

            if (string.IsNullOrWhiteSpace(desa) || string.IsNullOrWhiteSpace(kecamatan) || string.IsNullOrWhiteSpace(kabupaten))
            {
                var desaData = await _unitOfWork.DesaRepository.GetInfoDesaAsync();
                if (desaData != null)
                {
                    if (string.IsNullOrWhiteSpace(Desa)) Desa = desaData.NamaDesa ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(Kecamatan)) Kecamatan = desaData.Kecamatan ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(Kabupaten)) Kabupaten = desaData.Kabupaten ?? string.Empty;
                }
            }
        }

        protected void FillFromSuratData(SuratData suratData)
        {
            if (suratData?.Warga == null) return;
            FillWargaFields(suratData.Warga);
        }

        protected void FillWargaFields(WargaData warga)
        {
            var values = WargaFormMapper.ToFormValues(warga);
            Nama = values.Nama;
            TempatLahir = values.TempatLahir;
            TanggalLahir = ParseTanggalLahirToUiFormat(values.TanggalLahir);
            Pekerjaan = values.Pekerjaan;
            Pendidikan = values.Pendidikan;
            JenisKelamin = values.JenisKelamin;
            Agama = values.Agama;
            StatusPerkawinan = values.StatusPerkawinan;
            Kewarganegaraan = values.Kewarganegaraan;
        }

        protected async Task FillFieldsFromWargaAsync(WargaData warga)
        {
            if (warga == null) return;
            FillWargaFields(warga);
            await FillAlamatAsync(warga.Dusun, warga.Desa, warga.Kecamatan, warga.Kabupaten, warga.RT, warga.RW);
        }

        public virtual async Task CollectDataAsync(SuratData? suratData, ModeSimpan mode)
        {
            if (suratData == null) throw new ArgumentNullException(nameof(suratData));

            suratData.Warga = CollectBasicWargaData();

            if (mode == ModeSimpan.Draft)
            {
                // Alur draft: kumpulkan isian tanpa memblokir — data yang belum
                // lengkap diukur kemudian oleh SuratSaveService (ValidateAsync pada
                // SuratData), dan warga baru dibuat saat insert (paritas jalur
                // non-draft lewat GetOrCreateWargaAsync).
                await CollectSuratSpecificData(suratData);
                return;
            }

            if (!ValidateInput(out _))
                throw new ValidationException("Validasi input gagal");

            await SaveWargaData(suratData);
            await CollectSuratSpecificData(suratData);
        }

        protected virtual WargaData CollectBasicWargaData() => new()
        {
            NIK = GetNIK(),
            Nama = GetNama(),
            TempatLahir = GetTempatLahir(),
            TanggalLahir = ParseTanggalLahirToDbFormat(GetTanggalLahir()),
            JenisKelamin = GetJenisKelamin(),
            Agama = GetAgama(),
            Pekerjaan = GetPekerjaan(),
            StatusPerkawinan = GetStatusPerkawinan(),
            Pendidikan = GetPendidikan(),
            Kewarganegaraan = GetKewarganegaraan(),
            Dusun = Dusun.Trim(),
            RT = Rt.Trim(),
            RW = Rw.Trim(),
            Desa = Desa.Trim(),
            Kecamatan = Kecamatan.Trim(),
            Kabupaten = Kabupaten.Trim()
        };

        private async Task SaveWargaData(SuratData suratData)
        {
            if (_unitOfWork.WargaRepository == null)
                throw new InvalidOperationException("WargaRepository tidak tersedia");

            int idWarga = await _unitOfWork.WargaRepository.AddOrUpdateWargaAndGetIdAsync(suratData.Warga!);
            suratData.Warga!.ID_Warga = idWarga;
        }

        private async Task CollectSuratSpecificData(SuratData suratData)
        {
            suratData.NomorSurat = GetNomorSurat();
            suratData.TanggalSurat = (_isEditMode && suratData.TanggalSurat != default) ? suratData.TanggalSurat : DateTime.Now;

            await GetNamaPejabatPenandatanganAsync(suratData);
            await CollectSpecificDataAsync(suratData);
        }

        protected virtual async Task GetNamaPejabatPenandatanganAsync(SuratData suratData)
        {
            try
            {
                if (_unitOfWork.DesaRepository == null) return;

                if (suratData.Desa == null || string.IsNullOrWhiteSpace(suratData.Desa.NamaDesa))
                    suratData.Desa = await _unitOfWork.DesaRepository.GetInfoDesaAsync() ?? new DesaData();

                bool isKades = IsKadesSelected;
                suratData.PejabatPenandatangan = isKades ? "Kepala Desa" : "Sekretaris Desa";
                suratData.NamaPejabatPenandatangan = isKades
                    ? suratData.Desa?.KepalaDesa ?? "NAMA KEPALA DESA BELUM DISET"
                    : suratData.Desa?.SekretarisDesa ?? "NAMA SEKRETARIS DESA BELUM DISET";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in GetNamaPejabatPenandatanganAsync");
                suratData.NamaPejabatPenandatangan = "NAMA PEJABAT TIDAK TERSEDIA";
            }
        }

        // ===== Pencarian warga via NIK =====
        public virtual async Task OnNikLostFocusAsync(CancellationToken cancellationToken = default)
        {
            var nik = Nik?.Trim() ?? string.Empty;

            try
            {
                if (string.IsNullOrWhiteSpace(nik))
                {
                    ClearDataWarga();
                    return;
                }

                if (!Validator.ValidateNik(nik, out var nikError))
                {
                    await _messageService.ShowErrorAsync(nikError);
                    ClearDataWarga();
                    return;
                }

                var warga = await _unitOfWork.WargaRepository.GetWargaByNikAsync(nik);
                if (warga != null)
                {
                    await FillFieldsFromWargaAsync(warga);
                }
                // Jika tidak ditemukan, biarkan pengguna mengisi manual (paritas WinForms).
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Gagal memproses NIK warga.");
                await _messageService.ShowErrorAsync("Gagal memproses NIK");
            }
        }

        // ===== Utility =====
        private void SetControlText(ref string field, string? value) => field = value ?? string.Empty;

        protected virtual void ClearControls()
        {
            NomorSurat = string.Empty;
            Nik = string.Empty;
            Nama = string.Empty;
            TempatLahir = string.Empty;
            TanggalLahir = string.Empty;
            Pekerjaan = string.Empty;
            Pendidikan = string.Empty;
            Dusun = string.Empty;
            Rt = string.Empty;
            Rw = string.Empty;
            Desa = string.Empty;
            Kecamatan = string.Empty;
            Kabupaten = string.Empty;
            Keterangan = string.Empty;
            JenisKelamin = string.Empty;
            Agama = string.Empty;
            StatusPerkawinan = string.Empty;
            Kewarganegaraan = string.Empty;
            IsKadesSelected = true;
        }

        protected virtual void ClearDataWarga()
        {
            Nama = string.Empty;
            TempatLahir = string.Empty;
            TanggalLahir = string.Empty;
            Pekerjaan = string.Empty;
            Pendidikan = string.Empty;
            Agama = string.Empty;
            JenisKelamin = string.Empty;
            StatusPerkawinan = string.Empty;
            Kewarganegaraan = string.Empty;
            Dusun = string.Empty;
            Rt = string.Empty;
            Rw = string.Empty;
        }

        private static string CleanComponent(string? component) => component?.Replace(",", "").Trim() ?? string.Empty;

        protected static string ParseTanggalLahirToUiFormat(string? dbValue)
        {
            if (string.IsNullOrWhiteSpace(dbValue)) return string.Empty;
            if (DateTime.TryParseExact(dbValue, DateFormatDb, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
                return dt.ToString(DateFormatUi);
            if (DateTime.TryParse(dbValue, CultureInfo.GetCultureInfo("id-ID"), DateTimeStyles.None, out var dt2))
                return dt2.ToString(DateFormatUi);
            return dbValue;
        }

        protected static string ParseTanggalLahirToDbFormat(string? uiValue)
        {
            if (string.IsNullOrWhiteSpace(uiValue)) return string.Empty;
            if (DateTime.TryParseExact(uiValue, DateFormatUi, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
                return dt.ToString(DateFormatDb);
            return uiValue.Trim();
        }
    }
}
