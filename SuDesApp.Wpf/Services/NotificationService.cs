using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.Logging;
using SuDesApp.Configuration;
using SuDesApp.Wpf.Mvvm;

namespace SuDesApp.Wpf.Services
{
    /// <summary>
    /// Satu tombol tindakan pada notifikasi lonceng (mis. "Instal Sekarang" /
    /// "Instal Saat Keluar" untuk pembaruan yang sudah terunduh). Teksnya pendek
    /// dan tindakannya sudah disiapkan pengirim notifikasi; flyout cukup
    /// menjalankannya — tidak ada logika bisnis di lapisan tampilan.
    /// </summary>
    public sealed class NotificationAction
    {
        public NotificationAction(string text, Action execute, bool primary = false)
        {
            Text = text ?? string.Empty;
            Execute = execute ?? throw new ArgumentNullException(nameof(execute));
            Primary = primary;
        }

        public string Text { get; }

        public Action Execute { get; }

        /// <summary>Benar untuk tindakan utama (disorot) — mis. "Instal Sekarang".</summary>
        public bool Primary { get; }
    }

    /// <summary>Jenis notifikasi — menentukan ikon &amp; warna aksen pada popup.</summary>
    public enum NotificationType
    {
        Info,
        Success,
        Warning,
        Error
    }

    /// <summary>Satu item notifikasi pada popup lonceng.</summary>
    public class NotificationItem : ObservableObject
    {
        private bool _isRead;

        public NotificationType Type { get; }
        public string Icon { get; }
        public string Title { get; }
        public string Message { get; }
        public DateTime CreatedAt { get; }

        /// <summary>
        /// Kunci halaman tujuan bila notifikasi diklik (mis. "pembaruan").
        /// Kosong = tidak bisa diklik untuk navigasi.
        /// Dipetakan oleh MainWindowViewModel.BukaTujuanNotifikasiAsync.
        /// </summary>
        public string TujuanMenu { get; }

        /// <summary>True bila mengklik notifikasi ini membuka halaman terkait.</summary>
        public bool BisaDiklik => !string.IsNullOrEmpty(TujuanMenu);

        public bool IsRead
        {
            get => _isRead;
            set
            {
                if (!SetProperty(ref _isRead, value)) return;

                OnPropertyChanged(nameof(StatusAksesibel));
                OnPropertyChanged(nameof(NamaAksesibel));
            }
        }

        /// <summary>Jenis notifikasi untuk diucapkan pembaca layar.</summary>
        public string JenisAksesibel => Type switch
        {
            NotificationType.Success => "Berhasil",
            NotificationType.Warning => "Peringatan",
            NotificationType.Error => "Kesalahan",
            _ => "Informasi"
        };

        /// <summary>Status baca untuk <c>AutomationProperties.ItemStatus</c>.</summary>
        public string StatusAksesibel => IsRead ? "Sudah dibaca" : "Belum dibaca";

        /// <summary>
        /// Nama satu baris yang dibaca pembaca layar: jenis, judul, waktu, dan
        /// status baca. Isi pesan tetap di <c>HelpText</c> agar tidak terlalu panjang.
        /// </summary>
        public string NamaAksesibel =>
            $"{JenisAksesibel}, {Title}, {TimeDisplay}, {StatusAksesibel}";

        public string TimeDisplay
        {
            get
            {
                var elapsed = DateTime.Now - CreatedAt;
                if (elapsed.TotalMinutes < 1) return "baru saja";
                if (elapsed.TotalMinutes < 60) return $"{(int)elapsed.TotalMinutes} mnt lalu";
                if (elapsed.TotalHours < 24) return $"{(int)elapsed.TotalHours} jam lalu";
                return CreatedAt.ToString("dd/MM/yyyy HH:mm");
            }
        }

        private IReadOnlyList<string>? _messageLines;

        /// <summary>
        /// Pesan terpecah per baris — dirender sebagai baris terpisah (multi-line)
        /// tanpa ScrollViewer di dalam item.
        /// </summary>
        public IReadOnlyList<string> MessageLines =>
            _messageLines ??= (Message ?? string.Empty)
                .Replace("\r\n", "\n")
                .Split('\n')
                .SkipWhile(l => l.Trim().Length == 0)
                .ToArray();

        /// <summary>
        /// Tombol tindakan yang tampil di bawah pesan (boleh kosong). Dipakai
        /// notifikasi pembaruan siap pasang untuk menawarkan "Instal Sekarang"
        /// atau "Instal Saat Keluar" langsung dari lonceng.
        /// </summary>
        public IReadOnlyList<NotificationAction> Actions { get; }

        /// <summary>True bila notifikasi ini memiliki tombol tindakan.</summary>
        public bool HasActions => Actions.Count > 0;

