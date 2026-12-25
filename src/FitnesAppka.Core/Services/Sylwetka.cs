using FitnesAppka.Models;

namespace FitnesAppka.Services;

public enum Plec { Mezczyzna = 1, Kobieta = 2 }

public enum StrefaTalii { Ponizej, WNormie, Podwyzszona, Wysoka }

/// <summary>Wskaźniki z obwodów, niezależne od wagi.</summary>
public static class Sylwetka
{
    /// <summary>Szyja zmienia się wolno, więc można użyć pomiaru z innego dnia, ale nie starszego niż tyle dni.</summary>
    public const int SzyjaDni = 90;
    public const int BiodraDni = 30;

    /// <summary>
    /// Tłuszcz [%] metodą US Navy (Hodgdon i Beckett 1984), wszystko w cm. Gęstość ciała przelicza wzór Siriego.
    /// Null, gdy wynik jest poza zakresem, w którym wzór ma sens.
    /// </summary>
    public static double? TluszczNavy(Plec plec, double wzrost, double talia, double szyja, double? biodra)
    {
        double obwod = plec == Plec.Kobieta ? talia + (biodra ?? double.NaN) - szyja : talia - szyja;
        if (!(obwod > 0) || wzrost <= 0) return null;
        double gestosc = plec == Plec.Kobieta
            ? 1.29579 - 0.35004 * Math.Log10(obwod) + 0.22100 * Math.Log10(wzrost)
            : 1.0324 - 0.19077 * Math.Log10(obwod) + 0.15456 * Math.Log10(wzrost);
        double t = 495 / gestosc - 450;
        return t is >= 3 and <= 60 ? t : null;
    }

    /// <summary>Błąd standardowy metody w punktach procentowych, z tych samych prac.</summary>
    public static double BladNavy(Plec plec) => plec == Plec.Kobieta ? 3.7 : 3.5;

    public static List<Punkt> SeriaTluszczu(IReadOnlyList<Obwod> obwody, Plec plec, double wzrost)
    {
        double? Najblizszy(DateTime czas, Func<Obwod, double?> pole, int dni) => obwody
            .Where(o => pole(o) is not null && Math.Abs((o.Czas - czas).TotalDays) <= dni)
            .OrderBy(o => Math.Abs((o.Czas - czas).TotalDays)).Select(pole).FirstOrDefault();

        var wynik = new List<Punkt>();
        foreach (var o in obwody.Where(o => o.Talia is not null).OrderBy(o => o.Czas))
            if (Najblizszy(o.Czas, x => x.Szyja, SzyjaDni) is double szyja
                && TluszczNavy(plec, wzrost, o.Talia!.Value, szyja, Najblizszy(o.Czas, x => x.Biodra, BiodraDni)) is double t)
                wynik.Add(new(o.Czas, t));
        return wynik;
    }

    public static List<Punkt> SeriaTaliaWzrost(IEnumerable<Obwod> obwody, double wzrost) =>
        obwody.Where(o => o.Talia is not null).OrderBy(o => o.Czas).Select(o => new Punkt(o.Czas, o.Talia!.Value / wzrost)).ToList();

    /// <summary>Progi NICE NG246: 0,5 i 0,6, liczone z wartości zaokrąglonej do 2 miejsc, czyli tej na ekranie.</summary>
    public static StrefaTalii Strefa(double stosunek) => Math.Round(stosunek, 2) switch
    {
        < 0.4 => StrefaTalii.Ponizej, < 0.5 => StrefaTalii.WNormie, < 0.6 => StrefaTalii.Podwyzszona, _ => StrefaTalii.Wysoka,
    };

    /// <summary>Pomiar masy najbliższy danej chwili, nie dalej niż tydzień.</summary>
    public static double? MasaWtedy(IEnumerable<Punkt> masa, DateTime czas) => masa
        .Where(p => Math.Abs((p.Czas - czas).TotalDays) <= 7)
        .OrderBy(p => Math.Abs((p.Czas - czas).TotalDays)).Select(p => (double?)p.Wartosc).FirstOrDefault();
}
