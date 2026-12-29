using FitnesAppka.Models;
using FitnesAppka.Services;
using FitnesAppka.Wyglad;
using Microsoft.EntityFrameworkCore;

namespace FitnesAppka.Views;

/// <summary>Kalorie dzień po dniu, zestawienie z masą i droga do raportu.</summary>
public class DietaPage : StronaSekcji
{
    const int DniWykresu = 28, IleTygodni = 26, DniListy = 14;

    public DietaPage() : base("Dieta") { }

    protected override async Task OdswiezAsync()
    {
        var dieta = await Dane.DietaAsync();
        var plan = Ustawienia.PlanKcal;
        var dzis = DateTime.Today;
        Tresc.Children.Clear();

        if (dieta.Count == 0)
        {
            Tresc.Add(Ui.Pusto("Zapisuj kalorie",
                "Raz dziennie przepisz sumę kalorii z aplikacji z dietą, np. Respo. Zaległe dni możesz uzupełnić jeden po drugim.",
                Ui.Glowny("Wpisz kalorie", () => WpiszAsync(null))));
        }
        else
        {
            var o = Dieta.Licz(dieta, dzis.AddDays(-7), dzis.AddDays(-1), dzis, plan);
            var liczba = Ui.Wielka(64);
            Ui.UstawWielka(liczba, o.Kcal is double k ? Zapis.Kcal(k) : "–", "kcal");
            Tresc.Add(liczba);
            Tresc.Add(Ui.Opis((o.Kcal is null ? $"Średnia wymaga {Ruch.MinDni} dni z wpisem w ostatnich 7. Teraz: {o.Dni}." : $"średnio na dobę, {o.Dni} z 7 ostatnich dni")
                + (plan is double p && o.Kcal is double s ? $", {Roznica(s - p)}" : ""), 16));
            var wpisz = Ui.Glowny("Wpisz kalorie", () => WpiszAsync(null));
            wpisz.Margin = new Thickness(0, 16, 0, 0);
            Tresc.Add(wpisz);
            var raport = Ui.Drugi("Raport dla dietetyczki", RaportAsync);
            raport.Margin = new Thickness(0, 8, 0, 0);
            Tresc.Add(raport);

            Sekcja("Ostatnie 4 tygodnie", null);
            var kcal = dieta.Where(d => d.Kcal is not null).Select(d => (d.Dzien, d.Kcal!.Value)).ToList();
            var opis = Ui.Opis(plan is null ? "Dotknij słupka, aby odczytać dzień." : $"Linia przerywana to plan {Zapis.Kcal(plan.Value)} kcal. Dotknij słupka.", 15);
            Tresc.Add(opis);
            var wykres = new WykresDni { HeightRequest = 210, Margin = new Thickness(0, 8, 0, 0) };
            wykres.Pokaz(kcal, dzis.AddDays(1 - DniWykresu), dzis, plan);
            wykres.Wybrano += d => opis.Text = $"{d.ToString("dddd, d MMM", Zapis.Pl)}: " + (dieta.FirstOrDefault(x => x.Dzien == d) is { } w ? Opis(w, zKcal: true) : "brak wpisu");
            SemanticProperties.SetDescription(wykres, "Kalorie w kolejnych dniach. Dotknij, aby odczytać dzień.");
            Tresc.Add(wykres);

            await ZMasaAsync(kcal, dzis);
        }

        var plany = new List<View>();
        // Bez kalorii raport też ma sens: pokaże masę, talię i aktywność.
        if (dieta.Count == 0) plany.Add(Ui.Wiersz("Raport dla dietetyczki", "PDF z tygodnia, miesiąca lub 3 miesięcy", null, RaportAsync));
        plany.Add(Ui.Wiersz("Plan kalorii", "zalecenie dietetyczki na dobę", plan is double pl ? $"{Zapis.Kcal(pl)} kcal" : "Ustaw", () => Navigation.PushAsync(new WartoscPage("Plan kalorii",
                "Ile kalorii na dobę zaleca dietetyczka?", "kcal", Ustawienia.PlanKcal, 2000, 10, 800, 6000, 1, v => Ustawienia.PlanKcal = v))));
        Sekcja(dieta.Count == 0 ? "Raport i plan" : "Plan", null, plany.ToArray());

        if (dieta.Count > 0)
            Sekcja("Ostatnie dni", null, Enumerable.Range(0, DniListy).Select(i => dzis.AddDays(-i)).Select(d =>
            {
                var w = dieta.FirstOrDefault(x => x.Dzien == d);
                return (View)Ui.Wiersz(d.ToString("ddd, d MMM", Zapis.Pl), w is null ? "brak wpisu" : Opis(w, zKcal: false), w?.Kcal is double k ? Zapis.Kcal(k) : null, () => WpiszAsync(d));
            }).ToArray());
    }

