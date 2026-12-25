using FitnesAppka.Views;

namespace FitnesAppka;

public partial class App : Application
{
    readonly MainPage _strona;

    public App(MainPage strona)
    {
        InitializeComponent();
        _strona = strona;
    }

    protected override Window CreateWindow(IActivationState? activationState) =>
        new Window(new NavigationPage(_strona));
}
