using System.Linq;
using SuDesApp.Data.Models;
using Xunit;

namespace SuDesApp.Tests.Surat;

public sealed class NtcrContractTests
{
    [Fact]
    public void N3_boleh_dikosongkan_sebagai_template_isbat()
    {
        var errors = NtcrValidationPolicy.Validate(SuratConstants.NTCR_N3, new NtcrData());

        Assert.Empty(errors);
    }

    [Fact]
    public void N1_mewajibkan_identitas_istri_dan_orang_tua()
    {
        var ntcr = new NtcrData
        {
            NamaIstri = "Siti",
            TempatLahirIstri = "Karawang",
            TanggalLahirIstri = "2000-01-01",
            NikIstri = "3215010101000001",
            AgamaIstri = "Islam",
            PekerjaanIstri = "Karyawan"
        };

        var errors = NtcrValidationPolicy.Validate(SuratConstants.NTCR_N1, ntcr);

        Assert.Contains(errors, e => e.Contains("ayah", System.StringComparison.OrdinalIgnoreCase));
        Assert.Contains(errors, e => e.Contains("ibu", System.StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void N8_mewajibkan_alamat_dan_tujuan_numpang_tanpa_nik()
    {
        var ntcr = new NtcrData
        {
            NamaIstri = "Siti",
            TempatLahirIstri = "Karawang",
            TanggalLahirIstri = "2000-01-01"
        };

        var errors = NtcrValidationPolicy.Validate(SuratConstants.NTCR_N8, ntcr);

        Assert.Contains(errors, e => e.Contains("Alamat calon istri", System.StringComparison.OrdinalIgnoreCase));
        Assert.Contains(errors, e => e.Contains("Desa/kelurahan", System.StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(errors, e => e.Contains("NIK calon istri", System.StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(errors, e => e.Contains("Agama", System.StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(errors, e => e.Contains("Pekerjaan", System.StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void N8_lengkap_tidak_meminta_nik_agama_atau_pekerjaan()
    {
        var ntcr = new NtcrData
        {
            NamaIstri = "Siti",
            TempatLahirIstri = "Karawang",
            TanggalLahirIstri = "2000-01-01",
            AlamatIstri = "Jl. Melati",
            DesaNumpang = "Sukamaju",
            KecamatanNumpang = "Cikampek",
            KabupatenNumpang = "Karawang"
        };

        var errors = NtcrValidationPolicy.Validate(SuratConstants.NTCR_N8, ntcr);

        Assert.Empty(errors);
    }

    [Fact]
    public void Detail_json_memulihkan_alamat_dan_tujuan_yang_tidak_ada_di_kolom_dasar()
    {
        var sumber = new NtcrData
        {
            NamaIstri = "Siti",
            AlamatIstri = "Jl. Melati",
            KecamatanIstri = "Kecamatan Purwakarta",
            KabupatenIstri = "Kabupaten Purwakarta",
            DesaNumpang = "Sukamaju",
            KecamatanNumpang = "Cikampek",
            KabupatenNumpang = "Karawang",
            TujuanKua = "KUA Cikampek",
            AyahCalonSuami = new NtcrOrangTua { Nama = "Bapak" }
        };

        var json = NtcrDetailJson.Serialize(sumber);
        // Alamat utama adalah kolom dasar NTCR; DetailJson hanya menambah wilayahnya.
        var hasil = new NtcrData { AlamatIstri = "Jl. Melati" };
        Assert.True(NtcrDetailJson.TryApply(hasil, json, out var error), error);

        Assert.Equal("Jl. Melati, Kecamatan Purwakarta, Kabupaten Purwakarta", NtcrDisplayFormatter.AlamatIstri(hasil));
        Assert.Equal("Sukamaju, Cikampek, Karawang", NtcrDisplayFormatter.Tujuan(hasil));
        Assert.Equal("Bapak", hasil.AyahCalonSuami!.Nama);
    }

    [Fact]
    public void Detail_json_tanpa_kunci_tidak_mengosongkan_isian_lain()
    {
        var ntcr = new NtcrData
        {
            TujuanKua = "KUA lama",
            PihakDiterangkanN1 = "Istri",
            DesaNumpang = "Sukamaju",
            AyahCalonSuami = new NtcrOrangTua { Nama = "Bapak lama" }
        };

        Assert.True(NtcrDetailJson.TryApply(ntcr, "{\"AyahCalonSuami\":{}}", out var error), error);

        Assert.Equal("KUA lama", ntcr.TujuanKua);
        Assert.Equal("Istri", ntcr.PihakDiterangkanN1);
        Assert.Equal("Sukamaju", ntcr.DesaNumpang);
        Assert.Equal("Bapak lama", ntcr.AyahCalonSuami!.Nama);
    }

    [Fact]
    public void Detail_json_rusak_tidak_menjatuhkan_baris_register()
    {
        var ntcr = new NtcrData { NamaIstri = "Siti" };

        Assert.False(NtcrDetailJson.TryApply(ntcr, "{bukan-json", out var error));
        Assert.NotNull(error);
        Assert.Equal("Siti", ntcr.NamaIstri);
    }

    [Fact]
    public void Tujuan_n2_memakai_kua_dan_tanpa_tujuan_tetap_strip()
    {
        var n2 = new NtcrData { TujuanKua = "KUA Cikampek" };
        var n1 = new NtcrData();

        Assert.Equal("KUA Cikampek", NtcrDisplayFormatter.Tujuan(n2));
        Assert.Equal("-", NtcrDisplayFormatter.Tujuan(n1));
        Assert.Equal("-", NtcrDisplayFormatter.CalonIstri(n1));
    }
}
