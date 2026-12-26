using FitnesAppka.Models;
using FitnesAppka.Services;
using FitnesAppka.Wyglad;
using Microsoft.EntityFrameworkCore;

namespace FitnesAppka.Views;

/// <summary>Ostatnie obwody ze zmianą i historia wpisów.</summary>
public class ObwodyPage : Strona
{
    readonly VerticalStackLayout _tresc = new() { Padding = new Thickness(20, 4, 20, 100) };
    readonly View _naglowek;
    List<Obwod> _obwody = new();

    public ObwodyPage() : base("Obwody")
    {
        _naglowek = Naglowek();
        Zakladka(new ScrollView { Content = _tresc }, Ui.Plywajacy("Zmierz", "miarka", ZmierzAsync));
    }

    protected override async Task OdswiezAsync()
    {
        _obwody = await Dane.ObwodyAsync();
        _tresc.Children.Clear();
        _tresc.Add(_naglowek);
        if (_obwody.Count == 0)
        {
            _tresc.Add(Ui.Pusto("Zmierz się taśmą",
                "Obwody pokazują zmiany, których waga nie widzi. Mierz co 2–4 tygodnie, rano, zawsze w tych samych miejscach."));
            return;
        }

        _tresc.Add(new ContentView { Content = Ui.Lista(Wskazniki()), Margin = new Thickness(0, 8, 0, 0) });

        var lista = Ui.Lista(Miara.Wszystkie.Select(m => (m, s: m.Seria(_obwody))).Where(x => x.s.Count > 0).Select(x => (View)Ui.Wiersz(x.m.Nazwa,
            x.s.Count > 1 ? Zapis.ZmianaOd(x.s[^1].Wartosc - x.s[^2].Wartosc, "cm", x.s[^2].Czas) : Zapis.DataPelna(x.s[^1].Czas),
            $"{Zapis.Liczba(x.s[^1].Wartosc)} cm", () => Navigation.PushAsync(new ObwodPage(x.m, x.s)))));
        lista.Margin = new Thickness(0, 12, 0, 0);
        _tresc.Add(lista);

        var n = Ui.Naglowek("Historia");
        n.Margin = new Thickness(0, 28, 0, 12);
        _tresc.Add(n);
        _tresc.Add(Ui.Lista(_obwody.Select(o => (View)Ui.Wiersz(Zapis.DataPelna(o.Czas),
            string.Join(", ", Miara.Wszystkie.Where(m => m.Czytaj(o) is not null).Select(m => $"{m.Nazwa.ToLower(Zapis.Pl)} {Zapis.Liczba(m.Czytaj(o)!.Value)}")),
            null, () => UsunAsync(o)))));
    }

