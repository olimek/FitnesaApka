using Microsoft.Maui.Controls.Shapes;

namespace FitnesAppka.Wyglad;

/// <summary>Wspólne elementy interfejsu.</summary>
static class Ui
{
    public static T Barwa<T>(this T widok, BindableProperty cecha, Kolor k) where T : BindableObject
    {
        widok.SetAppThemeColor(cecha, k.Jasny, k.Ciemny);
        return widok;
    }

    public static Label Tekst(string t, double rozmiar = 16, string pismo = Pismo.Zwykle, Kolor? kolor = null) =>
        new Label { Text = t, FontSize = rozmiar, FontFamily = pismo, VerticalOptions = LayoutOptions.Center }
            .Barwa(Label.TextColorProperty, kolor ?? Paleta.Atrament);

    public static Label Opis(string t, double rozmiar = 14) => Tekst(t, rozmiar, Pismo.Zwykle, Paleta.Przygaszony);

    public static Label Naglowek(string t)
    {
        var l = Tekst(t, 19, Pismo.Mocne);
        SemanticProperties.SetHeadingLevel(l, SemanticHeadingLevel.Level2);
        return l;
    }

    static Button Podstawa(string t, Func<Task> akcja)
    {
        var b = new Button
        {
            Text = t, FontFamily = Pismo.Mocne, FontSize = 16, CornerRadius = 10,
            MinimumHeightRequest = 50, Padding = new Thickness(18, 0),
        };
        b.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Button.IsEnabled)) b.Opacity = b.IsEnabled ? 1 : 0.4;
        };
        b.Clicked += async (_, _) =>
        {
            // Blokada podwójnego dotknięcia bez ruszania IsEnabled, którym steruje ekran.
            if (b.InputTransparent) return;
            b.InputTransparent = true;
            try { await Bezpiecznie(akcja); }
            finally { b.InputTransparent = false; }
        };
        return b;
    }

    /// <summary>Główna czynność ekranu. Najwyżej jedna na ekran.</summary>
    public static Button Glowny(string t, Func<Task> akcja) => Podstawa(t, akcja)
        .Barwa(VisualElement.BackgroundColorProperty, Paleta.Akcja).Barwa(Button.TextColorProperty, Paleta.NaAkcji);

    public static Button Drugi(string t, Func<Task> akcja) => Podstawa(t, akcja)
        .Barwa(VisualElement.BackgroundColorProperty, Paleta.AkcjaTlo).Barwa(Button.TextColorProperty, Paleta.Akcja);

    public static Button Tekstowy(string t, Func<Task> akcja, Kolor? kolor = null)
    {
        var b = Podstawa(t, akcja).Barwa(Button.TextColorProperty, kolor ?? Paleta.Akcja);
        b.BackgroundColor = Colors.Transparent;
        b.Padding = new Thickness(8, 0);
        return b;
    }

    /// <summary>Pokazuje błąd zamiast zamykać aplikację.</summary>
    public static async Task Bezpiecznie(Func<Task> akcja)
    {
        try { await akcja(); }
        catch (Exception ex) { await Shell.Current.DisplayAlertAsync("Nie udało się", ex.Message, "OK"); }
    }

    public static BoxView Kreska() => new BoxView { HeightRequest = 1 }.Barwa(BoxView.ColorProperty, Paleta.Linia);

    /// <summary>Wiersz: nazwa z opisem po lewej, wartość po prawej. Z akcją dostaje znak "›" i reaguje na dotyk.</summary>
    public static Grid Wiersz(string nazwa, string? opis, string? wartosc, Func<Task>? akcja = null, Kolor? kolorNazwy = null)
    {
        var g = new Grid
        {
            ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) },
            ColumnSpacing = 10, MinimumHeightRequest = 56, Padding = new Thickness(0, 8),
        };
        var lewo = new VerticalStackLayout { VerticalOptions = LayoutOptions.Center, Spacing = 1 };
        lewo.Add(Tekst(nazwa, 16, Pismo.Srednie, kolorNazwy));
        if (opis is not null) lewo.Add(Opis(opis));
        g.Add(lewo, 0);
        if (wartosc is not null) g.Add(Tekst(wartosc, 19, Pismo.Liczby), 1);
        if (akcja is not null)
        {
            var strzalka = Opis("›", 22);
            AutomationProperties.SetIsInAccessibleTree(strzalka, false);
            g.ColumnDefinitions.Add(new(GridLength.Auto));
            g.Add(strzalka, 2);
            Dotyk(g, akcja);
            SemanticProperties.SetDescription(g, string.Join(", ", new[] { nazwa, wartosc, opis }.Where(x => x is not null)));
        }
        return g;
    }

    public static void Dotyk(View v, Func<Task> akcja)
    {
        var t = new TapGestureRecognizer();
        t.Tapped += async (_, _) =>
        {
            v.Opacity = 0.5;
            _ = v.FadeToAsync(1, 200);
            await Bezpiecznie(akcja);
        };
        v.GestureRecognizers.Add(t);
    }

    /// <summary>Wiersze rozdzielone kreskami.</summary>
    public static VerticalStackLayout Lista(IEnumerable<View> wiersze)
    {
        var s = new VerticalStackLayout();
        foreach (var w in wiersze)
        {
            if (s.Count > 0) s.Add(Kreska());
            s.Add(w);
        }
        return s;
    }

    /// <summary>Pusty ekran: co tu będzie i co zrobić.</summary>
    public static VerticalStackLayout Pusto(string naglowek, string opis, params View[] akcje)
    {
        var s = new VerticalStackLayout { Spacing = 12, Padding = new Thickness(0, 24) };
        s.Add(Tekst(naglowek, 24, Pismo.Mocne));
        s.Add(Opis(opis, 16));
        foreach (var a in akcje) s.Add(a);
        return s;
    }

    public static Border Pole(View zawartosc, Kolor tlo, double promien = 12) =>
        new Border { Content = zawartosc, StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = promien } }
            .Barwa(VisualElement.BackgroundColorProperty, tlo);
}

