using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using SuDesApp.Data.Models;
using SuDesApp.Data.Repositories;
using SuDesApp.GeneratorPdf;
using SuDesApp.Utilities;
using SuDesApp.Wpf.Mvvm;
using SuDesApp.Wpf.Services;

namespace SuDesApp.Wpf.ViewModels
{
    /// <summary>
    /// Halaman buku SK / Peraturan (SK, Perdes, Perkades) — padanan
    /// KeputusanPeraturan (WinForms): data dari arsip Excel jenis keputusan,
    /// filter tahun, pencarian cepat, Tambah/Edit/Hapus, cetak PDF dan Batal.
    /// </summary>
    public class KeputusanViewModel : ObservableObject
    {
        private readonly IArsipKeputusanRepository _repository;
        private readonly IDesaRepository _desaRepository;
        private readonly NavigationService _navigation;
        private readonly IMessageService _messageService;
        private readonly Func<string, DataKeputusan?, DataKeputusan?, InputKeputusanViewModel> _inputFactory;
        private readonly Func<string, string, Action?, PdfPreviewViewModel> _previewFactory;
        private readonly ILogger<KeputusanViewModel> _logger;
        private readonly SuDesApp.Services.PenjagaLisensi? _penjaga;

        private string _jenisKeputusan = "SK";
        private string? _selectedTahun;
        private KeputusanRow? _selectedRow;
        private bool _isLoading;
        private string _searchText = string.Empty;
        private string _statusInfo = string.Empty;
        private int _totalJenisCount;
        private int _tampilCount;
        private int _jumlahLampiranTersedia;
        private int _tahunTerbaru;
        private List<DataKeputusan> _semua = new();

        /// <summary>Baris arsip untuk jenis yang sedang aktif — dihitung sekali per muat.</summary>
        private List<DataKeputusan> _jenisRows = new();

        public int TotalJenisCount
        {
            get => _totalJenisCount;
            private set
            {
                if (!SetProperty(ref _totalJenisCount, value)) return;
                OnPropertyChanged(nameof(EmptyStateJudul));
                OnPropertyChanged(nameof(EmptyStatePesan));
                OnPropertyChanged(nameof(ArsipMasihKosong));
                OnPropertyChanged(nameof(FilterTidakMenemukan));
            }
        }

        public int TampilCount
        {
            get => _tampilCount;
            private set => SetProperty(ref _tampilCount, value);
        }

        /// <summary>Jumlah baris yang berkas lampirannya benar-benar ada di folder arsip.</summary>
        public int JumlahLampiranTersedia
        {
            get => _jumlahLampiranTersedia;
            private set => SetProperty(ref _jumlahLampiranTersedia, value);
        }

        public int TahunTerbaru
        {
            get => _tahunTerbaru;
            private set
            {
                if (SetProperty(ref _tahunTerbaru, value))
                {
                    OnPropertyChanged(nameof(TahunTerbaruLabel));
                }
            }
        }

        /// <summary>Tahun terbaru sebagai teks ("—" bila belum ada data).</summary>
        public string TahunTerbaruLabel => TahunTerbaru == 0 ? "—" : TahunTerbaru.ToString();

        /// <summary>True bila ada baris yang tampil (kontrol pesan "tidak ada data").</summary>
        public bool HasRows => Rows.Count > 0;

