using FitnesAppka.Models;
using FitnesAppka.Services;
using FitnesAppka.Wyglad;

namespace FitnesAppka.Views;

/// <summary>Dwa dowolne zakresy dat obok siebie.</summary>
public class PorownaniePage : Strona
{
    static readonly string[] Gotowe = { "30 dni", "90 dni", "Rok temu" };

    readonly Przelacznik _wybor = new(Gotowe, 0);
    readonly DatePicker _odA = Data(), _doA = Data(), _odB = Data(), _doB = Data();
    readonly VerticalStackLayout _wynik = new() { Spacing = 12 };
    List<Punkt> _masa = new(), _talia = new();
    List<Aktywnosc> _aktywnosci = new();
    bool _ustawiam;

    public PorownaniePage() : base("Porównaj okresy")
    {
        Ustaw(0);
        _wybor.Zmieniono += i => { Ustaw(i); Pokaz(); };
        foreach (var d in new[] { _odA, _doA, _odB, _doB })
            d.DateSelected += (_, _) =>
            {
                if (_ustawiam) return;
                _wybor.Wybierz(-1); // własne daty: żaden gotowy zakres nie jest wybrany
                Pokaz();
            };
        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(20, 8, 20, 32), Spacing = 16,
                Children = { _wybor, Ui.Lista(new[] { Zakres("Wcześniej", _odA, _doA), Zakres("Później", _odB, _doB) }), _wynik },
            },
        };
    }

    static DatePicker Data() => new DatePicker { MaximumDate = DateTime.Today, Format = "d MMM yyyy", FontFamily = Pismo.Srednie, FontSize = 16 }
        .Barwa(DatePicker.TextColorProperty, Paleta.Atrament);

    static View Zakres(string nazwa, DatePicker od, DatePicker do_)
    {
        SemanticProperties.SetDescription(od, $"{nazwa}, od");
        SemanticProperties.SetDescription(do_, $"{nazwa}, do");
        var g = new Grid
        {
            ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Auto) },
            ColumnSpacing = 8, Padding = new Thickness(18, 6), MinimumHeightRequest = 60,
        };
        g.Add(Ui.Tekst(nazwa, 16, Pismo.Srednie), 0);
        g.Add(od, 1);
        g.Add(Ui.Opis("–", 16), 2);
        g.Add(do_, 3);
        return g;
    }

    void Ustaw(int nr)
    {
        var dzis = DateTime.Today;
        int dni = nr == 0 ? 30 : 90;
        var (odB, doB) = (dzis.AddDays(1 - dni), dzis);
        var (odA, doA) = nr == 2 ? (odB.AddYears(-1), doB.AddYears(-1)) : (odB.AddDays(-dni), odB.AddDays(-1));
        _ustawiam = true;
        (_odA.Date, _doA.Date, _odB.Date, _doB.Date) = (odA, doA, odB, doB);
        _ustawiam = false;
    }

    protected override async Task OdswiezAsync()
    {
        _masa = Dane.Masa(await Dane.PomiaryAsync());
        _talia = Miara.Wszystkie[0].Seria(await Dane.ObwodyAsync());
        _aktywnosci = await Dane.AktywnosciAsync();
        Pokaz();
    }

    void Pokaz()
    {
        _wynik.Children.Clear();
        var (odA, doA, odB, doB) = (_odA.Date ?? DateTime.Today, _doA.Date ?? DateTime.Today, _odB.Date ?? DateTime.Today, _doB.Date ?? DateTime.Today);
        if (odA > doA || odB > doB)
        {
            _wynik.Add(Ui.Opis("Początek okresu jest po jego końcu. Popraw daty.", 16));
            return;
        }
        Okres Licz(DateTime od, DateTime do_) => Okres.Licz(_masa, _talia, _aktywnosci, od, do_, DateTime.Today);
        var (a, b) = (Licz(odA, doA), Licz(odB, doB));

        var wiersze = new List<View>();
        // Różnica z wartości zaokrąglonych, żeby zgadzała się z tym, co widać obok.
        void Dodaj(string nazwa, double krok, double? przed, double? po, Func<double, string> zapis, Func<double, string> roznica)
        {
            if (przed is null && po is null) return;
            double? Zaokraglij(double? v) => v is double w ? Math.Round(w / krok) * krok : null;
            var (x, y) = (Zaokraglij(przed), Zaokraglij(po));
            wiersze.Add(Ui.Wiersz(nazwa, $"{(x is double p ? zapis(p) : "brak danych")}, potem {(y is double q ? zapis(q) : "brak danych")}", x is double s && y is double t ? roznica(t - s) : "–"));
        }
        Dodaj("Masa, średnio", 0.1, a.Masa, b.Masa, v => $"{Zapis.Liczba(v)} kg", v => $"{Zapis.Zmiana(v)} kg");
        Dodaj("Tempo na tydzień", 0.1, a.Tempo, b.Tempo, v => $"{Zapis.Zmiana(v)} kg", v => $"{Zapis.Zmiana(v)} kg");
        Dodaj("Talia, średnio", 0.1, a.Talia, b.Talia, v => $"{Zapis.Liczba(v)} cm", v => $"{Zapis.Zmiana(v)} cm");
        Dodaj("Kroki na dobę", 100, a.Kroki, b.Kroki, Zapis.Tysiace, v => Znak(v, Math.Round(v / 100) == 0, Zapis.Tysiace));
        Dodaj("Sen na dobę", 1, a.SenMin, b.SenMin, Zapis.Czas, v => Znak(v, Math.Round(v) == 0, Zapis.Czas));
        Dodaj("Treningi na tydzień", 0.1, a.Treningi, b.Treningi, v => Zapis.Liczba(v), v => Zapis.Zmiana(v));

        if (wiersze.Count == 0)
        {
            _wynik.Add(Ui.Opis("Brak danych w obu okresach. Wybierz inne daty.", 16));
            return;
        }
        _wynik.Add(Ui.Lista(wiersze));
        var uwagi = $"Dni z ważeniem: {a.DniWazenia}, potem {b.DniWazenia}. Tempo wymaga 3 dni z ważeniem w ciągu co najmniej 14 dni.";
        if (odA <= doB && odB <= doA) uwagi = "Okresy nachodzą na siebie, więc różnice są zaniżone. " + uwagi;
        _wynik.Add(Ui.Opis(uwagi));
    }

    static string Znak(double v, bool zero, Func<double, string> zapis) => zero ? "0" : (v > 0 ? "+" : "−") + zapis(Math.Abs(v));
}