/// <summary>Ekran z tłem i kolorem z palety.</summary>
public abstract class Strona : ContentPage
{
    protected Strona(string tytul)
    {
        Title = tytul;
        this.Barwa(BackgroundColorProperty, Paleta.Tlo);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await Ui.Bezpiecznie(OdswiezAsync);
    }

    protected virtual Task OdswiezAsync() => Task.CompletedTask;
}

/// <summary>Przełącznik jednej z kilku opcji. Wybrana jest wypełniona.</summary>
public class Przelacznik : ContentView
{
    readonly List<(Border tlo, Label tekst, string nazwa)> _opcje = new();
    int _wybrana;

    public event Action<int>? Zmieniono;

    public Przelacznik(IEnumerable<string> opcje, int wybrana, bool przewijany = false)
    {
        _wybrana = wybrana;
        Layout uklad = przewijany ? new HorizontalStackLayout { Spacing = 6 } : new Grid { ColumnSpacing = 3 };
        foreach (var nazwa in opcje)
        {
            int nr = _opcje.Count;
            var tekst = Ui.Tekst(nazwa, 15, Pismo.Srednie);
            tekst.HorizontalOptions = LayoutOptions.Center;
            tekst.LineBreakMode = LineBreakMode.NoWrap;
            var pole = Ui.Pole(tekst, Paleta.AkcjaTlo, 8);
            pole.MinimumHeightRequest = 42;
            if (przewijany) pole.Padding = new Thickness(14, 0);
            var t = new TapGestureRecognizer();
            t.Tapped += (_, _) => { if (_wybrana != nr) { Wybierz(nr); Zmieniono?.Invoke(nr); } };
            pole.GestureRecognizers.Add(t);
            _opcje.Add((pole, tekst, nazwa));
            if (uklad is Grid g)
            {
                g.ColumnDefinitions.Add(new(GridLength.Star));
                g.Add(pole, nr);
            }
            else uklad.Add(pole);
        }
        Content = przewijany
            ? new ScrollView { Orientation = ScrollOrientation.Horizontal, HorizontalScrollBarVisibility = ScrollBarVisibility.Never, Content = uklad }
            : Ramka(uklad);
        Wybierz(wybrana);
    }

    static Border Ramka(View uklad)
    {
        var r = Ui.Pole(uklad, Paleta.AkcjaTlo, 11);
        r.Padding = 3;
        return r;
    }

    public void Wybierz(int nr)
    {
        _wybrana = nr;
        for (int i = 0; i < _opcje.Count; i++)
        {
            var (tlo, tekst, nazwa) = _opcje[i];
            bool w = i == nr;
            tlo.Barwa(BackgroundColorProperty, w ? Paleta.Akcja : Paleta.AkcjaTlo);
            tekst.Barwa(Label.TextColorProperty, w ? Paleta.NaAkcji : Paleta.Atrament);
            SemanticProperties.SetDescription(tlo, w ? $"{nazwa}, wybrane" : nazwa);
        }
    }
}
