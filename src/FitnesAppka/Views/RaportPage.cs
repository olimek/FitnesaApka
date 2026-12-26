using FitnesAppka.Wyglad;

namespace FitnesAppka.Views;

/// <summary>Wybór okresu i utworzenie raportu PDF.</summary>
public class RaportPage : Strona
{
    static readonly (string nazwa, int miesiace)[] Okresy = { ("3 mies.", 3), ("6 mies.", 6), ("Rok", 12), ("Całość", 0) };

    public RaportPage() : base("Raport PDF")
    {
        Zadanie();
        int nr = 0;
        var okres = new Przelacznik(Okresy.Select(o => o.nazwa), nr);
        okres.Zmieniono += i => nr = i;
        var notatki = new Switch { IsToggled = false };
        var aktywnosc = new Switch { IsToggled = true };
        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(20, 8, 20, 24), Spacing = 16,
                Children =
                {
                    Ui.Opis("Wykresy masy i talii, zmiany w okresie i tabela miesięcy. Zdjęć nie ma w raporcie.", 16),
                    okres,
                    Ui.Lista(new View[]
                    {
                        Ui.WierszZ("Kroki, sen i treningi", "średnie z okresu", aktywnosc),
                        Ui.WierszZ("Notatki", "mogą zawierać prywatne informacje", notatki),
                    }),
                    Ui.Glowny("Utwórz i udostępnij", async () =>
                    {
                        var od = Okresy[nr].miesiace is > 0 and var m ? DateTime.Today.AddMonths(-m) : (DateTime?)null;
                        var plik = await Raport.UtworzAsync(od, aktywnosc.IsToggled, notatki.IsToggled);
                        await Share.Default.RequestAsync(new ShareFileRequest { Title = "Raport PDF", File = new ShareFile(plik, "application/pdf") });
                    }),
                },
            },
        };
    }
}