    async Task ZMasaAsync(List<(DateTime dzien, double kcal)> kcal, DateTime dzis)
    {
        if (kcal.Count == 0) return;
        var masa = Dane.Masa(await Dane.PomiaryAsync());
        var od = new[] { kcal[0].dzien, dzis.AddDays(-7 * (IleTygodni - 1)) }.Max();
        if (od > dzis.AddDays(-49)) od = dzis.AddDays(-49);
        // Oś ma wąski margines na liczby, więc kalorie są w tysiącach.
        var tygodnie = Ruch.Tygodnie(kcal.ToDictionary(x => x.dzien, x => x.kcal / 1000), masa, od, dzis);
        if (tygodnie.All(t => t.Srednia is null)) return;
        Sekcja("Kalorie i masa", "Średnie tygodniowe. Dotknij tygodnia, aby odczytać liczby.");
        var opis = Ui.Tekst("", 16, Pismo.Srednie);
        void Opisz(Tydzien t) => opis.Text = $"{Zapis.Data(t.Od)} – {Zapis.Data(t.Od.AddDays(6))}: "
            + (t.Srednia is double v ? $"{Zapis.Kcal(v * 1000)} kcal" : $"mniej niż {Ruch.MinDni} dni z wpisem") + (t.ZmianaMasy is double z ? $", masa {Zapis.Zmiana(z)} kg" : "");
        Opisz(tygodnie.Last(t => t.Srednia is not null));
        Tresc.Add(opis);
        var wykres = new WykresTygodni { Margin = new Thickness(0, 12, 0, 0) };
        wykres.Pokaz(tygodnie, masa, "Kalorie na dobę, tys. kcal");
        wykres.Wybrano += Opisz;
        SemanticProperties.SetDescription(wykres, "Masa i średnie kalorie w kolejnych tygodniach.");
        Tresc.Add(wykres);
    }

    public static string Roznica(double v) => Math.Abs(v) < 5 ? "zgodnie z planem" : $"{Zapis.Kcal(Math.Abs(v))} kcal {(v > 0 ? "ponad plan" : "poniżej planu")}";

    static string Opis(DzienDiety d, bool zKcal)
    {
        var c = new List<string>();
        if (zKcal && d.Kcal is double k) c.Add($"{Zapis.Kcal(k)} kcal");
        if (d.Bialko is double b) c.Add($"białko {b:0} g");
        if (d.Tluszcz is double t) c.Add($"tłuszcz {t:0} g");
        if (d.Weglowodany is double w) c.Add($"węgl. {w:0} g");
        return c.Count == 0 ? "tylko kalorie" : string.Join(", ", c);
    }

    Task RaportAsync() => Navigation.PushAsync(new RaportDietyPage());

    Task WpiszAsync(DateTime? dzien) => Navigation.PushAsync(new KaloriePage(dzien ?? DateTime.Today));
}

/// <summary>Kalorie i makroskładniki jednego dnia. Wymagane są tylko kalorie.</summary>
public class KaloriePage : Strona
{
    static readonly (string nazwa, string jednostka, double max, Func<DzienDiety, double?> czytaj, Action<DzienDiety, double?> zapisz)[] Pola =
    {
        ("Kalorie", "kcal", 15000, d => d.Kcal, (d, v) => d.Kcal = v),
        ("Białko", "g", 1000, d => d.Bialko, (d, v) => d.Bialko = v),
        ("Tłuszcz", "g", 1000, d => d.Tluszcz, (d, v) => d.Tluszcz = v),
        ("Węglowodany", "g", 2000, d => d.Weglowodany, (d, v) => d.Weglowodany = v),
        ("Błonnik", "g", 300, d => d.Blonnik, (d, v) => d.Blonnik = v),
    };

