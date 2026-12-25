using FitnesAppka.Models;
using Androidx.Health.Connect.Client;
using Androidx.Health.Connect.Client.Records;
using Androidx.Health.Connect.Client.Request;
using Androidx.Health.Connect.Client.Time;
using Java.Time;

namespace FitnesAppka.Services;

/// <summary>Odczyt masy i tłuszczu z Health Connect (dane zapisuje Renpho Health).</summary>
public static class HealthConnectService
{
    const string PakietHealthConnect = "com.google.android.apps.healthdata";
    const string ActionZarzadzajZgodami = "android.health.connect.action.MANAGE_HEALTH_PERMISSIONS";

    /// <summary>Status SDK: 1 = dostępny (Android 14+ ma wbudowany Health Connect; starsze wymagają aplikacji).</summary>
    public static int Status()
    {
        var ctx = Platform.AppContext;
        return HealthConnectClient.Companion.GetSdkStatus(ctx, PakietHealthConnect);
    }

    /// <summary>Otwiera ekran Health Connect z zgodami tej aplikacji.</summary>
    public static void OtworzZgody()
    {
        var ctx = Platform.AppContext;
        var intent = new Android.Content.Intent(ActionZarzadzajZgodami);
        intent.PutExtra(Android.Content.Intent.ExtraPackageName, ctx.PackageName);
        intent.AddFlags(Android.Content.ActivityFlags.NewTask);
        ctx.StartActivity(intent);
    }

    /// <summary>Czyta masę i tłuszcz z okna czasowego i zwraca pomiary (źródło "HC").</summary>
    public static async Task<List<Pomiar>> OdczytajAsync(int dniWstecz)
    {
        var client = HealthConnectClient.Companion.GetOrCreate(Platform.AppContext);
        var teraz = Instant.Now();
        var od = teraz.MinusSeconds(60L * 60 * 24 * dniWstecz);
        var zakres = TimeRangeFilter.Companion.Between(od, teraz);

        var masy = await CzytajAsync<WeightRecord>(client, zakres);
        var tluszcze = await CzytajAsync<BodyFatRecord>(client, zakres);

        var wynik = new List<Pomiar>();
        foreach (var w in masy)
        {
            var czas = LocalDateTime.Ofinstant(w.Time, ZoneId.SystemDefault());
            wynik.Add(new Pomiar
            {
                Czas = czas,
                MasaKg = w.Weight.InKilograms,
                TluszczProc = null,
                Zrodlo = "HC",
            });
        }
        foreach (var t in tluszcze)
        {
            var czas = LocalDateTime.Ofinstant(t.Time, ZoneId.SystemDefault());
            wynik.Add(new Pomiar
            {
                // Tłuszcz bez masy: zapis osobno, Scalanie połączy po czasie.
                Czas = czas,
                MasaKg = 0,
                TluszczProc = t.Percentage.Value,
                Zrodlo = "HC",
            });
        }
        return wynik;
    }

    static async Task<List<T>> CzytajAsync<T>(HealthConnectClient client, TimeRangeFilter zakres) where T : Java.Lang.Object
    {
        // TODO(etap 0, weryfikacja): wywołanie suspend readRecords z C# wymaga Kontynuacji; patrz Kontynuacja.
        throw new NotImplementedException("Odczyt Health Connect: do weryfikacji na telefonie.");
    }
}