    /// <summary>Tłuszcz i talia do wzrostu albo to, czego jeszcze brakuje do ich policzenia.</summary>
    List<View> Wskazniki()
    {
        var wiersze = new List<View>();
        if (_obwody.All(o => o.Talia is null)) return new() { Ui.Wiersz("Tłuszcz z obwodów", "potrzebny pomiar talii", null, ZmierzAsync) };
        var (plec, wzrost) = (Ustawienia.Plec, Ustawienia.WzrostCm);

        if (plec is Plec p && wzrost is double h && Sylwetka.SeriaTluszczu(_obwody, p, h) is { Count: > 0 } t)
            wiersze.Add(Ui.Wiersz("Tłuszcz z obwodów", t.Count > 1 ? Zapis.ZmianaOd(t[^1].Wartosc - t[^2].Wartosc, "pkt proc.", t[^2].Czas) : $"błąd metody ±{Zapis.Liczba(Sylwetka.BladNavy(p))} pkt proc.",
                $"{Zapis.Liczba(t[^1].Wartosc)} %", () => Navigation.PushAsync(new TluszczPage(t, p))));
        else
        {
            var brak = new List<string>();
            if (plec is null) brak.Add("płeć");
            if (wzrost is null) brak.Add("wzrost");
            if (plec is not null && wzrost is not null || _obwody.All(o => o.Szyja is null)) brak.Add(plec == Plec.Kobieta ? "aktualne obwody szyi i bioder" : "aktualny obwód szyi");
            wiersze.Add(Ui.Wiersz("Tłuszcz z obwodów", "podaj: " + string.Join(", ", brak), null, async () =>
            {
                if (Ustawienia.Plec is null) await Pytania.PlecAsync(this);
                else if (Ustawienia.WzrostCm is null) { await Pytania.WzrostAsync(Navigation); return; }
                else { await ZmierzAsync(); return; }
                await OdswiezAsync();
            }));
        }

        if (wzrost is double w)
        {
            var s = Sylwetka.SeriaTaliaWzrost(_obwody, w);
            wiersze.Add(Ui.Wiersz("Talia do wzrostu", TaliaPage.Nazwa(Sylwetka.Strefa(s[^1].Wartosc)), Zapis.Liczba(s[^1].Wartosc, 2), () => Navigation.PushAsync(new TaliaPage(s, w))));
        }
        else wiersze.Add(Ui.Wiersz("Talia do wzrostu", "podaj: wzrost", null, () => Pytania.WzrostAsync(Navigation)));
        return wiersze;
    }

    Task ZmierzAsync() => Navigation.PushAsync(new MierzeniePage(_obwody));

    async Task UsunAsync(Obwod o)
    {
        if (await DisplayActionSheetAsync(Zapis.DataPelna(o.Czas), "Anuluj", "Usuń ten wpis") != "Usuń ten wpis") return;
        using var db = Miejsca.Baza();
        await db.Obwody.Where(x => x.Id == o.Id).ExecuteDeleteAsync();
        await OdswiezAsync();
    }
}

/// <summary>Wykres jednego obwodu.</summary>
public class ObwodPage : Strona
{
    public ObwodPage(Miara miara, List<Punkt> seria) : base(miara.Nazwa)
    {
        var w = new WykresSerii("cm") { Padding = new Thickness(20, 8, 20, 32) };
        w.Pokaz(seria, null);
        Content = new ScrollView { Content = w };
    }
}

/// <summary>Wszystkie obwody na jednym ekranie. Dotknięty wiersz rozwija taśmę, resztę można pominąć.</summary>
public class MierzeniePage : Strona
{
    sealed class Pozycja
    {
        public required Miara Miara;
        public required Punkt? Ostatni;
        public required Label Wartosc;
        public required ContentView Rozwiniecie;
        public Miarka? Miarka;
        public double? Nowa;
    }

    readonly List<Pozycja> _pozycje = new();
    readonly Button _zapisz;
    readonly List<Obwod> _dotad;

