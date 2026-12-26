using FitnesAppka.Models;
using FitnesAppka.Services;
using FitnesAppka.Wyglad;

namespace FitnesAppka.Views;

/// <summary>Ręczne dodanie masy, gdy waga nie przesłała pomiaru.</summary>
public class WazeniePage : Strona
{
    public WazeniePage(double? ostatnia) : base("Dodaj ważenie")
    {
        Zadanie();
        var data = new DatePicker { Date = DateTime.Today, MaximumDate = DateTime.Today, Format = "d MMMM yyyy", FontFamily = Pismo.Srednie, FontSize = 17 }
            .Barwa(DatePicker.TextColorProperty, Paleta.Atrament);
        var miarka = new Miarka(Math.Round(ostatnia ?? 80, 1), "kg", 0.1, 30, 300, 70, 10);
        var zapisz = Ui.Glowny("Zapisz ważenie", async () =>
        {
            var dzien = data.Date ?? DateTime.Today;
            var czas = dzien.Date == DateTime.Today ? DateTime.Now : dzien.Date.AddHours(8);
            if (Kontrola.Masa(Dane.Masa(await Dane.PomiaryAsync()), new(czas, miarka.Wartosc)) is { } o
                && !await DisplayAlertAsync("Na pewno?", Dane.Opisz(miarka.Wartosc, o, "kg") + ".", "Zapisz", "Popraw")) return;
            using var db = Miejsca.Baza();
            var (dodane, _) = await Scalanie.ZapiszAsync(db, new[] { new Pomiar { Czas = czas, MasaKg = miarka.Wartosc, Zrodlo = "Ręcznie" } });
            if (dodane == 0) throw new InvalidOperationException("Ważenie z tą godziną już jest. Usuń je najpierw w szczegółach.");
            await Navigation.PopAsync();
        });
        // Pierwszy raz taśma pokazuje masę przykładową, której nie wolno zapisać przez pomyłkę.
        zapisz.IsEnabled = ostatnia is not null;
        miarka.Zmieniono += () => zapisz.IsEnabled = true;

        var g = new Grid
        {
            Padding = new Thickness(20, 8, 20, 24), RowSpacing = 16,
            RowDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto), new(GridLength.Auto) },
        };
        var wiersz = new HorizontalStackLayout { Spacing = 12, Children = { Ui.Opis("Dzień", 16), data } };
        miarka.VerticalOptions = LayoutOptions.Center;
        g.Add(wiersz, 0, 0);
        g.Add(miarka, 0, 1);
        g.Add(Ui.Tekstowy("Dodaj notatkę do tego dnia", () => Navigation.PushAsync(new NotatkaPage(new Notatka { Dzien = (data.Date ?? DateTime.Today).Date }))), 0, 2);
        g.Add(zapisz, 0, 3);
        Content = g;
    }
}
