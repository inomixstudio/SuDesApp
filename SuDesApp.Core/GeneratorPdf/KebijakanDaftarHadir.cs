namespace SuDesApp.GeneratorPdf
{
    /// <summary>
    /// Aturan orientasi dan jumlah baris Daftar Hadir. Form dan generator PDF
    /// memakai sumber yang sama supaya pratinjau di layar tidak berbeda dari hasil cetak.
    /// </summary>
    public static class KebijakanDaftarHadir
    {
        private const int AmbangLanskap = 7;
        public const int BarisMinimumPotret = 10;
        private const int BarisMinimumLanskap = 6;

        public static bool GunakanLanskap(int jumlahKolom) => jumlahKolom >= AmbangLanskap;

        public static int BarisMinimum(int jumlahKolom) =>
            GunakanLanskap(jumlahKolom) ? BarisMinimumLanskap : BarisMinimumPotret;
    }
}
