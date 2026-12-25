using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Platform;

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
            Text = t, FontFamily = Pismo.Mocne, FontSize = 16, CornerRadius = 26,
            HeightRequest = 52, Padding = new Thickness(20, 0),
        };
        b.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Button.IsEnabled)) b.Opacity = b.IsEnabled ? 1 : 0.4;
        };
        // Krótkie ugięcie pod palcem: widać, że dotknięcie zadziałało.
        b.Pressed += (_, _) => b.ScaleToAsync(0.96, 80, Easing.CubicOut);
        b.Released += (_, _) => b.ScaleToAsync(1, 260, Easing.SpringOut);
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

    /// <summary>Główna czynność zakładki: przycisk z ikoną i nazwą, zawsze w zasięgu kciuka.</summary>
    public static Button Plywajacy(string t, string ikona, Func<Task> akcja)
    {
        var b = Glowny(t, akcja);
        (b.HeightRequest, b.CornerRadius, b.Padding) = (58, 20, new Thickness(20, 0, 24, 0));
        (b.HorizontalOptions, b.VerticalOptions, b.Margin) = (LayoutOptions.End, LayoutOptions.End, new Thickness(20, 16));
        b.ContentLayout = new Button.ButtonContentLayout(Button.ButtonContentLayout.ImagePosition.Left, 10);
        b.SetAppTheme<ImageSource>(Button.ImageSourceProperty, ikona + "_jasny.png", ikona + "_ciemny.png");
        b.Shadow = new Shadow { Brush = Colors.Black, Opacity = 0.18f, Radius = 14, Offset = new Point(0, 4) };
        return b;
    }

    /// <summary>Pokazuje błąd zamiast zamykać aplikację.</summary>
    public static async Task Bezpiecznie(Func<Task> akcja)
    {
        try { await akcja(); }
        catch (Exception ex) { await Shell.Current.DisplayAlertAsync("Nie udało się", ex.Message, "OK"); }
    }

    /// <summary>Wiersz: nazwa z opisem po lewej, wartość po prawej. Z akcją dostaje znak "›" i reaguje na dotyk.</summary>
    public static Grid Wiersz(string nazwa, string? opis, string? wartosc, Func<Task>? akcja = null, Kolor? kolorNazwy = null)
    {
        var g = new Grid
        {
            ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) },
            ColumnSpacing = 10, MinimumHeightRequest = 60, Padding = new Thickness(18, 10),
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

    /// <summary>Wiersz z kontrolką po prawej, np. przełącznikiem.</summary>
    public static Grid WierszZ(string nazwa, string? opis, View kontrolka)
    {
        var g = Wiersz(nazwa, opis, null);
        kontrolka.VerticalOptions = LayoutOptions.Center;
        SemanticProperties.SetDescription(kontrolka, nazwa);
        g.Add(kontrolka, 1);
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

    /// <summary>Wiersze jednej grupy: osobne pola z małym odstępem, zaokrąglone mocniej na końcach grupy.</summary>
    public static VerticalStackLayout Lista(IEnumerable<View> wiersze)
    {
        var s = new VerticalStackLayout { Spacing = 2 };
        var w = wiersze.ToList();
        for (int i = 0; i < w.Count; i++)
        {
            double gora = i == 0 ? 22 : 5, dol = i == w.Count - 1 ? 22 : 5;
            s.Add(new Border { Content = w[i], StrokeThickness = 0, Padding = 0, StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(gora, gora, dol, dol) } }
                .Barwa(VisualElement.BackgroundColorProperty, Paleta.Powierzchnia));
        }
        return s;
    }

    /// <summary>Duża liczba z mniejszą, spokojniejszą jednostką.</summary>
    public static Label Wielka(double rozmiar) => Tekst("", rozmiar, Pismo.Liczby);

    public static void UstawWielka(Label l, string liczba, string jednostka) => l.FormattedText = new FormattedString
    {
        Spans =
        {
            new Span { Text = liczba, FontSize = l.FontSize, FontFamily = Pismo.Liczby }.Barwa(Span.TextColorProperty, Paleta.Atrament),
            new Span { Text = " " + jednostka, FontSize = l.FontSize * 0.42, FontFamily = Pismo.Srednie }.Barwa(Span.TextColorProperty, Paleta.Przygaszony),
        },
    };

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

/// <summary>Przewijana treść z sekcjami, wspólna dla ekranów z listami.</summary>
public abstract class StronaSekcji : Strona
{
    protected readonly VerticalStackLayout Tresc = new() { Padding = new Thickness(20, 0, 20, 32) };

    protected StronaSekcji(string tytul) : base(tytul) => Content = new ScrollView { Content = Tresc };

