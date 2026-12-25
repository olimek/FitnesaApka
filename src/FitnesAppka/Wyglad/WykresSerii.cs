using FitnesAppka.Services;

namespace FitnesAppka.Wyglad;

/// <summary>Jedna seria pomiarów: duża liczba, wykres pod nią i trzy liczby z wybranego zakresu.</summary>
public class WykresSerii : VerticalStackLayout
{
    static readonly (string nazwa, int dni)[] Zakresy = { ("Miesiąc", 30), ("3 mies.", 91), ("Rok", 365), ("Całość", 0) };

    readonly Label _liczba = Ui.Wielka(76);
    readonly Label _data = Ui.Opis("", 16);
    readonly Wykres _wykres = new() { HeightRequest = 215 };
    readonly Label _pusto = Ui.Opis("", 16);
    readonly Przelacznik _zakres;
    readonly Grid _podsumowanie = new() { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star), new(GridLength.Star) }, ColumnSpacing = 2 };
    readonly Label _legenda = Ui.Opis("", 13);
    readonly string _jednostka;
    int _nr = 2;
    List<Punkt> _punkty = new();
    double? _cel;

    /// <param name="podLiczba">Widok między datą a wykresem, np. tempo.</param>
    public WykresSerii(string jednostka, View? podLiczba = null)
    {
        _jednostka = jednostka;
        _liczba.LineHeight = 0.9;
        _zakres = new(Zakresy.Select(z => z.nazwa), _nr);
        _zakres.Zmieniono += i => { _nr = i; Rysuj(); };
        _wykres.Wybrano += Odczyt;
        _pusto.HorizontalTextAlignment = TextAlignment.Center;
        _pusto.HeightRequest = 215;
        _pusto.VerticalTextAlignment = TextAlignment.Center;
        SemanticProperties.SetDescription(_wykres, "Wykres pomiarów. Te same liczby są na liście.");
        _legenda.HorizontalTextAlignment = TextAlignment.Center;

        Add(_liczba);
        Add(_data);
        if (podLiczba is not null) Add(podLiczba);
        Add(new Grid { Children = { _wykres, _pusto }, Margin = new Thickness(0, 14, 0, 8) });
        Add(_zakres);
        _podsumowanie.Margin = new Thickness(0, 14, 0, 0);
        Add(_podsumowanie);
        _legenda.Margin = new Thickness(0, 10, 0, 0);
        Add(_legenda);
    }

    public void Pokaz(List<Punkt> punkty, double? cel)
    {
        (_punkty, _cel) = (punkty, cel);
        Rysuj();
    }

    void Odczyt(Punkt p)
    {
        Ui.UstawWielka(_liczba, Zapis.Liczba(p.Wartosc), _jednostka);
        bool ostatni = p.Czas == _punkty[^1].Czas;
        _data.Text = ostatni ? $"{Zapis.DataPelna(p.Czas)}, {Zapis.Temu(p.Czas)}" : p.Czas.ToString("dddd, d MMMM yyyy", Zapis.Pl);
    }

    void Rysuj()
    {
        if (_punkty.Count == 0) return;
        Odczyt(_punkty[^1]);
        int dni = Zakresy[_nr].dni;
        var teraz = DateTime.Now;
        var od = dni > 0 ? teraz.AddDays(-dni) : _punkty[0].Czas;
        var w = _punkty.Where(p => p.Czas >= od).ToList();

        _wykres.IsVisible = _podsumowanie.IsVisible = _legenda.IsVisible = w.Count > 0;
        _pusto.IsVisible = w.Count == 0;
        _pusto.Text = $"Brak pomiarów w tym zakresie.\nOstatni: {Zapis.DataPelna(_punkty[^1].Czas)}.";
        if (w.Count == 0) return;

        _wykres.Pokaz(_punkty, od, teraz, _cel);
        _legenda.Text = (_wykres.MaTrend ? "Linia to trend" : "Trend pojawi się po 3 pomiarach") +
                        (_wykres.Przerwy > 0 ? ", urywa się po 30 dniach bez pomiaru" : "");
        _podsumowanie.Children.Clear();
        Kafel(0, "Zmiana", w.Count > 1 ? Zapis.Zmiana(w[^1].Wartosc - w[0].Wartosc) : "–");
        Kafel(1, "Najniżej", Zapis.Liczba(w.Min(p => p.Wartosc)));
        Kafel(2, "Najwyżej", Zapis.Liczba(w.Max(p => p.Wartosc)));
    }

    void Kafel(int nr, string nazwa, string wartosc)
    {
        var liczba = Ui.Tekst(wartosc, 22, Pismo.Liczby);
        var opis = Ui.Opis(nazwa);
        liczba.HorizontalOptions = opis.HorizontalOptions = LayoutOptions.Center;
        double l = nr == 0 ? 22 : 5, p = nr == 2 ? 22 : 5;
        var pole = Ui.Pole(new VerticalStackLayout { Padding = new Thickness(4, 12), Children = { liczba, opis } }, Paleta.Powierzchnia);
        pole.StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(l, p, l, p) };
        SemanticProperties.SetDescription(pole, $"{nazwa} w zakresie: {wartosc} {_jednostka}");
        _podsumowanie.Add(pole, nr);
    }
}
