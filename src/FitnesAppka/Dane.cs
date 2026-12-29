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

    /// <summary>Ważenia poza wynikami: czekające na decyzję albo odrzucone. Od najnowszego.</summary>
    public static async Task<List<Pomiar>> PominieteAsync(StanPomiaru stan)
    {
        using var db = Miejsca.Baza();
        return await db.Pomiary.IgnoreQueryFilters().AsNoTracking().Where(p => p.Stan == stan).OrderByDescending(p => p.Czas).ToListAsync();
    }

    public static async Task RozstrzygnijAsync(Pomiar p, bool przyjmij)
    {
        using var db = Miejsca.Baza();
        await Scalanie.RozstrzygnijAsync(db, p.Id, przyjmij);
    }

    /// <summary>"72,4 kg, o 8,1 kg mniej niż zwykle (80,5 kg)".</summary>
    public static string Opisz(double wartosc, Odchylenie o, string jednostka) =>
        $"{Zapis.Liczba(wartosc)} {jednostka}, o {Zapis.Liczba(Math.Abs(o.Roznica))} {jednostka} {(o.Roznica < 0 ? "mniej" : "więcej")} niż zwykle ({Zapis.Liczba(o.Typowa)} {jednostka})";

    public static async Task<List<Obwod>> ObwodyAsync()
    {
        using var db = Miejsca.Baza();
        return await db.Obwody.AsNoTracking().OrderByDescending(o => o.Czas).ToListAsync();
    }

    public static List<Punkt> Masa(IEnumerable<Pomiar> p) => p.Select(x => new Punkt(x.Czas, x.MasaKg)).OrderBy(x => x.Czas).ToList();

    /// <summary>Podział masy na tłuszcz i resztę. Pusty, gdy brakuje płci, wzrostu lub obwodów.</summary>
    public static List<Sklad> Sklady(IReadOnlyList<Obwod> obwody, IReadOnlyList<Punkt> masa) =>
        Ustawienia.Plec is Plec p && Ustawienia.WzrostCm is double w ? Sylwetka.Sklady(obwody, p, w, masa) : new();

    /// <summary>Notatki od najnowszej.</summary>
    public static async Task<List<Notatka>> NotatkiAsync()
    {
        using var db = Miejsca.Baza();
        return await db.Notatki.AsNoTracking().OrderByDescending(n => n.Dzien).ThenByDescending(n => n.Id).ToListAsync();
    }

    public static async Task<List<Aktywnosc>> AktywnosciAsync()
    {
        using var db = Miejsca.Baza();
        return await db.Aktywnosci.AsNoTracking().OrderBy(a => a.Dzien).ToListAsync();
    }

    public static async Task<List<DzienDiety>> DietaAsync()
    {
        using var db = Miejsca.Baza();
        return await db.Dieta.AsNoTracking().OrderBy(d => d.Dzien).ToListAsync();
    }

    public static bool MoznaCicho => HealthConnectService.Dostepny() && HealthConnectService.Nadana(ZgodyZdrowia.Masa);

    static readonly SemaphoreSlim Jedna = new(1, 1);

    /// <param name="pytaj">False = synchronizacja przy starcie lub w tle: bez próśb o zgody.</param>
    public static async Task<string> SynchronizujAsync(bool pytaj)
    {
        if (!HealthConnectService.Dostepny())
            return "Health Connect jest niedostępny. Zaktualizuj go w Sklepie Play.";
        if (pytaj && !(HealthConnectService.Nadana(ZgodyZdrowia.Masa) && HealthConnectService.Nadana(ZgodyZdrowia.Historia)))
            await HealthConnectService.PoprosOZgodyAsync();
        if (!HealthConnectService.Nadana(ZgodyZdrowia.Masa))
        {
            if (pytaj) await ZaproponujUstawieniaAsync("Brak zgody na odczyt masy", "Zezwól aplikacji na odczyt masy ciała w Health Connect.");
            return "Brak zgody na odczyt masy z Health Connect.";
        }

        await Jedna.WaitAsync();
        try
        {
            var (pomiary, zrodlo) = await HealthConnectService.OdczytajAsync();
            using var db = Miejsca.Baza();
            var (dodane, _) = await Scalanie.ZapiszAsync(db, pomiary, sprawdzaj: true);
            StanSynchronizacji.Zapisz(DateTime.Now, zrodlo);
            // Kłopot z krokami nie może ukryć udanego odczytu masy.
            var aktywnosc = "";
            try { await CzytajAktywnoscAsync(db, pytaj ? 365 : 30); }
            catch (Exception ex) { aktywnosc = $" Kroków, snu i treningów nie odczytano: {ex.Message}"; }
            if (pomiary.Count == 0)
                return "Health Connect nie ma pomiarów masy. Sprawdź, czy Renpho Health ma włączony zapis do Health Connect." + aktywnosc;
            var wynik = dodane == 0 ? "Brak nowych pomiarów" : "Dodano " + Zapis.Ile(dodane, "pomiar", "pomiary", "pomiarów");
            return $"{wynik}, sprawdzono o {DateTime.Now:HH:mm}." +
                   (HealthConnectService.Nadana(ZgodyZdrowia.Historia) ? "" : " Bez zgody na historię widać tylko 30 dni.") + aktywnosc;
        }
        finally { Jedna.Release(); }
    }

    static async Task<int> CzytajAktywnoscAsync(Data.AppDb db, int dni)
    {
        if (!HealthConnectService.JakasAktywnosc) return 0;
        // Pierwszy odczyt zawsze sięga po rok.
        var odczyt = await HealthConnectService.OdczytajAktywnoscAsync(await db.Aktywnosci.AnyAsync() ? dni : 365);
        await Ruch.ZapiszAsync(db, odczyt);
        return odczyt.Count;
    }

    /// <summary>Prosi o zgody na kroki, sen i treningi, a potem je czyta.</summary>
    public static async Task<string> PolaczAktywnoscAsync()
    {
        if (!HealthConnectService.Dostepny())
            return "Health Connect jest niedostępny. Zaktualizuj go w Sklepie Play.";
        await Permissions.RequestAsync<ZgodyAktywnosci>();
        if (!HealthConnectService.JakasAktywnosc)
        {
            await ZaproponujUstawieniaAsync("Brak zgody", "Zezwól aplikacji na odczyt kroków, snu lub treningów w Health Connect.");
            return "Brak zgody na odczyt kroków, snu i treningów.";
        }
        await Jedna.WaitAsync();
        try
        {
            using var db = Miejsca.Baza();
            int dni = await CzytajAktywnoscAsync(db, 365);
            return dni > 0 ? $"Odczytano {Zapis.Ile(dni, "dzień", "dni", "dni")}."
                : "Health Connect nie ma kroków, snu ani treningów. Włącz zapis do Health Connect w aplikacji, która je liczy, np. Samsung Health.";
        }
        finally { Jedna.Release(); }
    }

    public static async Task<string> WlaczTloAsync()
    {
        if (!HealthConnectService.TloDostepne())
            return "Ten telefon nie pozwala czytać Health Connect w tle. Pomiary pojawią się po otwarciu aplikacji.";
        if (!MoznaCicho) await HealthConnectService.PoprosOZgodyAsync();
        await Permissions.RequestAsync<ZgodaWTle>();
        if (!HealthConnectService.Nadana(ZgodaWTle.Tlo))
        {
            await ZaproponujUstawieniaAsync("Brak zgody na odczyt w tle", "Zezwól na dostęp do danych w tle w Health Connect.");
            return "Bez tej zgody pomiary pojawią się po otwarciu aplikacji.";
        }
        SynchronizacjaWTle.Zaplanuj();
        return "Nowe pomiary będą pobierane mniej więcej co 6 godzin. Dokładną porę wybiera Android.";
    }

    static async Task ZaproponujUstawieniaAsync(string tytul, string tresc)
    {
        if (await Shell.Current.DisplayAlertAsync(tytul, tresc, "Otwórz ustawienia", "Nie teraz")) HealthConnectService.OtworzUstawienia();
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

/// <summary>Kiedy ostatnio czytaliśmy Health Connect i która aplikacja zapisała tam masę.</summary>
public static class StanSynchronizacji
{
    public static void Zapisz(DateTime kiedy, string? pakiet)
    {
        Preferences.Default.Set("hc_kiedy", kiedy);
        if (pakiet is not null) Preferences.Default.Set("hc_pakiet", pakiet);
    }

    public static string? Opis
    {
        get
        {
            var kiedy = Preferences.Default.Get("hc_kiedy", DateTime.MinValue);
            if (kiedy == DateTime.MinValue) return null;
            var pakiet = Preferences.Default.Get("hc_pakiet", "");
            var skad = pakiet.Contains("renpho", StringComparison.OrdinalIgnoreCase) ? ", masa z Renpho" : pakiet.Length > 0 ? $", masa z {pakiet}" : ", brak pomiarów masy";
            return $"ostatnio {Zapis.Temu(kiedy)} o {kiedy:HH:mm}{skad}";
        }
    }
}
