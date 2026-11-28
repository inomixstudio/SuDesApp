using System.Collections.Generic;
using SuDesApp.Wpf.ViewModels;
using Xunit;

namespace SuDesApp.Tests.Surat
{
    /// <summary>
    /// Kontrak tombol/menu baris Register: surat yang dibatalkan bersifat final,
    /// jadi pratinjau/edit/cetak mati DAN UI diberi tahu lewat PropertyChanged
    /// saat status berubah (baris tidak dibuat ulang). Ekspor arsip tetap boleh.
    /// </summary>
    public class StatusBarisRegisterTests
    {
        [Fact]
        public void Baris_yang_dibatalkan_mematikan_aksi_dan_memberi_tahu_ui()
        {
            var model = new SuratDisplayModel { Status = "Draft" };

            Assert.True(model.BisaDiubah);
            Assert.True(model.BisaDicetak);

            var berubah = new List<string?>();
            model.PropertyChanged += (_, e) => berubah.Add(e.PropertyName);

            model.Status = "Cancelled";

            Assert.True(model.Dibatalkan);
            Assert.False(model.BisaDiubah);
            Assert.False(model.BisaDicetak);
            Assert.Contains(nameof(SuratDisplayModel.BisaDiubah), berubah);
            Assert.Contains(nameof(SuratDisplayModel.BisaDicetak), berubah);
        }
    }
}
