using SuDesApp.Data.Models;
using SuDesApp.GeneratorPdf;
using SudesPdf;
using Xunit;

namespace SuDesApp.Tests.Surat;

/// <summary>
/// Buku SK/Peraturan adalah formulir baris bernomor dengan kapasitas delapan
/// baris per halaman: delapan baris muat satu halaman, sembilan baris menjadi
/// dua halaman tanpa halaman kosong tambahan.
/// </summary>
public sealed class KeputusanPeraturanPaginationTests
{
    private static DesaData DesaContoh() => new()
    {
        NamaDesa = "Sukamaju",
        Kecamatan = "Cikarang",
        Kabupaten = "Bekasi",
        JenisKabupaten = "Kabupaten",
        KepalaDesa = "H. Ahmad Suryana",
        SekretarisDesa = "Dedi Suryadi"
    };

    private static DataKeputusan Baris(int id, string nomor) => new()
    {
        IdBarisExcel = id,
        JenisKeputusan = "SK",
        Nomor = nomor,
        Tanggal = new DateTime(2026, 1, id),
        Tentang = $"Penetapan kegiatan desa nomor {id}",
        Keterangan = "Keterangan arsip"
    };

    [Theory]
    [InlineData(8, 1)]
    [InlineData(9, 2)]
    public async Task DelapanBarisPerHalaman(int jumlahBaris, int jumlahHalaman)
    {
        var data = Enumerable.Range(1, jumlahBaris)
            .Select(i => Baris(i, $"{i:000}/SK/2026"))
            .ToList();

        await using var pdf = await Generate(data);
        Assert.Equal(jumlahHalaman, pdf.PageCount);
        Assert.Contains($"{jumlahBaris:000}/SK/2026",
            await pdf.GetTextAsync(jumlahHalaman - 1), StringComparison.Ordinal);
    }

    private static async Task<Document> Generate(List<DataKeputusan> data)
    {
        using var stream = new MemoryStream();
        new KeputusanPeraturanGenerator(DesaContoh())
            .GenerateKeputusanPdf(stream, data, "SK", 2026);
        return await Document.LoadAsync(stream.ToArray());
    }
}
