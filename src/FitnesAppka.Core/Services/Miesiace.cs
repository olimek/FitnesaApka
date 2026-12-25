namespace FitnesAppka.Services;

/// <summary>Zmiana w miesiącu: od wartości, z którą miesiąc się zaczął, do ostatniej w nim.</summary>
public record ZmianaMiesiaca(Punkt Od, Punkt Do)
{
    public double Zmiana => Do.Wartosc - Od.Wartosc;

    /// <param name="wsteczDni">Jak stary może być pomiar sprzed miesiąca, żeby był jego punktem startu.</param>
    /// <returns>Null, gdy w miesiącu nie ma pomiaru albo nie ma go z czym porównać.</returns>
    public static ZmianaMiesiaca? Licz(IEnumerable<Punkt> punkty, DateTime miesiac, int wsteczDni)
    {
        var od = new DateTime(miesiac.Year, miesiac.Month, 1);
        var lista = punkty.OrderBy(p => p.Czas).ToList();
        var w = lista.Where(p => p.Czas >= od && p.Czas < od.AddMonths(1)).ToList();
        if (w.Count == 0) return null;
        var przed = lista.Where(p => p.Czas < od && p.Czas >= od.AddDays(-wsteczDni)).ToList();
        var start = przed.Count > 0 ? przed[^1] : w[0];
        return start.Czas == w[^1].Czas ? null : new(start, w[^1]);
    }
}
