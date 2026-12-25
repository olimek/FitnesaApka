namespace FitnesAppka.Services;

/// <summary>Wartość w czasie: masa albo obwód.</summary>
public readonly record struct Punkt(DateTime Czas, double Wartosc);

/// <summary>Tempo zmian z ostatniego ciągłego okresu pomiarów.</summary>
/// <param name="NaTydzien">Zmiana na tydzień; ujemna = spadek.</param>
public record Tempo(double NaTydzien, DateTime Od, DateTime Do, int Pomiary)
{
    /// <summary>Poniżej tej zmiany na tydzień wartość uznajemy za stabilną.</summary>
    public const double ProgStabilny = 0.1;
    public bool Stabilnie => Math.Abs(NaTydzien) < ProgStabilny;
}

/// <summary>Wygładzanie i tempo dla nieregularnych pomiarów. Przerwa w pomiarach nigdy nie jest zgadywana.</summary>
public static class Trend
{
    /// <summary>Dłuższa przerwa dzieli dane na osobne okresy.</summary>
    public const int PrzerwaDni = 30;
    /// <summary>Tempo liczymy z tylu ostatnich dni.</summary>
    public const int OknoTempaDni = 42;

    /// <summary>Regresja liniowa y = a·x + b. Null, gdy mniej niż 2 różne x.</summary>
    public static (double a, double b)? Regresja(IReadOnlyList<(double x, double y)> punkty)
    {
        if (punkty.Count < 2) return null;
        double sx = punkty.Average(p => p.x), sy = punkty.Average(p => p.y);
        double licznik = 0, mianownik = 0;
        foreach (var (x, y) in punkty)
        {
            licznik += (x - sx) * (y - sy);
            mianownik += (x - sx) * (x - sx);
        }
        if (mianownik < 1e-9) return null;
        double a = licznik / mianownik;
        return (a, sy - a * sx);
    }

    /// <summary>Dzieli pomiary na okresy bez przerw dłuższych niż <see cref="PrzerwaDni"/>.</summary>
    public static List<List<Punkt>> Okresy(IEnumerable<Punkt> punkty)
    {
        var wynik = new List<List<Punkt>>();
        foreach (var p in punkty.OrderBy(p => p.Czas))
        {
            if (wynik.Count == 0 || (p.Czas - wynik[^1][^1].Czas).TotalDays > PrzerwaDni)
                wynik.Add(new());
            wynik[^1].Add(p);
        }
        return wynik;
    }

    /// <summary>
    /// Linia trendu jednego okresu, punkt na każdy dzień: lokalna regresja liniowa z wagami Gaussa.
    /// Nie opóźnia się względem danych jak średnia krocząca. Pusta, gdy okres ma mniej niż 3 dni pomiarowe.
    /// </summary>
    public static List<Punkt> Linia(IReadOnlyList<Punkt> okres)
    {
        var dni = Dzienne(okres);
        if (dni.Count < 3) return new();
        var t0 = dni[0].Czas;
        double dlugosc = (dni[^1].Czas - t0).TotalDays;
        // Przy ≥ 3 pomiarach w tygodniu wystarcza okno ok. tygodnia, przy rzadszych ok. miesiąca.
        double szerokosc = dni.Count / Math.Max(1, dlugosc / 7) >= 3 ? 3.5 : 14;

        var xy = dni.Select(p => (x: (p.Czas - t0).TotalDays, y: p.Wartosc)).ToList();
        var wynik = new List<Punkt>();
        int kroki = Math.Max(1, (int)Math.Ceiling(dlugosc));
        for (int i = 0; i <= kroki; i++)
        {
            double x = dlugosc * i / kroki;
            wynik.Add(new(t0.AddDays(x), Lokalnie(xy, x, szerokosc)));
        }
        return wynik;
    }

    static double Lokalnie(List<(double x, double y)> xy, double x0, double h)
    {
        double w = 0, wx = 0, wy = 0, wxx = 0, wxy = 0;
        foreach (var (x, y) in xy)
        {
            double d = x - x0, k = Math.Exp(-0.5 * d * d / (h * h));
            w += k; wx += k * d; wy += k * y; wxx += k * d * d; wxy += k * d * y;
        }
        double wyznacznik = w * wxx - wx * wx;
        // Za mało rozrzutu wokół punktu: zwykła średnia ważona.
        return wyznacznik < 1e-6 * w * w ? wy / w : (wxx * wy - wx * wxy) / wyznacznik;
    }

    /// <summary>
    /// Tempo z ostatniego okresu (do 42 dni wstecz od ostatniego pomiaru) metodą Theila–Sena: mediana nachyleń
    /// wszystkich par, więc jeden odstający pomiar go nie psuje. Null przy &lt; 3 dniach pomiarowych lub &lt; 14 dniach.
    /// </summary>
    public static Tempo? LiczTempo(IEnumerable<Punkt> punkty)
    {
        var okres = Okresy(punkty).LastOrDefault();
        if (okres is null) return null;
        var od = okres[^1].Czas.AddDays(-OknoTempaDni);
        var dni = Dzienne(okres.Where(p => p.Czas >= od));
        if (dni.Count < 3 || (dni[^1].Czas - dni[0].Czas).TotalDays < 14) return null;

        var nachylenia = new List<double>();
        for (int i = 0; i < dni.Count; i++)
            for (int j = i + 1; j < dni.Count; j++)
                nachylenia.Add((dni[j].Wartosc - dni[i].Wartosc) / (dni[j].Czas - dni[i].Czas).TotalDays);
        return new(Mediana(nachylenia) * 7, dni[0].Czas, dni[^1].Czas, dni.Count);
    }

    /// <summary>Data osiągnięcia celu przy obecnym tempie. Null, gdy tempo jest stabilne, w złą stronę lub to ponad 2 lata.</summary>
    public static DateTime? DataCelu(double teraz, double cel, Tempo? tempo)
    {
        if (tempo is null || tempo.Stabilnie) return null;
        double tygodnie = (cel - teraz) / tempo.NaTydzien;
        return tygodnie is > 0 and <= 104 ? tempo.Do.AddDays(tygodnie * 7) : null;
    }

    /// <summary>Jedna wartość na dzień (mediana), żeby powtórzone ważenie nie liczyło się podwójnie.</summary>
    static List<Punkt> Dzienne(IEnumerable<Punkt> punkty) =>
        punkty.GroupBy(p => p.Czas.Date).OrderBy(g => g.Key)
            .Select(g => new Punkt(g.Min(p => p.Czas), Mediana(g.Select(p => p.Wartosc)))).ToList();

    static double Mediana(IEnumerable<double> v)
    {
        var s = v.OrderBy(x => x).ToList();
        return s.Count % 2 == 1 ? s[s.Count / 2] : (s[s.Count / 2 - 1] + s[s.Count / 2]) / 2;
    }
}
