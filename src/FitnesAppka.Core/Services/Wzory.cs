using FitnesAppka.Models;

namespace FitnesAppka.Services;

/// <summary>Wartość wyliczona. Null = nie da się policzyć.</summary>
public record Szacunek(string Nazwa, double? Wartosc, string Jednostka);

/// <summary>Współczynniki tłuszcz[%] = A × masa + B, dopasowane do własnych danych użytkownika.</summary>
public record DopasowanieTluszczu(double A, double B)
{
    public double Licz(double masa) => A * masa + B;
}

/// <summary>Wartości pochodne od masy i tłuszczu. To szacunki, nie pomiary.</summary>
public static class Wzory
{
    /// <summary>Regresja liniowa tłuszcz(masa). Wymaga ≥ 5 pomiarów z różnymi masami.</summary>
    public static DopasowanieTluszczu? Dopasuj(IEnumerable<Pomiar> pomiary)
    {
        var punkty = pomiary.Where(p => p.TluszczProc is not null)
            .Select(p => (x: p.MasaKg, y: p.TluszczProc!.Value)).ToList();
        if (punkty.Count < 5) return null;
        var prosta = Trend.Regresja(punkty);
        return prosta is null ? null : new DopasowanieTluszczu(prosta.Value.a, prosta.Value.b);
    }

    /// <summary>Wzrost [m] wyliczony z BMI zapisanych w pomiarach (mediana).</summary>
    public static double? WzrostZBmi(IEnumerable<Pomiar> pomiary)
    {
        var w = pomiary.Where(p => p.Bmi is > 0).Select(p => Math.Sqrt(p.MasaKg / p.Bmi!.Value)).OrderBy(x => x).ToList();
        return w.Count == 0 ? null : Math.Round(w[w.Count / 2], 2);
    }

    /// <summary>Fragmenty nagłówków CSV Renpho odpowiadające szacunkom.</summary>
    static readonly (string nazwa, string[] slowa)[] Odpowiedniki =
    {
        ("Masa beztłuszczowa", new[] { "beztłuszcz", "fat-free", "fat free" }),
        ("Masa mięśniowa", new[] { "masa mięś", "muscle mass" }),
        ("Masa kostna", new[] { "kost", "kości", "bone" }),
        ("Woda", new[] { "wod", "water" }),
        ("Mięśnie szkieletowe", new[] { "szkielet", "skeletal" }),
        ("Białko", new[] { "białk", "protein" }),
        ("Tłuszcz podskórny", new[] { "podskór", "subcutaneous" }),
        ("BMR", new[] { "bmr", "podstawow", "basal" }),
    };

    /// <summary>Szacunki, których nie ma już wśród wartości z CSV Renpho.</summary>
    public static List<Szacunek> BezPowtorzen(IEnumerable<Szacunek> szacunki, IEnumerable<string> naglowkiCsv)
    {
        var male = naglowkiCsv.Select(n => n.ToLowerInvariant()).ToList();
        return szacunki.Where(s => !Odpowiedniki.Any(o => o.nazwa == s.Nazwa && male.Any(n => o.slowa.Any(n.Contains)))).ToList();
    }

    public static List<Szacunek> Licz(Pomiar p, DopasowanieTluszczu? dopasowanie, double? wzrostM)
    {
        double? t = p.TluszczProc ?? dopasowanie?.Licz(p.MasaKg);
        double? lbm = t is null ? null : p.MasaKg * (1 - t / 100);
        double? kosci = 0.05 * lbm;
        double? woda = 0.7220 * (100 - t);
        double? bmi = p.Bmi ?? (wzrostM is > 0 ? p.MasaKg / (wzrostM * wzrostM) : null);

        return new List<Szacunek>
        {
            new("BMI", bmi, ""),
            new(p.TluszczProc is null ? "Tłuszcz (z masy)" : "Tłuszcz", t, "%"),
            new("Masa beztłuszczowa", lbm, "kg"),
            new("Masa mięśniowa", lbm - kosci, "kg"),
            new("Masa kostna", kosci, "kg"),
            new("Woda", woda, "%"),
            new("Mięśnie szkieletowe", 0.6435 * (100 - t), "%"),
            new("Białko", 100 - t - woda - 100 * kosci / p.MasaKg, "%"),
            new("Tłuszcz podskórny", 0.868 * t, "%"),
            new("BMR", 370 + 21.6 * lbm, "kcal"),
        };
    }
}