        public KeputusanViewModel(
            IArsipKeputusanRepository repository,
            IDesaRepository desaRepository,
            NavigationService navigation,
            IMessageService messageService,
            Func<string, DataKeputusan?, DataKeputusan?, InputKeputusanViewModel> inputFactory,
            Func<string, string, Action?, PdfPreviewViewModel> previewFactory,
            ILogger<KeputusanViewModel> logger,
            SuDesApp.Services.PenjagaLisensi? penjaga = null)
        {
            _repository = repository ?? throw new ArgumentNullException(nameof(repository));
            _desaRepository = desaRepository ?? throw new ArgumentNullException(nameof(desaRepository));
            _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
            _messageService = messageService ?? throw new ArgumentNullException(nameof(messageService));
            _inputFactory = inputFactory ?? throw new ArgumentNullException(nameof(inputFactory));
            _previewFactory = previewFactory ?? throw new ArgumentNullException(nameof(previewFactory));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _penjaga = penjaga;

            SetSkCommand = new AsyncRelayCommand(() => SetJenisAsync("SK"));
            SetPerdesCommand = new AsyncRelayCommand(() => SetJenisAsync("PERDES"));
            SetPerkadesCommand = new AsyncRelayCommand(() => SetJenisAsync("PERKADES"));
            TambahCommand = new AsyncRelayCommand(AddAsync);
            EditCommand = new AsyncRelayCommand(EditAsync, () => SelectedRow != null);
            SalinCommand = new AsyncRelayCommand(SalinAsync, () => SelectedRow != null);
            HapusCommand = new AsyncRelayCommand(HapusAsync, () => SelectedRow != null);
            CetakCommand = new AsyncRelayCommand(CetakAsync, () => SelectedTahun != null);
            SegarkanCommand = new AsyncRelayCommand(() => LoadAsync());
            BukaContohPerdesCommand = new AsyncRelayCommand<ContohPerdesDokumen?>(BukaContohPerdesAsync, _ => !IsLoading);
            BukaLampiranCommand = new AsyncRelayCommand<KeputusanRow?>(BukaLampiranAsync);
            BatalCommand = new RelayCommand(() => _navigation.ShowDefault());
            BersihkanFilterCommand = new RelayCommand(BersihkanFilter);
        }

        /// <summary>Contoh Perdes bawaan yang bisa dijadikan isian awal formulir PERDES.</summary>
        public ObservableCollection<ContohPerdesDokumen> ContohPerdes { get; } =
            new(ContohPerdesCatalog.Semua);

        /// <summary>Buka satu contoh Perdes di formulir Buku Perdes (tab aktif).</summary>
        public AsyncRelayCommand<ContohPerdesDokumen?> BukaContohPerdesCommand { get; }

        /// <summary>Membuka berkas lampiran baris yang diklik; memberi peringatan bila hilang.</summary>
        public AsyncRelayCommand<KeputusanRow?> BukaLampiranCommand { get; }

        /// <summary>Dipancarkan setiap jenis arsip aktif berubah agar sidebar/judul mengikuti tab.</summary>
        public event Action<string>? JenisBerubah;

        /// <summary>Jenis arsip yang sedang dibuka; satu sumber untuk judul, tab, dan keadaan kosong.</summary>
        public string JenisKeputusan
        {
            get => _jenisKeputusan;
            private set
            {
                if (!SetProperty(ref _jenisKeputusan, value)) return;
                OnPropertyChanged(nameof(HeaderTitle));
                OnPropertyChanged(nameof(EmptyStateJudul));
                OnPropertyChanged(nameof(EmptyStatePesan));
                OnPropertyChanged(nameof(ArsipMasihKosong));
                OnPropertyChanged(nameof(FilterTidakMenemukan));
            }
        }

        public string HeaderTitle => JenisKeputusan switch
        {
            "SK" => "SK / KEPUTUSAN",
            "PERDES" => "PERDES",
            _ => "PERKADES"
        };

        /// <summary>Judul keadaan kosong: bedakan arsip yang memang kosong dari filter tanpa hasil.</summary>
        public string EmptyStateJudul => TotalJenisCount > 0
            ? "Tidak ada data yang cocok"
            : JenisKeputusan switch
            {
                "SK" => "Belum ada data keputusan",
                "PERDES" => "Belum ada data Peraturan Desa",
                _ => "Belum ada data Peraturan Kepala Desa"
            };

