using FitnesAppka.Models;
using FitnesAppka.Services;
using FitnesAppka.Wyglad;
using Microsoft.EntityFrameworkCore;

namespace FitnesAppka.Views;

/// <summary>Ostatnie obwody ze zmianą i historia wpisów.</summary>
public class ObwodyPage : Strona
{
    readonly VerticalStackLayout _tresc = new() { Padding = new Thickness(20, 12, 20, 32) };

    public ObwodyPage() : base("Obwody") => Content = new ScrollView { Content = _tresc };

    protected override async Task OdswiezAsync()
    {
        var obwody = await Dane.ObwodyAsync();
        var zmierz = Ui.Glowny("Zmierz obwody", () => Navigation.PushAsync(new MierzeniePage(obwody)));
        _tresc.Children.Clear();
        if (obwody.Count == 0)
        {
            _tresc.Add(Ui.Pusto("Zmierz się taśmą",
                "Sześć obwodów, ok. minuty. Mierz co 2–4 tygodnie, rano, zawsze w tych samych miejscach. Każdy możesz pominąć.", zmierz));
            return;
        }

        _tresc.Add(zmierz);
        var wiersze = new List<View>();
        for (int i = 0; i < Miara.Wszystkie.Length; i++)
        {
            int nr = i + 1;
            var s = Miara.Wszystkie[i].Seria(obwody);
            if (s.Count == 0) continue;
            wiersze.Add(Ui.Wiersz(Miara.Wszystkie[i].Nazwa,
                s.Count > 1 ? Zapis.ZmianaOd(s[^1].Wartosc - s[^2].Wartosc, "cm", s[^2].Czas) : Zapis.DataPelna(s[^1].Czas),
                $"{Zapis.Liczba(s[^1].Wartosc)} cm", () =>
                {
                    WykresyPage.Nastepna = nr;
                    Shell.Current.CurrentItem.CurrentItem = Shell.Current.CurrentItem.Items[1];
                    return Task.CompletedTask;
                }));
        }
        var lista = Ui.Lista(wiersze);
        lista.Margin = new Thickness(0, 12, 0, 0);
        _tresc.Add(lista);

        var n = Ui.Naglowek("Historia");
        n.Margin = new Thickness(0, 28, 0, 4);
        _tresc.Add(n);
        _tresc.Add(Ui.Lista(obwody.Select(o => (View)Ui.Wiersz(Zapis.DataPelna(o.Czas),
            string.Join(", ", Miara.Wszystkie.Where(m => m.Czytaj(o) is not null).Select(m => $"{m.Nazwa.ToLower(Zapis.Pl)} {Zapis.Liczba(m.Czytaj(o)!.Value)}")),
            null, () => UsunAsync(o)))));
    }

    async Task UsunAsync(Obwod o)
    {
        if (await DisplayActionSheetAsync(Zapis.DataPelna(o.Czas), "Anuluj", "Usuń ten wpis") != "Usuń ten wpis") return;
        using var db = Miejsca.Baza();
        await db.Obwody.Where(x => x.Id == o.Id).ExecuteDeleteAsync();
        await OdswiezAsync();
    }
}

/// <summary>Sześć obwodów po kolei, każdy na taśmie ustawionej na ostatnią wartość.</summary>
public class MierzeniePage : Strona
{
    readonly List<Obwod> _dotad;
    readonly Obwod _nowy = new();
    readonly Label _nazwa = Ui.Tekst("", 34, Pismo.Mocne);
    readonly Label _gdzie = Ui.Opis("", 17);
    readonly Label _poprzednio = Ui.Opis("", 16);
    readonly ContentView _miejsceMiarki = new() { VerticalOptions = LayoutOptions.Center };
    readonly ProgressBar _postep = new ProgressBar { HeightRequest = 4 }.Barwa(ProgressBar.ProgressColorProperty, Paleta.Akcja);
    readonly Button _dalej, _pomin;
    Miarka _miarka = null!;
    int _krok;

    public MierzeniePage(List<Obwod> dotad) : base("Obwody")
    {
        _dotad = dotad;
        _dalej = Ui.Glowny("Dalej", () => { Miara.Wszystkie[_krok].Zapisz(_nowy, _miarka.Wartosc); return NastepnyAsync(); });
        _pomin = Ui.Tekstowy("Pomiń", NastepnyAsync);

        var g = new Grid
        {
            Padding = new Thickness(20, 4, 20, 24), RowSpacing = 14,
            RowDefinitions = { new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) },
        };
        var przyciski = new Grid { ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star) }, ColumnSpacing = 12 };
        przyciski.Add(_pomin, 0);
        przyciski.Add(_dalej, 1);
        g.Add(_postep, 0, 0);
        g.Add(new VerticalStackLayout { Spacing = 4, Children = { _nazwa, _gdzie, _poprzednio } }, 0, 1);
        g.Add(_miejsceMiarki, 0, 2);
        g.Add(przyciski, 0, 3);
        Content = g;
        PokazKrok();
    }

    void PokazKrok()
    {
        var m = Miara.Wszystkie[_krok];
        var ostatni = m.Seria(_dotad).Select(p => (Punkt?)p).LastOrDefault();
        Title = $"Obwód {_krok + 1} z {Miara.Wszystkie.Length}";
        _postep.Progress = (_krok + 1.0) / Miara.Wszystkie.Length;
        _nazwa.Text = m.Nazwa;
        _gdzie.Text = m.Gdzie;
        _poprzednio.Text = ostatni is Punkt o ? $"Poprzednio {Zapis.Liczba(o.Wartosc)} cm, {Zapis.Data(o.Czas)}." : "";
        _miarka = new Miarka(ostatni?.Wartosc ?? m.Start, "cm", 0.5, 10, 250, 26, 10);
        _miejsceMiarki.Content = _miarka;
        // Pierwszy raz: przykładowej wartości nie da się zapisać przez pomyłkę.
        _dalej.IsEnabled = ostatni is not null;
        _miarka.Zmieniono += () => _dalej.IsEnabled = true;
        _dalej.Text = _krok == Miara.Wszystkie.Length - 1 ? "Zapisz obwody" : "Dalej";
    }

    async Task NastepnyAsync()
    {
        if (++_krok < Miara.Wszystkie.Length)
        {
            PokazKrok();
            return;
        }
        _krok--;
        if (Miara.Wszystkie.Any(m => m.Czytaj(_nowy) is not null))
        {
            _nowy.Czas = DateTime.Now;
            using var db = Miejsca.Baza();
            db.Obwody.Add(_nowy);
            await db.SaveChangesAsync();
        }
        await Navigation.PopAsync();
    }
}
