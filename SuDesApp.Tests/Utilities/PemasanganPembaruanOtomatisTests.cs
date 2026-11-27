using SuDesApp.Utilities;
using Xunit;

namespace SuDesApp.Tests.Utilities;

[Collection("PreferensiBersama")]
public sealed class PemasanganPembaruanOtomatisTests : IDisposable
{
    private readonly string _folder = Path.Combine(
        Path.GetTempPath(), "sudes-pasang-pembaruan-" + Guid.NewGuid().ToString("N"));
    private readonly Func<string>? _overrideAwal = AppPreferenceStore.LokasiOverride;

    public PemasanganPembaruanOtomatisTests()
    {
        Directory.CreateDirectory(_folder);
        AppPreferenceStore.LokasiOverride = () => Path.Combine(_folder, "prefs.json");
    }

    public void Dispose()
    {
        AppPreferenceStore.LokasiOverride = _overrideAwal;
        try
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
        }
        catch (IOException)
        {
            // Pembersihan uji tidak boleh menutupi hasil asersi.
        }
    }

    [Fact]
    public void PemasanganOtomatisSaatKeluar_AktifSecaraBawaan()
    {
        Assert.True(AppPreferenceStore.IsPasangPembaruanSaatKeluarOtomatis());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PemasanganOtomatisSaatKeluar_MengingatPilihanPengguna(bool aktif)
    {
        AppPreferenceStore.SetPasangPembaruanSaatKeluarOtomatis(aktif);

        Assert.Equal(aktif, AppPreferenceStore.IsPasangPembaruanSaatKeluarOtomatis());
    }
}
