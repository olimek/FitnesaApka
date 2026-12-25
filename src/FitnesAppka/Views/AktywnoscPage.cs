using FitnesAppka.Models;
using FitnesAppka.Services;
using FitnesAppka.Wyglad;

namespace FitnesAppka.Views;

/// <summary>Kroki, sen i treningi obok zmian masy, tydzień po tygodniu.</summary>
public class AktywnoscPage : StronaSekcji
{
    const int IleTygodni = 26;

    /// <param name="Podpis">Podpis słupków; wartość w jednostce, w której się je czyta.</param>
    sealed record Rodzaj(string Nazwa, string Zgoda, Func<Aktywnosc, double?> Pole, string Podpis, Func<double, string> Zapis, string Skad, bool BrakToZero = false);

    static readonly Rodzaj[] Rodzaje =
    {
        new("Kroki", ZgodyAktywnosci.Kroki, a => a.Kroki / 1000.0, "Kroki na dobę, tys.", v => $"{Zapis.Tysiace(v * 1000)} kroków na dobę", "kroków"),
        new("Sen", ZgodyAktywnosci.Sen, a => a.SenMin / 60.0, "Sen na dobę, godz.", v => $"{Zapis.Czas(v * 60)} snu na dobę", "snu"),
        // Dzienna średnia razy 7, żeby liczba znaczyła tyle, co "w tygodniu".
        new("Treningi", ZgodyAktywnosci.Trening, a => a.TreningMin * 7 / 60.0, "Treningi w tygodniu, godz.", v => $"{Zapis.Czas(v * 60)} treningu w tygodniu", "treningów", true),
    };

    int _nr;
    string? _komunikat;

    public AktywnoscPage() : base("Kroki, sen i treningi") { }

    protected override async Task OdswiezAsync()
    {
        var dni = await Dane.AktywnosciAsync();
        var masa = Dane.Masa(await Dane.PomiaryAsync());
        var r = Rodzaje[_nr];
        Tresc.Children.Clear();

        if (dni.Count == 0)
        {
            bool zgoda = HealthConnectService.Dostepny() && HealthConnectService.JakasAktywnosc;
            Tresc.Add(Ui.Pusto(zgoda ? "Brak danych" : "Połącz z Health Connect",
                zgoda ? "Zgoda jest, ale Health Connect nie ma kroków, snu ani treningów. Włącz zapis do Health Connect w aplikacji, która je liczy, np. Samsung Health."
                    : "Kroki, sen i treningi z telefonu lub zegarka zobaczysz obok zmian masy.",
                Ui.Glowny(zgoda ? "Sprawdź ponownie" : "Połącz", PolaczAsync)));
            if (_komunikat is not null) Tresc.Add(Ui.Opis(_komunikat));
            return;
        }

        var wybor = new Przelacznik(Rodzaje.Select(x => x.Nazwa), _nr) { Margin = new Thickness(0, 8, 0, 16) };
        wybor.Zmieniono += async i => { _nr = i; await Ui.Bezpiecznie(OdswiezAsync); };
        Tresc.Add(wybor);

        if (dni.All(d => r.Pole(d) is null))
        {
            bool zgoda = HealthConnectService.Dostepny() && HealthConnectService.Nadana(r.Zgoda);
            Tresc.Add(Ui.Pusto($"Brak {r.Skad}", zgoda ? $"Health Connect nie ma {r.Skad} z ostatniego roku." : $"Aplikacja nie ma zgody na odczyt {r.Skad}.",
                Ui.Drugi(zgoda ? "Sprawdź ponownie" : "Nadaj zgodę", PolaczAsync)));
            return;
        }

        // Od pierwszych danych, ale nie dalej niż pół roku; co najmniej 8 tygodni, żeby słupki miały rozsądną szerokość.
        var dzis = DateTime.Today;
        var od = new[] { dni.First(d => r.Pole(d) is not null).Dzien, dzis.AddDays(-7 * (IleTygodni - 1)) }.Max();
        if (od > dzis.AddDays(-49)) od = dzis.AddDays(-49);
        var tygodnie = Ruch.Tygodnie(dni, r.Pole, masa, od, dzis, r.BrakToZero);

        var ostatni = tygodnie.LastOrDefault(t => t.Srednia is not null);
        var opis = Ui.Tekst("", 19, Pismo.Mocne);
        var data = Ui.Opis("", 15);
        void Opisz(Tydzien t)
        {
            opis.Text = t.Srednia is double v ? r.Zapis(v) : $"Mniej niż {Ruch.MinDni} dni z danymi";
            data.Text = $"{Zapis.Data(t.Od)} – {Zapis.Data(t.Od.AddDays(6))}" + (t.ZmianaMasy is double z ? $", masa {Zapis.Zmiana(z)} kg" : "");
        }
        Opisz(ostatni ?? tygodnie[^1]);
        Tresc.Add(opis);
        Tresc.Add(data);
        var wykres = new WykresTygodni { Margin = new Thickness(0, 16, 0, 0) };
        wykres.Pokaz(tygodnie, masa, r.Podpis);
        wykres.Wybrano += Opisz;
        SemanticProperties.SetDescription(wykres, $"Masa i {r.Podpis} w kolejnych tygodniach. Dotknij tygodnia, aby odczytać liczby.");
        Tresc.Add(wykres);

        var p = Ruch.Porownaj(tygodnie);
        if (p is null)
            Sekcja("Związek z masą", $"Porównanie pojawi się, gdy będzie co najmniej {Ruch.MinTygodni} tygodni z regularnym ważeniem i danymi z Health Connect.");
        else
            Sekcja("Związek z masą", $"Z {Zapis.Ile(p.Tygodnie, "tygodnia", "tygodni", "tygodni")}. To zestawienie, a nie dowód, że jedno wynika z drugiego.",
                Ui.Wiersz($"Powyżej {r.Zapis(p.Granica)}", "średnia zmiana masy na tydzień", $"{Zapis.Zmiana(p.ZmianaPowyzej, 2)} kg"),
                Ui.Wiersz("Tyle samo lub mniej", "średnia zmiana masy na tydzień", $"{Zapis.Zmiana(p.ZmianaPonizej, 2)} kg"));
    }

    async Task PolaczAsync()
    {
        _komunikat = await Dane.PolaczAktywnoscAsync();
        await OdswiezAsync();
    }
}
