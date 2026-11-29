using System.Linq;
using System.Windows.Controls;
using SuDesApp.Wpf.Views;
using Xunit;

namespace SuDesApp.Tests.UI
{
    public class NtcrTableViewTests
    {
        [Fact]
        public void Kepala_tabel_muat_di_layar_target()
        {
            UtasWpf.Jalankan(() =>
            {
                UtasWpf.PastikanAplikasi();
                var view = new RegisterNtcrView();
                var grid = Assert.IsType<Grid>(view.FindName("TabelHeader"));

                var widths = grid.ColumnDefinitions
                    .Select(kolom => kolom.Width.Value)
                    .ToArray();

                // Header dan baris adalah dua Grid terpisah; lebar yang menyimpang
                // membuat judul tidak lagi sejajar dengan isinya.
                var daftar = Assert.IsType<ListBox>(view.FindName("TabelRegister"));
                var baris = Assert.IsType<Border>(daftar.ItemTemplate.LoadContent());
                var gridBaris = Assert.IsType<Grid>(baris.Child);
                Assert.Equal(widths, gridBaris.ColumnDefinitions.Select(k => k.Width.Value).ToArray());

                Assert.Equal(
                    new double[] { 38, 72, 98, 100, 130, 95, 120, 100, 130, 105, 72, 160 },
                    widths);

                // 1920x1080 @125% menyisakan ~1268 DIP untuk isi setelah sidebar.
                // Lebih dari itu memaksa pengguna menggulir horisontal untuk
                // mencapai tombol aksi di kolom terakhir.
                Assert.True(
                    widths.Sum() <= 1268,
                    $"Total lebar kolom {widths.Sum()} DIP melebihi ruang tabel 1268 DIP.");
            });
        }
    }
}
