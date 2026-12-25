namespace FitnesAppka.Views;

/// <summary>Wspólne elementy interfejsu.</summary>
static class Ui
{
    public static Label Tekst(string t, double rozmiar = 14, bool gruby = false) =>
        new() { Text = t, FontSize = rozmiar, FontAttributes = gruby ? FontAttributes.Bold : FontAttributes.None };

    public static Button Przycisk(string t, Func<Task> akcja)
    {
        var b = new Button { Text = t, Margin = new Thickness(0, 0, 8, 8) };
        b.Clicked += async (_, _) =>
        {
            b.IsEnabled = false;
            try { await akcja(); }
            catch (Exception ex) { await Shell.Current.DisplayAlertAsync("Błąd", ex.Message, "OK"); }
            finally { b.IsEnabled = true; }
        };
        return b;
    }

    public static FlexLayout Rzad(params View[] widoki)
    {
        var f = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
        foreach (var w in widoki) f.Children.Add(w);
        return f;
    }

    public static string Liczba(double? v, string jednostka, string format = "0.0") =>
        v is null ? "—" : $"{v.Value.ToString(format)} {jednostka}".TrimEnd();
}
