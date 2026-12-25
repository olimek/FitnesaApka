using FitnesAppka.Services;
using FitnesAppka.Wyglad;

namespace FitnesAppka.Views;

/// <summary>Kiedy przypominać o ważeniu, obwodach i zdjęciach. Każda zmiana zapisuje się od razu.</summary>
public class PrzypomnieniaPage : StronaSekcji
{
    const int ObwodyCo = 14, ZdjeciaCo = 28;
    static readonly (DayOfWeek dzien, string skrot, string nazwa)[] Dni =
    {
        (DayOfWeek.Monday, "Pn", "poniedziałek"), (DayOfWeek.Tuesday, "Wt", "wtorek"), (DayOfWeek.Wednesday, "Śr", "środa"), (DayOfWeek.Thursday, "Cz", "czwartek"),
        (DayOfWeek.Friday, "Pt", "piątek"), (DayOfWeek.Saturday, "So", "sobota"), (DayOfWeek.Sunday, "Nd", "niedziela"),
    };

    readonly Label _stan = Ui.Opis("", 15);
    readonly Button _zgoda;

    public PrzypomnieniaPage() : base("Przypomnienia")
    {
        var plan = UstawieniaPrzypomnien.Plan;
        var tydzien = new Grid { ColumnSpacing = 6 };
        foreach (var (dzien, skrot, nazwa) in Dni)
        {
            var tekst = Ui.Tekst(skrot, 15, Pismo.Srednie);
            tekst.HorizontalOptions = LayoutOptions.Center;
            var pole = Ui.Pole(tekst, Paleta.AkcjaTlo, 16);
            pole.HeightRequest = 48;
            void Pokaz(bool w)
            {
                pole.Barwa(BackgroundColorProperty, w ? Paleta.Akcja : Paleta.AkcjaTlo);
                tekst.Barwa(Label.TextColorProperty, w ? Paleta.NaAkcji : Paleta.Atrament);
                SemanticProperties.SetDescription(pole, w ? $"{nazwa}, wybrane" : nazwa);
            }
            Pokaz(plan.DniWazenia.Contains(dzien));
            Ui.Dotyk(pole, async () =>
            {
                var p = UstawieniaPrzypomnien.Plan;
                var nowe = p.DniWazenia.ToHashSet();
                if (!nowe.Remove(dzien)) nowe.Add(dzien);
                Pokaz(nowe.Contains(dzien));
                await ZapiszAsync(p with { DniWazenia = nowe });
            });
            tydzien.ColumnDefinitions.Add(new(GridLength.Star));
            tydzien.Add(pole, tydzien.ColumnDefinitions.Count - 1);
        }
        Sekcja("Ważenie", "Wybierz dni. Gdy zważysz się przed ustaloną godziną, przypomnienia nie będzie.");
        Tresc.Add(tydzien);

        var godzina = new TimePicker { Time = plan.Godzina, Format = "HH:mm", FontFamily = Pismo.Liczby, FontSize = 19 }.Barwa(TimePicker.TextColorProperty, Paleta.Atrament);
        godzina.PropertyChanged += async (_, e) =>
        {
            if (e.PropertyName == nameof(TimePicker.Time) && godzina.Time is TimeSpan t && t != UstawieniaPrzypomnien.Plan.Godzina)
                await Ui.Bezpiecznie(() => ZapiszAsync(UstawieniaPrzypomnien.Plan with { Godzina = t }));
        };
        Sekcja("Pozostałe", null,
            Ui.WierszZ("Obwody", "2 tygodnie po ostatnim mierzeniu", Przelacz(plan.ObwodyCo > 0, w => UstawieniaPrzypomnien.Plan with { ObwodyCo = w ? ObwodyCo : 0 })),
            Ui.WierszZ("Zdjęcia", "4 tygodnie po ostatnim zdjęciu", Przelacz(plan.ZdjeciaCo > 0, w => UstawieniaPrzypomnien.Plan with { ZdjeciaCo = w ? ZdjeciaCo : 0 })),
            Ui.WierszZ("Godzina", "wspólna dla wszystkich", godzina));

        _stan.Margin = new Thickness(0, 20, 0, 0);
        Tresc.Add(_stan);
        _zgoda = Ui.Drugi("Zezwól na powiadomienia", async () =>
        {
            if (await Permissions.RequestAsync<Permissions.PostNotifications>() != PermissionStatus.Granted) AppInfo.ShowSettingsUI();
            await StanAsync();
        });
        _zgoda.Margin = new Thickness(0, 12, 0, 0);
        Tresc.Add(_zgoda);
    }

    Switch Przelacz(bool wlaczony, Func<bool, PlanPrzypomnien> zmien)
    {
        var s = new Switch { IsToggled = wlaczony };
        s.Toggled += async (_, e) => await Ui.Bezpiecznie(() => ZapiszAsync(zmien(e.Value)));
        return s;
    }

    protected override Task OdswiezAsync() => StanAsync();

    async Task ZapiszAsync(PlanPrzypomnien plan)
    {
        bool pierwsze = !UstawieniaPrzypomnien.Plan.Wlaczony && plan.Wlaczony;
        UstawieniaPrzypomnien.Plan = plan;
        if (pierwsze) await Permissions.RequestAsync<Permissions.PostNotifications>();
        await StanAsync();
    }

    async Task StanAsync()
    {
        var nastepne = await Powiadomienia.ZaplanujAsync();
        bool zgoda = await Permissions.CheckStatusAsync<Permissions.PostNotifications>() == PermissionStatus.Granted;
        _zgoda.IsVisible = nastepne is not null && !zgoda;
        _stan.Text = nastepne is not DateTime n ? "Przypomnienia są wyłączone."
            : zgoda ? $"Następne: {n.ToString("dddd, d MMMM, HH:mm", Zapis.Pl)}."
            : "Android blokuje powiadomienia tej aplikacji, więc przypomnienia się nie pokażą.";
    }
}
