namespace FitnesAppka.Services;

/// <summary>Wynik, który nie pasuje do sąsiednich pomiarów.</summary>
/// <param name="Typowa">Mediana najbliższych w czasie pomiarów.</param>
/// <param name="Roznica">Nowy wynik minus typowa wartość.</param>
public record Odchylenie(double Typowa, double Roznica);

/// <summary>Wyłapuje literówki i ważenie innej osoby. Tylko pyta, o niczym nie decyduje.</summary>
public static class Kontrola
{
    const int IleDni = 5, OknoDni = 21;

    /// <summary>Od 3 kg. Po tygodniu bez ważenia dopuszczamy 1 kg więcej na każdy tydzień, najwyżej 10 kg.</summary>
    public static Odchylenie? Masa(IEnumerable<Punkt> dotad, Punkt nowy) =>
        Sprawdz(dotad, nowy, _ => 3, wolneDni: 7, naTydzien: 1, najwyzej: 10);

    /// <summary>Od 5 cm, a dla obwodów poniżej 50 cm (szyja, ramię, łydka) od 3 cm.</summary>
    public static Odchylenie? Obwod(IEnumerable<Punkt> dotad, Punkt nowy) =>
        Sprawdz(dotad, nowy, typowa => typowa < 50 ? 3 : 5, wolneDni: 14, naTydzien: 0.5, najwyzej: 15);

    static Odchylenie? Sprawdz(IEnumerable<Punkt> dotad, Punkt nowy, Func<double, double> prog, int wolneDni, double naTydzien, double najwyzej)
    {
        double Odstep(Punkt p) => Math.Abs((p.Czas - nowy.Czas).TotalDays);
        var wszystkie = dotad.ToList();
        if (wszystkie.Count == 0) return null;
        var najblizszy = wszystkie.MinBy(Odstep);
        double przerwa = Odstep(najblizszy);
        var sasiedzi = Trend.Dzienne(wszystkie.Where(p => Odstep(p) <= przerwa + OknoDni)).OrderBy(Odstep).Take(IleDni).ToList();
        double typowa = Trend.Mediana(sasiedzi.Select(p => p.Wartosc));

        double granica = Math.Min(najwyzej, prog(typowa) + naTydzien * Math.Max(0, przerwa - wolneDni) / 7);
        // Zgodność z samym najbliższym pomiarem wystarcza: po potwierdzonej dużej zmianie nie pytamy drugi raz.
        bool odstaje = Math.Abs(nowy.Wartosc - typowa) > granica && Math.Abs(nowy.Wartosc - najblizszy.Wartosc) > granica;
        return odstaje ? new(typowa, nowy.Wartosc - typowa) : null;
    }
}
