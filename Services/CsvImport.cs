using System.Globalization;
using FitnesAppka.Models;

namespace FitnesAppka.Services;

/// <summary>Czyta eksport CSV z Renpho Health. Separator ';', data RRRR.MM.DD, godzina GG:MM:SS, kropka dziesiętna, "--" = brak.</summary>
public static class CsvImport
{
    public static List<Pomiar> Parsuj(string tekst)
    {
        var wynik = new List<Pomiar>();
        var linie = tekst.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        foreach (var linia in linie)
        {
            var k = linia.Split(';');
            if (k.Length < 3 || k[0].StartsWith("data", StringComparison.OrdinalIgnoreCase))
                continue; // nagłówek lub pusta linia

            var czas = DateTime.ParseExact($"{k[0]} {k[1]}", "yyyy.MM.dd HH:mm:ss", CultureInfo.InvariantCulture);
            var masa = Liczba(k[2]) ?? throw new FormatException($"Brak masy: {linia}");

            wynik.Add(new Pomiar
            {
                Czas = czas,
                MasaKg = masa,
                Bmi = k.Length > 3 ? Liczba(k[3]) : null,
                TluszczProc = k.Length > 4 ? Liczba(k[4]) : null,
                Zrodlo = "CSV",
            });
        }
        return wynik;
    }

    static double? Liczba(string s) =>
        string.IsNullOrWhiteSpace(s) || s.Trim() == "--"
            ? null
            : double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
}
