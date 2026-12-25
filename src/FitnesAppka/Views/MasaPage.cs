using FitnesAppka.Services;
using FitnesAppka.Wyglad;

namespace FitnesAppka.Views;

/// <summary>Ile ważę, w którą stronę to idzie i ile zostało do celu.</summary>
public class MasaPage : Strona
{
    const int StaryPomiarDni = 14;

    readonly VerticalStackLayout _tresc = new() { Padding = new Thickness(20, 4, 20, 100) };
    readonly RefreshView _odswiezanie;
    readonly Label _tempo = Ui.Tekst("", 16, Pismo.Srednie);
    readonly WykresSerii _wykres;
    readonly View _naglowek;
    readonly Button _dodaj;
    string? _komunikat;
    double? _ostatnia;
    bool _cichaZrobiona;

    public MasaPage() : base("Masa")
    {
        _naglowek = Naglowek();
        var pigulka = Ui.Pole(_tempo, Paleta.AkcjaTlo, 16);
        (pigulka.Padding, pigulka.HorizontalOptions, pigulka.Margin) = (new Thickness(14, 7), LayoutOptions.Start, new Thickness(0, 12, 0, 0));
        _wykres = new WykresSerii("kg", pigulka);
        _odswiezanie = new RefreshView { Content = new ScrollView { Content = _tresc } }.Barwa(RefreshView.RefreshColorProperty, Paleta.Akcja);
        _odswiezanie.Refreshing += async (_, _) =>
        {
            await Ui.Bezpiecznie(() => SynchronizujAsync(pytaj: true));
            _odswiezanie.IsRefreshing = false;
        };
        _dodaj = Ui.Plywajacy("Dodaj ważenie", "plus", () => Navigation.PushAsync(new WazeniePage(_ostatnia)));
        Zakladka(_odswiezanie, _dodaj);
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
        _tresc.Children.Clear();
        _tresc.Add(_naglowek);
        _ostatnia = pomiary.FirstOrDefault()?.MasaKg;
        if (pomiary.Count == 0)
        {
            _tresc.Add(Ui.Pusto("Połącz wagę",
                "Pomiary z Renpho Health trafią tu same przez Health Connect. Starszą historię wczytasz z pliku CSV.",
                Ui.Glowny("Połącz z Health Connect", () => SynchronizujAsync(true)), Ui.Drugi("Importuj CSV", ImportujAsync)));
            if (_komunikat is not null) _tresc.Add(Ui.Opis(_komunikat));
            return;
        }

        var teraz = pomiary[0];
        var masa = Dane.Masa(pomiary);
        var tempo = Trend.LiczTempo(masa);
        bool stary = (DateTime.Today - teraz.Czas.Date).TotalDays > StaryPomiarDni;
        var cel = Ustawienia.CelKg;

        _tempo.Text = OpisTempa(tempo, stary);
        _wykres.Pokaz(masa, cel);
        _tresc.Add(_wykres);

        _tresc.Add(Odstep(28));
        _tresc.Add(cel is double c ? Cel(teraz.MasaKg, c, masa, tempo, stary)
            : Ui.Lista(new[] { Ui.Wiersz("Ustaw cel", "Zobaczysz, ile zostało i kiedy tam dojdziesz", null, CelAsync) }));

        var naglowek = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) }, Margin = new Thickness(0, 20, 0, 4) };
        naglowek.Add(Ui.Naglowek("Ostatnie ważenia"), 0);
        naglowek.Add(Ui.Tekstowy("Wszystkie", () => Navigation.PushAsync(new HistoriaPage())), 1);
        _tresc.Add(naglowek);
        _tresc.Add(Ui.Lista(pomiary.Take(3).Select((p, i) => (View)Ui.Wiersz(Zapis.Data(p.Czas),
            i + 1 < pomiary.Count ? Zapis.ZmianaOd(p.MasaKg - pomiary[i + 1].MasaKg, "kg", pomiary[i + 1].Czas) : "pierwszy pomiar",
            $"{Zapis.Liczba(p.MasaKg)} kg", () => Navigation.PushAsync(new SzczegolyPage(p))))));

        // Prośba o połączenie znika, gdy synchronizacja działa sama.
        if (!Dane.MoznaCicho && HealthConnectService.Dostepny())
        {
            _tresc.Add(Odstep(16));
            _tresc.Add(Ui.Lista(new[] { Ui.Wiersz("Połącz z Health Connect", "Pomiary z wagi będą pojawiać się same", null, () => SynchronizujAsync(true)) }));
        }
        var stan = Ui.Opis(_komunikat ?? "Pociągnij ekran w dół, aby zsynchronizować.", 13);
        (stan.HorizontalOptions, stan.HorizontalTextAlignment, stan.Margin) = (LayoutOptions.Center, TextAlignment.Center, new Thickness(0, 16, 0, 0));
        _tresc.Add(stan);
    }

    static BoxView Odstep(double h) => new() { HeightRequest = h, Color = Colors.Transparent };

    View Cel(double teraz, double cel, List<Punkt> masa, Tempo? tempo, bool stary)
    {
        double zostalo = Math.Abs(teraz - cel);
        var gora = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
        gora.Add(Ui.Tekst(zostalo < 0.05 ? "Cel osiągnięty" : $"{Zapis.Liczba(zostalo)} kg do celu", 20, Pismo.Mocne), 0);
        gora.Add(Ui.Opis($"cel {Zapis.Liczba(cel)}", 15), 1);
        var s = new VerticalStackLayout { Padding = new Thickness(18, 16), Spacing = 10, Children = { gora, new TasmaCelu(teraz, cel, masa.Min(p => p.Wartosc), masa.Max(p => p.Wartosc)) } };
        if (OpisCelu(teraz, cel, tempo, stary) is string opis) s.Add(Ui.Opis(opis, 15));
        var pole = Ui.Pole(s, Paleta.Powierzchnia, 22);
        SemanticProperties.SetDescription(pole, $"{Zapis.Liczba(zostalo)} kg do celu {Zapis.Liczba(cel)} kg. Dotknij, aby zmienić cel.");
        Ui.Dotyk(pole, CelAsync);
        return pole;
    }

    Task CelAsync() => Navigation.PushAsync(new WartoscPage("Cel masy", "Jaką masę chcesz osiągnąć?", "kg",
        Ustawienia.CelKg, _ostatnia ?? 80, 0.5, 30, 300, 26, v => Ustawienia.CelKg = v));

    static string OpisTempa(Tempo? t, bool stary)
    {
        if (t is null) return "Tempo po 3 ważeniach w 2 tygodnie";
        var okres = stary ? $", {Zapis.Data(t.Od)} – {Zapis.Data(t.Do)}" : "";
        return t.Stabilnie ? $"Masa stabilna{okres}" : $"{Zapis.Zmiana(t.NaTydzien)} kg na tydzień{okres}";
    }

    static string? OpisCelu(double teraz, double cel, Tempo? t, bool stary)
    {
        if (Math.Abs(teraz - cel) < 0.05) return null;
        if (stary) return "Zważ się, a policzę, kiedy dojdziesz do celu.";
        if (t is null) return null;
        if (Trend.DataCelu(teraz, cel, t) is DateTime d) return $"W tym tempie ok. {d.ToString("MMMM yyyy", Zapis.Pl)}.";
        return !t.Stabilnie && Math.Sign(cel - teraz) == Math.Sign(t.NaTydzien)
            ? "W tym tempie zajmie to ponad 2 lata." : "Obecne tempo nie prowadzi do celu.";
    }
}
