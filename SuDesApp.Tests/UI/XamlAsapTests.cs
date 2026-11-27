using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Resources;
using System.Threading;
using System.Windows;
using SuDesApp.Wpf;
using SuDesApp.Wpf.Views;
using Xunit;

namespace SuDesApp.Tests.UI
{
    /// <summary>
    /// Uji asap XAML: memuat kamus resource aplikasi dan seluruh view
    /// ber-konstruktor tanpa parameter di thread STA. Uji ViewModel tidak menyentuh XAML sama sekali,
    /// sehingga kunci resource yang hilang atau BAML yang rusak baru ketahuan
    /// saat aplikasi dijalankan manual. Uji ini menangkap regresi itu di CI.
    /// </summary>
    public sealed class XamlAsapTests
    {
        [Fact]
        public void Halaman_dan_kamus_resource_dapat_dimuat()
        {
            // Satu utas STA bersama (lihat UtasWpf): beberapa kelas uji memuat XAML,
            // dan dua instance Application dalam satu AppDomain menggagalkan seluruh
            // proses uji, bukan hanya satu uji.
            UtasWpf.Jalankan(() =>
            {
                UtasWpf.PastikanAplikasi();

                // Semua halaman/jendela ber-konstruktor tanpa parameter dimuat
                // sungguhan (InitializeComponent menjalankan parser BAML dan
                // resolusi StaticResource). Satu halaman yang rusak tidak boleh
                // hanya lolos karena bukan bagian dari daftar pendek.
                var jenisHalaman = typeof(App).Assembly.GetTypes()
                    .Where(t => (t.Namespace == "SuDesApp.Wpf.Views"
                            || t.Namespace == "SuDesApp.Wpf.Views.About")
                        && typeof(FrameworkElement).IsAssignableFrom(t)
                        && !t.IsAbstract
                        && t.GetConstructor(Type.EmptyTypes) is not null)
                    .OrderBy(t => t.Name)
                    .ToArray();

                Assert.NotEmpty(jenisHalaman);

                var gagal = new List<string>();
                foreach (var jenis in jenisHalaman)
                {
                    try
                    {
                        Assert.NotNull(Activator.CreateInstance(jenis));
                    }
                    catch (Exception ex)
                    {
                        gagal.Add($"{jenis.Name}: {ex.GetType().Name}: {ex.Message} | dalam: {ex.InnerException?.GetType().Name} {ex.InnerException?.Message}");
                    }
                }

                Assert.True(
                    gagal.Count == 0,
                    $"XAML gagal dimuat pada {gagal.Count} halaman:\n" + string.Join("\n", gagal));

                // Kunci dari App.xaml harus benar-benar terdaftar, bukan
                // hanya tidak melempar saat halaman dibuat.
                Assert.NotNull(Application.Current!.Resources["BoolToVis"]);
            });
        }

        [Fact]
        public void Ikon_aplikasi_terembed_sebagai_resource()
        {
            // Ikon jendela dimuat lewat pack URI saat MainWindow/LoginWindow diparse.
            // Pernah terjadi: resource ini tidak ikut ter-embed (build output rusak)
            // sehingga aplikasi TIDAK BISA DIMULAI sama sekali dengan pesan
            // "Cannot locate resource 'resources/appicon.ico'" — sementara uji view
            // tidak menangkapnya karena MainWindow/LoginWindow butuh ViewModel.
            var asm = typeof(App).Assembly;
            using var stream = asm.GetManifestResourceStream("SuDesApp.g.resources");
            Assert.True(stream is not null, "SuDesApp.g.resources tidak ada di assembly aplikasi");

            var nama = new List<string>();
            using (var baca = new ResourceReader(stream!))
            {
                foreach (DictionaryEntry e in baca)
                {
                    nama.Add(e.Key?.ToString() ?? string.Empty);
                }
            }

            Assert.Contains("resources/appicon.ico", nama);
            Assert.Contains("resources/appicon-256.png", nama);
        }
    }
}
