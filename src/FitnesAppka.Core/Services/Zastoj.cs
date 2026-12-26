namespace FitnesAppka.Services;

/// <summary>Okres, w którym trend masy praktycznie stoi.</summary>
public record Zastoj(DateTime Od, DateTime Do)
{
    public const int MinDni = 21;
    /// <summary>Tyle różnych dni z ważeniem trzeba, żeby odróżnić zastój od przypadku.</summary>
    public const int MinWazen = 5;

    public int Dni => (Do.Date - Od.Date).Days;

    /// <summary>
    /// Zastój: przez co najmniej 21 dni do ostatniego ważenia trend (mediana nachyleń) zmienił się w sumie o mniej
    /// niż zwykłe wahania dobowe, czyli 0,5 kg. Początek to najdłuższy taki okres liczony wstecz.
    /// </summary>
    public static Zastoj? Licz(IEnumerable<Punkt> masa)
    {
        var okres = Trend.Okresy(masa).LastOrDefault();
        if (okres is null) return null;
        var dni = Trend.Dzienne(okres);
        var koniec = dni[^1].Czas;
        Zastoj? wynik = null;
        for (int i = dni.Count - MinWazen; i >= 0; i--)
        {
            double dlugosc = (koniec - dni[i].Czas).TotalDays;
            if (dlugosc < MinDni) continue;
            if (Math.Abs(Trend.Nachylenie(dni.Skip(i).ToList()) * dlugosc) >= Prognoza.WahaniaKg) break;
            wynik = new(dni[i].Czas, koniec);
        }
        return wynik;
    }

    /// <summary>Zmiana talii w czasie zastoju [cm]. Null, gdy nie ma pomiaru z jego początku i z późniejszego czasu.</summary>
    public double? ZmianaTalii(IEnumerable<Punkt> talia)
    {
        var lista = talia.OrderBy(p => p.Czas).ToList();
        var przed = lista.Where(p => p.Czas >= Od.AddDays(-30) && p.Czas <= Od.AddDays(7)).ToList();
        var po = lista.Where(p => p.Czas >= Od.AddDays(14)).ToList();
        return przed.Count > 0 && po.Count > 0 ? po[^1].Wartosc - przed[^1].Wartosc : null;
    }
}
