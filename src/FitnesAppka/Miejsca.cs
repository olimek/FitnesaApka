using FitnesAppka.Data;
using Microsoft.EntityFrameworkCore;

namespace FitnesAppka;

/// <summary>Ścieżki danych aplikacji.</summary>
public static class Miejsca
{
    public static string PlikBazy => Path.Combine(FileSystem.AppDataDirectory, "fitnes.db3");

    public static string Zdjecia
    {
        get
        {
            var k = Path.Combine(FileSystem.AppDataDirectory, "zdjecia");
            Directory.CreateDirectory(k);
            return k;
        }
    }

    static readonly Lock Blokada = new();
    static bool _gotowa;

    /// <summary>Aktualizuje schemat raz na proces. Potrzebne też w tle, bo tam okno aplikacji nie powstaje.</summary>
    public static void Przygotuj()
    {
        lock (Blokada)
        {
            if (_gotowa) return;
            using var db = Baza();
            db.Database.Migrate();
            _gotowa = true;
        }
    }

    public static AppDb Baza() => new(PlikBazy);
}
