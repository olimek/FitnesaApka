using FitnesAppka.Models;
using FitnesAppka.Services;
using FitnesAppka.Wyglad;
using Microsoft.EntityFrameworkCore;

namespace FitnesAppka.Views;

/// <summary>Ile ważę, w którą stronę to idzie, ile do celu i co zrobić teraz.</summary>
public class StartPage : Strona
{
    const int StaryPomiarDni = 14;

    readonly VerticalStackLayout _tresc = new() { Padding = new Thickness(20, 0, 20, 32), Spacing = 0 };
    readonly RefreshView _odswiezanie;
    string? _komunikat;
    bool _cichaZrobiona;

    public StartPage() : base("Start")
    {
        _odswiezanie = new RefreshView { Content = new ScrollView { Content = _tresc } }
            .Barwa(RefreshView.RefreshColorProperty, Paleta.Akcja);
        _odswiezanie.Refreshing += async (_, _) =>
        {
            await Ui.Bezpiecznie(() => SynchronizujAsync(pytaj: true));
            _odswiezanie.IsRefreshing = false;
        };
        Content = _odswiezanie;
    }

    protected override async Task OdswiezAsync()
    {
        await RysujAsync();
        // Raz na uruchomienie, po cichu: błąd nie może zasłonić danych.
        if (_cichaZrobiona) return;
        _cichaZrobiona = true;
        try { if (Dane.MoznaCicho) await SynchronizujAsync(pytaj: false); }
        catch (Exception ex) { _komunikat = $"Synchronizacja nie powiodła się: {ex.Message}"; await RysujAsync(); }
    }

    async Task SynchronizujAsync(bool pytaj)
    {
        _komunikat = await Dane.SynchronizujAsync(pytaj);
        await RysujAsync();
    }

    async Task ImportujAsync()
    {
        _komunikat = await Dane.ImportCsvAsync() ?? _komunikat;
        await RysujAsync();
    }

