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

/// <summary>Kroki, sen i treningi. Osobna prośba: kto chce tylko masę, nie musi się na nie zgadzać.</summary>
public class ZgodyAktywnosci : Permissions.BasePlatformPermission
{
    public const string Kroki = "android.permission.health.READ_STEPS";
    public const string Sen = "android.permission.health.READ_SLEEP";
    public const string Trening = "android.permission.health.READ_EXERCISE";

    public override (string androidPermission, bool isRuntime)[] RequiredPermissions =>
        new[] { (Kroki, true), (Sen, true), (Trening, true), (ZgodyZdrowia.Historia, true) };
}

/// <summary>Odczyt, gdy aplikacja jest zamknięta. System pokazuje tę zgodę dopiero po zgodzie na jakieś dane.</summary>
public class ZgodaWTle : Permissions.BasePlatformPermission
{
    public const string Tlo = "android.permission.health.READ_HEALTH_DATA_IN_BACKGROUND";

    public override (string androidPermission, bool isRuntime)[] RequiredPermissions => new[] { (Tlo, true) };
}

/// <summary>Odczyt masy, tłuszczu, kroków, snu i treningów z Health Connect.</summary>
public static class HealthConnectService
{
    public static bool Dostepny() =>
        HealthConnectClient.Companion.GetSdkStatus(Platform.AppContext) == HealthConnectClient.SdkAvailable;

    public static bool Nadana(string zgoda) =>
        Platform.AppContext.CheckSelfPermission(zgoda) == Android.Content.PM.Permission.Granted;

    public static Task PoprosOZgodyAsync() => Permissions.RequestAsync<ZgodyZdrowia>();

    /// <summary>Starsze wersje Health Connect nie znają odczytu w tle.</summary>
    public static bool TloDostepne() => Dostepny() &&
        HealthConnectClient.Companion.GetOrCreate(Platform.AppContext).Features
            .GetFeatureStatus(HealthConnectFeatures.FeatureReadHealthDataInBackground) == HealthConnectFeatures.FeatureStatusAvailable;

    public static bool JakasAktywnosc => Nadana(ZgodyAktywnosci.Kroki) || Nadana(ZgodyAktywnosci.Sen) || Nadana(ZgodyAktywnosci.Trening);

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
    /// <returns>Pomiary i pakiet aplikacji, która zapisała najnowszy z nich.</returns>
    public static async Task<(List<Pomiar> pomiary, string? zrodlo)> OdczytajAsync()
    {
        var client = HealthConnectClient.Companion.GetOrCreate(Platform.AppContext);
        var teraz = DateTimeOffset.UtcNow;
        var od = teraz.AddDays(Nadana(ZgodyZdrowia.Historia) ? -3650 : -30);
        var zakres = TimeRangeFilter.Between(
            Instant.OfEpochMilli(od.ToUnixTimeMilliseconds())!,
            Instant.OfEpochMilli(teraz.ToUnixTimeMilliseconds())!);

        var masy = await CzytajAsync(client, Java.Lang.Class.FromType(typeof(WeightRecord)), zakres);
        var zrodlo = masy.OfType<WeightRecord>().MaxBy(r => r.Time.ToEpochMilli())?.Metadata.DataOrigin.PackageName;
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
        return (wynik, zrodlo);
    }