        public NotificationItem(
            NotificationType type,
            string title,
            string message,
            string? tujuanMenu = null,
            IReadOnlyList<NotificationAction>? actions = null,
            DateTime? createdAt = null)
        {
            Type = type;
            Title = title;
            Message = message;
            // Waktu asli dipertahankan saat riwayat dimuat ulang (bukan waktu buka aplikasi).
            CreatedAt = createdAt ?? DateTime.Now;
            IsRead = false;
            TujuanMenu = tujuanMenu ?? string.Empty;
            Actions = actions ?? Array.Empty<NotificationAction>();

            Icon = type switch
            {
                NotificationType.Success => "\u2714",   // ✔
                NotificationType.Warning => "\u26A0",   // ⚠
                NotificationType.Error => "\u2715",     // ✕
                _ => "\u2139"                            // ℹ
            };
        }

        /// <summary>Segarkan tampilan waktu relatif (dipanggil timer layanan).</summary>
        public void SegarkanWaktu()
        {
            OnPropertyChanged(nameof(TimeDisplay));
            OnPropertyChanged(nameof(NamaAksesibel));
        }
    }

    /// <summary>
    /// Pusat notifikasi in-app (ikon lonceng pada status bar, ala Visual Studio):
    /// modul lain cukup memanggil Add/Info/Success/Warning/Error untuk mengirim
    /// pemberitahuan; badge angka pada lonceng = jumlah notifikasi belum dibaca.
    /// </summary>
    public class NotificationService : ObservableObject, IDisposable
    {
        private const int _maxItems = 50;

        private readonly ILogger<NotificationService> _logger;
        private readonly RiwayatNotifikasiStore? _riwayat;
        private bool _disposed;

        /// <param name="riwayat">
        /// Penyimpanan riwayat lintas sesi. Null (mis. di uji lama) = riwayat hanya
        /// di memori seperti sebelumnya.
        /// </param>
        public NotificationService(
            ILogger<NotificationService> logger,
            RiwayatNotifikasiStore? riwayat = null)
        {
            _logger = logger;
            _riwayat = riwayat;
            MuatRiwayat();
        }

        /// <summary>
        /// Sakelar fitur: notifikasi yang halaman tujuannya termasuk fitur yang
        /// dimatikan (KonfigurasiFitur) tidak ditampilkan di lonceng. Ini menutup
        /// dua lubang sekaligus: entri riwayat LAMA yang terpersisten sebelum
        /// fiturnya dimatikan (MuatRiwayat), dan penambahan saat jalan dari
        /// pengirim yang lupa menghentikan diri sendiri (Add). Mengklik baris
        /// semacam itu memang no-op — gerbang rute di MainWindowViewModel.Show*Async
        /// sudah tertutup — jadi menampilkannya hanya membuat baris mati dan
        /// badge belum-dibaca berbohong. Berkas riwayat tidak ditulis ulang:
        /// bila sakelar dinyalakan kembali, entri muncul lagi pada muatan berikut.
        /// </summary>
        private static bool TujuanFiturNonaktif(string? tujuanMenu) => tujuanMenu switch
        {
            // IDM — pengirim: PemantauIdmBaru (dihentikan di startup).
            PemantauIdmBaru.TujuanMenu => !KonfigurasiFitur.IdmAktif,
            // Sinkron Android — pengirim: kabar impor otomatis
            // (MainWindowViewModel.Android); penghentinya ikut PemantauAndroidLatar.
            "sinkron-android" => !KonfigurasiFitur.SinkronAndroidAktif,
            // Lisensi — halaman Langganan dibekukan; tidak ada pengirim aktif tersisa.
            "langganan" => !KonfigurasiFitur.LisensiAktif,
            _ => false,
        };

        /// <summary>
        /// Isi lonceng dari sesi sebelumnya. Status belum-dibaca ikut dipulihkan
        /// supaya badge tidak berbohong setelah aplikasi dibuka lagi.
        /// </summary>
        private void MuatRiwayat()
        {
            if (_riwayat == null) return;

            try
            {
                foreach (var item in _riwayat.Muat())
                {
                    if (Items.Count >= _maxItems) break;

                    // Sakelar fitur: entri lama dengan tujuan fitur nonaktif
                    // tidak ikut dimuat ke lonceng (lihat TujuanFiturNonaktif).
                    if (TujuanFiturNonaktif(item.TujuanMenu)) continue;

                    Items.Add(item);
                }

                SegarkanUnread();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Riwayat notifikasi gagal dimuat.");
            }
        }

