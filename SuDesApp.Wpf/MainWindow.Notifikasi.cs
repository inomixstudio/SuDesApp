using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using SuDesApp.Utilities;
using SuDesApp.Wpf.Mvvm;
using SuDesApp.Wpf.Services;

namespace SuDesApp.Wpf
{
    /// <summary>Lonceng notifikasi: flyout, toast, dan animasi lonceng.</summary>
    public partial class MainWindow
    {
        /// <summary>
        /// Perintah window-level untuk pintasan notifikasi. Dipakai KeyBinding dan
        /// CommandBinding di MainWindow.xaml (Ctrl+Shift+N).
        /// </summary>
        public static readonly RoutedCommand BukaNotifikasiPerintah =
            new(nameof(BukaNotifikasiPerintah), typeof(MainWindow));

        private void BukaNotifikasiPerintah_Executed(object sender, ExecutedRoutedEventArgs e)
        {
            e.Handled = true;

            // Saat flyout sudah terbuka, pintasan memindahkan fokus ke isinya;
            // membuka ulang tidak perlu dan bisa memicu animasi yang tidak diinginkan.
            if (NotificationFlyout.IsOpen)
            {
                FokuskanIsiFlyout();
                return;
            }

            BukaFlyout();
        }

        private Storyboard? _bellStoryboard;

        /// <summary>Penutupan berikutnya harus mengembalikan fokus ke lonceng (Esc/bersihkan).</summary>
        private bool _kembalikanFokusKeLonceng;

        private void BukaFlyout()
        {
            if (!NotificationFlyout.IsOpen) NotificationFlyout.IsOpen = true;
        }

        private void TutupFlyout(bool kembalikanFokusKeLonceng)
        {
            if (!NotificationFlyout.IsOpen) return;

            _kembalikanFokusKeLonceng = kembalikanFokusKeLonceng;
            NotificationFlyout.IsOpen = false;
        }

        private void ToggleFlyout()
        {
            if (NotificationFlyout.IsOpen) TutupFlyout(kembalikanFokusKeLonceng: false);
            else BukaFlyout();
        }

        private void FokuskanLonceng() =>
            Dispatcher.BeginInvoke(
                new Action(() =>
                {
                    // Jangan rebut fokus bila flyout sudah dibuka lagi sebelum
                    // callback penutupan sempat berjalan.
                    if (!NotificationFlyout.IsOpen) NotificationBell.Focus();
                }),
                DispatcherPriority.Input);

        /// <summary>Toast Warning/Error: satu penunjuk waktu, tampil 6 detik.</summary>
        private readonly DispatcherTimer _toastTimer = new() { Interval = TimeSpan.FromSeconds(6) };

        /// <summary>Penaik event UIA wilayah live — lihat <see cref="PengumumanPembacaLayar"/>.</summary>
        private readonly PengumumanPembacaLayar _pengumuman = new();

        /// <summary>Jeda klik ganda mengikuti pengaturan Windows. Klik kedua pada
        /// lonceng diabaikan supaya double-click tidak membuka lalu menutup flyout
        /// dalam satu gerakan.</summary>
        [DllImport("user32.dll")]
        private static extern uint GetDoubleClickTime();

        private static readonly TimeSpan _jedaKlikGanda =
            TimeSpan.FromMilliseconds(Math.Max(250u, GetDoubleClickTime()));

        /// <summary>Klik lonceng terakhir yang benar-benar diproses. Klik kedua dari
        /// double-click diabaikan supaya double-click dari keadaan tertutup tidak
        /// membuka lalu langsung menutup lagi. TickCount64 monotonik, jadi
        /// perubahan jam sistem tidak membuat lonceng diam.</summary>
        private long? _klikLoncengTerakhir;

        /// <summary>True bila Click lonceng berasal dari tombol mouse. Klik dari
        /// keyboard tidak boleh terkena penjaga double-click.</summary>
        private bool _klikLoncengDariMouse;

