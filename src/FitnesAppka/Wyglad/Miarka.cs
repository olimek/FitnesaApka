using FitnesAppka.Services;

namespace FitnesAppka.Wyglad;

/// <summary>Wspólne rysowanie taśmy mierniczej.</summary>
static class Tasma
{
    public static readonly Microsoft.Maui.Graphics.IFont Cyfry = new Microsoft.Maui.Graphics.Font("BarlowSemiCondensed-SemiBold.ttf");
    public static readonly Microsoft.Maui.Graphics.IFont Napisy = new Microsoft.Maui.Graphics.Font("Barlow-Medium.ttf");

    /// <param name="krok">Najmniejsza kreska.</param>
    /// <param name="coIle">Co ile kresek długa kreska.</param>
    public static void Rysuj(ICanvas c, RectF r, float promien, Func<double, float> x, double od, double do_, double krok, int coIle, bool liczby)
    {
        c.SaveState();
        var ksztalt = new PathF();
        ksztalt.AppendRoundedRectangle(r, promien);
        c.ClipPath(ksztalt);
        c.FillColor = Paleta.Tasma.Teraz;
        c.FillRectangle(r);
        c.StrokeColor = c.FontColor = Paleta.NaTasmie.Teraz;
        c.Font = Cyfry;
        c.FontSize = 17;
        for (long i = (long)Math.Floor(od / krok); i <= (long)Math.Ceiling(do_ / krok); i++)
        {
            float px = x(i * krok);
            bool dluga = i % coIle == 0, srednia = coIle % 2 == 0 && i % (coIle / 2) == 0;
            c.StrokeSize = dluga ? 2 : 1;
            c.DrawLine(px, r.Top, px, r.Top + r.Height * (dluga ? 0.42f : srednia ? 0.32f : 0.2f));
            if (dluga && liczby)
                c.DrawString(Zapis.Liczba(i * krok, 0), px - 30, r.Bottom - 30, 60, 22, HorizontalAlignment.Center, VerticalAlignment.Center);
        }
        c.RestoreState();
    }

    public static void Wskaznik(ICanvas c, float x, float gora, float dol)
    {
        c.StrokeColor = c.FillColor = Paleta.Seria.Jasny;
        c.StrokeSize = 4;
        c.StrokeLineCap = LineCap.Round;
        c.DrawLine(x, gora, x, dol);
        c.FillCircle(x, gora, 7);
    }
}

/// <summary>Taśma do ustawiania wartości palcem. Wartość jest pod wskaźnikiem na środku.</summary>
public class Miarka : ContentView
{
    readonly double _krok, _min, _max;
    readonly float _naJednostke;
    readonly int _coIle;
    readonly string _jednostka;
    readonly Label _liczba;
    readonly GraphicsView _widok;
    double _wartosc, _start;
    float _palec;

    /// <summary>True, gdy użytkownik ustawił wartość (a nie widzi tylko domyślnej).</summary>
    public bool Ruszona { get; private set; }
    public event Action? Zmieniono;