        /// <summary>
        /// Pesan keadaan kosong. Menyuruh mengubah filter hanya benar bila arsip
        /// memang sudah berisi; arsip yang masih kosong harus mengajak menambah,
        /// bukan membuat pengguna mengganti kata kunci yang tidak pernah ada.
        /// </summary>
        public string EmptyStatePesan => TotalJenisCount > 0
            ? "Kata kunci atau tahun yang dipilih tidak menemukan data. Bersihkan filter untuk melihat seluruh arsip."
            : $"Arsip {LabelJenisKosong} masih kosong. Klik Tambah untuk mencatat data pertama — nomor, tanggal, tentang, dan keterangan wajib diisi.";

        /// <summary>Arsip jenis aktif belum punya satu baris pun (aksi: Tambah).</summary>
        public bool ArsipMasihKosong => TotalJenisCount == 0;

        /// <summary>Arsip berisi, tetapi filter tidak menyisakan baris (aksi: Bersihkan filter).</summary>
        public bool FilterTidakMenemukan => TotalJenisCount > 0;

        private string LabelJenisKosong => JenisKeputusan switch
        {
            "SK" => "Surat Keputusan",
            "PERDES" => "Peraturan Desa",
            _ => "Peraturan Kepala Desa"
        };

        public ObservableCollection<string> TahunOptions { get; } = new();

        /// <summary>
        /// Baris yang tampil di grid. Diganti sebagai satu koleksi utuh setiap kali
        /// filter berubah: DataGrid cukup sekali menyusun ulang (dan tetap
        /// tervirtualisasi), bukan menerima ribuan notifikasi baris satu per satu.
        /// </summary>
        private ObservableCollection<KeputusanRow> _rows = new();
        public ObservableCollection<KeputusanRow> Rows
        {
            get => _rows;
            private set => SetProperty(ref _rows, value);
        }

        /// <summary>Kata kunci pencarian (nomor, tentang, keterangan, tahun).</summary>
        public string SearchText
        {
            get => _searchText;
            set
            {
                if (SetProperty(ref _searchText, value ?? string.Empty))
                {
                    FilterRows();
                }
            }
        }

        /// <summary>Info jumlah baris yang tampil vs total arsip jenis ini.</summary>
        public string StatusInfo
        {
            get => _statusInfo;
            private set => SetProperty(ref _statusInfo, value);
        }

        public string? SelectedTahun
        {
            get => _selectedTahun;
            set
            {
                if (SetProperty(ref _selectedTahun, value))
                {
                    FilterRows();
                    ((AsyncRelayCommand)CetakCommand).RaiseCanExecuteChanged();
                }
            }
        }

        public KeputusanRow? SelectedRow
        {
            get => _selectedRow;
            set
            {
                if (SetProperty(ref _selectedRow, value))
                {
                    ((AsyncRelayCommand)EditCommand).RaiseCanExecuteChanged();
                    ((AsyncRelayCommand)SalinCommand).RaiseCanExecuteChanged();
                    ((AsyncRelayCommand)HapusCommand).RaiseCanExecuteChanged();
                }
            }
        }

        public bool IsLoading
        {
            get => _isLoading;
            private set => SetProperty(ref _isLoading, value);
        }

        public AsyncRelayCommand SetSkCommand { get; }
        public AsyncRelayCommand SetPerdesCommand { get; }
        public AsyncRelayCommand SetPerkadesCommand { get; }
        public AsyncRelayCommand TambahCommand { get; }
        public AsyncRelayCommand EditCommand { get; }
        public AsyncRelayCommand SalinCommand { get; }
        public AsyncRelayCommand HapusCommand { get; }
        public AsyncRelayCommand CetakCommand { get; }
        public AsyncRelayCommand SegarkanCommand { get; }
        public RelayCommand BatalCommand { get; }

        /// <summary>Kembalikan pencarian dan filter tahun ke keadaan awal.</summary>
        public RelayCommand BersihkanFilterCommand { get; }