        /// <summary>Klik di luar flyout menutup daftar. Popup memakai StaysOpen=True
        /// supaya klik pada lonceng dapat ditangani sebagai toggle oleh tombolnya,
        /// bukan ditutup lebih dulu oleh popup.</summary>
        private void MainWindow_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (!NotificationFlyout.IsOpen) return;
            if (NotificationBell.IsMouseOver) return;
            if (NotificationToast.IsMouseOver) return;
            if (NotificationFlyout.Child?.IsMouseOver == true) return;

            TutupFlyout(kembalikanFokusKeLonceng: false);
        }

        private void NotificationBell_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e) =>
            _klikLoncengDariMouse = true;

        private void NotificationBell_Click(object sender, RoutedEventArgs e)
        {
            bool dariMouse = _klikLoncengDariMouse;
            _klikLoncengDariMouse = false;

            long sekarang = Environment.TickCount64;
            if (dariMouse
                && _klikLoncengTerakhir is long terakhir
                && sekarang - terakhir < _jedaKlikGanda.TotalMilliseconds)
            {
                return;
            }

            // Hanya klik mouse yang bisa menjadi bagian double-click. Klik
            // keyboard selalu diproses supaya Enter cepat tidak terkunci.
            _klikLoncengTerakhir = dariMouse ? sekarang : null;
            ToggleFlyout();
        }

        private void NotificationFlyout_Opened(object? sender, EventArgs e)
        {
            // Popup baru membuat pohon visualnya saat dibuka. Fokuskan isinya
            // setelah container ListBox benar-benar terbentuk; tanpa ini fokus
            // tetap di halaman di belakang dan klik pertama hanya mengaktifkan popup.
            Dispatcher.BeginInvoke(new Action(FokuskanIsiFlyout), DispatcherPriority.Input);
        }

        private void FokuskanIsiFlyout()
        {
            if (!NotificationFlyout.IsOpen) return;

            if (NotificationList.Items.Count > 0)
            {
                FokuskanBarisNotifikasi(0);
                TandaiNotifikasiTerlihat();
                return;
            }

            NotificationList.Focus();
        }

        /// <summary>
        /// Fokuskan baris berdasarkan indeks, dengan cadangan ke daftar kosong
        /// bila tidak ada baris. Dipakai saat flyout dibuka dan setelah satu baris
        /// dihapus supaya fokus keyboard tidak hilang bersama tombol yang dihapus.
        /// </summary>
        private void FokuskanBarisNotifikasi(int indeks)
        {
            if (!NotificationFlyout.IsOpen) return;

            if (NotificationList.Items.Count == 0)
            {
                NotificationList.Focus();
                return;
            }

            indeks = Math.Clamp(indeks, 0, NotificationList.Items.Count - 1);
            NotificationList.SelectedIndex = indeks;
            NotificationList.ScrollIntoView(NotificationList.SelectedItem);
            NotificationList.Focus();
            if (NotificationList.ItemContainerGenerator.ContainerFromIndex(indeks) is ListBoxItem baris)
            {
                baris.Focus();
            }
        }

        /// <summary>
        /// Tandai dibaca HANYA baris yang kotaknya beririsan dengan viewport flyout.
        /// Baris yang belum pernah terlihat (di luar layar karena virtualisasi) tetap
        /// belum dibaca sampai pengguna menggulir ke sana atau flyout menampilkannya.
        /// </summary>
        private void TandaiNotifikasiTerlihat()
        {
            if (!NotificationFlyout.IsOpen) return;

            var kandidat = new List<(NotificationItem Item, Rect Kotak)>();
            for (int i = 0; i < NotificationList.Items.Count; i++)
            {
                if (NotificationList.Items[i] is not NotificationItem item) continue;
                if (NotificationList.ItemContainerGenerator.ContainerFromIndex(i) is not ListBoxItem wadah) continue;
                if (!wadah.IsVisible) continue;

                Point titik = wadah.TranslatePoint(new Point(0, 0), NotificationList);
                kandidat.Add((item, new Rect(titik, wadah.RenderSize)));
            }

            _viewModel.Notifications.TandaiDibacaBanyak(
                NotifikasiTerlihat.Pilih(kandidat, NotificationList.ActualHeight));
        }

        /// <summary>
        /// Baris baru masuk ke viewport setelah pengguna menggulir; tandai yang
        /// kini benar-benar tampil. Penundaan Loaded memberi layout kesempatan
        /// memperbarui posisi container virtualisasi.
        /// </summary>
        private void NotificationList_ScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            if (e.VerticalChange == 0 && e.ExtentHeightChange == 0) return;

            Dispatcher.BeginInvoke(
                new Action(TandaiNotifikasiTerlihat), DispatcherPriority.Loaded);
        }

        private void NotificationFlyout_Closed(object? sender, EventArgs e)
        {
            if (!_kembalikanFokusKeLonceng) return;

            _kembalikanFokusKeLonceng = false;
            if (NotificationFlyout.IsOpen) return;

            FokuskanLonceng();
        }

        private void MainWindow_Deactivated(object? sender, EventArgs e)
        {
            // Saat jendela kehilangan fokus (Alt+Tab), popup tidak boleh tertinggal
            // di atas aplikasi lain.
            if (NotificationFlyout.IsOpen) TutupFlyout(kembalikanFokusKeLonceng: false);
        }

        private void NotificationFlyout_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape) return;

            e.Handled = true;
            TutupFlyout(kembalikanFokusKeLonceng: true);
        }

        /// <summary>
        /// Animasi lonceng berayun (ala lonceng menggantung) setiap ada
        /// notifikasi baru. Storyboard dibangun sekali lalu diputar ulang;
        /// aman bila notifikasi masuk beruntun karena Begin selalu restart
        /// dari awal tanpa menumpuk.
        /// </summary>
        private void AnimateBellRing()
        {
            if (!SystemParameters.ClientAreaAnimation) return;
            if (NotificationBellIcon.RenderTransform is not RotateTransform) return;

            // Storyboard dibangun SEKALI lalu diputar ulang — tanpa alokasi ulang
            // keyframe per notifikasi, tetap ringan walau notifikasi masuk beruntun.
            if (_bellStoryboard == null)
            {
                var swing = new DoubleAnimationUsingKeyFrames
                {
                    Duration = TimeSpan.FromSeconds(0.9),
                    KeyFrames =
                    {
                        // Ayunan melebar lalu meredup perlahan (damped oscillation).
                        new EasingDoubleKeyFrame(0,    KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0))) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut } },
                        new EasingDoubleKeyFrame(28,   KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0.12))) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut } },
                        new EasingDoubleKeyFrame(-22,  KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0.30))) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut } },
                        new EasingDoubleKeyFrame(16,   KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0.46))) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut } },
                        new EasingDoubleKeyFrame(-10,  KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0.60))) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut } },
                        new EasingDoubleKeyFrame(5,    KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0.74))) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut } },
                        new EasingDoubleKeyFrame(0,    KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0.9))) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut } },
                    }
                };

                _bellStoryboard = new Storyboard();
                _bellStoryboard.Children.Add(swing);
                Storyboard.SetTarget(swing, NotificationBellIcon);
                Storyboard.SetTargetProperty(swing, new PropertyPath("(TextBlock.RenderTransform).(RotateTransform.Angle)"));
            }

            // Ikuti pilihan Lambat/Normal/Cepat tanpa membangun ulang keyframe.
            var dasar = TimeSpan.FromSeconds(0.9);
            var durasi = KecepatanAnimasiPrefs.Skala(dasar);
            _bellStoryboard.SpeedRatio = dasar.TotalSeconds / durasi.TotalSeconds;

            _bellStoryboard.Begin(this, true); // isCancellable: restart dari awal
        }

        private void Notifications_NotificationAdded(object? sender, NotificationItem e)
        {
            // Event dari service selalu dijalankan di UI thread oleh service.
            AnimateBellRing();

            // Warning/Error ditampilkan juga sebagai toast singkat supaya tidak
            // terlewat — Info/Success cukup lewat badge + ayunan lonceng.
            //
            // Kabar pembaruan tidak memakai toast/overlay sama sekali: halaman
            // Pembaruan sudah menampilkan kabarnya sendiri, dan pengguna memintanya
            // bebas dari popup. Cukup badge + lonceng yang bisa diklik ke halaman itu.
            bool kabarPembaruan = string.Equals(e.TujuanMenu, "pembaruan", StringComparison.Ordinal);
            if (!kabarPembaruan && e.Type is NotificationType.Warning or NotificationType.Error)
            {
                // Toast memakai wilayah assertive; notifikasi biasa cukup polite.
                TampilkanToast(e);
                Umumkan(ToastTitle);
                return;
            }

            UmumkanTeks(PengumumanPembacaLayar.Teks(e));
        }

        /// <summary>
        /// Pasang teks wilayah live lalu naikkan LiveRegionChanged satu putaran
        /// layout kemudian. Teks dipasang DI DALAM aksi yang dijadwalkan supaya dua
        /// notifikasi beruntun masing-masing mengumumkan isinya sendiri, bukan isi
        /// terbaru dua kali.
        /// </summary>
        private void UmumkanTeks(string teks) =>
            Dispatcher.BeginInvoke(
                new Action(() =>
                {
                    NotificationPengumuman.Text = teks;
                    _pengumuman.Umumkan(NotificationPengumuman);
                }),
                DispatcherPriority.Loaded);

        /// <summary>Naikkan LiveRegionChanged untuk wilayah yang sudah berisi teks.</summary>
        private void Umumkan(UIElement wilayah) =>
            Dispatcher.BeginInvoke(
                new Action(() => _pengumuman.Umumkan(wilayah)),
                DispatcherPriority.Loaded);

        private void NotificationClear_Click(object sender, RoutedEventArgs e)
        {
            _viewModel.Notifications.Clear();
            TutupFlyout(kembalikanFokusKeLonceng: true);
        }

        // ===== Interaksi flyout & toast notifikasi =====

        /// <summary>Klik baris notifikasi → tutup flyout, buka halaman terkait.</summary>
        private void NotificationList_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            // Tombol hapus/tindakan menandai MouseLeftButtonUp sebagai handled,
            // jadi handler ini hanya menerima klik pada badan baris.
            if (e.OriginalSource is not DependencyObject asal
                || ItemsControl.ContainerFromElement(NotificationList, asal) is not ListBoxItem baris
                || baris.DataContext is not NotificationItem item)
            {
                return;
            }

            e.Handled = true;
            BukaNotifikasi(item);
        }

        /// <summary>Enter/Space pada baris terpilih membuka halaman tujuan.</summary>
        private void NotificationList_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key is not (Key.Enter or Key.Space)) return;
            if (CariInduk<Button>(e.OriginalSource as DependencyObject) is not null) return;
            if (NotificationList.SelectedItem is not NotificationItem item) return;

            e.Handled = true;
            BukaNotifikasi(item);
        }

        private void BukaNotifikasi(NotificationItem item)
        {
            // Baris tanpa tujuan tetap boleh dibaca di daftar, tetapi tidak boleh
            // menutup flyout lalu tidak melakukan apa pun.
            if (!item.BisaDiklik) return;

            NotificationList.SelectedIndex = -1; // boleh diklik lagi lain waktu
            TutupFlyout(kembalikanFokusKeLonceng: false);

            PenangananGalatUi.Jalankan(
                () => _viewModel.BukaTujuanNotifikasiAsync(item),
                "Navigasi notifikasi");
        }

        /// <summary>Tombol ✕ pada satu baris notifikasi — hapus item itu saja.</summary>
        private void NotificationItemDelete_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is NotificationItem item)
            {
                int indeks = NotificationList.Items.IndexOf(item);
                _viewModel.Notifications.Hapus(item);

                // Baris di bawahnya naik ke viewport setelah penghapusan; pindahkan
                // fokus ke baris itu agar pengguna keyboard tidak kehilangan posisi.
                Dispatcher.BeginInvoke(
                    new Action(() =>
                    {
                        FokuskanBarisNotifikasi(indeks);
                        TandaiNotifikasiTerlihat();
                    }),
                    DispatcherPriority.Loaded);
            }
        }

        /// <summary>
        /// Jalankan tombol tindakan pada notifikasi (mis. "Instal Sekarang" /
        /// "Instal Saat Keluar"). Tindakannya sudah disiapkan pengirim notifikasi;
        /// handler ini hanya menutup flyout lalu menjalankannya.
        /// </summary>
        private void NotificationAction_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;

            if ((sender as FrameworkElement)?.DataContext is not NotificationAction aksi) return;

            // Tombol tindakan bukan navigasi: batalkan pilihan baris agar flyout
            // tidak ikut membuka halaman Pembaruan ketika pengguna memilih
            // "Instal Saat Keluar".
            NotificationList.SelectedItem = null;
            TutupFlyout(kembalikanFokusKeLonceng: false);
            try
            {
                aksi.Execute();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Tindakan notifikasi gagal: " + ex.Message);
            }
        }

        /// <summary>Tampilkan toast Warning/Error di pojok kanan bawah selama 6 detik.</summary>
        private void TampilkanToast(NotificationItem item)
        {
            bool error = item.Type == NotificationType.Error;
            ToastIcon.Text = item.Icon;
            ToastTitle.Text = item.Title;
            ToastMessage.Text = item.Message;
            // Live region membaca Name elemen, bukan HelpText: isi pesan ikut
            // diumumkan dengan menyatukan judul dan isi di sini.
            AutomationProperties.SetName(ToastTitle, PengumumanPembacaLayar.Teks(item));
            ToastIcon.Foreground = FindResource(error ? "ErrorTextBrush" : "WarningTextBrush") as Brush
                ?? (error ? Brushes.IndianRed : Brushes.DarkOrange);
            NotificationToast.BorderBrush = FindResource(error ? "ErrorBrush" : "WarningBrush") as Brush;

            SembunyikanToast();
            NotificationToast.Visibility = Visibility.Visible;

            // Masuk dari kanan: fade + geser singkat. Hanya Opacity/RenderTransform
            // (lapisan komposisi) dan tidak menunggu apa pun — toast sudah tampil
            // selagi bergerak. Dilewati bila animasi sistem dimatikan.
            if (SystemParameters.ClientAreaAnimation)
            {
                if (NotificationToast.RenderTransform is not TranslateTransform geser)
                {
                    geser = new TranslateTransform();
                    NotificationToast.RenderTransform = geser;
                }
                geser.BeginAnimation(TranslateTransform.XProperty, null);
                NotificationToast.BeginAnimation(OpacityProperty, null);

                var durasi = KecepatanAnimasiPrefs.Skala(TimeSpan.FromMilliseconds(220));
                var kurva = new CubicEase { EasingMode = EasingMode.EaseOut };
                NotificationToast.BeginAnimation(OpacityProperty,
                    new DoubleAnimation(0, 1, durasi) { EasingFunction = kurva });
                geser.BeginAnimation(TranslateTransform.XProperty,
                    new DoubleAnimation(24, 0, durasi) { EasingFunction = kurva });
            }

            _toastTimer.Stop();
            _toastTimer.Start();
        }

        private void SembunyikanToast()
        {
            _toastTimer.Stop();
            NotificationToast.Visibility = Visibility.Collapsed;
            NotificationToast.BeginAnimation(OpacityProperty, null);
            if (NotificationToast.RenderTransform is TranslateTransform t)
            {
                t.BeginAnimation(TranslateTransform.XProperty, null);
            }
        }

        /// <summary>Klik toast → buka daftar notifikasi lengkap.</summary>
        private void NotificationToast_Click(object sender, MouseButtonEventArgs e)
        {
            SembunyikanToast();
            if (NotificationFlyout.IsOpen) FokuskanIsiFlyout();
            else BukaFlyout();
        }

        private void NotificationToastClose_Click(object sender, RoutedEventArgs e)
        {
            SembunyikanToast();
        }

        private static T? CariInduk<T>(DependencyObject? current) where T : DependencyObject
        {
            while (current != null)
            {
                if (current is T match) return match;
                current = VisualTreeHelper.GetParent(current);
            }
            return null;
        }
    }
}
