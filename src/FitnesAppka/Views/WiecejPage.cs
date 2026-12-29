using FitnesAppka.Services;
using FitnesAppka.Wyglad;

namespace FitnesAppka.Views;

/// <summary>Cel, wzrost, przypomnienia, źródła danych i kopia zapasowa.</summary>
public class WiecejPage : StronaSekcji
{
    public WiecejPage() : base("Ustawienia") { }

    protected override async Task OdswiezAsync()
    {
        var pomiary = await Dane.PomiaryAsync();
        var (cel, wzrost) = (Ustawienia.CelKg, Ustawienia.WzrostCm);
        var zBmi = Wzory.WzrostZBmi(pomiary) * 100;
        var nastepne = await Powiadomienia.ZaplanujAsync();
        bool dostepny = HealthConnectService.Dostepny();
        bool tlo = dostepny && HealthConnectService.Nadana(ZgodaWTle.Tlo);

        Tresc.Children.Clear();
        Sekcja("Ty", null,
            Ui.Wiersz("Cel masy", Ustawienia.EtapKg is double e ? $"etapy co {e:0.#} kg" : null, cel is double c ? $"{Zapis.Liczba(c)} kg" : "Ustaw",
                () => Navigation.PushAsync(new CelPage(pomiary.FirstOrDefault()?.MasaKg))),
            Ui.Wiersz("Wzrost", wzrost is null && zBmi is not null ? "wyliczony z BMI, dotknij i potwierdź" : "do BMI i wskaźników z obwodów",
                (wzrost ?? zBmi) is double h ? $"{h:0} cm" : "Ustaw", () => Pytania.WzrostAsync(Navigation)),
            Ui.Wiersz("Płeć", "do wzoru na tłuszcz z obwodów", Ustawienia.Plec switch { Plec.Mezczyzna => "Mężczyzna", Plec.Kobieta => "Kobieta", _ => "Ustaw" },
                async () => { await Pytania.PlecAsync(this); await OdswiezAsync(); }),
            Ui.Wiersz("Przypomnienia", nastepne is DateTime n ? $"następne: {n.ToString("dddd, d MMM, HH:mm", Zapis.Pl)}" : "ważenie, obwody, zdjęcia", null,
                () => Navigation.PushAsync(new PrzypomnieniaPage())));
        Sekcja("Health Connect", dostepny ? StanSynchronizacji.Opis : "Niedostępny na tym telefonie. Zaktualizuj go w Sklepie Play.",
            Ui.Wiersz("Masa i tłuszcz", Dane.MoznaCicho ? "połączono, dotknij, aby zsynchronizować" : "brak zgody na odczyt", null,
                async () => await PowiedzAsync("Health Connect", await Dane.SynchronizujAsync(pytaj: true))),
            Ui.Wiersz("Kroki, sen i treningi", OpisZgodAktywnosci(dostepny), null,
                async () => await PowiedzAsync("Kroki, sen i treningi", await Dane.PolaczAktywnoscAsync())),
            Ui.Wiersz("Synchronizacja w tle", tlo ? "włączona, co ok. 6 godzin" : "wyłączona, pomiary pobiera otwarcie aplikacji", null, async () =>
            {
                if (tlo) HealthConnectService.OtworzUstawienia();
                else await PowiedzAsync("Synchronizacja w tle", await Dane.WlaczTloAsync());
            }));
        Sekcja("Kopia i pliki", null,
            Ui.Wiersz("Raport PDF", "wykresy i tabele dla lekarza lub trenera", null, () => Navigation.PushAsync(new RaportPage())),
            Ui.Wiersz("Raport dla dietetyczki", "dieta i masa: tydzień, miesiąc, 3 miesiące", null, () => Navigation.PushAsync(new RaportDietyPage())),
            Ui.Wiersz("Utwórz kopię", "plik ZIP ze wszystkimi danymi i zdjęciami", null, KopiaAsync),
            Ui.Wiersz("Odtwórz z kopii", "zastępuje obecne dane", null, OdtworzAsync),
            Ui.Wiersz("Importuj CSV", "historia wyeksportowana z Renpho Health", null, async () =>
            {
                if (await Dane.ImportCsvAsync() is string wynik) await PowiedzAsync("Import CSV", wynik);
            }),
            Ui.Wiersz("Eksportuj CSV", "ważenia do arkusza kalkulacyjnego", null, EksportAsync));

        var stopka = Ui.Opis($"Dane są tylko na tym telefonie i znikają po odinstalowaniu aplikacji. Kopia nie jest szyfrowana. Wersja {AppInfo.VersionString}.");
        stopka.Margin = new Thickness(0, 24, 0, 0);
        Tresc.Add(stopka);
    }