    readonly DatePicker _data;
    readonly List<Entry> _pola = new();
    readonly Button _usun;
    bool _wczytano;

    public KaloriePage(DateTime dzien) : base("Kalorie dnia")
    {
        Zadanie();
        _data = new DatePicker { MaximumDate = DateTime.Today, Date = dzien, Format = "d MMMM yyyy", FontFamily = Pismo.Srednie, FontSize = 17 }
            .Barwa(DatePicker.TextColorProperty, Paleta.Atrament);
        _data.DateSelected += async (_, _) => await Ui.Bezpiecznie(WczytajAsync);
        var wiersze = Pola.Select((p, i) =>
        {
            var e = new Entry
            {
                Keyboard = Keyboard.Numeric, FontFamily = Pismo.Liczby, FontSize = 22, HorizontalTextAlignment = TextAlignment.End, WidthRequest = 110,
                ReturnType = i < Pola.Length - 1 ? ReturnType.Next : ReturnType.Done,
            }.Barwa(Entry.TextColorProperty, Paleta.Atrament);
            int nr = i;
            e.Completed += (_, _) => { if (nr + 1 < _pola.Count) _pola[nr + 1].Focus(); };
            _pola.Add(e);
            var jednostka = Ui.Opis(p.jednostka, 16);
            jednostka.WidthRequest = 34;
            return (View)Ui.WierszZ(p.nazwa, i == 0 ? null : "jeśli znasz", new HorizontalStackLayout { Spacing = 8, Children = { e, jednostka } });
        }).ToList();
        _usun = Ui.Tekstowy("Usuń wpis", UsunAsync, Paleta.Usun);
        var przyciski = new Grid
        {
            ColumnDefinitions = { new(new GridLength(3, GridUnitType.Star)), new(new GridLength(2, GridUnitType.Star)) }, ColumnSpacing = 12, Padding = new Thickness(20, 8, 20, 16),
        };
        przyciski.Add(Ui.Drugi("Zapisz, dzień wstecz", ZapiszIWczesniejAsync), 0);
        przyciski.Add(Ui.Glowny("Zapisz", async () => { await ZapiszAsync(); await Navigation.PopAsync(); }), 1);
        // Przyciski stoją nad klawiaturą, bo zaległe dni wpisuje się jeden po drugim.
        var siatka = new Grid
        {
            RowDefinitions = { new(GridLength.Star), new(GridLength.Auto) },
            SafeAreaEdges = new SafeAreaEdges(SafeAreaRegions.None, SafeAreaRegions.None, SafeAreaRegions.None, SafeAreaRegions.SoftInput),
        };
        siatka.Add(new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(20, 8, 20, 8), Spacing = 16,
                Children = { new HorizontalStackLayout { Spacing = 12, Children = { Ui.Opis("Dzień", 16), _data } }, Ui.Lista(wiersze),
                    Ui.Opis("Wpisz sumę z całego dnia. Dzisiejszy dzień wejdzie do średnich jutro."), _usun },
            },
        }, 0, 0);
        siatka.Add(przyciski, 0, 1);
        Content = siatka;
    }

    // Tylko tutaj okno ma się zmniejszać nad klawiaturą. Reszta aplikacji przesuwa treść.
    protected override void OnAppearing()
    {
        base.OnAppearing();
        Platform.CurrentActivity?.Window?.SetSoftInputMode(Android.Views.SoftInput.AdjustResize);
    }

    protected override void OnDisappearing()
    {
        Platform.CurrentActivity?.Window?.SetSoftInputMode(Android.Views.SoftInput.AdjustPan);
        base.OnDisappearing();
    }

    DateTime Dzien => (_data.Date ?? DateTime.Today).Date;

    // Powrót do aplikacji (np. z Respo) nie może skasować wpisanych liczb.
    protected override Task OdswiezAsync()
    {
        if (_wczytano) return Task.CompletedTask;
        _wczytano = true;
        return WczytajAsync();
    }

    async Task WczytajAsync()
    {
        using var db = Miejsca.Baza();
        var dzien = Dzien;
        var d = await db.Dieta.AsNoTracking().FirstOrDefaultAsync(x => x.Dzien == dzien);
        for (int i = 0; i < Pola.Length; i++) _pola[i].Text = d is not null && Pola[i].czytaj(d) is double v ? v.ToString("0.#", Zapis.Pl) : "";
        _usun.IsVisible = d is not null;
    }

    async Task ZapiszAsync()
    {
        var d = new DzienDiety { Dzien = Dzien };
        for (int i = 0; i < Pola.Length; i++)
        {
            var t = _pola[i].Text?.Trim() ?? "";
            if (t.Length > 0) Pola[i].zapisz(d, Liczby.Czytaj(t, i == 0 ? 1 : 0, Pola[i].max, Pola[i].jednostka));
        }
        if (d.Kcal is null) throw new FormatException("Wpisz kalorie.");
        using var db = Miejsca.Baza();
        await Dieta.ZapiszAsync(db, d);
    }

    /// <summary>Szybkie uzupełnianie zaległości.</summary>
    async Task ZapiszIWczesniejAsync()
    {
        await ZapiszAsync();
        _data.Date = Dzien.AddDays(-1); // DateSelected wczyta wpis tego dnia
        _pola[0].Focus();
    }

    async Task UsunAsync()
    {
        using var db = Miejsca.Baza();
        var dzien = Dzien;
        await db.Dieta.Where(x => x.Dzien == dzien).ExecuteDeleteAsync();
        await Navigation.PopAsync();
    }
}

