using FitnesAppka.Models;
using FitnesAppka.Services;
using FitnesAppka.Wyglad;
using Microsoft.EntityFrameworkCore;

namespace FitnesAppka.Views;

/// <summary>Co się zmieniło w miesiącu: masa, obwody, aktywność, zdjęcia i notatki.</summary>
public class MiesiacPage : StronaSekcji
{
    /// <summary>Jak stary może być pomiar sprzed miesiąca, żeby od niego liczyć zmianę.</summary>
    public const int WsteczMasa = 31, WsteczObwody = 45;

    DateTime _miesiac = new(DateTime.Today.Year, DateTime.Today.Month, 1);
    int _ujecie;

    public MiesiacPage() : base("Podsumowanie miesiąca") { }

    protected override async Task OdswiezAsync()
    {
        var pomiary = await Dane.PomiaryAsync();
        var obwody = await Dane.ObwodyAsync();
        var aktywnosci = await Dane.AktywnosciAsync();
        var notatki = await Dane.NotatkiAsync();
        List<Zdjecie> zdjecia;
        using (var db = Miejsca.Baza()) zdjecia = await db.Zdjecia.AsNoTracking().OrderBy(z => z.Czas).ToListAsync();
        var (od, do_) = (_miesiac, _miesiac.AddMonths(1));
        bool W(DateTime d) => d >= od && d < do_;

        Tresc.Children.Clear();
        Tresc.Add(Wybor(pomiary.Select(p => p.Czas).Concat(obwody.Select(o => o.Czas)).DefaultIfEmpty(DateTime.Today).Min()));

        var masa = Dane.Masa(pomiary);
        var zmiana = ZmianaMiesiaca.Licz(masa, _miesiac, WsteczMasa);
        var liczba = Ui.Wielka(64);
        Ui.UstawWielka(liczba, zmiana is null ? "–" : Zapis.Zmiana(zmiana.Zmiana), "kg");
        Tresc.Add(liczba);
        Tresc.Add(Ui.Opis(zmiana is null ? "Za mało ważeń, aby policzyć zmianę masy."
            : $"{Zapis.Liczba(zmiana.Od.Wartosc)} kg {Zapis.Data(zmiana.Od.Czas)}, {Zapis.Liczba(zmiana.Do.Wartosc)} kg {Zapis.Data(zmiana.Do.Czas)}", 16));

        Jakosc(zmiana, ZmianaSkladu.Licz(Dane.Sklady(obwody, masa), _miesiac));

        var wiersze = Miara.Wszystkie.Select(m => (m, z: ZmianaMiesiaca.Licz(m.Seria(obwody), _miesiac, WsteczObwody))).Where(x => x.z is not null)
            .Select(x => (View)Ui.Wiersz(x.m.Nazwa, $"{Zapis.Liczba(x.z!.Od.Wartosc)} cm {Zapis.Data(x.z.Od.Czas)}, {Zapis.Liczba(x.z.Do.Wartosc)} cm {Zapis.Data(x.z.Do.Czas)}", $"{Zapis.Zmiana(x.z.Zmiana)} cm")).ToArray();
        Sekcja("Obwody", wiersze.Length == 0 ? "Zmierz się w tym i w poprzednim miesiącu, a zobaczysz różnicę." : null, wiersze);

        Aktywnosci(aktywnosci.Where(a => W(a.Dzien) && a.Dzien < DateTime.Today).ToList(), aktywnosci.Where(a => a.Dzien >= od.AddMonths(-1) && a.Dzien < od).ToList());
        Zdjecia(zdjecia, od, do_);

        Sekcja("Notatki", null, notatki.Where(n => W(n.Dzien)).Reverse().Select(n => (View)Notatki.Wiersz(n, Navigation))
            .Append(Ui.Wiersz("Dodaj notatkę", "np. urlop, choroba, zmiana diety", null,
                () => Navigation.PushAsync(new NotatkaPage(new Notatka { Dzien = W(DateTime.Today) ? DateTime.Today : od })))).ToArray());

        var raport = Ui.Drugi("Raport PDF", () => Navigation.PushAsync(new RaportPage()));
        raport.Margin = new Thickness(0, 28, 0, 0);
        Tresc.Add(raport);
    }

    void Jakosc(ZmianaMiesiaca? masa, ZmianaSkladu? z)
    {
        const string Tytul = "Tłuszcz czy mięśnie";
        if (z is null)
        {
            if (masa is null) return;
            Sekcja(Tytul, Ustawienia.Plec is null || Ustawienia.WzrostCm is null
                ? "Podaj płeć i wzrost w Ustawieniach oraz zmierz talię i szyję, a powiem, z czego wynika zmiana masy."
                : "Potrzebne są obwody talii i szyi oraz ważenie w ciągu 7 dni od mierzenia, w tym i w poprzednim miesiącu.");
            return;
        }
        Sekcja(Tytul, OpisJakosci(z),
            Ui.Wiersz("Tłuszcz", $"{Zapis.Data(z.Od.Czas)} – {Zapis.Data(z.Do.Czas)}", $"{Zapis.Zmiana(z.Tluszcz)} kg"),
            Ui.Wiersz("Reszta: mięśnie, woda, kości", null, $"{Zapis.Zmiana(z.Reszta)} kg"));
        var blad = Ui.Opis($"Taśma przyłożona o 1 cm inaczej zmienia wynik o ok. {Zapis.Liczba(z.Blad)} kg.", 13);
        blad.Margin = new Thickness(0, 10, 0, 0);
        Tresc.Add(blad);
    }

