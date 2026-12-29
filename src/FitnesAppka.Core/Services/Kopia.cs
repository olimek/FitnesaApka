using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using FitnesAppka.Data;
using FitnesAppka.Models;
using Microsoft.EntityFrameworkCore;

namespace FitnesAppka.Services;

/// <summary>Kopia zapasowa (ZIP: dane.json + zdjęcia), odtworzenie i eksport CSV.</summary>
public static class Kopia
{
    /// <param name="Ustawienia">Cel, wzrost. Brak w kopiach z wersji 1.0.</param>
    /// <param name="Dieta">Brak w kopiach sprzed 1.7.</param>
    /// <param name="Notatki">Brak w kopiach sprzed 1.3, tak jak <paramref name="Aktywnosci"/>.</param>
    public record Dane(int Wersja, List<Pomiar> Pomiary, List<Obwod> Obwody, List<Zdjecie> Zdjecia,
        Dictionary<string, double>? Ustawienia = null, List<Notatka>? Notatki = null, List<Aktywnosc>? Aktywnosci = null,
        List<DzienDiety>? Dieta = null);

    public static async Task UtworzAsync(AppDb db, string katalogZdjec, Stream cel,
        Dictionary<string, double>? ustawienia = null)
    {
        var dane = new Dane(1,
            await db.Pomiary.IgnoreQueryFilters().AsNoTracking().ToListAsync(),
            await db.Obwody.AsNoTracking().ToListAsync(),
            await db.Zdjecia.AsNoTracking().ToListAsync(),
            ustawienia,
            await db.Notatki.AsNoTracking().ToListAsync(),
            await db.Aktywnosci.AsNoTracking().ToListAsync(),
            await db.Dieta.AsNoTracking().ToListAsync());

        using var zip = new ZipArchive(cel, ZipArchiveMode.Create, leaveOpen: true);
        await using (var s = zip.CreateEntry("dane.json").Open())
            await JsonSerializer.SerializeAsync(s, dane);

        foreach (var z in dane.Zdjecia)
        {
            var sciezka = Path.Combine(katalogZdjec, z.Plik);
            if (File.Exists(sciezka))
                zip.CreateEntryFromFile(sciezka, $"zdjecia/{z.Plik}", CompressionLevel.NoCompression);
        }
    }

    /// <summary>Zastępuje całą zawartość bazy danymi z kopii. Najpierw czyta i sprawdza, potem kasuje.</summary>
    public static async Task<Dane> OdtworzAsync(AppDb db, string katalogZdjec, Stream zrodlo)
    {
        using var zip = new ZipArchive(zrodlo, ZipArchiveMode.Read, leaveOpen: true);
        var wpis = zip.GetEntry("dane.json") ?? throw new FormatException("To nie jest kopia FitnesAppka.");
        Dane dane;
        await using (var s = wpis.Open())
            dane = await JsonSerializer.DeserializeAsync<Dane>(s) ?? throw new FormatException("Pusta kopia.");
        if (dane.Wersja != 1) throw new FormatException($"Nieobsługiwana wersja kopii: {dane.Wersja}.");

        Directory.CreateDirectory(katalogZdjec);
        foreach (var z in dane.Zdjecia)
        {
            // Tylko sama nazwa pliku: wpis z kopii nie może zapisać poza katalogiem zdjęć.
            z.Plik = Path.GetFileName(z.Plik);
            zip.GetEntry($"zdjecia/{z.Plik}")?.ExtractToFile(Path.Combine(katalogZdjec, z.Plik), overwrite: true);
        }

        await using var tx = await db.Database.BeginTransactionAsync();
        await db.Pomiary.IgnoreQueryFilters().ExecuteDeleteAsync();
        await db.Obwody.ExecuteDeleteAsync();
        await db.Zdjecia.ExecuteDeleteAsync();
        await db.Notatki.ExecuteDeleteAsync();
        await db.Aktywnosci.ExecuteDeleteAsync();
        await db.Dieta.ExecuteDeleteAsync();
        db.ChangeTracker.Clear();
        db.Pomiary.AddRange(dane.Pomiary);
        db.Obwody.AddRange(dane.Obwody);
        db.Zdjecia.AddRange(dane.Zdjecia);
        db.Notatki.AddRange(dane.Notatki ?? new());
        db.Aktywnosci.AddRange(dane.Aktywnosci ?? new());
        db.Dieta.AddRange(dane.Dieta ?? new());
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        db.ChangeTracker.Clear();
        return dane;
    }

    /// <summary>Pomiary jako CSV w formacie, który <see cref="CsvImport"/> wczyta z powrotem.</summary>
    public static async Task<string> CsvAsync(AppDb db)
    {
        var sb = new StringBuilder("data;godzina;masa_kg;bmi;tluszcz_proc\n");
        foreach (var p in await db.Pomiary.AsNoTracking().OrderByDescending(p => p.Czas).ToListAsync())
        {
            string L(double? v) => v?.ToString("0.##", CultureInfo.InvariantCulture) ?? "--";
            sb.Append(p.Czas.ToString("yyyy.MM.dd;HH:mm:ss", CultureInfo.InvariantCulture))
              .Append($";{L(p.MasaKg)};{L(p.Bmi)};{L(p.TluszczProc)}\n");
        }
        return sb.ToString();
    }
}
