using System.Globalization;
using FitnesAppka.Models;
using FitnesAppka.Services;
using FitnesAppka.Wyglad;

namespace FitnesAppka;

/// <summary>Jeden z sześciu obwodów: nazwa, gdzie przyłożyć taśmę, od jakiej wartości zacząć.</summary>
public record Miara(string Nazwa, string Gdzie, double Start, Func<Obwod, double?> Czytaj, Action<Obwod, double> Zapisz)
{
    public static readonly Miara[] Wszystkie =
    {
        new("Talia", "Na wysokości pępka, po spokojnym wydechu.", 90, o => o.Talia, (o, v) => o.Talia = v),
        new("Klatka", "Przez brodawki, taśma poziomo, ręce opuszczone.", 100, o => o.Klatka, (o, v) => o.Klatka = v),
        new("Biodra", "W najszerszym miejscu pośladków, stopy razem.", 100, o => o.Biodra, (o, v) => o.Biodra = v),
        new("Ramię", "W połowie ramienia, mięsień rozluźniony. Zawsze ta sama ręka.", 32, o => o.Ramie, (o, v) => o.Ramie = v),
        new("Udo", "W połowie uda, ciężar na obu nogach. Zawsze ta sama noga.", 56, o => o.Udo, (o, v) => o.Udo = v),
        new("Łydka", "W najszerszym miejscu, stojąc.", 38, o => o.Lydka, (o, v) => o.Lydka = v),
    };

    public List<Punkt> Seria(IEnumerable<Obwod> obwody) =>
        obwody.Where(o => Czytaj(o) is not null).OrderBy(o => o.Czas).Select(o => new Punkt(o.Czas, Czytaj(o)!.Value)).ToList();
}

/// <summary>Ustawienia użytkownika. Trafiają do kopii zapasowej.</summary>
public static class Ustawienia
{
    static readonly string[] Klucze = { "cel_kg", "wzrost_cm" };

    static double? Czytaj(string k) => Preferences.Default.Get(k, 0.0) is > 0 and var v ? v : null;

    static void Zapisz(string k, double? v)
    {
        if (v is double x) Preferences.Default.Set(k, x);
        else Preferences.Default.Remove(k);
    }

    public static double? CelKg { get => Czytaj("cel_kg"); set => Zapisz("cel_kg", value); }
    public static double? WzrostCm { get => Czytaj("wzrost_cm"); set => Zapisz("wzrost_cm", value); }

    public static Dictionary<string, double> DoKopii() =>
        Klucze.Where(k => Czytaj(k) is not null).ToDictionary(k => k, k => Czytaj(k)!.Value);

    public static void ZKopii(Dictionary<string, double>? kopia)
    {
        if (kopia is null) return;
        foreach (var k in Klucze) Zapisz(k, kopia.TryGetValue(k, out var v) ? v : null);
    }
}

public static class Liczby
{
    public static double Czytaj(string tekst, double min, double max, string jednostka)
    {
        if (double.TryParse(tekst.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && v >= min && v <= max)
            return v;
        throw new FormatException($"Podaj liczbę od {min:0} do {max:0} {jednostka}.");
    }

    /// <summary>Pyta o liczbę. (false, _) = anulowano, (true, null) = wyczyszczono pole.</summary>
    public static async Task<(bool ok, double? wartosc)> ZapytajAsync(string tytul, string opis, double? obecna, double min, double max, string jednostka)
    {
        var t = await Shell.Current.DisplayPromptAsync(tytul, opis, "Zapisz", "Anuluj", keyboard: Keyboard.Numeric,
            initialValue: obecna is double o ? Zapis.Liczba(o, o % 1 == 0 ? 0 : 1) : "");
        if (t is null) return (false, null);
        return string.IsNullOrWhiteSpace(t) ? (true, null) : (true, Czytaj(t, min, max, jednostka));
    }
}