    public static string OpisJakosci(ZmianaSkladu z) => z.Ocena switch
    {
        Services.Jakosc.WGranicachBledu => "Zmiana jest mniejsza niż dokładność taśmy.",
        Services.Jakosc.TluszczUbylResztaZostala => "Ubył tłuszcz, reszta się utrzymała.",
        Services.Jakosc.UbyloObu => $"Ok. {z.UdzialTluszczu:0}% ubytku to tłuszcz.",
        Services.Jakosc.UbylaReszta => "Ubyło reszty, a nie tłuszczu. To może być woda albo mięśnie.",
        Services.Jakosc.TluszczUbylResztaPrzybyla => "Ubyło tłuszczu, przybyło reszty.",
        Services.Jakosc.PrzybyloTluszczu => "Przybyło tłuszczu.",
        _ => "Przybyło reszty, a nie tłuszczu.",
    };

    View Wybor(DateTime najstarszy)
    {
        var g = new Grid { ColumnDefinitions = { new(52), new(GridLength.Star), new(52) }, Margin = new Thickness(0, 4, 0, 12) };
        Button Strzalka(string znak, string opis, int o, bool wolno)
        {
            var b = Ui.Drugi(znak, async () => { _miesiac = _miesiac.AddMonths(o); await OdswiezAsync(); });
            (b.FontSize, b.Padding, b.IsEnabled) = (22, 0, wolno);
            SemanticProperties.SetDescription(b, opis);
            return b;
        }
        var nazwa = Ui.Tekst(_miesiac.ToString("MMMM yyyy", Zapis.Pl), 19, Pismo.Mocne);
        nazwa.HorizontalOptions = LayoutOptions.Center;
        g.Add(Strzalka("‹", "Poprzedni miesiąc", -1, _miesiac > najstarszy), 0);
        g.Add(nazwa, 1);
        g.Add(Strzalka("›", "Następny miesiąc", 1, _miesiac.AddMonths(1) <= DateTime.Today), 2);
        return g;
    }

    void Aktywnosci(List<Aktywnosc> teraz, List<Aktywnosc> przedtem)
    {
        var wiersze = new List<View>();
        void Dodaj(string nazwa, Func<Aktywnosc, double?> pole, Func<double, string> zapis)
        {
            if (teraz.Average(pole) is not double t) return;
            wiersze.Add(Ui.Wiersz(nazwa, przedtem.Average(pole) is double p ? $"miesiąc wcześniej {zapis(p)}" : "średnio na dobę", zapis(t)));
        }
        Dodaj("Kroki na dobę", a => a.Kroki, Zapis.Tysiace);
        Dodaj("Sen na dobę", a => a.SenMin, Zapis.Czas);
        int treningi = teraz.Sum(a => a.Treningi ?? 0), dawniej = przedtem.Sum(a => a.Treningi ?? 0);
        if (treningi + dawniej > 0)
            wiersze.Add(Ui.Wiersz("Treningi", $"łącznie {Zapis.Czas(teraz.Sum(a => a.TreningMin ?? 0))}, miesiąc wcześniej {dawniej}", $"{treningi}"));
        if (wiersze.Count > 0) Sekcja("Aktywność", null, wiersze.ToArray());
    }

    void Zdjecia(List<Zdjecie> wszystkie, DateTime od, DateTime do_)
    {
        // Lewe: ostatnie sprzed miesiąca, a gdy go nie ma, pierwsze w miesiącu. Prawe: ostatnie w miesiącu.
        var pary = Enum.GetValues<Ujecie>().Select(u =>
        {
            var z = wszystkie.Where(x => x.Ujecie == u && x.Czas < do_).ToList();
            var po = z.LastOrDefault(x => x.Czas >= od);
            var przed = z.LastOrDefault(x => x.Czas < od) ?? z.FirstOrDefault();
            return (u, przed, po);
        }).Where(x => x.po is not null && x.przed!.Id != x.po.Id).ToList();
        Sekcja("Zdjęcia", pary.Count == 0 ? "Zrób zdjęcie w tym miesiącu, a porównam je z wcześniejszym." : null);
        if (pary.Count == 0) return;

        _ujecie = Math.Min(_ujecie, pary.Count - 1);
        var ramka = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star) }, ColumnSpacing = 2 };
        void Pokaz(int nr)
        {
            _ujecie = nr;
            ramka.Children.Clear();
            ramka.Add(Zdjecie(pary[nr].przed!), 0);
            ramka.Add(Zdjecie(pary[nr].po!), 1);
        }
        if (pary.Count > 1)
        {
            var p = new Przelacznik(pary.Select(x => x.u switch { Ujecie.Przod => "Przód", Ujecie.Bok => "Bok", _ => "Tył" }), _ujecie) { Margin = new Thickness(0, 0, 0, 12) };
            p.Zmieniono += Pokaz;
            Tresc.Add(p);
        }
        Tresc.Add(ramka);
        Pokaz(_ujecie);
    }

    static View Zdjecie(Zdjecie z)
    {
        var data = Ui.Opis(Zapis.Data(z.Czas), 15);
        data.HorizontalOptions = LayoutOptions.Center;
        return new VerticalStackLayout
        {
            Spacing = 6,
            Children = { new Image { Source = ImageSource.FromFile(Path.Combine(Miejsca.Zdjecia, z.Plik)), Aspect = Aspect.AspectFit, HeightRequest = 240 }, data },
        };
    }
}
