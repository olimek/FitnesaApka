using FitnesAppka.Services;
using FitnesAppka.Wyglad;

namespace FitnesAppka.Views;

/// <summary>Dane o użytkowniku, o które pyta więcej niż jeden ekran.</summary>
static class Pytania
{
    public static async Task PlecAsync(Page strona)
    {
        const string m = "Mężczyzna", k = "Kobieta", usun = "Usuń odpowiedź";
        var wybor = await strona.DisplayActionSheetAsync("Wzór na tłuszcz ma dwie wersje. Której użyć?", "Anuluj", Ustawienia.Plec is null ? null : usun, m, k);
        if (wybor == m) Ustawienia.Plec = Plec.Mezczyzna;
        else if (wybor == k) Ustawienia.Plec = Plec.Kobieta;
        else if (wybor == usun) Ustawienia.Plec = null;
    }

    public static async Task WzrostAsync(INavigation nawigacja)
    {
        var zBmi = Wzory.WzrostZBmi(await Dane.PomiaryAsync()) * 100;
        var pytanie = Ustawienia.WzrostCm is null && zBmi is double h ? $"Z BMI wychodzi {h:0} cm. Popraw albo zapisz, aby potwierdzić." : "Potrzebny do BMI, tłuszczu z obwodów i talii do wzrostu.";
        await nawigacja.PushAsync(new WartoscPage("Wzrost", pytanie, "cm", Ustawienia.WzrostCm, Math.Round(zBmi ?? 175), 0.5, 100, 250, 26, v => Ustawienia.WzrostCm = v));
    }
}
