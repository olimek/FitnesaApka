using System.Globalization;
using FitnesAppka.Models;
using Microsoft.EntityFrameworkCore;

namespace FitnesAppka.Views;

/// <summary>Szybki wpis 6 obwodów: klawisz "Dalej" przechodzi do następnego pola.</summary>
public class ObwodyPage : ContentPage
{
    static readonly string[] Nazwy = { "Talia", "Klatka", "Biodra", "Ramię", "Udo", "Łydka" };
    readonly Entry[] _pola = new Entry[6];
    readonly VerticalStackLayout _historia = new() { Spacing = 4 };

    public ObwodyPage()
    {
        Title = "Obwody";
        var formularz = new Grid { ColumnDefinitions = { new(90), new(GridLength.Star) } };
        for (int i = 0; i < 6; i++)
        {
            int nr = i;
            _pola[i] = new Entry { Keyboard = Keyboard.Numeric, ReturnType = i < 5 ? ReturnType.Next : ReturnType.Done };
            _pola[i].Completed += (_, _) => { if (nr < 5) _pola[nr + 1].Focus(); };
            formularz.RowDefinitions.Add(new(GridLength.Auto));
            var l = Ui.Tekst(Nazwy[i]);
            l.VerticalOptions = LayoutOptions.Center;
            formularz.Add(l, 0, i);
            formularz.Add(_pola[i], 1, i);
        }

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = 16, Spacing = 6,
                Children =
                {
                    Ui.Tekst("Obwody w cm. Puste pole = pominięte.", 12), formularz,
                    Ui.Przycisk("Zapisz", ZapiszAsync), Ui.Tekst("Historia (dotknij, aby usunąć)", 16, true), _historia,
                },
            },
        };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await OdswiezAsync();
    }

    async Task ZapiszAsync()
    {
        var w = new double?[6];
        for (int i = 0; i < 6; i++)
        {
            var t = _pola[i].Text?.Trim().Replace(',', '.');
            if (string.IsNullOrEmpty(t)) continue;
            if (!double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) || v is < 10 or > 300)
                throw new FormatException($"{Nazwy[i]}: podaj liczbę od 10 do 300 cm.");
            w[i] = v;
        }
        if (w.All(x => x is null)) return;

        using var db = Miejsca.Baza();
        db.Obwody.Add(new Obwod { Czas = DateTime.Now, Talia = w[0], Klatka = w[1], Biodra = w[2], Ramie = w[3], Udo = w[4], Lydka = w[5] });
        await db.SaveChangesAsync();
        foreach (var p in _pola) p.Text = "";
        await OdswiezAsync();
    }

    async Task OdswiezAsync()
    {
        using var db = Miejsca.Baza();
        var lista = await db.Obwody.AsNoTracking().OrderByDescending(o => o.Czas).ToListAsync();
        double?[] Wartosci(Obwod o) => new[] { o.Talia, o.Klatka, o.Biodra, o.Ramie, o.Udo, o.Lydka };
        for (int i = 0; i < 6; i++)
            _pola[i].Placeholder = lista.Select(o => Wartosci(o)[i]).FirstOrDefault(v => v is not null) is double v
                ? $"ostatnio {v:0.0}" : "cm";
        _historia.Children.Clear();
        foreach (var o in lista)
        {
            var opis = $"{o.Czas:dd.MM.yyyy}: " + string.Join(", ", Wartosci(o).Select((v, i) => (v, i))
                .Where(x => x.v is not null).Select(x => $"{Nazwy[x.i]} {x.v:0.0}"));
            var wiersz = new Label { Text = opis, Padding = new Thickness(4, 8) };
            var dotyk = new TapGestureRecognizer();
            dotyk.Tapped += async (_, _) =>
            {
                if (!await DisplayAlertAsync("Usunąć wpis?", opis, "Usuń", "Anuluj")) return;
                using var baza = Miejsca.Baza();
                await baza.Obwody.Where(x => x.Id == o.Id).ExecuteDeleteAsync();
                await OdswiezAsync();
            };
            wiersz.GestureRecognizers.Add(dotyk);
            _historia.Add(wiersz);
        }
    }
}
