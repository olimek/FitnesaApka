using FitnesAppka.Models;
using FitnesAppka.Services;
using FitnesAppka.Wyglad;
using Microsoft.EntityFrameworkCore;

namespace FitnesAppka;

/// <summary>Czynności na danych wspólne dla kilku ekranów. Zwracają komunikat dla użytkownika.</summary>
public static class Dane
{
    public static async Task<List<Pomiar>> PomiaryAsync()
    {
        using var db = Miejsca.Baza();
        return await db.Pomiary.AsNoTracking().OrderByDescending(p => p.Czas).ToListAsync();
    }

    public static async Task<List<Obwod>> ObwodyAsync()
    {
        using var db = Miejsca.Baza();
        return await db.Obwody.AsNoTracking().OrderByDescending(o => o.Czas).ToListAsync();
    }

    public static List<Punkt> Masa(IEnumerable<Pomiar> p) => p.Select(x => new Punkt(x.Czas, x.MasaKg)).OrderBy(x => x.Czas).ToList();

    public static bool MoznaCicho => HealthConnectService.Dostepny() && HealthConnectService.Nadana(ZgodyZdrowia.Masa);

    static readonly SemaphoreSlim Jedna = new(1, 1);

    /// <param name="pytaj">False = synchronizacja w tle: bez próśb o zgody.</param>
    public static async Task<string> SynchronizujAsync(bool pytaj)
    {
        if (!HealthConnectService.Dostepny())
            return "Health Connect jest niedostępny. Zaktualizuj go w Sklepie Play.";
        if (pytaj && !(HealthConnectService.Nadana(ZgodyZdrowia.Masa) && HealthConnectService.Nadana(ZgodyZdrowia.Historia)))
            await HealthConnectService.PoprosOZgodyAsync();
        if (!HealthConnectService.Nadana(ZgodyZdrowia.Masa))
        {
            if (pytaj && await Shell.Current.DisplayAlertAsync("Brak zgody na odczyt masy",
                    "Zezwól aplikacji na odczyt masy ciała w Health Connect.", "Otwórz ustawienia", "Nie teraz"))
                HealthConnectService.OtworzUstawienia();
            return "Brak zgody na odczyt masy z Health Connect.";
        }

        await Jedna.WaitAsync();
        try
        {
            var pomiary = await HealthConnectService.OdczytajAsync();
            using var db = Miejsca.Baza();
            var (dodane, _) = await Scalanie.ZapiszAsync(db, pomiary);
            if (pomiary.Count == 0)
                return "Health Connect nie ma pomiarów masy. Sprawdź, czy Renpho Health ma włączony zapis do Health Connect.";
            var wynik = dodane == 0 ? "Brak nowych pomiarów" : "Dodano " + Zapis.Ile(dodane, "pomiar", "pomiary", "pomiarów");
            return $"{wynik}, sprawdzono o {DateTime.Now:HH:mm}." +
                   (HealthConnectService.Nadana(ZgodyZdrowia.Historia) ? "" : " Bez zgody na historię widać tylko 30 dni.");
        }
        finally { Jedna.Release(); }
    }

    /// <summary>Null = użytkownik nie wybrał pliku.</summary>
    public static async Task<string?> ImportCsvAsync()
    {
        var plik = await FilePicker.Default.PickAsync(new PickOptions { PickerTitle = "Plik CSV z Renpho Health" });
        if (plik is null) return null;
        using var czytnik = new StreamReader(await plik.OpenReadAsync());
        var pomiary = CsvImport.Parsuj(await czytnik.ReadToEndAsync());
        using var db = Miejsca.Baza();
        var (dodane, scalone) = await Scalanie.ZapiszAsync(db, pomiary);
        return $"Wczytano {Zapis.Ile(pomiary.Count, "pomiar", "pomiary", "pomiarów")}: {dodane} nowych, {scalone} już było.";
    }
}