        /// <summary>Inisialisasi awal (dipanggil factory navigasi). Jenis: SK / PERDES / PERKADES.</summary>
        public async Task SetJenisAsync(string jenisKeputusan)
        {
            JenisKeputusan = (jenisKeputusan ?? "SK").ToUpperInvariant();

            // Umumkan juga saat jenisnya sama: halaman bisa dibuka langsung lewat
            // rute/menu, dan sidebar harus menandai tab yang benar.
            JenisBerubah?.Invoke(JenisKeputusan);

            // Pindah tab SK/PERDES/PERKADES tidak perlu membaca ulang seluruh tabel:
            // ketiga jenisnya satu tabel, jadi data yang sudah dimuat dipakai lagi.
            await LoadAsync(muatUlangData: false);
        }

        /// <summary>
        /// Buka satu contoh Perdes bawaan di formulir Buku Perdes. Isi contoh
        /// dimuat sebagai halaman naskah yang dapat disunting; berkas contoh asli
        /// tidak pernah diubah. Nomor dan tanggal tetap diisi saat pratinjau/simpan
        /// dari kolom formulir, sehingga naskah yang terbit tidak membawa nomor
        /// atau tanggal contoh.
        /// </summary>
        private async Task BukaContohPerdesAsync(ContohPerdesDokumen? contoh)
        {
            if (contoh == null) return;
            if (!contoh.BerkasAda)
            {
                await _messageService.ShowWarningAsync(
                    "Berkas contoh Perdes tidak ditemukan. Jalankan pembaruan atau instal ulang aplikasi.");
                return;
            }

            if (JenisKeputusan != "PERDES")
            {
                await SetJenisAsync("PERDES");
            }

            var prefill = new DataKeputusan
            {
                JenisKeputusan = "PERDES",
                Nomor = contoh.Nomor,
                Tanggal = DateTime.Today,
                Tentang = contoh.Tentang,
                Keterangan = contoh.Keterangan
            };

            await BukaFormulirAsync(null, prefill, naskahContoh: contoh.Kunci);
        }

