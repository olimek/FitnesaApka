using System.Globalization;

namespace FitnesAppka.Wyglad;

/// <summary>Kolor z wersją dla jasnego i ciemnego motywu.</summary>
public sealed record Kolor(Color Jasny, Color Ciemny)
{
    /// <summary>Wydruk jest zawsze jasny, niezależnie od motywu telefonu.</summary>
    public static bool ZawszeJasny { get; set; }

    public Color Teraz => !ZawszeJasny && Application.Current?.RequestedTheme == AppTheme.Dark ? Ciemny : Jasny;
}

public static class Paleta
{
    static Kolor K(string jasny, string ciemny) => new(Color.FromArgb(jasny), Color.FromArgb(ciemny));

    public static readonly Kolor Tlo = K("#F6F7F9", "#0D141A");
    public static readonly Kolor Powierzchnia = K("#FFFFFF", "#18222B");
    public static readonly Kolor Atrament = K("#14242F", "#EDF3F7");
    public static readonly Kolor Przygaszony = K("#52636F", "#A3B4C0");
    public static readonly Kolor Linia = K("#DDE3E8", "#26333E");
    public static readonly Kolor Akcja = K("#1B5E8C", "#8CC8F0");
    public static readonly Kolor NaAkcji = K("#FFFFFF", "#0B2436");
    public static readonly Kolor AkcjaTlo = K("#DFE9F1", "#1F2F3C");
    public static readonly Kolor Seria = K("#1F6FB8", "#4A9BE0");
    public static readonly Kolor Usun = K("#B3261E", "#F2A9A3");
    /// <summary>Żółć taśmy mierniczej. Tylko tam, gdzie pokazujemy lub ustawiamy pomiar.</summary>
    public static readonly Kolor Tasma = K("#F5C52B", "#EDBD25");
    public static readonly Kolor NaTasmie = K("#1D1A10", "#1D1A10");
}

public static class Pismo
{
    public const string Zwykle = "Barlow";
    public const string Srednie = "BarlowMedium";
    public const string Mocne = "BarlowSemiBold";
    /// <summary>Wąski krój do dużych liczb.</summary>
    public const string Liczby = "BarlowLiczby";
}

/// <summary>Polski zapis liczb i dat, niezależny od języka telefonu.</summary>
public static class Zapis
{
    public static readonly CultureInfo Pl = CultureInfo.GetCultureInfo("pl-PL");

    public static string Liczba(double v, int miejsca = 1) => v.ToString("F" + miejsca, Pl).Replace('-', '−');

    public static string Zmiana(double v, int miejsca = 1)
    {
        v = Math.Round(v, miejsca);
        return v == 0 ? "0" : (v > 0 ? "+" : "−") + Math.Abs(v).ToString("F" + miejsca, Pl);
    }

    /// <summary>"−0,5 cm od 21 paź" albo "bez zmian od 21 paź".</summary>
    public static string ZmianaOd(double v, string jednostka, DateTime od) =>
        (Math.Round(v, 1) == 0 ? "bez zmian" : $"{Zmiana(v)} {jednostka}") + $" od {Data(od)}";

    /// <summary>"21 lis" w tym roku, "21 lis 2025" w innym.</summary>
    public static string Data(DateTime d) =>
        d.ToString(d.Year == DateTime.Now.Year ? "d MMM" : "d MMM yyyy", Pl);

    public static string DataPelna(DateTime d) => d.ToString("d MMMM yyyy", Pl);

    /// <summary>8 400 z twardą spacją, zaokrąglone do setek.</summary>
    public static string Tysiace(double v) => (Math.Round(v / 100) * 100).ToString("#,0", Pl).Replace(' ', '\u00A0');

    /// <summary>2 130 z twardą spacją, zaokrąglone do dziesiątek.</summary>
    public static string Kcal(double v) => (Math.Round(v / 10) * 10).ToString("#,0", Pl).Replace(' ', '\u00A0');

    /// <summary>"7 h 10 min"</summary>
    public static string Czas(double minuty)
    {
        int m = (int)Math.Round(minuty);
        return m < 60 ? $"{m} min" : m % 60 == 0 ? $"{m / 60} h" : $"{m / 60} h {m % 60} min";
    }

    public static string Temu(DateTime d)
    {
        int dni = (DateTime.Today - d.Date).Days;
        return dni switch { <= 0 => "dzisiaj", 1 => "wczoraj", _ => $"{dni} dni temu" };
    }

    /// <summary>Odmiana: 1 pomiar, 2 pomiary, 5 pomiarów.</summary>
    public static string Ile(int n, string jeden, string dwa, string piec)
    {
        int j = n % 10, d = n % 100;
        return $"{n} {(n == 1 ? jeden : j is >= 2 and <= 4 && d is not (>= 12 and <= 14) ? dwa : piec)}";
    }
}