        /// <summary>Simpan keadaan terkini; kegagalan penyimpanan tidak boleh mengganggu UI.</summary>
        private void SimpanRiwayat()
        {
            if (_riwayat == null) return;

            try
            {
                // Tombol tindakan adalah closure sesi ini dan tidak bisa dibuat
                // ulang dari JSON. Menyimpannya tanpa tombol menghasilkan baris
                // "Pembaruan siap dipasang" yang tidak bisa memasang apa pun;
                // lebih baik notifikasi bertombol tidak masuk riwayat sama sekali.
                _riwayat.Simpan(Items.Where(i => !i.HasActions));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Riwayat notifikasi gagal disimpan.");
            }
        }

        /// <summary>Daftar notifikasi (terbaru di atas), dibatasi <c>_maxItems</c>.</summary>
        public ObservableCollection<NotificationItem> Items { get; } = new();

        /// <summary>
        /// Dibangkitkan setiap ada notifikasi baru (di UI thread) membawa itemnya —
        /// dipakai MainWindow untuk menganimasikan lonceng berayun dan menampilkan
        /// toast untuk jenis Warning/Error.
        /// </summary>
        public event EventHandler<NotificationItem>? NotificationAdded;

        private int _unreadCount;

        /// <summary>Jumlah notifikasi yang belum dibaca — angka pada badge lonceng.</summary>
        public int UnreadCount
        {
            get => _unreadCount;
            private set
            {
                if (SetProperty(ref _unreadCount, value))
                {
                    OnPropertyChanged(nameof(HasUnread));
                    OnPropertyChanged(nameof(UnreadCountText));
                    OnPropertyChanged(nameof(NamaAksesibelLonceng));
                }
            }
        }

        /// <summary>
        /// Satu-satunya tempat menghitung badge. Daftar dibatasi 50 item, jadi
        /// pemindaian penuh jauh lebih murah daripada menjaga penambahan dan
        /// pengurangan manual di setiap operasi.
        /// </summary>
        private void SegarkanUnread()
        {
            UnreadCount = Items.Count(i => !i.IsRead);

            if (Items.Count == 0) _timerWaktu?.Stop();
            else PastikanTimerWaktu();
        }

        /// <summary>
        /// Nama aksesibel lonceng untuk pembaca layar. Angka belum-dibaca ikut
        /// diucapkan supaya pengguna tahu keadaannya tanpa harus membuka flyout.
        /// </summary>
        public string NamaAksesibelLonceng => UnreadCount switch
        {
            <= 0 => "Notifikasi, tidak ada yang belum dibaca",
            1 => "Notifikasi, 1 belum dibaca",
            _ => $"Notifikasi, {UnreadCount} belum dibaca"
        };

        public bool HasUnread => UnreadCount > 0;

        /// <summary>Teks badge: kosong bila tidak ada, angka bila ada (99+ bila lebih).</summary>
        public string UnreadCountText => UnreadCount > 99 ? "99+" : UnreadCount > 0 ? UnreadCount.ToString() : "";

        private DispatcherTimer? _timerWaktu;

        /// <summary>
        /// Timer 30 detik yang menyegarkan waktu relatif ("baru saja", "5 mnt lalu")
        /// pada seluruh item — tanpa ini teks waktu membeku pada nilai saat dibuat.
        /// Berhenti sendiri saat daftar kosong.
        /// </summary>
        private void PastikanTimerWaktu()
        {
            if (_timerWaktu != null)
            {
                if (!_timerWaktu.IsEnabled) _timerWaktu.Start();
                return;
            }

            _timerWaktu = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
            _timerWaktu.Tick += (_, _) =>
            {
                foreach (var item in Items)
                {
                    item.SegarkanWaktu();
                }

                if (Items.Count == 0) _timerWaktu.Stop();
            };
            _timerWaktu.Start();
        }

        /// <summary>
        /// Tambah notifikasi baru ke puncak daftar. Aman dipanggil dari thread
        /// mana pun (polling WA, auto-proses) — pekerjaan UI dijadwalkan dengan
        /// BeginInvoke sehingga pemanggil tidak pernah menunggu UI (ringan).
        /// <paramref name="tujuanMenu"/> opsional: kunci halaman yang dibuka saat
        /// notifikasi diklik (lihat MainWindowViewModel.BukaTujuanNotifikasiAsync).
        /// </summary>
        public void Add(
            NotificationType type,
            string title,
            string message,
            string? tujuanMenu = null,
            IReadOnlyList<NotificationAction>? actions = null)
        {
            // Sakelar fitur: tolak di sumber — lonceng tidak boleh menerima
            // notifikasi yang halamannya sedang dimatikan (lihat TujuanFiturNonaktif).
            if (TujuanFiturNonaktif(tujuanMenu))
            {
                _logger.LogDebug(
                    "Notifikasi '{Title}' tidak ditampilkan — fitur tujuannya dinonaktifkan (KonfigurasiFitur).",
                    title);
                return;
            }

            var item = new NotificationItem(type, title, message, tujuanMenu, actions);
            JalankanDiUtasUi(() => AddCore(item), tunggu: false);

            // Log di luar antrean UI: I/O log tidak ikut membebani UI thread.
            // Isi notifikasi bisa memuat nama warga, jadi cukup jenisnya —
            // isinya sudah tampil di lonceng aplikasi.
            _logger.LogDebug("Notifikasi {Type} ditambahkan.", type);
        }

