using FitnesAppka.Models;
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

        var obwody = await Dane.ObwodyAsync();
        _tempo.Text = OpisTempa(tempo, stary);
        _wykres.Pokaz(masa, cel, await Dane.NotatkiAsync());
        if (await Dane.PominieteAsync(StanPomiaru.DoSprawdzenia) is { Count: > 0 } czekajace) _tresc.Add(Pytanie(czekajace, masa));
        else if (Swiezy(masa, teraz.MasaKg, cel) is { } kamien) _tresc.Add(Osiagniecie(kamien));
        _tresc.Add(_wykres);

        _tresc.Add(Odstep(28));
        _tresc.Add(cel is double c ? Cel(teraz.MasaKg, c, masa, tempo, stary, obwody)
            : Ui.Lista(new[] { Ui.Wiersz("Ustaw cel", "Zobaczysz, ile zostało i kiedy tam dojdziesz", null, CelAsync) }));

        var aktywnosci = await Dane.AktywnosciAsync();
        var miesiac = Ui.Lista(new[]
        {
            Ui.Wiersz("Podsumowanie miesiąca", OpisMiesiaca(masa, obwody), null, () => Navigation.PushAsync(new MiesiacPage())),
            Ui.Wiersz("Kroki, sen i treningi", OpisAktywnosci(aktywnosci), null, () => Navigation.PushAsync(new AktywnoscPage())),
            Ui.Wiersz("Dieta", OpisDiety(await Dane.DietaAsync()), null, () => Navigation.PushAsync(new DietaPage())),
            Ui.Wiersz("Porównaj okresy", "dwa zakresy dat obok siebie", null, () => Navigation.PushAsync(new PorownaniePage())),
        });
        miesiac.Margin = new Thickness(0, 12, 0, 0);
        _tresc.Add(miesiac);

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

    /// <summary>Ważenie z synchronizacji, które nie pasuje do poprzednich. Do decyzji nie liczy się nigdzie.</summary>
    View Pytanie(List<Pomiar> czekajace, List<Punkt> masa)
    {
        var p = czekajace[0];
        var opis = Kontrola.Masa(masa, new(p.Czas, p.MasaKg)) is { } o ? Dane.Opisz(p.MasaKg, o, "kg") : $"{Zapis.Liczba(p.MasaKg)} kg";
        async Task Decyzja(bool moje)
        {
            await Dane.RozstrzygnijAsync(p, moje);
            await RysujAsync();
        }
        var przyciski = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star) }, ColumnSpacing = 10, Margin = new Thickness(0, 6, 0, 0) };
        przyciski.Add(Ui.Drugi("Nie moje", () => Decyzja(false)), 0);
        przyciski.Add(Ui.Drugi("Moje", () => Decyzja(true)), 1);
        var s = new VerticalStackLayout
        {
            Padding = new Thickness(18, 16), Spacing = 6,
            Children = { Ui.Tekst("Czy to Twoje ważenie?", 20, Pismo.Mocne), Ui.Tekst($"{Zapis.Data(p.Czas)}, {p.Czas:HH:mm}: {opis}."), przyciski },
        };
        if (czekajace.Count > 1) s.Add(Ui.Opis($"Czeka jeszcze: {czekajace.Count - 1}."));
        var pole = Ui.Pole(s, Paleta.Powierzchnia, 22);
        pole.Margin = new Thickness(0, 8, 0, 20);
        return pole;
    }

    const string KluczKamieni = "kamienie_zamkniete";

    static string[] Zamkniete => Preferences.Default.Get(KluczKamieni, "").Split(';', StringSplitOptions.RemoveEmptyEntries);

    static Kamien? Swiezy(List<Punkt> masa, double teraz, double? cel)
    {
        Punkt? start = cel is not null && Ustawienia.CelStartKg is double m && Ustawienia.CelOd is DateTime od ? new(od, m) : null;
        bool wDol = cel is not double c || c <= (start?.Wartosc ?? teraz);
        return Kamienie.Licz(masa, start, wDol, DateTime.Today).FirstOrDefault(k => !Zamkniete.Contains(k.Id));
    }

    /// <summary>Kamień milowy. Znika po zamknięciu albo po 14 dniach.</summary>
    View Osiagniecie(Kamien k)
    {
        bool wDol = k.Rodzaj == RodzajKamienia.Rekord ? k.Wartosc < k.Poprzedni.Wartosc : _ostatnia < k.Poprzedni.Wartosc;
        var (tytul, opis) = k.Rodzaj == RodzajKamienia.Rekord
            ? ($"{(wDol ? "Najniższa" : "Najwyższa")} masa {(k.CalaHistoria ? "w historii" : "od roku")}",
               $"{Zapis.Liczba(k.Wartosc)} kg, {Zapis.Data(k.Kiedy)}. Poprzednio {Zapis.Liczba(k.Poprzedni.Wartosc)} kg, {Zapis.Data(k.Poprzedni.Czas)}.")
            : ($"{k.Wartosc:0} kg {(wDol ? "mniej" : "więcej")}",
               $"Od {Zapis.Liczba(k.Poprzedni.Wartosc)} kg, {Zapis.Data(k.Poprzedni.Czas)}. Potwierdzone 3 dniami ważenia.");
        var g = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) }, ColumnSpacing = 8, Padding = new Thickness(18, 12, 8, 12) };
        g.Add(new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center, Children = { Ui.Tekst(tytul, 20, Pismo.Mocne), Ui.Tekst(opis, 15) } }, 0);
        g.Add(Ui.Tekstowy("OK", async () =>
        {
            // Wystarczy pamiętać kilka ostatnich: starsze i tak nie są już świeże.
            Preferences.Default.Set(KluczKamieni, string.Join(';', Zamkniete.Append(k.Id).TakeLast(20)));
            await RysujAsync();
        }), 1);
        var pole = Ui.Pole(g, Paleta.AkcjaTlo, 22);
        pole.Margin = new Thickness(0, 8, 0, 20);
        return pole;
    }

    View Cel(double teraz, double cel, List<Punkt> masa, Tempo? tempo, bool stary, List<Obwod> obwody)
    {
        double zostalo = Math.Abs(teraz - cel);
        var gora = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
        gora.Add(Ui.Tekst(zostalo < 0.05 ? "Cel osiągnięty" : $"{Zapis.Liczba(zostalo)} kg do celu", 20, Pismo.Mocne), 0);
        gora.Add(Ui.Opis($"cel {Zapis.Liczba(cel)}", 15), 1);
        var s = new VerticalStackLayout { Padding = new Thickness(18, 16), Spacing = 10, Children = { gora, new TasmaCelu(teraz, cel, masa.Min(p => p.Wartosc), masa.Max(p => p.Wartosc)) } };
        if (OpisEtapu(teraz, cel, masa) is string etap) s.Add(Ui.Tekst(etap, 16, Pismo.Srednie));
        // Tuż przy celu stała masa to sukces, a nie zastój.
        if (!stary && zostalo >= 1 && Zastoj.Licz(masa) is { } zastoj)
        {
            s.Add(Ui.Tekst($"Zastój od {Zapis.Data(zastoj.Od)} ({zastoj.Dni} dni)", 16, Pismo.Srednie));
            s.Add(Ui.Opis("Trend zmienił się w tym czasie o mniej niż 0,5 kg." + OpisTalii(zastoj, obwody, chudnie: cel < teraz), 15));
        }
        else if (OpisCelu(teraz, cel, tempo, stary, masa) is string opis) s.Add(Ui.Opis(opis, 15));
        var pole = Ui.Pole(s, Paleta.Powierzchnia, 22);
        SemanticProperties.SetDescription(pole, $"{Zapis.Liczba(zostalo)} kg do celu {Zapis.Liczba(cel)} kg. Dotknij, aby zmienić cel.");
        Ui.Dotyk(pole, CelAsync);
        return pole;
    }

    Task CelAsync() => Navigation.PushAsync(new CelPage(_ostatnia));

    static string OpisMiesiaca(List<Punkt> masa, List<Obwod> obwody)
    {
        var m = DateTime.Today;
        var czesci = new List<string>();
        if (ZmianaMiesiaca.Licz(masa, m, MiesiacPage.WsteczMasa) is { } z) czesci.Add($"masa {Zapis.Zmiana(z.Zmiana)} kg");
        if (ZmianaMiesiaca.Licz(Miara.Wszystkie[0].Seria(obwody), m, MiesiacPage.WsteczObwody) is { } t) czesci.Add($"talia {Zapis.Zmiana(t.Zmiana)} cm");
        return $"{m.ToString("MMMM", Zapis.Pl)}: " + (czesci.Count > 0 ? string.Join(", ", czesci) : "za mało pomiarów");
    }

    static string OpisDiety(List<DzienDiety> dieta) =>
        Dieta.Licz(dieta, DateTime.Today.AddDays(-7), DateTime.Today.AddDays(-1), DateTime.Today, null) is { Kcal: double k, Dni: var dni }
            ? $"średnio {Zapis.Kcal(k)} kcal, {dni} z 7 dni" : "kalorie i raport dla dietetyczki";

    static string OpisAktywnosci(List<Aktywnosc> dni)
    {
        var tydzien = dni.Where(d => d.Dzien < DateTime.Today && d.Dzien >= DateTime.Today.AddDays(-7)).ToList();
        var czesci = new List<string>();
        if (tydzien.Average(d => d.Kroki) is double k) czesci.Add($"{Zapis.Tysiace(k)} kroków");
        if (tydzien.Average(d => d.SenMin) is double s) czesci.Add($"{Zapis.Czas(s)} snu");
        if (czesci.Count > 0) return $"średnio {string.Join(", ", czesci)} na dobę";
        return HealthConnectService.Dostepny() && HealthConnectService.JakasAktywnosc ? "brak danych z ostatnich 7 dni" : "połącz, aby zestawić je z masą";
    }

    static string? OpisEtapu(double teraz, double cel, List<Punkt> masa)
    {
        if (Ustawienia.EtapKg is not double krok || Ustawienia.CelStartKg is not double start || Ustawienia.CelOd is not DateTime od) return null;
        var odCelu = masa.Where(p => p.Czas >= od).Select(p => p.Wartosc).Append(start);
        if (Etapy.Licz(start, cel, krok, cel < start ? odCelu.Min() : odCelu.Max()) is not { Nastepny: double n } e) return null;
        return $"Etap {e.Osiagniete + 1} z {e.Progi.Count}: jeszcze {Zapis.Liczba(Math.Abs(teraz - n))} kg do {Zapis.Liczba(n)}";
    }

    /// <summary>Taśma rozstrzyga, czy stała masa oznacza brak postępu.</summary>
    static string OpisTalii(Zastoj z, List<Obwod> obwody, bool chudnie)
    {
        if (!chudnie) return "";
        return z.ZmianaTalii(Miara.Wszystkie[0].Seria(obwody)) switch
        {
            null => " Zmierz talię: pokaże, czy mimo to ubywa tłuszczu.",
            <= -1 and var t => $" Talia {Zapis.Zmiana(t)} cm, więc tłuszczu mogło ubyć mimo stałej masy.",
            >= 1 and var t => $" Talia {Zapis.Zmiana(t)} cm.",
            _ => " Talia też bez wyraźnej zmiany.",
        };
    }

    static string OpisTempa(Tempo? t, bool stary)
    {
        if (t is null) return "Tempo po 3 ważeniach w 2 tygodnie";
        var okres = stary ? $", {Zapis.Data(t.Od)} – {Zapis.Data(t.Do)}" : "";
        return t.Stabilnie ? $"Masa stabilna{okres}" : $"{Zapis.Zmiana(t.NaTydzien)} kg na tydzień{okres}";
    }

    static string? OpisCelu(double teraz, double cel, Tempo? t, bool stary, List<Punkt> masa)
    {
        if (Math.Abs(teraz - cel) < 0.05) return null;
        if (stary) return "Zważ się, a policzę, kiedy dojdziesz do celu.";
        if (t is null) return null;
        if (Prognoza.Licz(masa, cel) is { } g)
        {
            static string M(DateTime d) => d.ToString("MMM yyyy", Zapis.Pl);
            var srodek = $"W tym tempie: {g.Data.ToString("MMMM yyyy", Zapis.Pl)}. ";
            if (g.Najpozniej is not DateTime k) return srodek + $"Najwcześniej {M(g.Najwczesniej)}, najpóźniejszej daty nie da się podać: za mało ważeń lub duże wahania.";
            return M(g.Najwczesniej) == M(k) ? srodek.TrimEnd() : srodek + $"Prawdopodobny zakres: {M(g.Najwczesniej)} – {M(k)}.";
        }
        return !t.Stabilnie && Math.Sign(cel - teraz) == Math.Sign(t.NaTydzien)
            ? "W tym tempie zajmie to ponad 2 lata." : "Obecne tempo nie prowadzi do celu.";
    }
}
