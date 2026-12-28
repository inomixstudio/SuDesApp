using System;
using System.IO;
using System.Text;
using System.Windows.Input;
using SuDesApp.Wpf.Utilities;
using Xunit;

namespace SuDesApp.Tests.UI;

/// <summary>
/// Pintasan notifikasi hanya berguna bila (1) gesture-nya jelas, (2) benar-benar
/// terpasang di jendela utama, dan (3) tombolnya memberi tahu pintasan itu.
/// Uji ini menjaga ketiganya agar lonceng tidak kembali hanya bisa dicapai lewat Tab.
/// </summary>
public sealed class PintasanNotifikasiTests
{
    [Fact]
    public void Pintasan_membuka_flyout_dengan_Ctrl_Shift_N()
    {
        Assert.Equal(Key.N, PintasanNotifikasi.Buka.Key);
        Assert.Equal(ModifierKeys.Control | ModifierKeys.Shift, PintasanNotifikasi.Buka.Modifiers);
        Assert.Contains("Ctrl+Shift+N", PintasanNotifikasi.Keterangan, StringComparison.Ordinal);
    }

    [Fact]
    public void MainWindow_memasang_KeyBinding_dan_CommandBinding()
    {
        string xaml = Baca("SuDesApp.Wpf", "MainWindow.xaml");

        Assert.Contains("Gesture=\"{x:Static u:PintasanNotifikasi.Buka}\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Command=\"{x:Static local:MainWindow.BukaNotifikasiPerintah}\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Executed=\"BukaNotifikasiPerintah_Executed\"", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void Lonceng_memakai_nama_aksesibel_berjumlah_dan_help_text_pintasan()
    {
        string xaml = Baca("SuDesApp.Wpf", "MainWindow.xaml");

        Assert.Contains(
            "AutomationProperties.Name=\"{Binding Notifications.NamaAksesibelLonceng}\"",
            xaml,
            StringComparison.Ordinal);
        Assert.Contains(
            "AutomationProperties.HelpText=\"{x:Static u:PintasanNotifikasi.Keterangan}\"",
            xaml,
            StringComparison.Ordinal);
        Assert.Contains(
            "ToolTip=\"{x:Static u:PintasanNotifikasi.Keterangan}\"",
            xaml,
            StringComparison.Ordinal);
    }

    private static string Baca(params string[] bagian)
    {
        string jalur = Path.Combine(CariAkarRepo(), Path.Combine(bagian));
        return File.ReadAllText(jalur, Encoding.UTF8);
    }

    private static string CariAkarRepo()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "SuDesApp.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repo tidak ditemukan.");
    }
}
