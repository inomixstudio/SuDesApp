using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using SuDesApp.Wpf.ViewModels;

namespace SuDesApp.Wpf.Views
{
    public partial class AboutView : UserControl
    {
        /// <summary>Di bawah lebar ini, nav kiri tidak lagi menyisakan ruang yang layak untuk isi.</summary>
        private const double LebarSempit = 760;

        public static readonly DependencyProperty SempitProperty = DependencyProperty.Register(
            nameof(Sempit), typeof(bool), typeof(AboutView), new PropertyMetadata(false));

        /// <summary>
        /// Satu-satunya keadaan tata letak responsif halaman. Nilainya ditentukan
        /// dari lebar view; XAML menurunkan seluruh tampilan sempit darinya.
        /// </summary>
        public bool Sempit
        {
            get => (bool)GetValue(SempitProperty);
            private set => SetValue(SempitProperty, value);
        }

        private readonly DispatcherTimer _uptimeTimer;
        private AboutViewModel? _vm;

        public AboutView()
        {
            InitializeComponent();

            // Uptime pada kartu "Instalasi ini" disegarkan tiap 30 detik.
            // Timer hanya jalan saat view dimuat (Unloaded menghentikannya)
            // supaya tidak ada kerja background saat halaman tidak terlihat.
            _uptimeTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
            _uptimeTimer.Tick += (_, _) =>
            {
                if (DataContext is AboutViewModel vm)
                {
                    vm.RefreshUptime();
                }
            };

            DataContextChanged += (_, e) => PasangViewModel(e.NewValue as AboutViewModel);
            Loaded += (_, _) =>
            {
                PasangViewModel(DataContext as AboutViewModel);
                SesuaikanLebar();
                _uptimeTimer.Start();
            };
            Unloaded += (_, _) =>
            {
                _uptimeTimer.Stop();
                PasangViewModel(null);
            };
        }

        private void PasangViewModel(AboutViewModel? vm)
        {
            if (ReferenceEquals(_vm, vm))
            {
                return;
            }

            if (_vm is not null)
            {
                _vm.PropertyChanged -= Vm_PropertyChanged;
            }

            _vm = vm;

            if (_vm is not null)
            {
                _vm.PropertyChanged += Vm_PropertyChanged;
                KontenScroll?.ScrollToTop();
            }
        }

        private void Vm_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(AboutViewModel.BagianAktif))
            {
                // Bagian baru tidak boleh mewarisi posisi gulir bagian sebelumnya.
                KontenScroll?.ScrollToTop();
            }
        }

        private void AkarHalaman_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            SesuaikanLebar();
        }

        /// <summary>
        /// Menentukan satu keadaan tata letak dari lebar view. Tampilan turunannya
        /// (nav, pemilih, lencana, kolom kartu) diatur XAML lewat binding ke
        /// <see cref="Sempit"/>; di sini hanya lebar kolom nav yang perlu diubah
        /// karena ColumnDefinition tidak bisa memakai DataTrigger ancestor.
        /// </summary>
        private void SesuaikanLebar()
        {
            var sempit = ActualWidth < LebarSempit;
            if (Sempit == sempit)
            {
                return;
            }

            Sempit = sempit;
            KolomNav.Width = sempit ? new GridLength(0) : new GridLength(250);
        }
    }
}
