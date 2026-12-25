using FitnesAppka.Wyglad;

namespace FitnesAppka.Views;

/// <summary>Cel masy i opcjonalne cele pośrednie.</summary>
public class CelPage : Strona
{
    static readonly double[] Kroki = { 0, 1, 2, 5 };

    public CelPage(double? masaTeraz) : base("Cel masy")
    {
        Zadanie();
        var obecny = Ustawienia.CelKg;
        var miarka = new Miarka(obecny ?? Math.Round(masaTeraz ?? 80), "kg", 0.5, 30, 300, 26, 10) { VerticalOptions = LayoutOptions.Center };
        int nr = Math.Max(0, Array.IndexOf(Kroki, Ustawienia.EtapKg ?? 0));
        var etapy = new Przelacznik(Kroki.Select(k => k == 0 ? "Bez" : $"co {k:0} kg"), nr);
        etapy.Zmieniono += i => nr = i;

        var g = new Grid
        {
            Padding = new Thickness(20, 8, 20, 24), RowSpacing = 8,
            RowDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Auto) },
        };
        g.Add(Ui.Opis("Jaką masę chcesz osiągnąć?", 17), 0, 0);
        g.Add(miarka, 0, 1);
        g.Add(new VerticalStackLayout { Spacing = 8, Margin = new Thickness(0, 0, 0, 16), Children = { Ui.Opis("Cele pośrednie po drodze", 15), etapy } }, 0, 2);
        g.Add(Ui.Glowny("Zapisz cel", () =>
        {
            Ustawienia.UstawCel(miarka.Wartosc, nr == 0 ? null : Kroki[nr], masaTeraz);
            return Navigation.PopAsync();
        }), 0, 3);
        if (obecny is not null)
            g.Add(Ui.Tekstowy("Usuń cel", () => { Ustawienia.UstawCel(null, null, null); return Navigation.PopAsync(); }, Paleta.Usun), 0, 4);
        Content = g;
    }
}
