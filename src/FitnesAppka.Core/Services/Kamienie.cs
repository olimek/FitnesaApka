namespace FitnesAppka.Services;

public enum RodzajKamienia { Rekord, Krok }

/// <summary>Kamień milowy masy.</summary>
/// <param name="Kiedy">Ważenie, które go osiągnęło.</param>
/// <param name="Wartosc">Rekord: nowa masa. Krok: ile kg od startu (5, 10, 15...).</param>
/// <param name="Poprzedni">Rekord: poprzednia skrajna masa. Krok: masa startowa.</param>
/// <param name="CalaHistoria">Rekord obejmuje całą historię, krótszą niż rok.</param>
public record Kamien(RodzajKamienia Rodzaj, DateTime Kiedy, double Wartosc, Punkt Poprzedni, bool CalaHistoria = false)
{
    /// <summary>Stały dla tego samego osiągnięcia, żeby zamknięty komunikat nie wracał.</summary>
    public string Id => Rodzaj == RodzajKamienia.Rekord ? $"rekord-{Kiedy:yyyyMMdd}" : $"krok-{Wartosc:0}-{Poprzedni.Czas:yyyyMMdd}";
}

public static class Kamienie
{
    public const int KrokKg = 5;
    /// <summary>Komunikat dotyczy świeżego osiągnięcia.</summary>
    const int SwiezeDni = 14;
    /// <summary>Podczas zwykłego spadku każde ważenie bywa najniższe. Rekord liczy się, gdy poprzedni ma co najmniej tyle dni.</summary>
    const int StaryRekordDni = 30;
    const int MinHistoriaDni = 90;

    /// <param name="start">Masa i dzień ustawienia celu. Null: najwyższa (najniższa) masa z ostatniego roku.</param>
    /// <param name="wDol">False, gdy celem jest przybranie na masie.</param>
    /// <returns>Świeże osiągnięcia, od najważniejszego.</returns>
    public static List<Kamien> Licz(IEnumerable<Punkt> masa, Punkt? start, bool wDol, DateTime dzis)
    {
        double znak = wDol ? 1 : -1;
        // Po odwróceniu znaku przybieranie liczy się tak samo jak spadek.
        var dni = Trend.Dzienne(masa).Select(p => p with { Wartosc = p.Wartosc * znak }).ToList();
        var wynik = new List<Kamien>();
        if (dni.Count == 0) return wynik;
        var od = dzis.Date.AddDays(-SwiezeDni);

        if (Krok(dni, start is Punkt s ? s with { Wartosc = s.Wartosc * znak } : null) is { } k && k.Kiedy >= od)
            wynik.Add(k with { Poprzedni = k.Poprzedni with { Wartosc = k.Poprzedni.Wartosc * znak } });
        if (Rekord(dni, od) is { } r)
            wynik.Add(r with { Wartosc = r.Wartosc * znak, Poprzedni = r.Poprzedni with { Wartosc = r.Poprzedni.Wartosc * znak } });
        return wynik;
    }

    static Kamien? Rekord(List<Punkt> dni, DateTime od)
    {
        for (int i = dni.Count - 1; i > 0 && dni[i].Czas >= od; i--)
        {
            var przed = dni.Take(i).Where(p => p.Czas >= dni[i].Czas.AddYears(-1)).ToList();
            if (przed.Count == 0 || (dni[i].Czas - przed[0].Czas).TotalDays < MinHistoriaDni) continue;
            // Przy równych wartościach liczy się ostatnia.
            var poprzedni = przed.OrderBy(p => p.Wartosc).ThenByDescending(p => p.Czas).First();
            if (dni[i].Wartosc < poprzedni.Wartosc && (dni[i].Czas - poprzedni.Czas).TotalDays >= StaryRekordDni)
                return new(RodzajKamienia.Rekord, dni[i].Czas, dni[i].Wartosc, poprzedni, CalaHistoria: przed.Count == i && przed[0].Czas > dni[i].Czas.AddYears(-1).AddDays(StaryRekordDni));
        }
        return null;
    }

    /// <summary>Kolejne 5 kg od startu. Liczy się mediana 3 ostatnich dni, więc jedno niskie ważenie nie wystarcza.</summary>
    static Kamien? Krok(List<Punkt> dni, Punkt? start)
    {
        Punkt Mediana3(int i) => new(dni[i].Czas, Trend.Mediana(dni.Skip(i - 2).Take(3).Select(p => p.Wartosc)));
        if (start is null)
        {
            var rok = Enumerable.Range(0, dni.Count).Where(i => i >= 2 && dni[i].Czas >= dni[^1].Czas.AddYears(-1)).Select(Mediana3).ToList();
            if (rok.Count == 0) return null;
            start = rok.MaxBy(p => p.Wartosc);
        }
        Kamien? ostatni = null;
        for (int i = 2; i < dni.Count; i++)
        {
            // Wszystkie 3 dni muszą być po starcie.
            if (dni[i - 2].Czas.Date < start.Value.Czas.Date) continue;
            int kroki = (int)Math.Floor((start.Value.Wartosc - Mediana3(i).Wartosc) / KrokKg + 1e-9);
            if (kroki > 0 && kroki * KrokKg > (ostatni?.Wartosc ?? 0)) ostatni = new(RodzajKamienia.Krok, dni[i].Czas, kroki * KrokKg, start.Value);
        }
        return ostatni;
    }
}
