using System.Windows.Controls;

namespace SuDesApp.Wpf.Views
{
    public partial class CatatanRilisView : UserControl
    {
        public CatatanRilisView()
        {
            InitializeComponent();

            // Halaman ini di-cache oleh MainWindowViewModel; ViewModel-nya baru,
            // tetapi ScrollViewer tetap membawa posisi gulir dari kunjungan sebelumnya.
            // Tanpa reset, pengguna kembali ke tengah kartu lama meski ringkasan
            // menyatakan versi terbaru ada di atas.
            DataContextChanged += (_, _) => DaftarVersi.ScrollToTop();
            Loaded += (_, _) => DaftarVersi.ScrollToTop();
        }
    }
}
