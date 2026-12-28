using System;
using System.IO;
using System.Text.RegularExpressions;
using SuDesApp.Data.Models;
using Xunit;

namespace SuDesApp.Tests.UI;

public sealed class BuatSuratCatalogTests
{
    [Fact]
    public void SetiapPilihanMenu_DipetakanOlehInputControlFactory()
    {
        var peta = File.ReadAllText(Path.Combine(
            CariAkarRepo(), "SuDesApp.Wpf", "Input", "InputControlFactory.cs"));
        var jenisDidukung = Regex.Matches(peta, @"case\s+SuratConstants\.(\w+)\s*:")
            .Select(cocok => cocok.Groups[1].Value)
            .ToHashSet(StringComparer.Ordinal);

        var belumDipetakan = MenuSuratKatalog.Semua
            .Where(pilihan => !jenisDidukung.Contains(pilihan.Jenis))
            .Select(pilihan => $"{pilihan.Label} ({pilihan.Jenis})")
            .ToArray();

        Assert.True(belumDipetakan.Length == 0,
            "Pilihan menu tidak ditangani InputControlFactory: " + string.Join(", ", belumDipetakan));
    }

    private static string CariAkarRepo()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "SuDesApp.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Repo tidak ditemukan.");
    }
}
