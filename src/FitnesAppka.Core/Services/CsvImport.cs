using System.Globalization;
using System.Text.Json;
using FitnesAppka.Models;

namespace FitnesAppka.Services;

/// <summary>
/// Czyta eksport CSV. Kolumny rozpoznaje po nagłówkach, separator (';', ',', tab) wykrywa z pierwszego wiersza.
/// "--" oznacza brak danych. Nierozpoznane kolumny trafiają do <see cref="Pomiar.Dodatkowe"/>.
/// </summary>
public static class CsvImport
{
    static readonly string[] Formaty =
    {
        "yyyy.MM.dd HH:mm:ss", "yyyy-MM-dd HH:mm:ss", "yyyy/MM/dd HH:mm:ss",
        "yyyy.MM.dd HH:mm", "yyyy-MM-dd HH:mm", "dd.MM.yyyy HH:mm:ss", "dd.MM.yyyy HH:mm",
    };

    public static List<Pomiar> Parsuj(string tekst)
    {
        var linie = tekst.TrimStart('\uFEFF')
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (linie.Length == 0) throw new FormatException("Plik jest pusty.");

        var sep = new[] { ';', '\t', ',' }.OrderByDescending(s => linie[0].Count(c => c == s)).First();
        var naglowki = Podziel(linie[0], sep);
        var male = naglowki.Select(n => n.ToLowerInvariant()).ToArray();

        int Szukaj(Func<string, bool> warunek) => Array.FindIndex(male, n => warunek(n));

        int iData = Szukaj(n => n.Contains("data") || n.Contains("date") || n.Contains("czas") || n.Contains("time"));
        int iGodz = Array.FindIndex(male, n => n.Contains("godzin") || n == "time" || n == "czas");
        if (iGodz == iData) iGodz = -1;
        int iMasa = Szukaj(n => (n.StartsWith("masa_kg") || n.StartsWith("masa ciała") || n.StartsWith("waga")
                                 || n.StartsWith("weight") || n == "masa" || n.StartsWith("masa (") || n.StartsWith("masa(")));
        int iBmi = Szukaj(n => n.StartsWith("bmi"));
        int iTl = Szukaj(n => (n.Contains("tłuszcz") || n.Contains("tluszcz") || n.Contains("body fat"))
                              && !n.Contains("trzew") && !n.Contains("podsk") && !n.Contains("masa"));

        if (iData < 0 || iMasa < 0)
            throw new FormatException($"Nie rozpoznano kolumny daty lub masy. Nagłówki: {string.Join(" | ", naglowki)}");

        var wynik = new List<Pomiar>();
        for (int w = 1; w < linie.Length; w++)
        {
            var k = Podziel(linie[w], sep);
            if (k.Length <= Math.Max(iData, iMasa)) continue;

            var tekstCzasu = iGodz >= 0 && iGodz < k.Length ? $"{k[iData]} {k[iGodz]}" : k[iData].Replace(",", "");
            if (!DateTime.TryParseExact(tekstCzasu.Trim(), Formaty, CultureInfo.InvariantCulture, DateTimeStyles.None, out var czas))
                throw new FormatException($"Wiersz {w + 1}: nieznany format daty \"{tekstCzasu}\".");

            var masa = Liczba(k[iMasa]);
            if (masa is null or <= 0) continue;

            var reszta = new Dictionary<string, string>();
            for (int i = 0; i < k.Length && i < naglowki.Length; i++)
                if (i != iData && i != iGodz && i != iMasa && i != iBmi && i != iTl && k[i] is not ("" or "--"))
                    reszta[naglowki[i]] = k[i];

            wynik.Add(new Pomiar
            {
                Czas = czas,
                MasaKg = masa.Value,
                Bmi = iBmi >= 0 && iBmi < k.Length ? Liczba(k[iBmi]) : null,
                TluszczProc = iTl >= 0 && iTl < k.Length ? Liczba(k[iTl]) : null,
                Dodatkowe = reszta.Count > 0 ? JsonSerializer.Serialize(reszta) : null,
                Zrodlo = "CSV",
            });
        }
        return wynik;
    }

    /// <summary>Dzieli wiersz z obsługą pól w cudzysłowie.</summary>
    static string[] Podziel(string linia, char sep)
    {
        var pola = new List<string>();
        var bufor = new System.Text.StringBuilder();
        bool wCudzyslowie = false;
        foreach (var c in linia)
        {
            if (c == '"') wCudzyslowie = !wCudzyslowie;
            else if (c == sep && !wCudzyslowie) { pola.Add(bufor.ToString().Trim()); bufor.Clear(); }
            else bufor.Append(c);
        }
        pola.Add(bufor.ToString().Trim());
        return pola.ToArray();
    }

    /// <summary>Liczba z kropką lub przecinkiem dziesiętnym; dopisek jednostki (kg, %) jest ignorowany.</summary>
    static double? Liczba(string s)
    {
        var czyste = s.Replace("kg", "", StringComparison.OrdinalIgnoreCase).Replace("%", "").Trim().Replace(',', '.');
        return double.TryParse(czyste, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;
    }
}
