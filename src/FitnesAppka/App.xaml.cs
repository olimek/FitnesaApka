using FitnesAppka.Views;
using FitnesAppka.Wyglad;
using Microsoft.EntityFrameworkCore;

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
        using (var db = Miejsca.Baza())
            db.Database.Migrate();

        var zakladki = new TabBar();
        foreach (var (tytul, ikona, strona) in new (string, string, Page)[]
                 {
                     ("Start", "tab_start", new StartPage()), ("Wykresy", "tab_wykresy", new WykresyPage()),
                     ("Obwody", "tab_obwody", new ObwodyPage()), ("Zdjęcia", "tab_zdjecia", new ZdjeciaPage()),
                     ("Więcej", "tab_wiecej", new WiecejPage()),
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
        return new Window(shell);
    }
}
