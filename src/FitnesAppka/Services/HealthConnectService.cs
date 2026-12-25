using AndroidX.Health.Connect.Client;
using AndroidX.Health.Connect.Client.Records;
using AndroidX.Health.Connect.Client.Request;
using AndroidX.Health.Connect.Client.Response;
using AndroidX.Health.Connect.Client.Time;
using FitnesAppka.Models;
using Java.Time;

namespace FitnesAppka.Services;

/// <summary>Zgody Health Connect jako uprawnienia Androida (Android 14+).</summary>
public class ZgodyZdrowia : Permissions.BasePlatformPermission
{
    public const string Masa = "android.permission.health.READ_WEIGHT";
    public const string Tluszcz = "android.permission.health.READ_BODY_FAT";
    public const string Historia = "android.permission.health.READ_HEALTH_DATA_HISTORY";

    public override (string androidPermission, bool isRuntime)[] RequiredPermissions =>
        new[] { (Masa, true), (Tluszcz, true), (Historia, true) };
}

/// <summary>Odczyt masy i tłuszczu z Health Connect (dane zapisuje Renpho Health).</summary>
public static class HealthConnectService
{
    public static bool Dostepny() =>
        HealthConnectClient.Companion.GetSdkStatus(Platform.AppContext) == HealthConnectClient.SdkAvailable;

    public static bool Nadana(string zgoda) =>
        Platform.AppContext.CheckSelfPermission(zgoda) == Android.Content.PM.Permission.Granted;

    public static Task PoprosOZgodyAsync() => Permissions.RequestAsync<ZgodyZdrowia>();

    /// <summary>Otwiera ekran zgód tej aplikacji w Health Connect (Android nie pyta ponownie po dwóch odmowach).</summary>
    public static void OtworzUstawienia()
    {
        var intent = new Android.Content.Intent("android.health.connect.action.MANAGE_HEALTH_PERMISSIONS")
            .PutExtra(Android.Content.Intent.ExtraPackageName, Platform.AppContext.PackageName)
            .AddFlags(Android.Content.ActivityFlags.NewTask);
        try { Platform.AppContext.StartActivity(intent); }
        catch (Android.Content.ActivityNotFoundException)
        {
            Platform.AppContext.StartActivity(new Android.Content.Intent("android.health.connect.action.HEALTH_HOME_SETTINGS")
                .AddFlags(Android.Content.ActivityFlags.NewTask));
        }
    }

    /// <summary>Czyta masę i tłuszcz. Bez zgody na historię Health Connect daje tylko ok. 30 dni.</summary>
    public static async Task<List<Pomiar>> OdczytajAsync()
    {
        var client = HealthConnectClient.Companion.GetOrCreate(Platform.AppContext);
        var teraz = DateTimeOffset.UtcNow;
        var od = teraz.AddDays(Nadana(ZgodyZdrowia.Historia) ? -3650 : -30);
        var zakres = TimeRangeFilter.Between(
            Instant.OfEpochMilli(od.ToUnixTimeMilliseconds())!,
            Instant.OfEpochMilli(teraz.ToUnixTimeMilliseconds())!);

        var masy = await CzytajAsync(client, Java.Lang.Class.FromType(typeof(WeightRecord)), zakres);
        var wynik = masy.OfType<WeightRecord>()
            .Select(r => new Pomiar { Czas = CzasLokalny(r.Time), MasaKg = Math.Round(r.Weight.Kilograms, 2), Zrodlo = "HC" })
            .ToList();

        if (Nadana(ZgodyZdrowia.Tluszcz))
        {
            var tluszcze = await CzytajAsync(client, Java.Lang.Class.FromType(typeof(BodyFatRecord)), zakres);
            foreach (var t in tluszcze.OfType<BodyFatRecord>())
            {
                var czas = CzasLokalny(t.Time);
                var para = wynik.FirstOrDefault(p => Math.Abs((p.Czas - czas).TotalSeconds) <= Scalanie.OknoSekund);
                if (para is not null)
                    para.TluszczProc = Math.Round(t.Percentage.Value, 1);
            }
        }
        return wynik;
    }

    static DateTime CzasLokalny(Instant chwila) =>
        DateTimeOffset.FromUnixTimeMilliseconds(chwila.ToEpochMilli()).ToLocalTime().DateTime;

    /// <summary>Czyta wszystkie strony wyników jednego typu rekordu.</summary>
    static async Task<List<Java.Lang.Object>> CzytajAsync(IHealthConnectClient client, Java.Lang.Class typ, TimeRangeFilter zakres)
    {
        var lista = new List<Java.Lang.Object>();
        string? strona = null;
        do
        {
            var zadanie = new ReadRecordsRequest(
                Kotlin.Jvm.JvmClassMappingKt.GetKotlinClass(typ), zakres,
                new List<AndroidX.Health.Connect.Client.Records.Metadata.DataOrigin>(), true, 1000, strona);
            var kont = new Kontynuacja();
            var surowy = client.ReadRecords(zadanie, kont);
            var odp = surowy as ReadRecordsResponse
                      ?? (ReadRecordsResponse)await kont.Zadanie.WaitAsync(TimeSpan.FromSeconds(30));

            lista.AddRange(odp.Records.Cast<Java.Lang.Object>());
            strona = odp.PageToken;
        } while (!string.IsNullOrEmpty(strona));
        return lista;
    }
}

/// <summary>Kontynuacja dla funkcji suspend z Kotlina. Wynik przychodzi przez ResumeWith.</summary>
sealed class Kontynuacja : Java.Lang.Object, Kotlin.Coroutines.IContinuation
{
    readonly TaskCompletionSource<Java.Lang.Object> _zrodlo = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task<Java.Lang.Object> Zadanie => _zrodlo.Task;

    public Kotlin.Coroutines.ICoroutineContext Context => Kotlin.Coroutines.EmptyCoroutineContext.Instance;

    public void ResumeWith(Java.Lang.Object? wynik)
    {
        // Sukces to sam obiekt odpowiedzi; porażka to opakowany Result.Failure.
        if (wynik is ReadRecordsResponse)
            _zrodlo.TrySetResult(wynik);
        else
            _zrodlo.TrySetException(new InvalidOperationException($"Health Connect: {wynik}"));
    }
}