        private void AddCore(NotificationItem item)
        {
            Items.Insert(0, item);
            if (Items.Count > _maxItems)
            {
                Items.RemoveAt(Items.Count - 1);
            }

            SegarkanUnread();
            SimpanRiwayat();
            NotificationAdded?.Invoke(this, item);
        }

        public void Info(string title, string message, string? tujuanMenu = null, IReadOnlyList<NotificationAction>? actions = null)
            => Add(NotificationType.Info, title, message, tujuanMenu, actions);
        public void Success(string title, string message, string? tujuanMenu = null, IReadOnlyList<NotificationAction>? actions = null)
            => Add(NotificationType.Success, title, message, tujuanMenu, actions);
        public void Warning(string title, string message, string? tujuanMenu = null, IReadOnlyList<NotificationAction>? actions = null)
            => Add(NotificationType.Warning, title, message, tujuanMenu, actions);
        public void Error(string title, string message, string? tujuanMenu = null, IReadOnlyList<NotificationAction>? actions = null)
            => Add(NotificationType.Error, title, message, tujuanMenu, actions);

        /// <summary>
        /// Hapus kabar lama yang sudah tidak berlaku — mis. "surat warga ditahan" untuk
        /// permintaan yang kini sudah dilanjutkan sendiri. Judul yang sama boleh muncul
        /// lebih dari sekali di riwayat lama; semuanya dibuang.
        /// </summary>
        /// <returns>Jumlah kabar yang dihapus.</returns>
        public int HapusPesanLama(string judul, string? memuat = null)
        {
            int jumlah = 0;

            // Pencarian dan penghapusan harus di UI thread yang sama: Items terikat
            // ke ListBox, sedangkan pemanggil bisa berasal dari thread latar.
            JalankanDiUtasUi(() =>
            {
                var usang = Items
                    .Where(i => string.Equals(i.Title, judul, StringComparison.OrdinalIgnoreCase)
                                && (string.IsNullOrEmpty(memuat)
                                    || i.Message.Contains(memuat!, StringComparison.OrdinalIgnoreCase)))
                    .ToList();

                jumlah = usang.Count;
                if (jumlah == 0) return;

                foreach (var item in usang)
                {
                    Items.Remove(item);
                }

                SegarkanUnread();
                SimpanRiwayat();
            });

            return jumlah;
        }

        /// <summary>
        /// Jalankan perubahan koleksi di UI thread. Tanpa Application.Current (unit
        /// test) aksi berjalan langsung; BeginInvoke dipakai untuk penambahan agar
        /// pemanggil dari thread latar tidak menunggu UI.
        /// </summary>
        private static void JalankanDiUtasUi(Action aksi, bool tunggu = true)
        {
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher is null || dispatcher.CheckAccess())
            {
                aksi();
                return;
            }

            if (tunggu) dispatcher.Invoke(aksi);
            else _ = dispatcher.BeginInvoke(aksi);
        }

        /// <summary>Hapus satu notifikasi dari daftar (tombol ✕ per item).</summary>
        public void Hapus(NotificationItem item)
        {
            JalankanDiUtasUi(() =>
            {
                if (!Items.Remove(item)) return;

                SegarkanUnread();
                SimpanRiwayat();
            });
        }

        /// <summary>
        /// Tandai sekumpulan notifikasi yang benar-benar tampil di flyout. Satu
        /// pemindaian dan satu penyimpanan untuk seluruh baris, bukan satu tulis
        /// berkas per baris saat flyout dibuka atau digulir.
        /// </summary>
        public void TandaiDibacaBanyak(IEnumerable<NotificationItem>? items)
        {
            if (items is null) return;

            JalankanDiUtasUi(() =>
            {
                bool berubah = false;
                foreach (var item in items)
                {
                    if (item is null || item.IsRead || !Items.Contains(item)) continue;

                    item.IsRead = true;
                    berubah = true;
                }

                if (!berubah) return;

                SegarkanUnread();
                SimpanRiwayat();
            });
        }

        /// <summary>Bersihkan seluruh daftar notifikasi.</summary>
        public void Clear()
        {
            JalankanDiUtasUi(() =>
            {
                Items.Clear();
                SegarkanUnread();
                SimpanRiwayat();
            });
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _timerWaktu?.Stop();
            _timerWaktu = null;
        }
    }
}
