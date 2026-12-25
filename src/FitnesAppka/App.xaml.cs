using FitnesAppka.Views;
using FitnesAppka.Wyglad;

namespace FitnesAppka;

public partial class App : Application
{
    public App()
    {
        // Systemowe pola dat mają być po polsku także na telefonie z innym językiem.
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Globalization.CultureInfo.CurrentCulture = Zapis.Pl;
        InitializeComponent();
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        try { return Okno(); }
        catch (Exception ex)
        {
            // Błąd startu ma być widoczny na ekranie, a nie zamykać aplikację.
            return new Window(new ContentPage
            {
                Content = new ScrollView { Content = new Label { Text = $"Błąd startu:\n{ex}", Margin = 16 } },
            });
        }
    }

    static Window Okno()
    {
        Miejsca.Przygotuj();
        // Nie wstrzymuje startu; błąd planowania nie może zablokować aplikacji.
        _ = Task.Run(async () =>
        {
            try { SynchronizacjaWTle.Zaplanuj(); await Powiadomienia.ZaplanujAsync(); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
        });

        var zakladki = new TabBar();
        foreach (var (tytul, ikona, strona) in new (string, string, Page)[]
                 {
                     ("Masa", "tab_masa", new MasaPage()), ("Obwody", "tab_obwody", new ObwodyPage()), ("Zdjęcia", "tab_zdjecia", new ZdjeciaPage()),
                 })
            zakladki.Items.Add(new Tab
            {
                Title = tytul, Icon = ikona + ".png",
                Items = { new ShellContent { Content = strona } },
            });

        var shell = new Shell();
        shell.Barwa(Shell.BackgroundColorProperty, Paleta.Tlo).Barwa(Shell.TitleColorProperty, Paleta.Atrament)
            .Barwa(Shell.ForegroundColorProperty, Paleta.Akcja)
            .Barwa(Shell.TabBarBackgroundColorProperty, Paleta.Powierzchnia).Barwa(Shell.TabBarTitleColorProperty, Paleta.Akcja)
            .Barwa(Shell.TabBarForegroundColorProperty, Paleta.Akcja).Barwa(Shell.TabBarUnselectedColorProperty, Paleta.Przygaszony);
        shell.Items.Add(zakladki);
        _zakladki = zakladki;
        PokazZakladke(_naStart);
        return new Window(shell);
    }

    static TabBar? _zakladki;
    static int _naStart;

    /// <summary>Dotknięte przypomnienie otwiera właściwą zakładkę, także gdy aplikacja dopiero startuje.</summary>
    public static void PokazZakladke(int nr)
    {
        _naStart = nr;
        if (_zakladki is not null && nr >= 0 && nr < _zakladki.Items.Count) _zakladki.CurrentItem = _zakladki.Items[nr];
    }
}