/// <summary>Wybór okresu i utworzenie raportu dla dietetyczki.</summary>
public class RaportDietyPage : Strona
{
    public RaportDietyPage() : base("Raport dla dietetyczki")
    {
        Zadanie();
        int nr = 0;
        var okres = new Przelacznik(RaportDiety.Okresy.Select(o => o.nazwa), nr);
        // Dzisiejszy dzień jeszcze trwa, więc domyślnie raport kończy się wczoraj.
        var koniec = new DatePicker { MaximumDate = DateTime.Today, Date = DateTime.Today.AddDays(-1), Format = "d MMM yyyy", FontFamily = Pismo.Srednie, FontSize = 16 }
            .Barwa(DatePicker.TextColorProperty, Paleta.Atrament);
        var notatki = new Switch { IsToggled = false };
        var zakres = Ui.Opis("", 15);
        void Opisz()
        {
            var (od, do_) = RaportDiety.Zakres(nr, koniec.Date ?? DateTime.Today);
            zakres.Text = $"{Zapis.DataPelna(od)} – {Zapis.DataPelna(do_)}, {(do_ - od).Days + 1} dni. Pełne tygodnie, żeby weekendy liczyły się równo.";
        }
        Opisz();
        okres.Zmieniono += i => { nr = i; Opisz(); };
        koniec.DateSelected += (_, _) => Opisz();
        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(20, 8, 20, 24), Spacing = 16,
                Children =
                {
                    Ui.Opis("Kalorie, makroskładniki, masa, talia i aktywność, obok poprzedniego okresu. Zdjęć nie ma w raporcie.", 16),
                    okres,
                    zakres,
                    Ui.Lista(new View[] { Ui.WierszZ("Ostatni dzień", null, koniec), Ui.WierszZ("Notatki", "mogą zawierać prywatne informacje", notatki) }),
                    Ui.Glowny("Utwórz i udostępnij", async () =>
                    {
                        var plik = await RaportDiety.UtworzAsync(nr, koniec.Date ?? DateTime.Today, notatki.IsToggled);
                        await Share.Default.RequestAsync(new ShareFileRequest { Title = "Raport dla dietetyczki", File = new ShareFile(plik, "application/pdf") });
                    }),
                },
            },
        };
    }
}