    async Task RysujAsync()
    {
        var pomiary = await Dane.PomiaryAsync();
        var obwody = await Dane.ObwodyAsync();
        List<Zdjecie> zdjecia;
        using (var db = Miejsca.Baza())
            zdjecia = await db.Zdjecia.AsNoTracking().OrderByDescending(z => z.Czas).ToListAsync();

        _tresc.Children.Clear();
        if (pomiary.Count == 0)
        {
            _tresc.Add(Ui.Pusto("Zacznij od pierwszego pomiaru",
                "Aplikacja pobiera masę z Renpho Health przez Health Connect. Starszą historię wczytasz z pliku CSV.",
                Ui.Glowny("Synchronizuj z wagą", () => SynchronizujAsync(true)), Ui.Drugi("Importuj CSV", ImportujAsync),
                Ui.Tekstowy("Dodaj pomiar ręcznie", () => Navigation.PushAsync(new WazeniePage(null)))));
            if (_komunikat is not null) _tresc.Add(Ui.Opis(_komunikat));
            return;
        }

        var teraz = pomiary[0];
        var masa = Dane.Masa(pomiary);
        var tempo = Trend.LiczTempo(masa);
        bool stary = (DateTime.Today - teraz.Czas.Date).TotalDays > StaryPomiarDni;
        var cel = Ustawienia.CelKg;

        var liczba = Ui.Tekst($"{Zapis.Liczba(teraz.MasaKg)} kg", 68, Pismo.Liczby);
        liczba.LineHeight = 0.95;
        _tresc.Add(liczba);
        _tresc.Add(Ui.Opis($"{Zapis.DataPelna(teraz.Czas)}, {Zapis.Temu(teraz.Czas)}", 16));
        _tresc.Add(new TasmaPodglad(teraz.MasaKg, pomiary.Min(p => p.MasaKg), pomiary.Max(p => p.MasaKg), cel)
            { Margin = new Thickness(-20, 14, -20, 14) });

        _tresc.Add(Ui.Tekst(OpisTempa(tempo, stary), 19, Pismo.Srednie));
        var dalej = OpisCelu(teraz.MasaKg, cel, tempo, stary);
        if (dalej is not null) _tresc.Add(new ContentView { Content = Ui.Opis(dalej, 16), Padding = new Thickness(0, 4, 0, 0) });

        var przyciski = new Grid
        {
            ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star) }, ColumnSpacing = 10, Margin = new Thickness(0, 20, 0, 0),
        };
        przyciski.Add(Ui.Glowny("Synchronizuj", () => SynchronizujAsync(true)), 0);
        przyciski.Add(Ui.Drugi("Dodaj ręcznie", () => Navigation.PushAsync(new WazeniePage(teraz.MasaKg))), 1);
        _tresc.Add(przyciski);
        if (_komunikat is not null)
            _tresc.Add(new ContentView { Content = Ui.Opis(_komunikat), Padding = new Thickness(0, 8, 0, 0) });

        var pierwszy = pomiary[^1];
        var talia = Miara.Wszystkie[0].Seria(obwody);
        var wiersze = new List<View>
        {
            Ui.Wiersz("Zmiana od początku", $"od {Zapis.DataPelna(pierwszy.Czas)}", $"{Zapis.Zmiana(teraz.MasaKg - pierwszy.MasaKg)} kg", () => Zakladka(1)),
            cel is double c
                ? Ui.Wiersz("Do celu", $"cel {Zapis.Liczba(c)} kg", Math.Abs(teraz.MasaKg - c) < 0.05 ? "osiągnięty" : $"{Zapis.Liczba(Math.Abs(teraz.MasaKg - c))} kg", CelAsync)
                : Ui.Wiersz("Cel", "Pokaże na taśmie, ile zostało", "Ustaw", CelAsync),
            Ui.Wiersz("Talia", talia.Count > 0 ? Zapis.DataPelna(talia[^1].Czas) : "Pokazuje zmiany, których waga nie widzi",
                talia.Count > 0 ? $"{Zapis.Liczba(talia[^1].Wartosc)} cm" : "Zmierz", () => Zakladka(2)),
            Ui.Wiersz("Zdjęcia", zdjecia.Count > 0 ? $"ostatnie {Zapis.DataPelna(zdjecia[0].Czas)}" : "Przód, bok i tył do porównań",
                zdjecia.Count > 0 ? zdjecia.Count.ToString() : "Zrób", () => Zakladka(3)),
        };
        var podsumowanie = Ui.Lista(wiersze);
        podsumowanie.Margin = new Thickness(0, 20, 0, 0);
        _tresc.Add(podsumowanie);

        var naglowek = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) }, Margin = new Thickness(0, 24, 0, 0) };
        naglowek.Add(Ui.Naglowek("Ostatnie ważenia"), 0);
        naglowek.Add(Ui.Tekstowy("Wszystkie", () => Navigation.PushAsync(new HistoriaPage())), 1);
        _tresc.Add(naglowek);
        _tresc.Add(Ui.Lista(pomiary.Take(5).Select((p, i) => (View)Ui.Wiersz(Zapis.Data(p.Czas),
            i + 1 < pomiary.Count ? Zapis.ZmianaOd(p.MasaKg - pomiary[i + 1].MasaKg, "kg", pomiary[i + 1].Czas) : "pierwszy pomiar",
            $"{Zapis.Liczba(p.MasaKg)} kg", () => Navigation.PushAsync(new SzczegolyPage(p))))));
    }

    static Task Zakladka(int nr)
    {
        Shell.Current.CurrentItem.CurrentItem = Shell.Current.CurrentItem.Items[nr];
        return Task.CompletedTask;
    }

    async Task CelAsync()
    {
        var (ok, v) = await Liczby.ZapytajAsync("Cel masy", "Kilogramy. Puste pole usuwa cel.", Ustawienia.CelKg, 30, 300, "kg");
        if (!ok) return;
        Ustawienia.CelKg = v;
        await RysujAsync();
    }

    static string OpisTempa(Tempo? t, bool stary)
    {
        if (t is null) return "Tempo pokażę po 3 ważeniach w ciągu co najmniej 2 tygodni.";
        var okres = $"od {Zapis.Data(t.Od)} do {Zapis.Data(t.Do)}";
        if (t.Stabilnie) return stary ? $"Masa była stabilna {okres}." : "Masa jest stabilna.";
        var ile = Zapis.Liczba(Math.Abs(t.NaTydzien));
        return stary
            ? $"{(t.NaTydzien < 0 ? "Ubywało" : "Przybywało")} {ile} kg na tydzień, {okres}."
            : $"{(t.NaTydzien < 0 ? "Ubywa" : "Przybywa")} {ile} kg na tydzień.";
    }

    static string? OpisCelu(double teraz, double? cel, Tempo? t, bool stary)
    {
        if (stary) return "Zważ się, żeby zobaczyć aktualne tempo.";
        if (t is null) return null;
        var podstawa = $"Na podstawie {t.Pomiary} ważeń od {Zapis.Data(t.Od)}.";
        if (cel is not double c || Math.Abs(teraz - c) < 0.05) return podstawa;
        return Trend.DataCelu(teraz, c, t) is DateTime d
            ? $"W tym tempie cel osiągniesz ok. {d.ToString("MMMM yyyy", Zapis.Pl)}. {podstawa}"
            : $"To tempo nie prowadzi do celu. {podstawa}";
    }
}
