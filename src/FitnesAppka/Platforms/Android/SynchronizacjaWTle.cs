using Android.App;
using Android.App.Job;
using Android.Content;
using FitnesAppka.Services;

namespace FitnesAppka;

/// <summary>Odczyt Health Connect co ok. 6 godzin, gdy użytkownik dał zgodę na dostęp w tle.</summary>
[Service(Name = "com.example.fitnesappka.SynchronizacjaWTle", Permission = "android.permission.BIND_JOB_SERVICE", Exported = true)]
public class SynchronizacjaWTle : JobService
{
    const int Id = 1;
    const long Co = 6 * 60 * 60 * 1000;

    public static void Zaplanuj()
    {
        var kontekst = Android.App.Application.Context;
        var planista = (JobScheduler)kontekst.GetSystemService(JobSchedulerService)!;
        if (!HealthConnectService.Nadana(ZgodaWTle.Tlo)) { planista.Cancel(Id); return; }
        if (planista.GetPendingJob(Id) is not null) return;
        planista.Schedule(new JobInfo.Builder(Id, new ComponentName(kontekst, Java.Lang.Class.FromType(typeof(SynchronizacjaWTle))))
            .SetPeriodic(Co)!.SetPersisted(true)!.Build()!);
    }

    public override bool OnStartJob(JobParameters? p)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                Miejsca.Przygotuj();
                if (Dane.MoznaCicho && HealthConnectService.Nadana(ZgodaWTle.Tlo)) await Dane.SynchronizujAsync(pytaj: false);
            }
            catch (Exception ex) { Android.Util.Log.Warn("FitnesAppka", $"Synchronizacja w tle: {ex}"); }
            // Bez ponawiania: następna próba i tak jest za kilka godzin.
            finally { JobFinished(p, false); }
        });
        return true;
    }

    public override bool OnStopJob(JobParameters? p) => false;
}
