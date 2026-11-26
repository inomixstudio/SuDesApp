using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SuDesApp.Configuration;
using SuDesApp.Interfaces;
using SuDesApp.Data.Models;
using SuDesApp.GeneratorPdf;
using SuDesApp.Utilities;
using SuDesApp.Services;
using SuDesApp.Wpf.Input;
using SuDesApp.Wpf.Mvvm;
using SuDesApp.Wpf.Services;

namespace SuDesApp.Wpf.ViewModels
{
    /// <summary>
    /// ViewModel host untuk satu form input surat — setara InputForm (WinForms).
    /// Menangani alur buka -> isi -> simpan -> generate PDF, serta mode EDIT surat
    /// yang sudah ada (muat ulang data -> UpdateAsync -> regenerate PDF).
    /// </summary>
    public class InputWindowViewModel : ObservableObject
    {
        private readonly InputControlFactory _inputFactory;
        private readonly IServiceProvider _serviceProvider;
        private readonly IMessageService _messageService;
        private readonly IUnitOfWork _unitOfWork;
        private readonly AppConfig _appConfig;
        private readonly NavigationService _navigation;
        private readonly Func<string, string, int?, PdfPreviewViewModel> _previewFactory;
        private readonly Func<string, string, Action?, PdfPreviewViewModel>? _previewKembali;
        private readonly IPeringatanDataDesaContoh? _peringatan;
        private readonly SuratSaveService _simpanService;
        private readonly ILogger<InputWindowViewModel> _logger;

        private ISuratInput? _input;
        private object? _inputView;
        private string _title = "Input Surat";
        private string _templateName = string.Empty;
        private bool _isBusy;
        private bool _isEditMode;
        private int _editSuratId;
        private string _editOriginalNomor = string.Empty;
        private bool _tampilPeringatanDataContoh;
        private string _pesanPeringatanDataContoh = string.Empty;
        private PdfPreviewViewModel? _pratinjau;

        /// <summary>
        /// Tugas inisialisasi form (isi nomor otomatis) yang dijalankan di latar
        /// saat form dibuka, supaya form tampil cepat. Disimpan agar bisa ditunggu
        /// sebelum menyimpan.
        /// </summary>
        private Task? _tugasInisialisasi;

        public event Action? RequestClose;

        /// <summary>
        /// Terpanggil setelah surat tersimpan (baru atau hasil edit) dengan argumen ID surat.
        /// Dipakai pratinjau PDF untuk memuat ulang dokumen secara otomatis.
        /// </summary>
        public static event Action<int>? SuratSaved;

        public InputWindowViewModel(
            InputControlFactory inputFactory,
            IServiceProvider serviceProvider,
            IMessageService messageService,
            IUnitOfWork unitOfWork,
            AppConfig appConfig,
            NavigationService navigation,
            Func<string, string, int?, PdfPreviewViewModel> previewFactory,
            SuDesApp.Services.SuratSaveService simpanService,
            ILogger<InputWindowViewModel> logger,
            IPeringatanDataDesaContoh? peringatan = null,
            Func<string, string, Action?, PdfPreviewViewModel>? previewDenganKembali = null)
        {
            _inputFactory = inputFactory ?? throw new ArgumentNullException(nameof(inputFactory));
            _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
            _messageService = messageService ?? throw new ArgumentNullException(nameof(messageService));
            _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
            _appConfig = appConfig ?? throw new ArgumentNullException(nameof(appConfig));
            _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
            _previewFactory = previewFactory ?? throw new ArgumentNullException(nameof(previewFactory));
            _simpanService = simpanService ?? throw new ArgumentNullException(nameof(simpanService));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));