    static string OpisZgodAktywnosci(bool dostepny)
    {
        if (!dostepny) return "brak zgody na odczyt";
        var brak = new[] { (ZgodyAktywnosci.Kroki, "kroków"), (ZgodyAktywnosci.Sen, "snu"), (ZgodyAktywnosci.Trening, "treningów") }
            .Where(z => !HealthConnectService.Nadana(z.Item1)).Select(z => z.Item2).ToList();
        return brak.Count switch { 0 => "połączono", 3 => "brak zgody na odczyt", _ => "brak zgody na odczyt " + string.Join(" i ", brak) };
    }

    async Task PowiedzAsync(string tytul, string tresc)
    {
        await DisplayAlertAsync(tytul, tresc, "OK");
        await OdswiezAsync();
    }

    static Task UdostepnijAsync(string sciezka) =>
        Share.Default.RequestAsync(new ShareFileRequest { Title = "Zapisz plik", File = new ShareFile(sciezka) });

    async Task KopiaAsync()
    {
        var sciezka = Path.Combine(FileSystem.CacheDirectory, $"fitnesappka_{DateTime.Now:yyyyMMdd_HHmm}.zip");
        using (var db = Miejsca.Baza())
        await using (var plik = File.Create(sciezka))
            await Kopia.UtworzAsync(db, Miejsca.Zdjecia, plik, Ustawienia.DoKopii());
        await UdostepnijAsync(sciezka);
    }

    async Task OdtworzAsync()
    {
        var wybrany = await FilePicker.Default.PickAsync(new PickOptions { PickerTitle = "Kopia ZIP" });
        if (wybrany is null) return;
        if (!await DisplayAlertAsync("Zastąpić obecne dane?", $"Dane w aplikacji zastąpi zawartość pliku {wybrany.FileName}.", "Zastąp", "Anuluj")) return;

        // ZIP wymaga strumienia z przewijaniem.
        using var tymczasowy = new FileStream(Path.Combine(FileSystem.CacheDirectory, "odtwarzanie.zip"), FileMode.Create,
            FileAccess.ReadWrite, FileShare.None, 4096, FileOptions.DeleteOnClose);
        await using (var zrodlo = await wybrany.OpenReadAsync())
            await zrodlo.CopyToAsync(tymczasowy);
        tymczasowy.Position = 0;

        using var db = Miejsca.Baza();
        var d = await Kopia.OdtworzAsync(db, Miejsca.Zdjecia, tymczasowy);
        Ustawienia.ZKopii(d.Ustawienia);
        await PowiedzAsync("Kopia odtworzona", $"Ważenia: {d.Pomiary.Count}, obwody: {d.Obwody.Count}, zdjęcia: {d.Zdjecia.Count}.");
    }

    async Task EksportAsync()
    {
        var sciezka = Path.Combine(FileSystem.CacheDirectory, $"wazenia_{DateTime.Now:yyyyMMdd}.csv");
        using (var db = Miejsca.Baza())
            await File.WriteAllTextAsync(sciezka, await Kopia.CsvAsync(db));
        await UdostepnijAsync(sciezka);
    }
}
