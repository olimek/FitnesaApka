using Android.App;
using Android.Content;
using FitnesAppka.Services;
using Microsoft.EntityFrameworkCore;

namespace FitnesAppka;

/// <summary>Plan przypomnień w ustawieniach telefonu.</summary>
public static class UstawieniaPrzypomnien
{
    public static PlanPrzypomnien Plan
    {
        get
        {
            int maska = Preferences.Default.Get("przyp_dni", 0);
            return new(Enum.GetValues<DayOfWeek>().Where(d => (maska >> (int)d & 1) == 1).ToHashSet(),
                Preferences.Default.Get("przyp_obwody", 0), Preferences.Default.Get("przyp_zdjecia", 0),
                TimeSpan.FromMinutes(Preferences.Default.Get("przyp_godzina", 7 * 60)));
        }
        set
        {
            if (!Plan.Wlaczony) Preferences.Default.Set("przyp_od", DateTime.Now);
            Preferences.Default.Set("przyp_dni", value.DniWazenia.Sum(d => 1 << (int)d));
            Preferences.Default.Set("przyp_obwody", value.ObwodyCo);
            Preferences.Default.Set("przyp_zdjecia", value.ZdjeciaCo);
            Preferences.Default.Set("przyp_godzina", (int)value.Godzina.TotalMinutes);
        }
    }

    public static DateTime Od => Preferences.Default.Get("przyp_od", DateTime.Now);
}

/// <summary>Jeden budzik na najbliższe przypomnienie. Co pokazać, sprawdzamy dopiero, gdy zadzwoni.</summary>
public static class Powiadomienia
{
    public const string Zakladka = "zakladka";
    const string Kanal = "przypomnienia";
    static Context Kontekst => Android.App.Application.Context;

    static async Task<Dictionary<Czynnosc, DateTime>> OstatnioAsync()
    {
        using var db = Miejsca.Baza();
        var wynik = new Dictionary<Czynnosc, DateTime>();
        if (await db.Pomiary.MaxAsync(p => (DateTime?)p.Czas) is DateTime w) wynik[Czynnosc.Waga] = w;
        if (await db.Obwody.MaxAsync(o => (DateTime?)o.Czas) is DateTime o) wynik[Czynnosc.Obwody] = o;
        if (await db.Zdjecia.MaxAsync(z => (DateTime?)z.Czas) is DateTime z) wynik[Czynnosc.Zdjecia] = z;
        return wynik;
    }

    /// <returns>Chwila następnego przypomnienia albo null, gdy wyłączone.</returns>
    public static async Task<DateTime?> ZaplanujAsync()
    {
        var budzik = (AlarmManager)Kontekst.GetSystemService(Context.AlarmService)!;
        var zamiar = PendingIntent.GetBroadcast(Kontekst, 0, new Intent(Kontekst, typeof(OdbiorcaPrzypomnien)).SetAction(OdbiorcaPrzypomnien.Pora),
            PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;
        var kiedy = Przypomnienia.Nastepne(UstawieniaPrzypomnien.Plan, DateTime.Now, await OstatnioAsync(), UstawieniaPrzypomnien.Od);
        if (kiedy is DateTime k)
        {
            long ms = new DateTimeOffset(k).ToUnixTimeMilliseconds();
            // Niedokładny budzik Android opóźnia nawet o godzinę, a ważenie ma sens rano.
            if (budzik.CanScheduleExactAlarms()) budzik.SetExactAndAllowWhileIdle(AlarmType.RtcWakeup, ms, zamiar);
            else budzik.SetAndAllowWhileIdle(AlarmType.RtcWakeup, ms, zamiar);
        }
        else budzik.Cancel(zamiar);
        return kiedy;
    }

    public static async Task PokazAsync()
    {
        var co = Przypomnienia.NaDzien(UstawieniaPrzypomnien.Plan, DateTime.Now, await OstatnioAsync(), UstawieniaPrzypomnien.Od);
        if (co.Count == 0) return;

        var menedzer = (NotificationManager)Kontekst.GetSystemService(Context.NotificationService)!;
        menedzer.CreateNotificationChannel(new NotificationChannel(Kanal, "Przypomnienia", NotificationImportance.Default));
        var nazwy = co.Select(c => c switch { Czynnosc.Waga => "ważenie", Czynnosc.Obwody => "obwody", _ => "zdjęcia" }).ToList();
        var tytul = "Czas na " + (nazwy.Count == 1 ? nazwy[0] : string.Join(", ", nazwy.SkipLast(1)) + " i " + nazwy[^1]);
        var tresc = co[0] switch
        {
            Czynnosc.Waga => "Rano, przed śniadaniem, wynik jest najbardziej porównywalny.",
            Czynnosc.Obwody => "Zmierz w tych samych miejscach co ostatnio.",
            _ => "To samo miejsce i światło co ostatnio.",
        };
        var otworz = new Intent(Kontekst, typeof(MainActivity)).SetFlags(ActivityFlags.NewTask | ActivityFlags.SingleTop).PutExtra(Zakladka, (int)co[0]);
        menedzer.Notify(1, new Notification.Builder(Kontekst, Kanal)
            .SetSmallIcon(Resource.Drawable.ic_powiadomienie)!.SetContentTitle(tytul)!.SetContentText(tresc)!.SetAutoCancel(true)!
            .SetContentIntent(PendingIntent.GetActivity(Kontekst, 1, otworz, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent))!
            .Build());
    }
}

/// <summary>Budzi się o porze przypomnienia oraz po restarcie, aktualizacji i zmianie zegara, które kasują lub przesuwają budziki.</summary>
[BroadcastReceiver(Name = "com.example.fitnesappka.OdbiorcaPrzypomnien", Exported = false)]
[IntentFilter(new[] { Intent.ActionBootCompleted, Intent.ActionMyPackageReplaced, Intent.ActionTimezoneChanged, Intent.ActionTimeChanged })]
public class OdbiorcaPrzypomnien : BroadcastReceiver
{
    public const string Pora = "com.example.fitnesappka.PORA";

    public override void OnReceive(Context? context, Intent? intent)
    {
        bool pora = intent?.Action == Pora;
        var wynik = GoAsync();
        _ = Task.Run(async () =>
        {
            try
            {
                Miejsca.Przygotuj();
                if (pora)
                {
                    // Dzisiejsze ważenie mogło już trafić do Health Connect. Odbiornik ma ok. 10 s, więc czekamy krótko.
                    try
                    {
                        if (Dane.MoznaCicho && HealthConnectService.Nadana(ZgodaWTle.Tlo))
                            await Dane.SynchronizujAsync(pytaj: false).WaitAsync(TimeSpan.FromSeconds(6));
                    }
                    catch (Exception ex) { Android.Util.Log.Warn("FitnesAppka", $"Synchronizacja przed przypomnieniem: {ex.Message}"); }
                    await Powiadomienia.PokazAsync();
                }
                await Powiadomienia.ZaplanujAsync();
            }
            catch (Exception ex) { Android.Util.Log.Error("FitnesAppka", $"Przypomnienia: {ex}"); }
            finally { wynik?.Finish(); }
        });
    }
}
