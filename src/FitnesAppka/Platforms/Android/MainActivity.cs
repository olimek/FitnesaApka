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
        // Android 15+ sam rozciąga aplikację pod paski systemu. Na 14 włączamy to samo, żeby wygląd był jednakowy.
        if (Window is not null && !OperatingSystem.IsAndroidVersionAtLeast(35))
        {
            WindowCompat.SetDecorFitsSystemWindows(Window, false);
            Window.SetStatusBarColor(Android.Graphics.Color.Transparent);
            Window.SetNavigationBarColor(Android.Graphics.Color.Transparent);
        }
        if (Window is not null) Window.NavigationBarContrastEnforced = false;
        UstawPaski(Resources!.Configuration!);
        if (savedInstanceState is null) OtworzZakladke(Intent);
    }

    protected override void OnNewIntent(Android.Content.Intent? intent)
    {
        base.OnNewIntent(intent);
        OtworzZakladke(intent);
    }

    static void OtworzZakladke(Android.Content.Intent? intent)
    {
        if (intent?.GetIntExtra(Powiadomienia.Zakladka, -1) is >= 0 and var nr) App.PokazZakladke(nr);
    }

    public override void OnConfigurationChanged(Configuration newConfig)
    {
        base.OnConfigurationChanged(newConfig);
        UstawPaski(newConfig);
        Wyglad.Strona.BezZmianyPaska(Window?.DecorView);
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
        // Pasek zakładek sam nie zmienia tła zaznaczenia, gdy motyw zmieni się w trakcie działania.
        if (Zakladki(Window.DecorView) is { } z)
            z.ItemActiveIndicatorColor = ColorStateList.ValueOf(Android.Graphics.Color.ParseColor(jasny ? "#DFE9F1" : "#1F2F3C"));
    }

    static Google.Android.Material.BottomNavigation.BottomNavigationView? Zakladki(Android.Views.View? v)
    {
        if (v is Google.Android.Material.BottomNavigation.BottomNavigationView z) return z;
        if (v is Android.Views.ViewGroup g)
            for (int i = 0; i < g.ChildCount; i++)
                if (Zakladki(g.GetChildAt(i)) is { } w) return w;
        return null;
    }
}
