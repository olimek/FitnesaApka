using FitnesAppka.Models;
using FitnesAppka.Wyglad;

namespace FitnesAppka.Views;

/// <summary>Wszystkie ważenia, pogrupowane miesiącami.</summary>
public class HistoriaPage : Strona
{
    public record Pozycja(Pomiar Pomiar, string Dzien, string Zmiana, string Masa);

    public class Miesiac(string nazwa, IEnumerable<Pozycja> p) : List<Pozycja>(p)
    {
        public string Nazwa { get; } = nazwa;
    }

    readonly CollectionView _lista = new() { IsGrouped = true, SelectionMode = SelectionMode.Single };

    public HistoriaPage() : base("Wszystkie ważenia")
    {
        _lista.GroupHeaderTemplate = new DataTemplate(() =>
        {
            var l = Ui.Naglowek("");
            l.Margin = new Thickness(20, 24, 20, 6);
            l.SetBinding(Label.TextProperty, nameof(Miesiac.Nazwa));
            return l;
        });
        _lista.ItemTemplate = new DataTemplate(() =>
        {
            var g = new Grid
            {
                Padding = new Thickness(20, 0), HeightRequest = 52, ColumnSpacing = 12,
                ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto), new(96) },
                BackgroundColor = Colors.Transparent,
            };
            var dzien = Ui.Tekst("", 16, Pismo.Srednie);
            dzien.SetBinding(Label.TextProperty, nameof(Pozycja.Dzien));
            var zmiana = Ui.Opis("", 15);
            zmiana.SetBinding(Label.TextProperty, nameof(Pozycja.Zmiana));
            var masa = Ui.Tekst("", 19, Pismo.Liczby);
            masa.HorizontalTextAlignment = TextAlignment.End;
            masa.SetBinding(Label.TextProperty, nameof(Pozycja.Masa));
            g.Add(dzien, 0);
            g.Add(zmiana, 1);
            g.Add(masa, 2);
            return g;
        });
        _lista.SelectionChanged += async (_, e) =>
        {
            if (e.CurrentSelection.FirstOrDefault() is not Pozycja p) return;
            _lista.SelectedItem = null;
            await Navigation.PushAsync(new SzczegolyPage(p.Pomiar));
        };
        Content = _lista;
    }

    protected override async Task OdswiezAsync()
    {
        var pomiary = await Dane.PomiaryAsync();
        _lista.ItemsSource = pomiary
            .Select((p, i) => new Pozycja(p, p.Czas.ToString("ddd d MMM, HH:mm", Zapis.Pl),
                i + 1 < pomiary.Count ? Zapis.Zmiana(p.MasaKg - pomiary[i + 1].MasaKg) : "", $"{Zapis.Liczba(p.MasaKg)} kg"))
            .GroupBy(x => new DateTime(x.Pomiar.Czas.Year, x.Pomiar.Czas.Month, 1))
            .Select(g => new Miesiac(g.Key.ToString("MMMM yyyy", Zapis.Pl), g)).ToList();
        var odrzucone = await Dane.PominieteAsync(StanPomiaru.Odrzucony);
        _lista.Header = odrzucone.Count == 0 ? null
            : new ContentView { Padding = new Thickness(12, 0), Content = Ui.Tekstowy($"Odrzucone ważenia: {odrzucone.Count}", () => PrzywrocAsync(odrzucone)) };
    }

    async Task PrzywrocAsync(List<Pomiar> odrzucone)
    {
        var opcje = odrzucone.Select(p => $"{p.Czas.ToString("d MMM yyyy, HH:mm", Zapis.Pl)}: {Zapis.Liczba(p.MasaKg)} kg").ToArray();
        int nr = Array.IndexOf(opcje, await DisplayActionSheetAsync("Przywróć ważenie", "Anuluj", null, opcje));
        if (nr < 0) return;
        await Dane.RozstrzygnijAsync(odrzucone[nr], przyjmij: true);
        await OdswiezAsync();
    }
}
