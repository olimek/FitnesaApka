using FitnesAppka.Wyglad;

namespace FitnesAppka.Views;

/// <summary>Ustawienie jednej liczby na taśmie: cel albo wzrost.</summary>
public class WartoscPage : Strona
{
    public WartoscPage(string tytul, string pytanie, string jednostka, double? obecna, double domyslna,
        double krok, double min, double max, float naJednostke, Action<double?> zapisz) : base(tytul)
    {
        Zadanie();
        var miarka = new Miarka(obecna ?? domyslna, jednostka, krok, min, max, naJednostke, 10) { VerticalOptions = LayoutOptions.Center };
        var g = new Grid
        {
            Padding = new Thickness(20, 8, 20, 24), RowSpacing = 8,
            RowDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto), new(GridLength.Auto) },
        };
        g.Add(Ui.Opis(pytanie, 17), 0, 0);
        g.Add(miarka, 0, 1);
        g.Add(Ui.Glowny("Zapisz", () => { zapisz(miarka.Wartosc); return Navigation.PopAsync(); }), 0, 2);
        if (obecna is not null)
            g.Add(Ui.Tekstowy("Usuń", () => { zapisz(null); return Navigation.PopAsync(); }, Paleta.Usun), 0, 3);
        Content = g;
    }
}
