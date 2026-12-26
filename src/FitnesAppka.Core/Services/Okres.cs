using FitnesAppka.Models;

namespace FitnesAppka.Services;

/// <summary>Średnie z dowolnego zakresu dni, do porównania z innym zakresem. Null = za mało danych.</summary>
/// <param name="Tempo">Zmiana masy w kg na tydzień.</param>
/// <param name="Treningi">Liczba treningów na tydzień.</param>
public record Okres(int DniWazenia, double? Masa, double? Tempo, double? Talia, double? Kroki, double? SenMin, double? Treningi)
{
    /// <param name="od">Pierwszy dzień.</param>
    /// <param name="do_">Ostatni dzień, włącznie.</param>
    /// <param name="dzis">Dzisiejsza aktywność jeszcze trwa, więc jej nie liczymy.</param>
    public static Okres Licz(IEnumerable<Punkt> masa, IEnumerable<Punkt> talia, IReadOnlyList<Aktywnosc> aktywnosci, DateTime od, DateTime do_, DateTime dzis)
    {
        bool W(DateTime d) => d.Date >= od.Date && d.Date <= do_.Date;
        var m = Trend.Dzienne(masa.Where(p => W(p.Czas)));
        var t = talia.Where(p => W(p.Czas)).ToList();
        var a = aktywnosci.Where(x => W(x.Dzien) && x.Dzien.Date < dzis.Date).ToList();

        double? Srednia(Func<Aktywnosc, double?> pole)
        {
            var v = a.Select(pole).OfType<double>().ToList();
            return v.Count >= Ruch.MinDni ? v.Average() : null;
        }

        double? treningi = null;
        // Dzień bez wpisu to dzień bez treningu, ale dopiero od pierwszego wpisu w historii.
        if (aktywnosci.Where(x => x.Treningi is not null).Select(x => (DateTime?)x.Dzien.Date).Min() is DateTime pierwszy)
        {
            var start = pierwszy > od.Date ? pierwszy : od.Date;
            var koniec = do_.Date < dzis.Date ? do_.Date : dzis.Date.AddDays(-1);
            int dni = (koniec - start).Days + 1;
            if (dni >= 7) treningi = a.Sum(x => x.Treningi ?? 0) * 7.0 / dni;
        }

        return new(m.Count,
            m.Count > 0 ? m.Average(p => p.Wartosc) : null,
            m.Count >= 3 && (m[^1].Czas - m[0].Czas).TotalDays >= 14 ? Trend.Nachylenie(m) * 7 : null,
            t.Count > 0 ? t.Average(p => p.Wartosc) : null,
            Srednia(x => x.Kroki), Srednia(x => x.SenMin), treningi);
    }
}
