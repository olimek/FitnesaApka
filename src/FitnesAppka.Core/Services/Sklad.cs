namespace FitnesAppka.Services;

/// <summary>Masa z jednego dnia podzielona na tłuszcz (z obwodów) i resztę.</summary>
/// <param name="NaCm">O ile kg zmienia się wynik, gdy taśma na talii pokaże 1 cm więcej.</param>
public record Sklad(DateTime Czas, double Tluszcz, double Reszta, double NaCm);

public enum Jakosc { WGranicachBledu, TluszczUbylResztaZostala, UbyloObu, UbylaReszta, TluszczUbylResztaPrzybyla, PrzybyloTluszczu, PrzybyloReszty }

/// <summary>Z czego wynika zmiana masy w miesiącu.</summary>
public record ZmianaSkladu(Sklad Od, Sklad Do)
{
    /// <summary>Jak stary może być skład sprzed miesiąca, żeby od niego liczyć.</summary>
    public const int WsteczDni = 45;

    public double Tluszcz => Do.Tluszcz - Od.Tluszcz;
    public double Reszta => Do.Reszta - Od.Reszta;
    public double Blad => Math.Max(Od.NaCm, Do.NaCm);
    /// <summary>Jaka część ubytku to tłuszcz [%], do pełnych dziesiątek: dokładniej taśma nie pozwala.</summary>
    public double UdzialTluszczu => Math.Round(Tluszcz / (Tluszcz + Reszta) * 10) * 10;

    public Jakosc Ocena
    {
        get
        {
            bool tl = Math.Abs(Tluszcz) >= Blad, re = Math.Abs(Reszta) >= Blad;
            if (!tl && !re) return Jakosc.WGranicachBledu;
            if (tl && !re) return Tluszcz < 0 ? Jakosc.TluszczUbylResztaZostala : Jakosc.PrzybyloTluszczu;
            if (!tl) return Reszta < 0 ? Jakosc.UbylaReszta : Jakosc.PrzybyloReszty;
            if (Tluszcz < 0) return Reszta < 0 ? Jakosc.UbyloObu : Jakosc.TluszczUbylResztaPrzybyla;
            return Reszta < 0 ? Jakosc.UbylaReszta : Jakosc.PrzybyloTluszczu;
        }
    }

    public static ZmianaSkladu? Licz(IReadOnlyList<Sklad> sklady, DateTime miesiac)
    {
        // Te same zasady wyboru początku i końca co dla masy i obwodów.
        var z = ZmianaMiesiaca.Licz(sklady.Select(s => new Punkt(s.Czas, 0)), miesiac, WsteczDni);
        return z is null ? null : new(sklady.First(s => s.Czas == z.Od.Czas), sklady.First(s => s.Czas == z.Do.Czas));
    }
}