    protected void Sekcja(string tytul, string? opis, params View[] wiersze)
    {
        var n = Ui.Naglowek(tytul);
        n.Margin = new Thickness(0, Tresc.Count == 0 ? 8 : 28, 0, opis is null ? 12 : 4);
        Tresc.Add(n);
        if (opis is not null) Tresc.Add(new ContentView { Content = Ui.Opis(opis), Padding = new Thickness(0, 0, 0, 12) });
        if (wiersze.Length > 0) Tresc.Add(Ui.Lista(wiersze));
    }
}

/// <summary>Ekran z tłem i kolorem z palety.</summary>
public abstract class Strona : ContentPage
{
    protected Strona(string tytul)
    {
        Title = tytul;
        this.Barwa(BackgroundColorProperty, Paleta.Tlo);
        SafeAreaEdges = new SafeAreaEdges(SafeAreaRegions.Container);
        Shell.SetTitleView(this, Ui.Tekst(tytul, 21, Pismo.Mocne));
        // Dopiero po załadowaniu ekran wisi w oknie razem ze swoim paskiem.
        Loaded += (_, _) => Dispatcher.Dispatch(() => BezZmianyPaska(Platform.CurrentActivity?.Window?.DecorView));
    }

    /// <summary>Ekran zakładki: tytuł i ustawienia w treści zamiast paska, główna czynność na dole.</summary>
    protected void Zakladka(View tresc, Button czynnosc)
    {
        Shell.SetNavBarIsVisible(this, false);
        Content = new Grid { Children = { tresc, czynnosc } };
        if ((tresc is ContentView t ? t.Content : tresc) is not ScrollView przewijak) return;
        // Po przewinięciu zostaje sama ikona, żeby nie zasłaniać treści.
        var nazwa = czynnosc.Text;
        SemanticProperties.SetDescription(czynnosc, nazwa);
        przewijak.Scrolled += (_, e) =>
        {
            bool sama = e.ScrollY > 24;
            if (sama == (czynnosc.Text.Length == 0)) return;
            czynnosc.Text = sama ? "" : nazwa;
            czynnosc.Padding = sama ? new Thickness(17, 0) : new Thickness(20, 0, 24, 0);
        };
    }

    /// <summary>Ekran jednego zadania: bez zakładek, wraca się strzałką albo zapisem.</summary>
    protected void Zadanie() => Shell.SetTabBarIsVisible(this, false);

    /// <summary>Tytuł zakładki z ikoną ustawień.</summary>
    protected View Naglowek()
    {
        var g = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) }, HeightRequest = 56 };
        var tytul = Ui.Tekst(Title, 26, Pismo.Mocne);
        SemanticProperties.SetHeadingLevel(tytul, SemanticHeadingLevel.Level1);
        g.Add(tytul, 0);
        var ikona = new Image { WidthRequest = 24, HeightRequest = 24, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
        ikona.SetAppTheme<ImageSource>(Image.SourceProperty, "ustawienia_jasny.png", "ustawienia_ciemny.png");
        var pole = Ui.Pole(ikona, Paleta.Powierzchnia, 24);
        (pole.WidthRequest, pole.HeightRequest, pole.VerticalOptions) = (48, 48, LayoutOptions.Center);
        SemanticProperties.SetDescription(pole, "Ustawienia");
        Ui.Dotyk(pole, () => Navigation.PushAsync(new Views.WiecejPage()));
        g.Add(pole, 1);
        return g;
    }

    /// <summary>Pasek u góry domyślnie zmienia kolor po przewinięciu, ale tylko w części pod zegarem. Zostawiamy go w kolorze tła.</summary>
    public static void BezZmianyPaska(Android.Views.View? v)
    {
        if (v is Google.Android.Material.AppBar.AppBarLayout pasek)
            pasek.Background = new Android.Graphics.Drawables.ColorDrawable(Paleta.Tlo.Teraz.ToPlatform());
        else if (v is Android.Views.ViewGroup g)
            for (int i = 0; i < g.ChildCount; i++) BezZmianyPaska(g.GetChildAt(i));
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
        Layout uklad = przewijany ? new HorizontalStackLayout { Spacing = 6 } : new Grid { ColumnSpacing = 2 };
        foreach (var nazwa in opcje)
        {
            int nr = _opcje.Count;
            var tekst = Ui.Tekst(nazwa, 15, Pismo.Srednie);
            tekst.HorizontalOptions = LayoutOptions.Center;
            tekst.LineBreakMode = LineBreakMode.NoWrap;
            var pole = Ui.Pole(tekst, Paleta.AkcjaTlo, 18);
            pole.MinimumHeightRequest = 38;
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
        var r = Ui.Pole(uklad, Paleta.AkcjaTlo, 22);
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
