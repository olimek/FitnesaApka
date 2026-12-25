namespace FitnesAppka.Services;

/// <summary>Kiedy masa dojdzie do celu, jeśli tempo się utrzyma.</summary>
/// <param name="Najwczesniej">Początek zakresu 80%.</param>
/// <param name="Najpozniej">Koniec zakresu 80%. Null = tempo jest zbyt niepewne, by go podać.</param>
public record Prognoza(DateTime Data, DateTime Najwczesniej, DateTime? Najpozniej)
{
    public const int NajdalejDni = 728;

    /// <summary>
    /// Zwykłe wahania masy z dnia na dzień [kg]. Założenie, nie pomiar: bez niego trzy ważenia leżące
    /// przypadkiem na prostej dałyby pozornie dokładną datę.
    /// </summary>
    public const double WahaniaKg = 0.5;

    /// <summary>Kwantyl 0,9 rozkładu t (przedział dwustronny 80%) dla 1, 2, 3… stopni swobody.</summary>
    static readonly double[] KwantylT = { 3.078, 1.886, 1.638, 1.533, 1.476, 1.440, 1.415, 1.397, 1.383, 1.372 };

    /// <summary>
    /// Prosta o nachyleniu z <see cref="Trend.LiczTempo"/>, wokół niej pas niepewności średniej z regresji.
    /// Zakres dat to przecięcia brzegów pasa z celem. Null, gdy brak tempa, tempo jest stabilne albo prosta
    /// nie dochodzi do celu w 2 lata.
    /// </summary>
    public static Prognoza? Licz(IEnumerable<Punkt> masa, double cel)
    {
        var punkty = masa as IReadOnlyCollection<Punkt> ?? masa.ToList();
        var tempo = Trend.LiczTempo(punkty);
        if (tempo is null || tempo.Stabilnie) return null;

        var dni = Trend.Dzienne(punkty.Where(p => p.Czas >= tempo.Od && p.Czas <= tempo.Do));
        double a = tempo.NaTydzien / 7;
        var xy = dni.Select(p => (x: (p.Czas - tempo.Do).TotalDays, y: p.Wartosc)).ToList(); // x = 0: ostatni pomiar
        double b = Trend.Mediana(xy.Select(p => p.y - a * p.x));
        int kierunek = Math.Sign(a);
        if (kierunek * (cel - b) <= 0) return null; // cel już miniony albo po drugiej stronie

        double data = (cel - b) / a;
        if (data > NajdalejDni) return null;

        int n = xy.Count;
        double sx = xy.Average(p => p.x), sxx = xy.Sum(p => (p.x - sx) * (p.x - sx));
        var odchylenia = xy.Select(p => Math.Abs(p.y - a * p.x - b)).ToList();
        // Przy większej liczbie pomiarów rozrzut z mediany odchyleń, żeby jeden dziwny pomiar nie rozdmuchał zakresu.
        double reszty = n >= 8 ? 1.4826 * Trend.Mediana(odchylenia) : Math.Sqrt(odchylenia.Sum(o => o * o) / (n - 2));
        double t = n - 2 <= KwantylT.Length ? KwantylT[n - 3] : 1.33;
        double s = t * Math.Max(reszty, WahaniaKg);
        // Ile brakuje do celu (dodatnie = jeszcze nie), gdy masa idzie brzegiem pasa.
        double Brak(double x, int brzeg) => kierunek * (cel - (b + a * x)) - brzeg * s * Math.Sqrt(1.0 / n + (x - sx) * (x - sx) / sxx);

        int od = Enumerable.Range(0, (int)Math.Ceiling(data) + 1).First(x => Brak(x, 1) <= 0 || x >= data);
        int? do_ = Enumerable.Range((int)data, NajdalejDni - (int)data + 1).Select(x => (int?)x).FirstOrDefault(x => Brak(x!.Value, -1) <= 0);
        return new(tempo.Do.AddDays(data), tempo.Do.AddDays(Math.Min(od, data)), do_ is int k ? tempo.Do.AddDays(Math.Max(k, data)) : null);
    }
}

/// <summary>Cele pośrednie: okrągłe odległości od celu, np. co 2 kg.</summary>
/// <param name="Nastepny">Najbliższy nieosiągnięty. Null = wszystkie osiągnięte.</param>
public record Etapy(IReadOnlyList<double> Progi, int Osiagniete, double? Nastepny)
{
    /// <param name="najlepsza">Masa najbliższa celowi od chwili jego ustawienia. Etap raz osiągnięty zostaje osiągnięty.</param>
    public static Etapy? Licz(double start, double cel, double krok, double najlepsza)
    {
        if (krok <= 0 || Math.Abs(start - cel) < 1e-6) return null;
        int kierunek = Math.Sign(cel - start);
        var progi = new List<double>();
        for (int i = 0; Math.Abs(start - cel) - i * krok > 1e-6; i++) progi.Insert(0, Math.Round(cel - kierunek * i * krok, 2));
        int osiagniete = progi.Count(p => kierunek * (najlepsza - p) >= -1e-6);
        return new(progi, osiagniete, osiagniete < progi.Count ? progi[osiagniete] : null);
    }
}
