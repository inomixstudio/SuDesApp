using System;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using SuDesApp.Wpf;

namespace SuDesApp.Tests.UI
{
    /// <summary>
    /// Satu utas STA + satu <see cref="Application"/> untuk semua uji yang memuat
    /// XAML aplikasi.
    ///
    /// <para>
    /// WPF hanya mengizinkan SATU instance <c>Application</c> per AppDomain, tetapi
    /// xunit menjalankan kelas uji secara PARALEL dalam satu proses. Setiap uji yang
    /// menulis <c>if (Application.Current is null) new App()</c> pada utasnya sendiri
    /// pernah melihat <c>null</c> bersamaan, lalu melempar "Cannot create more than
    /// one System.Windows.Application instance in the same AppDomain". Karena galat
    /// itu terjadi di utas latar tanpa pemilik, seluruh proses uji mati
    /// ("Test Run Aborted") — bukan hanya satu uji yang gagal, dan uji lain yang
    /// belum berjalan tidak dilaporkan sama sekali.
    /// </para>
    ///
    /// <para>
    /// Sekali utas (bukan sekadar satu instance App) juga dibutuhkan karena kuas dari
    /// App.xaml adalah <c>Freezable</c>: memakai kuas yang dibuat di utas A pada utas B
    /// gagal tanpa pesan yang jelas. Jadi semua pekerjaan UI masuk ke utas yang sama.
    /// </para>
    /// </summary>
    internal static class UtasWpf
    {
        private static readonly object _kunci = new();
        private static Dispatcher? _dispatcher;

        /// <summary>
        /// Jalankan <paramref name="aksi"/> pada utas STA bersama (dibuat bila belum
        /// ada), setelah <c>Application</c> tersedia di utas itu. Galat dari aksi
        /// dilempar kembali ke pemanggil apa adanya, sehingga xunit melaporkan ujinnya,
        /// bukan prosesnya.
        /// </summary>
        public static void Jalankan(Action aksi, int timeoutDetik = 120)
        {
            var dispatcher = PastikanUtas();

            // Invoke (bukan Wait pada Task) supaya exception aslinya tidak dibungkus
            // AggregateException; token hanya menjaga supaya uji tidak menggantung.
            using var batal = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutDetik));
            dispatcher.Invoke(aksi, DispatcherPriority.Send, batal.Token);
        }

        private static Dispatcher PastikanUtas()
        {
            lock (_kunci)
            {
                if (_dispatcher is { HasShutdownFinished: false })
                {
                    return _dispatcher;
                }

                using var siap = new ManualResetEventSlim(false);
                Dispatcher? baru = null;

                var utas = new Thread(() =>
                {
                    baru = Dispatcher.CurrentDispatcher;
                    siap.Set();
                    Dispatcher.Run();
                })
                {
                    IsBackground = true,
                    Name = "UjiWpfSta",
                };
                utas.SetApartmentState(ApartmentState.STA);
                utas.Start();

                if (!siap.Wait(TimeSpan.FromSeconds(30)) || baru is null)
                {
                    throw new InvalidOperationException("Utas STA untuk uji XAML tidak siap dalam 30 detik.");
                }

                _dispatcher = baru;
                return _dispatcher;
            }
        }

        /// <summary>
        /// Pasang <c>Application</c> aplikasi sekali pada utas bersama. Harus dipanggil
        /// dari dalam <see cref="Jalankan"/> (utas STA yang sama).
        /// </summary>
        public static void PastikanAplikasi()
        {
            if (Application.Current is not null)
            {
                return;
            }

            var app = new App();
            app.InitializeComponent();
        }
    }
}
