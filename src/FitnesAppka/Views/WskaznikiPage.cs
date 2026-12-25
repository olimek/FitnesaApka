using FitnesAppka.Services;
using FitnesAppka.Wyglad;

namespace FitnesAppka.Views;

/// <summary>Tłuszcz z obwodów i masa bez tłuszczu: czy ubywa tłuszczu, czy mięśni.</summary>
public class TluszczPage : StronaSekcji
{
    readonly List<Punkt> _seria;

    public TluszczPage(List<Punkt> seria, Plec plec) : base("Tłuszcz z obwodów")
    {
        _seria = seria;
        _blad = Sylwetka.BladNavy(plec);
    }

    readonly double _blad;

    protected override async Task OdswiezAsync()
    {
        var masa = Dane.Masa(await Dane.PomiaryAsync());
        Tresc.Children.Clear();
        var w = new WykresSerii("%") { Margin = new Thickness(0, 8, 0, 0) };
        w.Pokaz(_seria, null);
        Tresc.Add(w);

        // Skład tylko z dni, w których jest też masa: inaczej mieszalibyśmy różne tygodnie.
        var sklad = _seria.Select(p => (p.Czas, t: p.Wartosc, m: Sylwetka.MasaWtedy(masa, p.Czas))).Where(x => x.m is not null)
            .Select(x => (x.Czas, tluszcz: x.m!.Value * x.t / 100, reszta: x.m.Value * (1 - x.t / 100))).ToList();
        if (sklad.Count > 0)
        {
            var (a, b) = (sklad[0], sklad[^1]);
            string? Zmiana(double v) => sklad.Count > 1 ? Zapis.ZmianaOd(v, "kg", a.Czas) : null;
            Sekcja("Skład ciała", null,
                Ui.Wiersz("Tłuszcz", Zmiana(b.tluszcz - a.tluszcz), $"{Zapis.Liczba(b.tluszcz)} kg"),
                Ui.Wiersz("Reszta: mięśnie, woda, kości", Zmiana(b.reszta - a.reszta), $"{Zapis.Liczba(b.reszta)} kg"));
        }
        else Sekcja("Skład ciała", "Zważ się w ciągu 7 dni od mierzenia, a rozdzielę masę na tłuszcz i resztę.");
        Sekcja("Jak to czytać", $"Szacunek metodą US Navy z talii, szyi i wzrostu, u kobiet także bioder. Typowy błąd to ±{Zapis.Liczba(_blad)} pkt proc. " +
            "Dlatego patrz na kierunek zmian z kilku miesięcy, a nie na pojedynczy wynik.");
    }
}

/// <summary>Talia podzielona przez wzrost.</summary>
public class TaliaPage : StronaSekcji
{
    readonly List<Punkt> _seria;
    readonly double _wzrost;

    public TaliaPage(List<Punkt> seria, double wzrost) : base("Talia do wzrostu") => (_seria, _wzrost) = (seria, wzrost);

    public static string Nazwa(StrefaTalii s) => s switch
    {
        StrefaTalii.Ponizej => "poniżej typowego zakresu",
        StrefaTalii.WNormie => "bez podwyższonego ryzyka",
        StrefaTalii.Podwyzszona => "podwyższone ryzyko zdrowotne",
        _ => "wysokie ryzyko zdrowotne",
    };

    protected override async Task OdswiezAsync()
    {
        var teraz = _seria[^1].Wartosc;
        var strefa = Sylwetka.Strefa(teraz);
        Tresc.Children.Clear();
        // Linia odniesienia: najbliższy próg, pod który warto zejść.
        var w = new WykresSerii("", miejsca: 2, nazwaCelu: "próg") { Margin = new Thickness(0, 8, 0, 0) };
        w.Pokaz(_seria, strefa == StrefaTalii.Wysoka ? 0.6 : 0.5);
        Tresc.Add(w);
        var prog = 0.5 * _wzrost;
        double brak = teraz * _wzrost - prog;
        Sekcja("Co to znaczy", char.ToUpper(Nazwa(strefa)[0]) + Nazwa(strefa)[1..] + ". " + (brak > 0
            ? $"Do progu 0,5 brakuje {Zapis.Liczba(brak)} cm w talii, czyli zejścia do {Zapis.Liczba(prog)} cm."
            : $"Próg 0,5 to u Ciebie {Zapis.Liczba(prog)} cm w talii."),
            Ui.Wiersz("Bez podwyższonego ryzyka", null, "0,40–0,49"),
            Ui.Wiersz("Podwyższone", null, "0,50–0,59"),
            Ui.Wiersz("Wysokie", null, "od 0,60"));
        var pomiary = await Dane.PomiaryAsync();
        double? bmi = pomiary.Count > 0 ? pomiary[0].MasaKg / Math.Pow(_wzrost / 100, 2) : null;
        var uwaga = Ui.Opis("Progi z wytycznych NICE NG246 dla dorosłych z BMI poniżej 35. " +
            (bmi >= 35 ? $"Twoje BMI to {Zapis.Liczba(bmi.Value)}, więc progi mogą nie pasować. " : "") +
            "NICE mierzy talię w połowie między żebrami a biodrem, aplikacja na wysokości pępka, więc wynik może się nieco różnić. To nie jest diagnoza.");
        uwaga.Margin = new Thickness(0, 16, 0, 0);
        Tresc.Add(uwaga);
    }
}
