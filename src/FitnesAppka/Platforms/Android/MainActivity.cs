using Android.App;
using Android.Content.PM;
using Android.Content.Res;
using Android.OS;
using AndroidX.Core.View;

namespace FitnesAppka;

// Stała nazwa klasy: odwołuje się do niej activity-alias w AndroidManifest.xml.
[Activity(Name = "com.example.fitnesappka.MainActivity", Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        UstawPaski(Resources!.Configuration!);
    }

    public override void OnConfigurationChanged(Configuration newConfig)
    {
        base.OnConfigurationChanged(newConfig);
        UstawPaski(newConfig);
    }

    /// <summary>Ciemne ikony paska stanu w jasnym motywie, jasne w ciemnym.</summary>
    void UstawPaski(Configuration konfiguracja)
    {
        if (Window is null) return;
        bool jasny = (konfiguracja.UiMode & UiMode.NightMask) != UiMode.NightYes;
        var paski = WindowCompat.GetInsetsController(Window, Window.DecorView);
        if (paski is null) return;
        paski.AppearanceLightStatusBars = jasny;
        paski.AppearanceLightNavigationBars = jasny;
    }
}
