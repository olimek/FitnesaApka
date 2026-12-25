using FitnesAppka.Views;
using Microsoft.EntityFrameworkCore;

namespace FitnesAppka;

public partial class App : Application
{
    public App() => InitializeComponent();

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
        foreach (var (tytul, strona) in new (string, Page)[]
                 {
                     ("Start", new StartPage()), ("Wykresy", new WykresyPage()), ("Obwody", new ObwodyPage()),
                     ("Zdjęcia", new ZdjeciaPage()), ("Kopia", new KopiaPage()),
                 })
            zakladki.Items.Add(new ShellContent { Title = tytul, Content = strona });

        var shell = new Shell();
        shell.Items.Add(zakladki);
        return new Window(shell);
    }
}