    /// <summary>Sumy dzienne z ostatnich <paramref name="dni"/> dni, tylko dla nadanych zgód.</summary>
    public static async Task<List<Aktywnosc>> OdczytajAktywnoscAsync(int dni)
    {
        var client = HealthConnectClient.Companion.GetOrCreate(Platform.AppContext);
        var od = DateTime.Today.AddDays(-(Nadana(ZgodyZdrowia.Historia) ? dni : Math.Min(dni, 29)));
        var wynik = new Dictionary<DateTime, Aktywnosc>();
        Aktywnosc Dzien(DateTime d) => wynik.TryGetValue(d.Date, out var a) ? a : wynik[d.Date] = new Aktywnosc { Dzien = d.Date };

        if (Nadana(ZgodyAktywnosci.Kroki))
        {
            // Agregacja, a nie suma rekordów: telefon i zegarek liczą te same kroki.
            var kroki = StepsRecord.CountTotal;
            var zadanie = new AggregateGroupByPeriodRequest(new[] { kroki },
                TimeRangeFilter.Between(LocalDateTime.Of(od.Year, od.Month, od.Day, 0, 0)!, LocalDateTime.Now()!),
                Period.OfDays(1)!, new List<AndroidX.Health.Connect.Client.Records.Metadata.DataOrigin>());
            var surowe = await WywolajAsync(k => client.AggregateGroupByPeriod(zadanie, k));
            using var lista = new Android.Runtime.JavaList<AndroidX.Health.Connect.Client.Aggregate.AggregationResultGroupedByPeriod>(
                surowe.Handle, Android.Runtime.JniHandleOwnership.DoNotTransfer);
            foreach (var g in lista)
                if (g?.Result.Get(kroki) is Java.Lang.Number n && n.LongValue() > 0)
                    Dzien(new DateTime(g.StartTime.Year, g.StartTime.MonthValue, g.StartTime.DayOfMonth)).Kroki = (int)n.LongValue();
        }

        var zakres = TimeRangeFilter.Between(Instant.OfEpochMilli(new DateTimeOffset(od).ToUnixTimeMilliseconds())!,
            Instant.OfEpochMilli(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())!);
        if (Nadana(ZgodyAktywnosci.Sen))
        {
            var sen = (await CzytajAsync(client, Java.Lang.Class.FromType(typeof(SleepSessionRecord)), zakres)).OfType<SleepSessionRecord>()
                .Select(r => (od: CzasLokalny(r.StartTime), do_: CzasLokalny(r.EndTime)));
            foreach (var d in sen.GroupBy(o => o.do_.Date)) Dzien(d.Key).SenMin = Ruch.Minuty(d);
        }
        if (Nadana(ZgodyAktywnosci.Trening))
        {
            var treningi = (await CzytajAsync(client, Java.Lang.Class.FromType(typeof(ExerciseSessionRecord)), zakres)).OfType<ExerciseSessionRecord>()
                .Select(r => (od: CzasLokalny(r.StartTime), do_: CzasLokalny(r.EndTime)));
            foreach (var d in treningi.GroupBy(o => o.od.Date))
                (Dzien(d.Key).TreningMin, Dzien(d.Key).Treningi) = (Ruch.Minuty(d), Ruch.Osobne(d));
        }
        return wynik.Values.ToList();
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
            var odp = (ReadRecordsResponse)await WywolajAsync(k => client.ReadRecords(zadanie, k));

            lista.AddRange(odp.Records.Cast<Java.Lang.Object>());
            strona = odp.PageToken;
        } while (!string.IsNullOrEmpty(strona));
        return lista;
    }

    /// <summary>Funkcja suspend oddaje wynik od razu albo znacznik zawieszenia; wtedy wynik przychodzi kontynuacją.</summary>
    static async Task<Java.Lang.Object> WywolajAsync(Func<Kotlin.Coroutines.IContinuation, Java.Lang.Object?> funkcja)
    {
        var kont = new Kontynuacja();
        var surowy = funkcja(kont);
        return surowy is not null && surowy.Class.Name != "kotlin.coroutines.intrinsics.CoroutineSingletons"
            ? surowy : await kont.Zadanie.WaitAsync(TimeSpan.FromSeconds(30));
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
        if (wynik is not null && wynik.Class.Name != "kotlin.Result$Failure")
            _zrodlo.TrySetResult(wynik);
        else
            _zrodlo.TrySetException(new InvalidOperationException($"Health Connect: {wynik}"));
    }
}
