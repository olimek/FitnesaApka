using System.Text.Json;
using FitnesAppka.Models;
using FitnesAppka.Services;
using FitnesAppka.Wyglad;
using Microsoft.EntityFrameworkCore;

namespace FitnesAppka.Views;

/// <summary>Jedno ważenie: wartości z Renpho i szacunki, wyraźnie rozdzielone.</summary>
public class SzczegolyPage : Strona
{
    readonly Pomiar _p;
    readonly VerticalStackLayout _tresc = new() { Padding = new Thickness(20, 0, 20, 32) };

    public SzczegolyPage(Pomiar p) : base("Ważenie")
    {
        _p = p;
        Content = new ScrollView { Content = _tresc };
    }

    protected override async Task OdswiezAsync()
    {
        var wszystkie = await Dane.PomiaryAsync();
        double? wzrost = Ustawienia.WzrostCm / 100 ?? Wzory.WzrostZBmi(wszystkie);
        var zCsv = _p.Dodatkowe is null ? new() : JsonSerializer.Deserialize<Dictionary<string, string>>(_p.Dodatkowe)!;

        _tresc.Children.Clear();
        var liczba = Ui.Wielka(64);
        Ui.UstawWielka(liczba, Zapis.Liczba(_p.MasaKg, 2), "kg");
        _tresc.Add(liczba);
        var zrodlo = _p.Zrodlo.Replace("HC", "Health Connect").Replace("CSV", "plik CSV").Replace("Ręcznie", "wpis ręczny").Replace("+", " i ");
        _tresc.Add(Ui.Opis($"{_p.Czas.ToString("dddd, d MMMM yyyy, HH:mm", Zapis.Pl)}. Źródło: {zrodlo}.", 16));

        var notatki = (await Dane.NotatkiAsync()).Where(n => n.Dzien.Date == _p.Czas.Date).ToList();
        Sekcja("Notatki", null);
        _tresc.Add(Ui.Lista(notatki.Select(n => (View)Notatki.Wiersz(n, Navigation, zData: false))
            .Append(Ui.Wiersz("Dodaj notatkę", "np. urlop, choroba, zmiana diety", null, () => Navigation.PushAsync(new NotatkaPage(new Notatka { Dzien = _p.Czas.Date }))))));

        if (zCsv.Count > 0)
        {
            Sekcja("Z Renpho", null);
            _tresc.Add(Ui.Lista(zCsv.Select(x => (View)Ui.Wiersz(x.Key, null, x.Value.Replace('.', ',')))));
        }

        Sekcja("Szacunki", "Waga mierzy masę. Te wartości wynikają ze wzorów, więc nie odróżniają utraty tłuszczu od utraty mięśni.");
        var szacunki = Wzory.BezPowtorzen(Wzory.Licz(_p, Wzory.Dopasuj(wszystkie), wzrost), zCsv.Keys);
        var znane = szacunki.Where(s => s.Wartosc is not null).ToList();
        _tresc.Add(znane.Count > 0
            ? Ui.Lista(znane.Select(s => (View)Ui.Wiersz(s.Nazwa == "BMR" ? "Spoczynkowa przemiana (BMR)" : s.Nazwa, null, $"{Zapis.Liczba(s.Wartosc!.Value, s.Jednostka == "kcal" ? 0 : 1)} {s.Jednostka}".Trim())))
            : Ui.Opis("Podaj wzrost w Ustawieniach, a policzę BMI.", 16));

        _tresc.Add(new ContentView { Padding = new Thickness(0, 24, 0, 0), Content = Ui.Tekstowy("Usuń ważenie", UsunAsync, Paleta.Usun) });
    }

    void Sekcja(string tytul, string? opis)
    {
        var n = Ui.Naglowek(tytul);
        n.Margin = new Thickness(0, 28, 0, 10);
        _tresc.Add(n);
        if (opis is not null) _tresc.Add(new ContentView { Content = Ui.Opis(opis), Padding = new Thickness(0, 0, 0, 12) });
    }

    async Task UsunAsync()
    {
        if (!await DisplayAlertAsync("Usunąć ważenie?", "Jeśli jest w Health Connect, następna synchronizacja doda je ponownie.", "Usuń", "Anuluj")) return;
        using var db = Miejsca.Baza();
        await db.Pomiary.Where(x => x.Id == _p.Id).ExecuteDeleteAsync();
        await Navigation.PopAsync();
    }
}
