namespace FitnesAppka.Services;

public enum Czynnosc { Waga, Obwody, Zdjecia }

/// <param name="DniWazenia">Puste = bez przypomnień o ważeniu.</param>
/// <param name="ObwodyCo">Co ile dni; 0 = wyłączone.</param>
/// <param name="ZdjeciaCo">Co ile dni; 0 = wyłączone.</param>
public record PlanPrzypomnien(IReadOnlySet<DayOfWeek> DniWazenia, int ObwodyCo, int ZdjeciaCo, TimeSpan Godzina)
{
    public bool Wlaczony => DniWazenia.Count > 0 || ObwodyCo > 0 || ZdjeciaCo > 0;
}

/// <summary>Kiedy i o czym przypomnieć. Zrobione w terminie nie przypomina, zaległe przypomina raz na tydzień.</summary>
public static class Przypomnienia
{
    const int PonawiajCo = 7;

    /// <param name="ostatnio">Ostatni wpis danej czynności; brak = liczymy od włączenia przypomnień.</param>
    public static List<Czynnosc> NaDzien(PlanPrzypomnien plan, DateTime dzien, IReadOnlyDictionary<Czynnosc, DateTime> ostatnio, DateTime wlaczono)
    {
        var wynik = new List<Czynnosc>();
        if (plan.DniWazenia.Contains(dzien.DayOfWeek) && !(ostatnio.TryGetValue(Czynnosc.Waga, out var w) && w.Date >= dzien.Date))
            wynik.Add(Czynnosc.Waga);
        foreach (var (c, co) in new[] { (Czynnosc.Obwody, plan.ObwodyCo), (Czynnosc.Zdjecia, plan.ZdjeciaCo) })
        {
            if (co <= 0) continue;
            // Nic jeszcze nie ma: pierwsze przypomnienie dzień po włączeniu.
            var termin = ostatnio.TryGetValue(c, out var o) ? o.Date.AddDays(co) : wlaczono.Date.AddDays(1);
            // Termin sprzed włączenia przypomnień też zaczyna się liczyć od włączenia.
            if (termin <= wlaczono.Date) termin = wlaczono.Date.AddDays(1);
            int po = (dzien.Date - termin).Days;
            if (po >= 0 && po % PonawiajCo == 0) wynik.Add(c);
        }
        return wynik;
    }

    /// <summary>Najbliższa chwila po <paramref name="teraz"/>, w której jest o czym przypomnieć.</summary>
    public static DateTime? Nastepne(PlanPrzypomnien plan, DateTime teraz, IReadOnlyDictionary<Czynnosc, DateTime> ostatnio, DateTime wlaczono)
    {
        if (!plan.Wlaczony) return null;
        for (int i = 0; i <= 366; i++)
        {
            var chwila = teraz.Date.AddDays(i) + plan.Godzina;
            if (chwila > teraz && NaDzien(plan, chwila, ostatnio, wlaczono).Count > 0) return chwila;
        }
        return null;
    }
}
