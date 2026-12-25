namespace FitnesAppka.Services;

public static class Trend
{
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

    /// <summary>
    /// Średnia z 7 dni dla każdego punktu. Pusta lista, gdy pomiary są rzadsze niż ok. 3 na tydzień.
    /// </summary>
    public static List<(DateTime czas, double wartosc)> Srednia7(IReadOnlyList<(DateTime czas, double wartosc)> punkty)
    {
        if (punkty.Count < 3) return new();
        var posortowane = punkty.OrderBy(p => p.czas).ToList();
        var tygodnie = Math.Max(1, (posortowane[^1].czas - posortowane[0].czas).TotalDays / 7);
        if (posortowane.Count / tygodnie < 3) return new();

        return posortowane.Select(p => (p.czas,
            posortowane.Where(q => q.czas <= p.czas && q.czas > p.czas.AddDays(-7)).Average(q => q.wartosc))).ToList();
    }
}
