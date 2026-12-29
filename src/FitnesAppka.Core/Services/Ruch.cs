using FitnesAppka.Data;
using FitnesAppka.Models;
using Microsoft.EntityFrameworkCore;

namespace FitnesAppka.Services;

/// <summary>Tydzień od poniedziałku: średnia dzienna aktywności i zmiana trendu masy.</summary>
public record Tydzien(DateTime Od, double? Srednia, double? ZmianaMasy);

/// <summary>Jak zmieniała się masa w tygodniach z większą i mniejszą aktywnością.</summary>
public record Porownanie(double Granica, double ZmianaPowyzej, double ZmianaPonizej, int Tygodnie);

public static class Ruch
{
    /// <summary>Tyle dni z danymi musi mieć tydzień, żeby jego średnia coś znaczyła.</summary>
    public const int MinDni = 4;
    public const int MinTygodni = 8;

    /// <summary>Zapisuje dni z Health Connect. Brak wartości nie kasuje tej, którą już mamy.</summary>
    public static async Task ZapiszAsync(AppDb db, IEnumerable<Aktywnosc> nowe)
    {
        var baza = await db.Aktywnosci.ToDictionaryAsync(a => a.Dzien);
        foreach (var n in nowe)
        {
            if (!baza.TryGetValue(n.Dzien.Date, out var a))
            {
                a = new Aktywnosc { Dzien = n.Dzien.Date };
                db.Aktywnosci.Add(a);
                baza[a.Dzien] = a;
            }
            a.Kroki = n.Kroki ?? a.Kroki;
            a.SenMin = n.SenMin ?? a.SenMin;
            a.TreningMin = n.TreningMin ?? a.TreningMin;
            a.Treningi = n.Treningi ?? a.Treningi;
        }
        await db.SaveChangesAsync();
    }

    /// <summary>Łączny czas odcinków w minutach. Nakładające się (ten sam sen z zegarka i telefonu) liczą się raz.</summary>
    public static int Minuty(IEnumerable<(DateTime od, DateTime do_)> odcinki)
    {
        double suma = 0;
        DateTime koniec = DateTime.MinValue;
        foreach (var (od, do_) in odcinki.OrderBy(o => o.od))
        {
            if (do_ <= koniec) continue;
            suma += (do_ - (od > koniec ? od : koniec)).TotalMinutes;
            koniec = do_;
        }
        return (int)Math.Round(suma);
    }

    /// <summary>Ile osobnych odcinków zostaje po złączeniu nakładających się.</summary>
    public static int Osobne(IEnumerable<(DateTime od, DateTime do_)> odcinki)
    {
        int ile = 0;
        DateTime koniec = DateTime.MinValue;
        foreach (var (od, do_) in odcinki.OrderBy(o => o.od))
        {
            if (od >= koniec) ile++;
            if (do_ > koniec) koniec = do_;
        }
        return ile;
    }

    public static DateTime Poniedzialek(DateTime d) => d.Date.AddDays(-(((int)d.DayOfWeek + 6) % 7));

    /// <param name="brakToZero">Dla treningów: dzień bez wpisu to dzień bez treningu, ale dopiero od pierwszego wpisu.</param>
    public static List<Tydzien> Tygodnie(IReadOnlyList<Aktywnosc> dni, Func<Aktywnosc, double?> pole, IEnumerable<Punkt> masa,
        DateTime od, DateTime dzis, bool brakToZero = false) =>
        Tygodnie(dni.Where(d => pole(d) is not null).ToDictionary(d => d.Dzien.Date, d => pole(d)!.Value), masa, od, dzis, brakToZero);

    /// <param name="wartosci">Dzień i jego wartość.</param>
    public static List<Tydzien> Tygodnie(IReadOnlyDictionary<DateTime, double> wartosci, IEnumerable<Punkt> masa, DateTime od, DateTime dzis, bool brakToZero = false)
    {
        var pierwszy = wartosci.Count > 0 ? wartosci.Keys.Min() : DateTime.MaxValue;
        var linie = Trend.Okresy(masa).Select(o => Trend.Linia(o)).Where(l => l.Count > 1).ToList();
        double? MasaW(List<Punkt> linia, DateTime t) =>
            t < linia[0].Czas.Date || t > linia[^1].Czas.Date.AddDays(1) ? null : linia.MinBy(p => Math.Abs((p.Czas - t).TotalHours)).Wartosc;

        var wynik = new List<Tydzien>();
        for (var t = Poniedzialek(od); t <= dzis; t = t.AddDays(7))
        {
            var w = new List<double>();
            // Dzisiejszy dzień jeszcze trwa, więc zaniżałby średnią.
            for (var d = t; d < t.AddDays(7) && d < dzis.Date; d = d.AddDays(1))
                if (wartosci.TryGetValue(d, out var v)) w.Add(v);
                else if (brakToZero && d >= pierwszy) w.Add(0);
            var zmiana = linie.Select(l => MasaW(l, t.AddDays(7)) - MasaW(l, t)).FirstOrDefault(z => z is not null);
            wynik.Add(new(t, w.Count >= MinDni ? w.Average() : null, zmiana));
        }
        return wynik;
    }

    /// <summary>Dzieli tygodnie medianą aktywności. Null przy mniej niż 8 pełnych tygodniach albo stałej aktywności.</summary>
    public static Porownanie? Porownaj(IEnumerable<Tydzien> tygodnie)
    {
        var t = tygodnie.Where(x => x.Srednia is not null && x.ZmianaMasy is not null).ToList();
        if (t.Count < MinTygodni) return null;
        double granica = Trend.Mediana(t.Select(x => x.Srednia!.Value));
        var wyzej = t.Where(x => x.Srednia > granica).ToList();
        var nizej = t.Where(x => x.Srednia <= granica).ToList();
        if (wyzej.Count < 3 || nizej.Count < 3) return null;
        return new(granica, wyzej.Average(x => x.ZmianaMasy!.Value), nizej.Average(x => x.ZmianaMasy!.Value), t.Count);
    }
}