    public Miarka(double wartosc, string jednostka, double krok, double min, double max, float naJednostke, int coIle, double rozmiar = 72)
    {
        (_wartosc, _jednostka, _krok, _min, _max, _naJednostke, _coIle) = (wartosc, jednostka, krok, min, max, naJednostke, coIle);
        _liczba = Ui.Wielka(rozmiar);
        _liczba.HorizontalOptions = LayoutOptions.Center;
        Ui.Dotyk(_liczba, WpiszAsync);

        _widok = new GraphicsView { HeightRequest = 100, Drawable = new Rysunek(this) };
        _widok.StartInteraction += (_, e) =>
        {
            (_palec, _start) = (e.Touches[0].X, _wartosc);
            // Przewijany ekran nie może przejąć ruchu, który ustawia wartość.
            (_widok.Handler?.PlatformView as Android.Views.View)?.Parent?.RequestDisallowInterceptTouchEvent(true);
        };
        _widok.DragInteraction += (_, e) => Ustaw(_start - (e.Touches[0].X - _palec) / _naJednostke);

        var gora = new Grid { ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) } };
        gora.Add(Krok("−", "Mniej", -krok), 0);
        gora.Add(_liczba, 1);
        gora.Add(Krok("+", "Więcej", krok), 2);
        var podpowiedz = Ui.Opis("Przesuń taśmę albo dotknij liczby, aby ją wpisać");
        podpowiedz.HorizontalOptions = LayoutOptions.Center;
        podpowiedz.HorizontalTextAlignment = TextAlignment.Center;
        Content = new VerticalStackLayout { Spacing = 12, Children = { gora, _widok, podpowiedz } };
        Pokaz();
    }

    Button Krok(string znak, string opis, double zmiana)
    {
        var b = Ui.Drugi(znak, () => { Ustaw(_wartosc + zmiana); return Task.CompletedTask; });
        (b.FontSize, b.WidthRequest, b.Padding, b.VerticalOptions) = (24, 52, 0, LayoutOptions.Center);
        SemanticProperties.SetDescription(b, $"{opis} o {Zapis.Liczba(_krok)} {_jednostka}");
        return b;
    }

    public double Wartosc => _wartosc;

    void Ustaw(double v)
    {
        v = Math.Round(Math.Clamp(Math.Round(v / _krok) * _krok, _min, _max), 2);
        if (Ruszona && v == _wartosc) return;
        _wartosc = v;
        Ruszona = true;
        Platform.CurrentActivity?.Window?.DecorView.PerformHapticFeedback(Android.Views.FeedbackConstants.ClockTick);
        Pokaz();
        Zmieniono?.Invoke();
    }

    void Pokaz()
    {
        Ui.UstawWielka(_liczba, Zapis.Liczba(_wartosc, _krok < 1 ? 1 : 0), _jednostka);
        _widok.Invalidate();
    }

    async Task WpiszAsync()
    {
        var t = await Shell.Current.DisplayPromptAsync("Wpisz wartość", $"Od {_min:0} do {_max:0} {_jednostka}", "Ustaw", "Anuluj",
            keyboard: Keyboard.Numeric, initialValue: Zapis.Liczba(_wartosc, _krok < 1 ? 1 : 0));
        if (t is null) return;
        Ustaw(Liczby.Czytaj(t, _min, _max, _jednostka));
    }

    sealed class Rysunek(Miarka m) : IDrawable
    {
        public void Draw(ICanvas c, RectF r)
        {
            float srodek = r.Width / 2;
            double zakres = srodek / m._naJednostke;
            Tasma.Rysuj(c, new RectF(0, 14, r.Width, r.Height - 14), 18, v => srodek + (float)((v - m._wartosc) * m._naJednostke),
                m._wartosc - zakres, m._wartosc + zakres, m._krok, m._coIle, liczby: true);
            Tasma.Wskaznik(c, srodek, 8, r.Height - 36); // nie zasłania liczb
        }
    }
}

/// <summary>Wąska taśma od celu do przeciwnego krańca pomiarów: gdzie jest masa teraz.</summary>
public class TasmaCelu : GraphicsView, IDrawable
{
    readonly double _teraz, _od, _do;

    public TasmaCelu(double teraz, double cel, double min, double max)
    {
        _teraz = teraz;
        double lo = Math.Min(min, cel), hi = Math.Max(max, cel), zapas = Math.Max(0.5, (hi - lo) * 0.04);
        (_od, _do) = (lo - zapas, hi + zapas);
        HeightRequest = 38;
        Drawable = this;
        InputTransparent = true;
        SemanticProperties.SetDescription(this, $"Teraz {Zapis.Liczba(teraz)} kg, cel {Zapis.Liczba(cel)} kg");
    }

    public void Draw(ICanvas c, RectF r)
    {
        float X(double v) => (float)((v - _od) / (_do - _od)) * r.Width;
        Tasma.Rysuj(c, new RectF(0, 12, r.Width, 26), 9, X, _od, _do, _do - _od > 60 ? 5 : 1, _do - _od > 60 ? 4 : 5, liczby: false);
        Tasma.Wskaznik(c, X(_teraz), 7, 34);
    }
}
