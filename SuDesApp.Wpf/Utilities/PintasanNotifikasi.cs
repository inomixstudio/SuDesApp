using System.Windows.Input;

namespace SuDesApp.Wpf.Utilities
{
    /// <summary>
    /// Pintasan window-level untuk membuka flyout lonceng tanpa harus mencari
    /// tombolnya lewat Tab. Satu tempat untuk gesture dan teks bantuannya supaya
    /// tooltip, nama aksesibel, dan KeyBinding tidak pernah berbeda ejaan.
    /// </summary>
    public static class PintasanNotifikasi
    {
        /// <summary>Ctrl+Shift+N — belum dipakai pintasan lain di aplikasi.</summary>
        public static KeyGesture Buka { get; } =
            new(Key.N, ModifierKeys.Control | ModifierKeys.Shift);

        public static string Teks => "Ctrl+Shift+N";

        /// <summary>Teks tooltip/HelpText yang menyebut pintasannya.</summary>
        public static string Keterangan => $"Buka daftar notifikasi ({Teks})";
    }
}