            _peringatan = peringatan;
            _previewKembali = previewDenganKembali;
            SaveCommand = new AsyncRelayCommand(SaveAsync, () => !IsBusy && (_tugasInisialisasi == null || _tugasInisialisasi.IsCompleted));
            CancelCommand = new AsyncRelayCommand(CancelAsync);
            PratinjauCommand = new AsyncRelayCommand(PratinjauAsync, () => !IsBusy);
            BukaPengaturanSuratCommand = new RelayCommand(BukaPengaturanSurat);
        }

        // =================================================================
        // Pemberitahuan inline (pengganti dialog popup)
        // =================================================================

        /// <summary>
        /// Kabar halaman yang tampil di dalam form (bukan dialog popup): hasil simpan,
        /// data yang belum valid, dan kegagalan membuat PDF. Kartu berkunci sama saling
        /// menimpa, jadi menekan Simpan berulang tidak menumpuk kartu.
        /// </summary>
        public KumpulanPesanInline Pesan { get; } = new();

        // =================================================================
        // Peringatan data desa contoh (ditampilkan di atas form, bukan dialog)
        // =================================================================

        /// <summary>
        /// Benar bila data desa masih contoh sehingga surat ini akan mencetak data
        /// contoh pada kop dan tanda tangan. Muncul sendiri saat form dibuka.
        /// </summary>
        public bool TampilPeringatanDataContoh
        {
            get => _tampilPeringatanDataContoh;
            private set => SetProperty(ref _tampilPeringatanDataContoh, value);
        }

        /// <summary>Pesan peringatan data desa contoh untuk banner di atas form surat.</summary>
        public string PesanPeringatanDataContoh
        {
            get => _pesanPeringatanDataContoh;
            private set => SetProperty(ref _pesanPeringatanDataContoh, value ?? string.Empty);
        }

        /// <summary>Tombol banner: langsung ke Pengaturan Surat (bagian Data Desa).</summary>
        public RelayCommand BukaPengaturanSuratCommand { get; }

        /// <summary>
        /// Periksa data desa contoh lalu tampilkan/matikan banner peringatan.
        /// Dipanggil saat form dibuka supaya pengguna tahu keadaannya sebelum
        /// menekan Simpan (penjaga kedua tetap aktif saat menyimpan).
        /// </summary>
        public async Task PeriksaPeringatanDataContohAsync()
        {
            if (_peringatan == null)
            {
                return;
            }

            try
            {
                var keadaan = await _peringatan.PeriksaAsync();
                TampilPeringatanDataContoh = keadaan.MasihContoh;
                PesanPeringatanDataContoh = keadaan.MasihContoh
                    ? $"Data desa masih contoh: {keadaan.RingkasField}. Surat ini akan mencetak data contoh itu pada kop dan tanda tangan."
                    : string.Empty;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Gagal memeriksa peringatan data desa contoh");
            }
        }

        /// <summary>
        /// Jalankan pekerjaan latar yang kegagalannya tidak boleh menggagalkan alur
        /// utama, tetapi tetap dicatat di log.
        /// </summary>
        private void JalankanLatar(Func<Task> kerja, string konteks)
        {
            _ = JalankanDanCatatAsync(kerja, konteks);
        }

        private async Task JalankanDanCatatAsync(Func<Task> kerja, string konteks)
        {
            try
            {
                await kerja();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Gagal {Konteks}", konteks);
            }
        }

        private void BukaPengaturanSurat()
        {
            try
            {
                // Serahkan ke jalur menu (VM bertahan + DibukaAsync). Menyelesaikan
                // SetelanViewModel di sini dulu menghasilkan form KOSONG: data desa,
                // pilihan wilayah, ukuran kertas, dan logo belum dimuat, sementara
                // tombol Simpan tetap bisa ditekan dan menulis separuh data ke database.
                _navigation.ShowSetelanBagianSurat(0);   // bagian 0: Data Desa
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Gagal membuka Pengaturan Surat dari banner peringatan data contoh");
            }
        }

        public string Title
        {
            get => _title;
            private set => SetProperty(ref _title, value);
        }

        /// <summary>Label tombol simpan: "Simpan" (baru) / "Simpan Perubahan" (edit).</summary>
        public string SaveButtonText => _isEditMode ? "Simpan Perubahan" : "Simpan";

        public object? InputView
        {
            get => _inputView;
            private set => SetProperty(ref _inputView, value);
        }

        public bool IsBusy
        {
            get => _isBusy;
            set
            {
                if (SetProperty(ref _isBusy, value))
                {
                    ((AsyncRelayCommand)SaveCommand).RaiseCanExecuteChanged();
                    ((AsyncRelayCommand)PratinjauCommand).RaiseCanExecuteChanged();
                }
            }
        }

        public AsyncRelayCommand SaveCommand { get; }
        public AsyncRelayCommand CancelCommand { get; }

        /// <summary>
        /// Tombol Pratinjau: menampilkan hasil cetak surat yang SEDANG diisi tanpa
        /// menyimpannya ke register. Nomor surat yang tampil hanya isian form, bukan
        /// nomor yang sudah terpakai.
        /// </summary>
        public AsyncRelayCommand PratinjauCommand { get; }

        /// <summary>
        /// Halaman pratinjau PDF yang sedang ditampilkan di dalam form (null = sedang
        /// mengisi). Form tidak ditinggalkan saat pratinjau dibuka, sehingga isian
        /// tetap utuh ketika pratinjau ditutup.
        /// </summary>
        public PdfPreviewViewModel? Pratinjau
        {
            get => _pratinjau;
            private set
            {
                if (!SetProperty(ref _pratinjau, value)) return;
                OnPropertyChanged(nameof(PratinjauAktif));
                OnPropertyChanged(nameof(TampilForm));
            }
        }

        /// <summary>Benar bila pratinjau sedang terbuka (isi form disembunyikan).</summary>
        public bool PratinjauAktif => _pratinjau != null;

        /// <summary>Kebalikan <see cref="PratinjauAktif"/> — dipakai binding Visibility form.</summary>
        public bool TampilForm => _pratinjau == null;

        /// <summary>
        /// Nama tampilan untuk judul host: label blanko NTCR yang ramah ("N1 — Surat
        /// Pengantar Nikah") bila template-nya blanko NTCR; selain itu nama template
        /// huruf biasa.
        /// </summary>
        private static string FriendlyTypeName(string templateName)
        {
            var blanko = NtcrKatalog.Cari(templateName);
            if (blanko != null)
            {
                return blanko.Judul;
            }

            return string.IsNullOrWhiteSpace(templateName) ? templateName : templateName.Replace('_', ' ');
        }

        /// <summary>Konfigurasi form untuk surat baru.</summary>
        public void Configure(string templateName)
        {
            _templateName = templateName;
            _isEditMode = false;
            _editSuratId = 0;
            _editOriginalNomor = string.Empty;
            (_input, var view) = _inputFactory.Create(templateName);
            InputView = view;
            Title = $"Input Surat — {FriendlyTypeName(templateName)}";
            OnPropertyChanged(nameof(SaveButtonText));

            if (_input is BaseSuratInputViewModel baseVm)
            {
                baseVm.SetEditMode(false);
                _tugasInisialisasi = InitializeAsync(baseVm);
                BeriTahuTombolSetelahInisialisasi();
            }

            // Peringatan data desa contoh muncul sendiri saat form dibuka, supaya
            // pengguna tahu sebelum menekan Simpan (bukan hanya saat disimpan).
            JalankanLatar(PeriksaPeringatanDataContohAsync, "memeriksa peringatan data contoh");
        }

        /// <summary>
        /// Varian eksplisit: sama dengan Configure tetapi mengembalikan Task
        /// inisialisasi sehingga pemanggil (navigasi/uji) bisa await hasil nomor
        /// otomatis. Configure tetap sinkron untuk kompatibilitas lama.
        /// </summary>
        public Task ConfigureAsync(string templateName)
        {
            Configure(templateName);
            return _tugasInisialisasi ?? Task.CompletedTask;
        }

        /// <summary>
        /// Konfigurasi form dalam MODE EDIT: muat data surat yang sudah ada, isi form,
        /// dan kunci nomor surat (nomor tidak boleh diubah saat edit).
        /// </summary>
        public async Task ConfigureForEditAsync(int idSurat)
        {
            var existing = await _unitOfWork.SuratRepository.GetByIdAsync(idSurat)
                ?? throw new InvalidOperationException($"Surat #{idSurat} tidak ditemukan.");

            _templateName = existing.NamaJenis
                ?? throw new InvalidOperationException("Jenis surat tidak diketahui.");
            _isEditMode = true;
            _editSuratId = idSurat;
            _editOriginalNomor = existing.NomorSurat ?? string.Empty;

            (_input, var view) = _inputFactory.Create(_templateName);
            InputView = view;
            Title = $"Edit Surat — {FriendlyTypeName(_templateName)} (No. {_editOriginalNomor})";
            OnPropertyChanged(nameof(SaveButtonText));

            if (_input is BaseSuratInputViewModel baseVm)
            {
                baseVm.SetEditMode(true);
                baseVm.SetNomorSurat(_editOriginalNomor);
                await baseVm.InitializeAsync();
                await baseVm.FillDataAsync(existing);
            }

            await PeriksaPeringatanDataContohAsync();
        }

        /// <summary>
        /// Tombol Simpan menjadikan <see cref="_tugasInisialisasi"/> sebagai syarat
        /// CanExecute-nya, tetapi AsyncRelayCommand di sini TIDAK memakai
        /// CommandManager.RequerySuggested — CanExecute hanya ditinjau ulang saat
        /// RaiseCanExecuteChanged dipanggil. Tanpa laporan ini, CanExecute dinilai
        /// sekali di awal (tugas masih jalan → disabled) dan tombol Simpan tetap
        /// mati walau isian sudah siap di semua jenis surat.
        /// </summary>
        private void BeriTahuTombolSetelahInisialisasi()
        {
            var tugas = _tugasInisialisasi;
            if (tugas == null) return;

            // Lanjutan dijalankan di thread UI bila ada (aplikasi WPF); pada uji
            // tanpa SynchronizationContext cukup thread pool. Lanjutan berjalan
            // juga saat tugas gagal — tombol tetap menyala agar pengguna bisa
            // mencoba Simpan (galatnya dicatat di log oleh SaveAsync).
            var scheduler = SynchronizationContext.Current != null
                ? TaskScheduler.FromCurrentSynchronizationContext()
                : TaskScheduler.Current;
            tugas.ContinueWith(
                _ => ((AsyncRelayCommand)SaveCommand).RaiseCanExecuteChanged(),
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                scheduler);
        }

        /// <summary>Inisialisasi form lalu isi nomor surat otomatis (paritas WinForms).</summary>
        private async Task InitializeAsync(BaseSuratInputViewModel baseVm)
        {
            await baseVm.InitializeAsync();

            if (string.IsNullOrWhiteSpace(baseVm.GetNomorSurat()))
            {
                await FillNomorSuratAsync(baseVm);
            }
        }

        private async Task FillNomorSuratAsync(BaseSuratInputViewModel baseVm)
        {
            try
            {
                // Nomor surat (MAX+1) di thread latar; UI thread tidak diblokir.
                var jenis = await Task.Run(() => _unitOfWork.JenisSuratRepository.GetJenisSuratByNamaAsync(_templateName)).ConfigureAwait(true);
                if (jenis != null)
                {
                    var nomor = await Task.Run(() => _unitOfWork.JenisSuratRepository.GenerateNomorSuratAsync(jenis.KodeJenis!)).ConfigureAwait(true);
                    baseVm.SetNomorSurat(nomor);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Gagal mengisi nomor surat otomatis untuk {Template}", _templateName);
            }
        }

        /// <summary>Mengisi nomor surat otomatis bila form kosong (dipanggil sebelum simpan).</summary>
        private async Task EnsureNomorSuratAsync()
        {
            if (_input is not BaseSuratInputViewModel baseVm)
                return;

            if (!string.IsNullOrWhiteSpace(baseVm.GetNomorSurat()))
                return;

            await FillNomorSuratAsync(baseVm);
        }

        // =================================================================
        // Pratinjau sebelum menyimpan
        // =================================================================

        /// <summary>Judul halaman pratinjau dari isian form (mudah diuji tanpa WPF).</summary>
        internal static string JudulPratinjau(string? namaJenis, string templateName, string? nomor)
        {
            string nama = string.IsNullOrWhiteSpace(namaJenis)
                ? (templateName ?? string.Empty)
                : namaJenis!.Trim();
            string no = (nomor ?? string.Empty).Trim();
            return no.Length == 0 ? "Pratinjau " + nama : "Pratinjau " + nama + " — " + no;
        }

        /// <summary>
        /// Tombol Pratinjau: susun surat dari isian yang SEDANG ada di form, buat
        /// PDF sementara, lalu tampilkan halaman pratinjau DI DALAM form.
        ///
        /// Bila form MASIH KOSONG, tombol ini juga berfungsi sebagai cetak
        /// template kosong: kerangka surat (kop, judul, label & titik-titik)
        /// tercetak utuh tanpa perlu mengisi apa pun — sesuai permintaan
        /// "bisa dicetak tanpa inputan data".
        /// </summary>
        private async Task PratinjauAsync()
        {
            if (_input == null || IsBusy) return;

            IsBusy = true;
            try
            {
                var suratData = new SuratData(
                    _unitOfWork.SuratRepository,
                    _unitOfWork.WargaRepository,
                    _unitOfWork.DesaRepository,
                    _unitOfWork.JenisSuratRepository,
                    _serviceProvider.GetService<ILogger<SuratData>>());

                // Mode pratinjau aktif SEJAK pengumpulan isian — bukan hanya saat PDF
                // dirender. Handler yang menulis ke database (mis. warga anak pada
                // Izin Ortu) membaca penanda ini dan menahan diri, sehingga pratinjau
                // tidak meninggalkan bekas pada data. Cakupannya AsyncLocal, jadi
                // jalur simpan/cetak tidak terpengaruh.
                string? path;
                string? penyebabPratinjau = null;
                using (PratinjauIsian.Pakai())
                {
                    // Mode Draft: isian yang belum lengkap dibiarkan apa adanya — justru
                    // itu gunanya pratinjau, melihat bagian mana yang masih kosong.
                    await _input.CollectDataAsync(suratData, ModeSimpan.Draft);
                    await suratData.EnsureDesaDataLoadedAsync(_unitOfWork.DesaRepository);

                    try
                    {
                        // Selama pembuatan PDF, kolom kosong tercetak sebagai
                        // titik-titik sehingga kerangka surat tetap tampil utuh.
                        // Generate di thread_pool agar UI tetap responsif.
                        var hasilPdf = await Task.Run(() => SuratPdfHelper.GeneratePdfAsync(
                            _serviceProvider, _appConfig, suratData, _logger, _templateName)).ConfigureAwait(true);
                        path = hasilPdf.Jalur;
                        penyebabPratinjau = hasilPdf.PesanGalat;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Gagal membuat PDF pratinjau surat {Template}", _templateName);
                        Pesan.Galat("Pratinjau gagal dibuat",
                            $"Dokumen contoh tidak bisa dibuat. Penyebabnya: {ex.Message}",
                            "pratinjau-surat");
                        return;
                    }
                }

                if (path == null)
                {
                    Pesan.Peringatan("Pratinjau belum tersedia",
                        $"Dokumen contoh untuk jenis {_templateName} belum bisa dibuat. "
                        + $"Penyebabnya: {penyebabPratinjau} "
                        + "Isian tetap bisa disimpan seperti biasa.",
                        "pratinjau-surat");
                    return;
                }

                string judul = JudulPratinjau(suratData.NamaJenis, _templateName, suratData.NomorSurat);

                if (_previewKembali == null)
                {
                    // Perakitan tanpa callback kembali (mis. uji): tetap tampilkan
                    // pratinjau sebagai halaman penuh seperti alur lama.
                    _navigation.Navigate(_previewFactory(judul, path, null));
                    return;
                }

                Pesan.Tutup(Pesan.FirstOrDefault(p => p.Kunci == "pratinjau-surat"));
                Pratinjau = _previewKembali(judul, path, TutupPratinjau);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Gagal menyiapkan pratinjau surat {Template}", _templateName);
                Pesan.Galat("Pratinjau gagal disiapkan",
                    $"Surat belum bisa dipratinjau. Penyebabnya: {ex.Message}", "pratinjau-surat");
            }
            finally
            {
                IsBusy = false;
            }
        }

        /// <summary>Batal pada pratinjau: kembali ke isian yang tidak berubah.</summary>
        private void TutupPratinjau()
        {
            Pratinjau = null;
            Pesan.Tampilkan(JenisPesanInline.Info, "Pratinjau ditutup",
                "Isian Anda masih utuh. Pratinjau tadi tidak disimpan ke register — "
                + "tekan Simpan bila suratnya sudah siap diterbitkan.",
                "pratinjau-surat");
        }

        private async Task SaveAsync()
        {
            if (_input == null || IsBusy) return;

            // Data desa masih contoh: surat resmi akan keluar dengan nama desa/pejabat
            // contoh. Beri kesempatan menghentikan penyimpanan lebih dulu.
            if (_peringatan != null)
            {
                string kegiatan = _isEditMode
                    ? "Perubahan surat ini akan disimpan dan dicetak ulang."
                    : "Surat ini akan disimpan dan dicetak.";

                if (!await _peringatan.BolehLanjutAsync(kegiatan, _messageService))
                {
                    await PeriksaPeringatanDataContohAsync();
                    return;
                }
            }

            IsBusy = true;
            try
            {
                if (_isEditMode)
                {
                    await SaveEditAsync();
                }
                else
                {
                    await SaveNewAsync(ModeSimpan.Aktif);
                }
            }
            catch (ValidationException ex)
            {
                Pesan.Peringatan("Isian surat belum lengkap", ex.Message, "simpan-surat");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Gagal menyimpan surat {Template}", _templateName);
                Pesan.Galat("Gagal menyimpan surat", $"Surat belum tersimpan. Penyebabnya: {ex.Message}",
                    "simpan-surat");
            }
            finally
            {
                IsBusy = false;
            }
        }

        /// <summary>
        /// Alur surat baru: kumpul → validasi sesuai mode (draft eksplisit) →
        /// insert atomik → generate PDF → pratinjau. Semua keputusan simpan
        /// di SuratSaveService; VM hanya menyiapkan objek dan menampilkan hasil.
        /// </summary>
        private async Task SaveNewAsync(ModeSimpan mode)
        {
            // Pastikan inisialisasi form (termasuk nomor otomatis) selesai lebih
            // dulu: Configure menjalankannya di latar supaya form cepat tampil.
            if (_tugasInisialisasi != null)
            {
                try { await _tugasInisialisasi; }
                catch (Exception ex) { _logger.LogError(ex, "Inisialisasi form surat gagal"); }
            }

            await EnsureNomorSuratAsync();

            var suratData = new SuratData(
                _unitOfWork.SuratRepository,
                _unitOfWork.WargaRepository,
                _unitOfWork.DesaRepository,
                _unitOfWork.JenisSuratRepository,
                _serviceProvider.GetService<ILogger<SuratData>>());

            var hasil = await _simpanService.SimpanBaruAsync(
                suratData,
                mode,
                s => _input!.CollectDataAsync(s, mode));

            await suratData.EnsureDesaDataLoadedAsync(_unitOfWork.DesaRepository);

            var pdfPath = await GeneratePdfAsync(suratData, hasil.ID_Surat);
            if (pdfPath != null)
            {
                _logger.LogInformation("PDF dibuat: {Path}", pdfPath);
                var preview = _previewFactory(
                    $"Surat {suratData.NamaJenis} — {suratData.NomorSurat}", pdfPath, hasil.ID_Surat);
                _navigation.Navigate(preview);
            }

            if (hasil.Status == "Draft")
            {
                Pesan.Sukses("Surat tersimpan",
                    $"Surat disimpan sebagai DRAFT (No. {suratData.NomorSurat}). " +
                    "Lengkapi datanya lewat klik kanan surat di Register → Edit.",
                    "simpan-surat");
            }
            else
            {
                Pesan.Sukses("Surat berhasil disimpan",
                    $"Surat bernomor {suratData.NomorSurat} sudah tersimpan, dan pratinjauannya dibuka.",
                    "simpan-surat");
            }
            SuratSaved?.Invoke(hasil.ID_Surat);

            // Tidak memanggil RequestClose di sini: saat form dipasang di content
            // host utama (bukan modal), navigasi ke pratinjau sudah mengganti konten.
            // RequestClose hanya dipakai jalur batal/penyimpanan draft.
        }

        /// <summary>
        /// Alur edit: muat baris yang ada → kumpul sesuai mode → UpdateAsync → PDF baru.
        /// Draft yang belum lengkap tetap tersimpan; yang sudah lengkap naik ke Aktif.
        /// </summary>
        private async Task SaveEditAsync()
        {
            var existing = await _unitOfWork.SuratRepository.GetByIdAsync(_editSuratId);
            if (existing == null)
            {
                Pesan.Galat("Surat tidak ditemukan",
                    $"Surat #{_editSuratId} mungkin sudah dihapus, jadi perubahannya tidak dapat disimpan.",
                    "simpan-surat");
                RequestClose?.Invoke();
                return;
            }

            var statusAsli = existing.Status;
            var wasDraft = string.Equals(statusAsli, "Draft", StringComparison.OrdinalIgnoreCase);
            var mode = wasDraft ? ModeSimpan.Draft : ModeSimpan.Aktif;

            try
            {
                var hasil = await _simpanService.PerbaruiAsync(existing, mode,
                    s => _input!.CollectDataAsync(s, mode));

                await existing.EnsureDesaDataLoadedAsync(_unitOfWork.DesaRepository);

                var pdfPath = await GeneratePdfAsync(existing, existing.ID_Surat);
                if (pdfPath != null)
                {
                    _logger.LogInformation("PDF hasil edit dibuat: {Path}", pdfPath);
                    var preview = _previewFactory(
                        $"Surat {existing.NamaJenis} — {existing.NomorSurat}", pdfPath, existing.ID_Surat);
                    _navigation.Navigate(preview);
                }

                Pesan.Sukses("Perubahan surat tersimpan",
                    $"Surat nomor {existing.NomorSurat} sudah diperbarui, dan pratinjauannya dibuka ulang.",
                    "simpan-surat");
                SuratSaved?.Invoke(existing.ID_Surat);
            }
            catch (ValidationException ex)
            {
                Pesan.Peringatan("Perubahan belum tersimpan",
                    ex.Message.Replace("Surat belum lengkap: ", "Lengkapi dulu isian berikut:\n").Replace("; ", "\n"),
                    "simpan-surat");
            }
            catch (InvalidOperationException ex)
            {
                Pesan.Galat("Gagal menyimpan perubahan",
                    "Perubahan surat tidak tersimpan di database. Coba ulangi sebentar lagi.",
                    "simpan-surat");
                _logger.LogError(ex, "Gagal update surat #{Id}", _editSuratId);
            }
        }

        /// <summary>
        /// Tombol Batal: bila pengguna sudah mulai mengisi data (NIK/Nama), tawarkan
        /// menyimpan sebagai DRAFT agar isian tidak hilang; surat baru default-nya Aktif
        /// hanya bila disimpan lewat tombol Simpan. Mode edit: Batal cukup menutup form.
        /// </summary>
        private async Task CancelAsync()
        {
            // Mode edit: tidak ada risiko kehilangan isian (data asli tetap di DB).
            if (_isEditMode)
            {
                RequestClose?.Invoke();
                return;
            }

            // Deteksi isian: NIK atau Nama sudah diisi pada form aktif.
            string? nik = null, nama = null;
            if (_input is BaseSuratInputViewModel baseVm)
            {
                nik = baseVm.Nik?.Trim();
                nama = baseVm.Nama?.Trim();
            }
            bool adaIsian = !string.IsNullOrWhiteSpace(nik) || !string.IsNullOrWhiteSpace(nama);

            if (!adaIsian)
            {
                RequestClose?.Invoke();
                return;
            }

            try
            {
                bool simpanDraft = await _messageService.ShowConfirmationAsync(
                    "Surat Belum Disimpan",
                    "Ada data yang sudah diisi (NIK/Nama).\n\n" +
                    "YA = simpan sebagai DRAFT (dilanjutkan nanti lewat klik kanan di Register → Edit)\n" +
                    "TIDAK = buang isian dan tutup form");

                if (simpanDraft)
                {
                    await SaveSuratAsDraftAsync();
                }
                else
                {
                    // Buang isian — tutup tanpa menyimpan.
                    RequestClose?.Invoke();
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Gagal pada alur batal/draft surat {Template}", _templateName);
                Pesan.Galat("Gagal menyimpan draft",
                    $"Isian surat tidak jadi disimpan sebagai draft. Penyebabnya: {ex.Message}",
                    "simpan-surat");
            }
        }

        /// <summary>
        /// Simpan isian saat ini sebagai surat DRAFT (boleh belum lengkap).
        /// Bila data ternyata sudah lengkap/valid, surat langsung dianggap Aktif.
        /// </summary>
        private async Task SaveSuratAsDraftAsync()
        {
            await SaveNewAsync(ModeSimpan.Draft);

            // Jalur batal/penyimpanan draft menutup form (paritas perilaku lama).
            RequestClose?.Invoke();
        }

        private async Task<string?> GeneratePdfAsync(SuratData suratData, int idSurat)
        {
            try
            {
                var hasilPdf = await SuratPdfHelper.GeneratePdfAsync(
                    _serviceProvider, _appConfig, suratData, _logger, _templateName);
                if (!hasilPdf.Berhasil)
                {
                    Pesan.Peringatan("Surat tersimpan, PDF gagal dibuat",
                        $"Jenis {_templateName} belum berhasil dibuatkan dokumennya. " +
                        $"Penyebabnya: {hasilPdf.PesanGalat}",
                        "pdf-surat");
                }
                return hasilPdf.Jalur;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Gagal membuat PDF untuk surat #{Id}", idSurat);
                Pesan.Peringatan("Surat tersimpan, PDF gagal dibuat",
                    $"Suratnya aman di register, hanya dokumen PDF-nya yang belum jadi. " +
                    $"Penyebabnya: {ex.Message}",
                    "pdf-surat");
                return null;
            }
        }
    }
}