    public MierzeniePage(List<Obwod> dotad) : base("Nowe obwody")
    {
        _dotad = dotad;
        Zadanie();
        var wiersze = new List<View>();
        foreach (var m in Miara.Wszystkie)
        {
            var ostatni = m.Seria(dotad).Select(p => (Punkt?)p).LastOrDefault();
            var p = new Pozycja { Miara = m, Ostatni = ostatni, Wartosc = Ui.Tekst("", 19, Pismo.Liczby), Rozwiniecie = new ContentView { IsVisible = false } };
            var naglowek = new Grid
            {
                ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) }, MinimumHeightRequest = 60, Padding = new Thickness(18, 10),
                BackgroundColor = Colors.Transparent,
            };
            naglowek.Add(Ui.Tekst(m.Nazwa, 17, Pismo.Srednie), 0);
            naglowek.Add(p.Wartosc, 1);
            Ui.Dotyk(naglowek, () => { Rozwin(p.Rozwiniecie.IsVisible ? null : p); return Task.CompletedTask; });
            wiersze.Add(new VerticalStackLayout { Children = { naglowek, p.Rozwiniecie } });
            _pozycje.Add(p);
        }
        _zapisz = Ui.Glowny("", ZapiszAsync);
        _zapisz.Margin = new Thickness(20, 8, 20, 20);
        var lista = Ui.Lista(wiersze);
        lista.Padding = new Thickness(20, 8, 20, 12);
        var g = new Grid { RowDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
        g.Add(new ScrollView { Content = lista }, 0, 0);
        g.Add(_zapisz, 0, 1);
        Content = g;
        Rozwin(_pozycje[0]);
    }

    void Rozwin(Pozycja? wybrana)
    {
        foreach (var p in _pozycje)
        {
            if (p == wybrana && p.Miarka is null)
            {
                p.Miarka = new Miarka(p.Ostatni?.Wartosc ?? p.Miara.Start, "cm", 0.5, 10, 250, 26, 10, 48);
                // Samo rozwinięcie niczego nie zapisuje; liczy się ustawienie taśmy albo "Bez zmian".
                var dalej = Ui.Drugi(p.Ostatni is null ? "Dalej" : "Bez zmian", () => { p.Nowa = p.Miarka.Wartosc; Nastepna(p); return Task.CompletedTask; });
                dalej.IsEnabled = p.Ostatni is not null;
                p.Miarka.Zmieniono += () => { p.Nowa = p.Miarka.Wartosc; dalej.Text = "Dalej"; dalej.IsEnabled = true; Odswiez(); };
                p.Rozwiniecie.Content = new VerticalStackLayout { Padding = new Thickness(18, 0, 18, 18), Spacing = 14, Children = { Ui.Opis(p.Miara.JakMierzyc, 15), p.Miarka, dalej } };
            }
            p.Rozwiniecie.IsVisible = p == wybrana;
        }
        Odswiez();
    }

    void Nastepna(Pozycja p) => Rozwin(_pozycje.SkipWhile(x => x != p).Skip(1).FirstOrDefault(x => x.Nowa is null));

    void Odswiez()
    {
        foreach (var p in _pozycje)
        {
            p.Wartosc.IsVisible = !p.Rozwiniecie.IsVisible;
            p.Wartosc.Text = p.Nowa is double v ? $"{Zapis.Liczba(v)} cm" : p.Ostatni is Punkt o ? Zapis.Liczba(o.Wartosc) : "–";
            p.Wartosc.Barwa(Label.TextColorProperty, p.Nowa is null ? Paleta.Przygaszony : Paleta.Akcja);
        }
        int ile = _pozycje.Count(p => p.Nowa is not null);
        _zapisz.IsEnabled = ile > 0;
        _zapisz.Text = ile == 0 ? "Ustaw co najmniej jeden obwód" : $"Zapisz {Zapis.Ile(ile, "obwód", "obwody", "obwodów")}";
    }

    async Task ZapiszAsync()
    {
        var nowy = new Obwod { Czas = DateTime.Now };
        foreach (var p in _pozycje)
            if (p.Nowa is double v) p.Miara.Zapisz(nowy, v);
        var dziwne = _pozycje.Where(p => p.Nowa is not null)
            .Select(p => (p, o: Kontrola.Obwod(p.Miara.Seria(_dotad), new(nowy.Czas, p.Nowa!.Value)))).Where(x => x.o is not null).ToList();
        if (dziwne.Count > 0 && !await DisplayAlertAsync("Na pewno?",
            string.Join("\n", dziwne.Select(x => $"{x.p.Miara.Nazwa}: {Dane.Opisz(x.p.Nowa!.Value, x.o!, "cm")}.")), "Zapisz", "Popraw"))
        {
            Rozwin(dziwne[0].p);
            return;
        }
        using var db = Miejsca.Baza();
        db.Obwody.Add(nowy);
        await db.SaveChangesAsync();
        await Navigation.PopAsync();
    }
}
