using System.Text.Json;
using FitnesAppka.Models;
using FitnesAppka.Services;
using Microsoft.EntityFrameworkCore;

namespace FitnesAppka.Views;

/// <summary>Wartości wyliczone dla jednego pomiaru, oznaczone jako szacunek.</summary>
public class SzacunkiPage : ContentPage
{
    readonly Pomiar _p;
    readonly VerticalStackLayout _lista = new() { Padding = 16, Spacing = 6 };

    public SzacunkiPage(Pomiar p)
    {
        _p = p;
        Title = $"{p.Czas:dd.MM.yyyy HH:mm}";
        Content = new ScrollView { Content = _lista };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        using var db = Miejsca.Baza();
        var wszystkie = await db.Pomiary.AsNoTracking().ToListAsync();
        double zapisany = Preferences.Default.Get("wzrost_cm", 0.0);
        double? wzrost = zapisany > 0 ? zapisany / 100 : Wzory.WzrostZBmi(wszystkie);

        _lista.Children.Clear();
        _lista.Add(Ui.Tekst($"Masa: {_p.MasaKg:0.00} kg ({_p.Zrodlo})", 20, true));
        _lista.Add(Ui.Tekst("Szacunki. Waga mierzy masę; reszta wynika ze wzorów.", 12));
        foreach (var s in Wzory.Licz(_p, Wzory.Dopasuj(wszystkie), wzrost))
            _lista.Add(Ui.Tekst($"{s.Nazwa}: {(s.Wartosc is null ? "brak wzoru" : Ui.Liczba(s.Wartosc, s.Jednostka))}"));

        if (_p.Dodatkowe is not null)
        {
            _lista.Add(Ui.Tekst("Z pliku CSV Renpho", 16, true));
            foreach (var (nazwa, wartosc) in JsonSerializer.Deserialize<Dictionary<string, string>>(_p.Dodatkowe)!)
                _lista.Add(Ui.Tekst($"{nazwa}: {wartosc}"));
        }

        _lista.Add(Ui.Przycisk("Usuń pomiar", async () =>
        {
            if (!await DisplayAlertAsync("Usunąć pomiar?", "Synchronizacja może dodać go ponownie.", "Usuń", "Anuluj")) return;
            using var baza = Miejsca.Baza();
            await baza.Pomiary.Where(x => x.Id == _p.Id).ExecuteDeleteAsync();
            await Navigation.PopAsync();
        }));
    }
}