        /// <summary>Membuka lampiran baris; berkas hilang tetap bisa diklik agar alasannya jelas.</summary>
        private async Task BukaLampiranAsync(KeputusanRow? row)
        {
            row ??= SelectedRow;
            if (row == null || !row.PunyaLampiran) return;

            try
            {
                string? fullPath = _repository.ResolveWordFullPath(row.FileWord);
                if (fullPath == null)
                {
                    if (await _messageService.ShowConfirmationAsync(
                        "Berkas Lampiran Hilang",
                        $"Berkas '{row.FileWord}' tercatat di arsip, tetapi tidak ditemukan di folder penyimpanan.\n\n" +
                        "Data tetap aman. Buka formulir Edit untuk memilih berkas pengganti?"))
                    {
                        await BukaFormulirAsync(row.Data, null);
                    }
                    return;
                }

                System.Diagnostics.Process.Start(
                    new System.Diagnostics.ProcessStartInfo(fullPath) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Gagal membuka lampiran keputusan {Berkas}", row.FileWord);
                await _messageService.ShowErrorAsync("Gagal membuka berkas lampiran: " + ex.Message);
            }
        }

        /// <param name="muatUlangData">
        /// True untuk membaca ulang seluruh arsip dari database (muat pertama,
        /// tombol Segarkan, dan setelah simpan/hapus). False untuk memakai data
        /// yang sudah ada di memori — mis. saat berpindah tab SK/PERDES/PERKADES.
        /// </param>
        public async Task LoadAsync(bool muatUlangData = true)
        {
            try
            {
                IsLoading = true;

                if (muatUlangData || _semua.Count == 0)
                {
                    _semua = await _repository.GetAllAsync() ?? new List<DataKeputusan>();
                }

                // Sekali jalan saja: baris untuk jenis aktif, lalu dipakai ulang oleh
                // FilterRows saat tahun/pencarian berubah (tidak difilter dua kali).
                _jenisRows = _semua
                    .Where(k => k.JenisKeputusan.Equals(JenisKeputusan, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                var years = _jenisRows
                    .Select(k => k.Tanggal.Year)
                    .Distinct()
                    .OrderByDescending(y => y)
                    .Select(y => y.ToString())
                    .ToList();

                TahunOptions.Clear();
                TahunOptions.Add("Semua Tahun"); // Add "All Years" option
                foreach (var year in years) TahunOptions.Add(year);

                TotalJenisCount = _jenisRows.Count;
                TahunTerbaru = years.Count > 0 && int.TryParse(years[0], out int lastYear) ? lastYear : 0;
                SelectedTahun = "Semua Tahun"; // Default to show all
                FilterRows();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Gagal memuat arsip keputusan {Jenis}", JenisKeputusan);
                await _messageService.ShowErrorAsync("Gagal memuat arsip: " + ex.Message);
            }
            finally
            {
                IsLoading = false;
            }
        }

        private void FilterRows()
        {
            bool isAllYears = SelectedTahun == "Semua Tahun";
            int.TryParse(SelectedTahun, out int selectedYear);

            // Pencarian cepat: cocokkan di nomor/tentang/keterangan/tanggal (case-insensitive).
            string? q = string.IsNullOrWhiteSpace(SearchText) ? null : SearchText.Trim();

            var jenisRows = _jenisRows;

            var filtered = jenisRows
                .Where(k => (isAllYears || selectedYear == 0 || k.Tanggal.Year == selectedYear) &&
                            (q == null ||
                             k.Nomor.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                             k.Tentang.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                             k.Keterangan.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                             k.Tanggal.ToString("dd-MM-yyyy").Contains(q, StringComparison.OrdinalIgnoreCase) ||
                             k.Tanggal.Year.ToString().Contains(q, StringComparison.OrdinalIgnoreCase)))
                .OrderByDescending(k => k.Tanggal)
                .ToList();

            var baris = new List<KeputusanRow>(filtered.Count);
            int no = 1;
            foreach (var item in filtered)
            {
                bool berkasTersedia = _repository.ResolveWordFullPath(item.FileWord) != null;
                baris.Add(new KeputusanRow(item, no++, berkasTersedia));
            }
            Rows = new ObservableCollection<KeputusanRow>(baris);

            TampilCount = baris.Count;
            // KPI menghitung berkas yang benar-benar bisa dibuka, bukan nama
            // berkas yang tercatat tetapi sudah hilang dari folder arsip.
            JumlahLampiranTersedia = baris.Count(k => k.BerkasTersedia);
            OnPropertyChanged(nameof(HasRows));
            UpdateStatusInfo(jenisRows.Count, baris.Count);
        }

        private void BersihkanFilter()
        {
            SearchText = string.Empty;

            if (TahunOptions.Contains("Semua Tahun"))
            {
                SelectedTahun = "Semua Tahun";
            }
        }

        private void UpdateStatusInfo(int totalJenis, int tampil)
        {
            StatusInfo = tampil == totalJenis
                ? $"Menampilkan {tampil} data."
                : $"Menampilkan {tampil} dari {totalJenis} data.";
        }

        private Task AddAsync() => BukaFormulirAsync(null, null);

        /// <summary>
        /// Buka formulir input/edit SK/Peraturan sebagai halaman di area konten utama.
        /// Setelah tersimpan (atau dibatalkan) halaman kembali ke daftar arsip.
        /// </summary>
        private async Task BukaFormulirAsync(
            DataKeputusan? editData, DataKeputusan? prefill, string? naskahContoh = null)
        {
            try
            {
                var vm = _inputFactory(JenisKeputusan, editData, prefill);
                if (!string.IsNullOrWhiteSpace(naskahContoh))
                {
                    await vm.GunakanNaskahContohAsync(naskahContoh).ConfigureAwait(true);
                }
                vm.Tersimpan += () => _ = LoadAsync();
                vm.RequestClose += () => _navigation.Navigate(this);
                _navigation.Navigate(vm);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Gagal membuka formulir input keputusan {Jenis}", JenisKeputusan);
                await _messageService.ShowErrorAsync("Gagal membuka formulir input: " + ex.Message);
            }
        }

        private async Task SalinAsync()
        {
            if (SelectedRow == null) return;
            var salinan = new DataKeputusan
            {
                JenisKeputusan = SelectedRow.Data.JenisKeputusan,
                Nomor = SelectedRow.Data.Nomor,
                Tanggal = SelectedRow.Data.Tanggal,
                Tentang = SelectedRow.Data.Tentang,
                Keterangan = SelectedRow.Data.Keterangan,
                // PERDES: PDF sumber dipakai untuk menyalin halaman naskah ke
                // formulir; SK/PERKADES mengabaikan nilai ini (MuatNaskahAwal
                // hanya membacanya untuk PERDES) dan berkas tidak ikut tersalin.
                FileWord = SelectedRow.Data.FileWord
            };
            await BukaFormulirAsync(null, salinan);
        }

        private Task EditAsync() =>
            SelectedRow == null ? Task.CompletedTask : BukaFormulirAsync(SelectedRow.Data, null);

        private async Task HapusAsync()
        {
            if (SelectedRow == null) return;
            var infoFile = string.IsNullOrWhiteSpace(SelectedRow.FileWord)
                ? string.Empty
                : "\n\nBerkas lampiran terkait di folder penyimpanan juga akan dihapus.";
            bool confirmed = await _messageService.ShowConfirmationAsync(
                "Konfirmasi Hapus",
                $"Yakin ingin menghapus Nomor '{SelectedRow.Nomor}'?{infoFile}");
            if (!confirmed) return;

            try
            {
                await _repository.DeleteAsync(SelectedRow.IdBaris);
                await LoadAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Gagal menghapus arsip keputusan");
                await _messageService.ShowErrorAsync("Gagal menghapus data: " + ex.Message);
            }
        }

        private async Task CetakAsync()
        {
            if (_penjaga is { CetakTerkunci: true })
            {
                await _messageService.ShowInfoAsync(
                    SuDesApp.Services.PenjagaLisensi.PesanCetakTerkunci);
                return;
            }

            // Filter "Semua Tahun" (bukan angka) berarti cetak seluruh tahun untuk jenis ini.
            int? year = int.TryParse(SelectedTahun, out int parsedYear) ? parsedYear : null;

            try
            {
                var desaData = await _desaRepository.GetInfoDesaAsync() ?? new DesaData();
                var dataToPrint = _semua
                    .Where(k => k.JenisKeputusan.Equals(JenisKeputusan, StringComparison.OrdinalIgnoreCase) &&
                                (!year.HasValue || k.Tanggal.Year == year.Value))
                    .OrderByDescending(k => k.Tanggal)
                    .ToList();
                if (dataToPrint.Count == 0)
                {
                    await _messageService.ShowWarningAsync("Tidak ada data untuk dicetak.");
                    return;
                }

                var generator = new KeputusanPeraturanGenerator(desaData);
                using var stream = new MemoryStream();
                generator.GenerateKeputusanPdf(stream, dataToPrint, JenisKeputusan, year);

                string tahunLabel = year?.ToString() ?? "SemuaTahun";
                string tempPath = await PratinjauPdf
                    .SimpanAsync((string?)null, stream.ToArray(), $"Arsip_{JenisKeputusan}_{tahunLabel}")
                    .ConfigureAwait(true);

                string judul = $"{HeaderTitle} {year?.ToString() ?? "Semua Tahun"}";
                _navigation.Navigate(_previewFactory(judul, tempPath, () => _navigation.Navigate(this)));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Gagal mencetak PDF keputusan");
                await _messageService.ShowErrorAsync("Gagal mencetak PDF: " + ex.Message);
            }
        }

    }
}
