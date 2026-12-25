using AndroidX.Health.Connect.Client;
using AndroidX.Health.Connect.Client.Records;
using AndroidX.Health.Connect.Client.Request;
using AndroidX.Health.Connect.Client.Response;
using AndroidX.Health.Connect.Client.Time;
using FitnesAppka.Models;
using Java.Time;

namespace FitnesAppka.Services;

/// <summary>Odczyt masy i tłuszczu z Health Connect (dane zapisuje Renpho Health).</summary>
public static class HealthConnectService
{
    const string PakietHealthConnect = "com.google.android.apps.healthdata";
    const string ActionZarzadzajZgodami = "android.health.connect.action.MANAGE_HEALTH_PERMISSIONS";
    const long OknoMs = Scalanie.OknoSekund * 1000L;

    /// <summary>Status SDK: 1 = dostępny. Inne wartości = brak lub wymagana aktualizacja aplikacji Health Connect.</summary>
    public static int Status() =>
        HealthConnectClient.Companion.GetSdkStatus(Platform.AppContext, PakietHealthConnect);

    /// <summary>Otwiera ekran Health Connect z zgodami tej aplikacji.</summary>
    public static void OtworzZgody()
    {
        var ctx = Platform.AppContext;
        var intent = new Android.Content.Intent(ActionZarzadzajZgodami);
        intent.PutExtra(Android.Content.Intent.ExtraPackageName, ctx.PackageName);
        intent.AddFlags(Android.Content.ActivityFlags.NewTask);
        ctx.StartActivity(intent);
    }

    /// <summary>Czyta masę i tłuszcz z ostatnich <paramref name="dniWstecz"/> dni. Tłuszcz paruje z masą po czasie (≤60 s).</summary>
    public static async Task<List<Pomiar>> OdczytajAsync(int dniWstecz)
    {
        var client = HealthConnectClient.Companion.GetOrCreate(Platform.AppContext);
        var terazMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var odMs = DateTimeOffset.UtcNow.AddDays(-dniWstecz).ToUnixTimeMilliseconds();
        var zakres = TimeRangeFilter.Between(
            Instant.OfEpochMilli(odMs), Instant.OfEpochMilli(terazMs));

        var masy = await CzytajAsync(client, Java.Lang.Class.FromType(typeof(WeightRecord)), zakres);
        var tluszcze = await CzytajAsync(client, Java.Lang.Class.FromType(typeof(BodyFatRecord)), zakres);

        var wynik = new List<Pomiar>();
        foreach (var r in masy.OfType<WeightRecord>())
        {
            wynik.Add(new Pomiar
            {
                Czas = CzasLokalny(r.Time),
                MasaKg = r.Weight.Kilograms,
                Zrodlo = "HC",
            });
        }
        // Tłuszcz bez masy w tym samym oknie czasowym nie tworzy pomiaru: waga zawsze podaje masę.
        foreach (var t in tluszcze.OfType<BodyFatRecord>())
        {
            var czas = CzasLokalny(t.Time);
            var para = wynik.FirstOrDefault(p => Math.Abs((p.Czas - czas).TotalSeconds) <= Scalanie.OknoSekund);
            if (para is not null)
                para.TluszczProc = t.Percentage.Value;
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
            var kotlinClass = Kotlin.Jvm.JvmClassMappingKt.GetKotlinClass(typ);
            var zadanie = new ReadRecordsRequest(kotlinClass, zakres, new List<AndroidX.Health.Connect.Client.Records.Metadata.DataOrigin>(), true, 1000, strona);
            var kont = new Kontynuacja();
            var surowy = client.ReadRecords(zadanie, kont);
            var odp = surowy as ReadRecordsResponse ?? (ReadRecordsResponse)await kont.Zadanie;

            lista.AddRange(odp.Records.Cast<Java.Lang.Object>());
            strona = odp.PageToken;
        } while (strona is not null);
        return lista;
    }
}

/// <summary>Kontynuacja dla funkcji suspend z Kotlina. Wynik przychodzi przez ResumeWith.</summary>
sealed class Kontynuacja : Java.Lang.Object, Kotlin.Coroutines.IContinuation
{
    readonly TaskCompletionSource<Java.Lang.Object> _zrodlo = new();

    public Task<Java.Lang.Object> Zadanie => _zrodlo.Task;

    public Kotlin.Coroutines.ICoroutineContext Context =>
        Kotlin.Coroutines.EmptyCoroutineContext.Instance;

    public void ResumeWith(Java.Lang.Object? wynik)
    {
        // Wynik sukcesu to sam obiekt; porażka to Result.Failure (nie ReadRecordsResponse).
        if (wynik is ReadRecordsResponse)
            _zrodlo.TrySetResult(wynik);
        else
            _zrodlo.TrySetException(new InvalidOperationException($"Health Connect: {wynik}"));
    }
}
