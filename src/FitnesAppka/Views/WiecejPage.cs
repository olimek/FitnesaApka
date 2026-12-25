using FitnesAppka.Services;
using FitnesAppka.Wyglad;

namespace FitnesAppka.Views;

/// <summary>Cel, wzrost, źródła danych i kopia zapasowa.</summary>
public class WiecejPage : Strona
{
    readonly VerticalStackLayout _tresc = new() { Padding = new Thickness(20, 0, 20, 32) };

    public WiecejPage() : base("Ustawienia") => Content = new ScrollView { Content = _tresc };

    protected override async Task OdswiezAsync()
    {
        var pomiary = await Dane.PomiaryAsync();
        var (cel, wzrost) = (Ustawienia.CelKg, Ustawienia.WzrostCm);
        var zBmi = Wzory.WzrostZBmi(pomiary) * 100;

        _tresc.Children.Clear();
        Sekcja("Ty",
            Ui.Wiersz("Cel masy", null, cel is double c ? $"{Zapis.Liczba(c)} kg" : "Ustaw", async () =>
            {
                await Navigation.PushAsync(new WartoscPage("Cel masy", "Jaką masę chcesz osiągnąć?", "kg", cel,
                    pomiary.FirstOrDefault()?.MasaKg ?? 80, 0.5, 30, 300, 26, v => Ustawienia.CelKg = v));
            }),
            Ui.Wiersz("Wzrost", wzrost is null && zBmi is not null ? "odczytany z BMI w pliku Renpho" : "do obliczenia BMI",
                (wzrost ?? zBmi) is double h ? $"{h:0} cm" : "Ustaw", async () =>
                {
                    await Navigation.PushAsync(new WartoscPage("Wzrost", "Potrzebny do obliczenia BMI.", "cm", wzrost,
                        Math.Round(zBmi ?? 175), 0.5, 100, 250, 26, v => Ustawienia.WzrostCm = v));
                }));
        Sekcja("Dane z wagi",
            Ui.Wiersz("Health Connect", Dane.MoznaCicho ? "połączono, synchronizuje się przy starcie" : "brak zgody na odczyt masy", null,
                async () => await PowiedzAsync("Health Connect", await Dane.SynchronizujAsync(pytaj: true))),
            Ui.Wiersz("Importuj CSV", "historia wyeksportowana z Renpho Health", null, async () =>
            {
                if (await Dane.ImportCsvAsync() is string wynik) await PowiedzAsync("Import CSV", wynik);
            }));
        Sekcja("Kopia zapasowa",
            Ui.Wiersz("Utwórz kopię", "plik ZIP z pomiarami, obwodami i zdjęciami", null, KopiaAsync),
            Ui.Wiersz("Odtwórz z kopii", "zastępuje obecne dane", null, OdtworzAsync),
            Ui.Wiersz("Eksportuj CSV", "ważenia do arkusza kalkulacyjnego", null, EksportAsync));

        var stopka = Ui.Opis($"Dane są tylko na tym telefonie i znikają po odinstalowaniu aplikacji. Kopia nie jest szyfrowana. Wersja {AppInfo.VersionString}.");
        stopka.Margin = new Thickness(0, 24, 0, 0);
        _tresc.Add(stopka);
    }

    void Sekcja(string tytul, params View[] wiersze)
    {
        var n = Ui.Naglowek(tytul);
        n.Margin = new Thickness(0, _tresc.Count == 0 ? 8 : 28, 0, 12);
        _tresc.Add(n);
        _tresc.Add(Ui.Lista(wiersze));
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
