using System.Collections.Generic;
using System.Windows;

namespace SuDesApp.Wpf.Services
{
    /// <summary>
    /// Aturan "benar-benar tampil" untuk penandaan dibaca: hanya baris yang
    /// kotaknya beririsan dengan tinggi viewport yang dihitung terlihat. Baris
    /// yang direalisasikan tetapi seluruhnya di atas/bawah viewport (mis. sisa
    /// virtualisasi) tidak ikut ditandai.
    /// </summary>
    public static class NotifikasiTerlihat
    {
        public static List<NotificationItem> Pilih(
            IEnumerable<(NotificationItem Item, Rect Kotak)> kandidat,
            double tinggiViewport)
        {
            var hasil = new List<NotificationItem>();
            if (kandidat == null || tinggiViewport <= 0) return hasil;

            foreach (var (item, kotak) in kandidat)
            {
                if (item == null) continue;

                // Beririsan bila sisi bawah masih di bawah titik nol dan sisi atas
                // belum melewati tinggi viewport.
                if (kotak.Bottom > 0 && kotak.Top < tinggiViewport)
                {
                    hasil.Add(item);
                }
            }

            return hasil;
        }
    }
}
