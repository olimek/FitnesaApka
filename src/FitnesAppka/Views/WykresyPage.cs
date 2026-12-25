using FitnesAppka.Services;
using FitnesAppka.Wyglad;

namespace FitnesAppka.Views;

/// <summary>Wykres masy lub obwodu. Dotknięcie wykresu pokazuje pojedynczy pomiar.</summary>
public class WykresyPage : Strona
{
    static readonly (string nazwa, int dni)[] Zakresy = { ("Miesiąc", 30), ("3 mies.", 91), ("Rok", 365), ("Całość", 0) };

    /// <summary>Seria do pokazania przy następnym wejściu (0 = masa, 1–6 = obwody).</summary>
    public static int? Nastepna;

    readonly VerticalStackLayout _gora = new() { Spacing = 10 };
    readonly Label _liczba = Ui.Tekst("", 44, Pismo.Liczby);
    readonly Label _data = Ui.Opis("", 16);
    readonly Wykres _wykres = new() { HeightRequest = 300 };
    readonly VerticalStackLayout _pusto = new() { IsVisible = false };
    readonly VerticalStackLayout _dol = new();
    readonly Przelacznik _zakres = new(Zakresy.Select(z => z.nazwa), 2);
    int _seria, _nrZakresu = 2;
    List<(int nr, string nazwa, string jednostka, List<Punkt> punkty)> _serie = new();

    public WykresyPage() : base("Wykresy")
    {
        _zakres.Zmieniono += i => { _nrZakresu = i; Pokaz(); };
        _wykres.Wybrano += Odczyt;
        SemanticProperties.SetDescription(_wykres, "Wykres pomiarów. Liczby są też na liście ważeń i obwodów.");
        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(20, 12, 20, 32), Spacing = 12,
                Children = { _gora, _zakres, new VerticalStackLayout { Children = { _liczba, _data } }, _wykres, _pusto, _dol },
            },
        };
    }

    protected override async Task OdswiezAsync()
    {
        var pomiary = await Dane.PomiaryAsync();
        var obwody = await Dane.ObwodyAsync();
        _serie = new() { (0, "Masa", "kg", Dane.Masa(pomiary)) };
        for (int i = 0; i < Miara.Wszystkie.Length; i++)
        {
            var s = Miara.Wszystkie[i].Seria(obwody);
            if (s.Count > 0) _serie.Add((i + 1, Miara.Wszystkie[i].Nazwa, "cm", s));
        }
        if (Nastepna is int n) (_seria, Nastepna) = (n, null);
        int nr = Math.Max(0, _serie.FindIndex(s => s.nr == _seria));
        _seria = _serie[nr].nr;

        _gora.Children.Clear();
        if (_serie.Count > 1)
        {
            var wybor = new Przelacznik(_serie.Select(s => s.nazwa), nr, przewijany: true);
            wybor.Zmieniono += i => { _seria = _serie[i].nr; Pokaz(); };
            _gora.Add(wybor);
        }
        Pokaz();
    }

    void Odczyt(Punkt p)
    {
        var s = _serie.First(x => x.nr == _seria);
        _liczba.Text = $"{Zapis.Liczba(p.Wartosc)} {s.jednostka}";
        _data.Text = p.Czas.ToString("dddd, d MMMM yyyy", Zapis.Pl);
    }

    void Pokaz()
    {
        var s = _serie.First(x => x.nr == _seria);
        int dni = Zakresy[_nrZakresu].dni;
        var do_ = DateTime.Now;
        var od = dni > 0 ? do_.AddDays(-dni) : s.punkty.Count > 0 ? s.punkty[0].Czas : do_;
        var w = s.punkty.Where(p => p.Czas >= od).ToList();

        _pusto.Children.Clear();
        _dol.Children.Clear();
        _pusto.IsVisible = w.Count == 0;
        _wykres.IsVisible = _liczba.IsVisible = _data.IsVisible = w.Count > 0;
        if (w.Count == 0)
        {
            _pusto.Add(s.punkty.Count == 0
                ? Ui.Pusto("Brak danych", "Zsynchronizuj wagę na ekranie Start, a pojawi się tu wykres.")
                : Ui.Pusto("Brak pomiarów w tym zakresie", $"Ostatni pomiar: {Zapis.DataPelna(s.punkty[^1].Czas)}.",
                    Ui.Drugi("Pokaż całość", () => { _zakres.Wybierz(3); _nrZakresu = 3; Pokaz(); return Task.CompletedTask; })));
            return;
        }

        _wykres.Pokaz(s.punkty, od, do_, _seria == 0 ? Ustawienia.CelKg : null);
        Odczyt(w[^1]);

        var legenda = (_wykres.MaTrend ? "Kropki to pomiary, linia to trend." : "Trend pojawi się po 3 pomiarach bez przerwy dłuższej niż 30 dni.") +
                      (_wykres.Przerwy > 0 ? " Linia urywa się tam, gdzie przez ponad 30 dni nie było pomiaru." : "") + " Dotknij wykresu, aby odczytać pomiar.";
        _dol.Add(Ui.Opis(legenda));

        var (min, max) = (w.MinBy(p => p.Wartosc), w.MaxBy(p => p.Wartosc));
        var tempo = Trend.LiczTempo(s.punkty);
        string L(double v) => $"{Zapis.Liczba(v)} {s.jednostka}";
        var wiersze = new List<View>();
        if (tempo is not null)
            wiersze.Add(Ui.Wiersz("Ostatnie tempo", $"{Zapis.Data(tempo.Od)} – {Zapis.Data(tempo.Do)}, {Zapis.Ile(tempo.Pomiary, "pomiar", "pomiary", "pomiarów")}",
                $"{Zapis.Zmiana(tempo.NaTydzien)} {s.jednostka}/tydz."));
        if (w.Count > 1)
            wiersze.Add(Ui.Wiersz("Zmiana w zakresie", $"{Zapis.Data(w[0].Czas)} – {Zapis.Data(w[^1].Czas)}", $"{Zapis.Zmiana(w[^1].Wartosc - w[0].Wartosc)} {s.jednostka}"));
        wiersze.Add(Ui.Wiersz("Najniżej", Zapis.DataPelna(min.Czas), L(min.Wartosc)));
        wiersze.Add(Ui.Wiersz("Najwyżej", Zapis.DataPelna(max.Czas), L(max.Wartosc)));
        var lista = Ui.Lista(wiersze);
        lista.Margin = new Thickness(0, 12, 0, 0);
        _dol.Add(lista);
    }
}
