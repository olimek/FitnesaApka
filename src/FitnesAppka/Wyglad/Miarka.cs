using FitnesAppka.Services;

namespace FitnesAppka.Wyglad;

/// <summary>Wspólne rysowanie taśmy mierniczej.</summary>
static class Tasma
{
    public static readonly Microsoft.Maui.Graphics.IFont Cyfry = new Microsoft.Maui.Graphics.Font("BarlowSemiCondensed-SemiBold.ttf");
    public static readonly Microsoft.Maui.Graphics.IFont Napisy = new Microsoft.Maui.Graphics.Font("Barlow-Medium.ttf");

    /// <param name="krok">Najmniejsza kreska.</param>
    /// <param name="coIle">Co ile kresek długa kreska z liczbą.</param>
    public static void Rysuj(ICanvas c, RectF r, Func<double, float> x, double od, double do_, double krok, int coIle)
    {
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
            if (dluga)
                c.DrawString(Zapis.Liczba(i * krok, 0), px - 30, r.Bottom - 26, 60, 22, HorizontalAlignment.Center, VerticalAlignment.Center);
        }
    }
}

/// <summary>Taśma do ustawiania wartości palcem. Wartość jest pod wskaźnikiem na środku.</summary>
public class Miarka : ContentView
{
    readonly double _krok, _min, _max;
    readonly float _naJednostke;
    readonly int _coIle, _miejsca;
    readonly string _jednostka;
    readonly Label _liczba;
    readonly GraphicsView _widok;
    double _wartosc, _start;
    float _palec;

    /// <summary>True, gdy użytkownik ustawił wartość (a nie widzi tylko domyślnej).</summary>
    public bool Ruszona { get; private set; }
    public event Action? Zmieniono;

    public Miarka(double wartosc, string jednostka, double krok, double min, double max, float naJednostke, int coIle)
    {
        (_wartosc, _jednostka, _krok, _min, _max, _naJednostke, _coIle) = (wartosc, jednostka, krok, min, max, naJednostke, coIle);
        _miejsca = 1;
        _liczba = Ui.Tekst("", 68, Pismo.Liczby);
        _liczba.HorizontalOptions = LayoutOptions.Center;
        Ui.Dotyk(_liczba, WpiszAsync);

        _widok = new GraphicsView { HeightRequest = 104, Drawable = new Rysunek(this), Margin = new Thickness(-20, 0) };
        _widok.StartInteraction += (_, e) => { _palec = e.Touches[0].X; _start = _wartosc; };
        _widok.DragInteraction += (_, e) => Ustaw(_start - (e.Touches[0].X - _palec) / _naJednostke);

        var mniej = Ui.Drugi("−", () => { Ustaw(_wartosc - _krok); return Task.CompletedTask; });
        var wiecej = Ui.Drugi("+", () => { Ustaw(_wartosc + _krok); return Task.CompletedTask; });
        foreach (var (b, opis) in new[] { (mniej, "Mniej"), (wiecej, "Więcej") })
        {
            b.FontSize = 24;
            b.WidthRequest = 72;
            SemanticProperties.SetDescription(b, $"{opis} o {Zapis.Liczba(krok)} {jednostka}");
        }
        var podpowiedz = Ui.Opis("Przesuń taśmę albo dotknij liczby, aby ją wpisać.");
        podpowiedz.HorizontalOptions = LayoutOptions.Center;
        podpowiedz.HorizontalTextAlignment = TextAlignment.Center;
        var dol = new Grid { ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) }, ColumnSpacing = 12 };
        dol.Add(mniej, 0);
        dol.Add(podpowiedz, 1);
        dol.Add(wiecej, 2);
        Content = new VerticalStackLayout { Spacing = 14, Children = { _liczba, _widok, dol } };
        Pokaz();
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
        _liczba.Text = $"{Zapis.Liczba(_wartosc, _miejsca)} {_jednostka}";
        _widok.Invalidate();
    }

    async Task WpiszAsync()
    {
        var t = await Shell.Current.DisplayPromptAsync("Wpisz wartość", $"Od {_min:0} do {_max:0} {_jednostka}", "Ustaw", "Anuluj",
            keyboard: Keyboard.Numeric, initialValue: Zapis.Liczba(_wartosc, _miejsca));
        if (t is null) return;
        Ustaw(Liczby.Czytaj(t, _min, _max, _jednostka));
    }

    sealed class Rysunek(Miarka m) : IDrawable
    {
        public void Draw(ICanvas c, RectF r)
        {
            float srodek = r.Width / 2;
            double zakres = srodek / m._naJednostke;
            Tasma.Rysuj(c, new RectF(0, 14, r.Width, r.Height - 14), v => srodek + (float)((v - m._wartosc) * m._naJednostke),
                m._wartosc - zakres, m._wartosc + zakres, m._krok, m._coIle);
            c.StrokeColor = c.FillColor = Paleta.Seria.Jasny;
            c.StrokeSize = 3;
            c.DrawLine(srodek, 8, srodek, r.Height - 30); // nie zasłania liczb
            c.FillCircle(srodek, 8, 7);
        }
    }
}

/// <summary>Taśma tylko do odczytu: gdzie jest masa teraz, najniżej i cel.</summary>
public class TasmaPodglad : GraphicsView, IDrawable
{
    readonly double _teraz, _od, _do;
    readonly List<(double wartosc, string opis)> _znaczniki;

    public TasmaPodglad(double teraz, double min, double max, double? cel)
    {
        _teraz = teraz;
        _znaczniki = new() { (min, $"najniżej {Zapis.Liczba(min)}"), (max, $"najwyżej {Zapis.Liczba(max)}") };
        if (cel is double g) _znaczniki.Insert(0, (g, $"cel {Zapis.Liczba(g)}"));
        double lo = Math.Min(min, cel ?? min), hi = Math.Max(max, cel ?? max), zapas = Math.Max(1.5, (hi - lo) * 0.12);
        _od = lo - zapas;
        _do = hi + zapas;
        HeightRequest = 104;
        Drawable = this;
        InputTransparent = true;
        SemanticProperties.SetDescription(this, $"Taśma: teraz {Zapis.Liczba(teraz)} kg, " + string.Join(", ", _znaczniki.Select(z => z.opis)));
    }

    public void Draw(ICanvas c, RectF r)
    {
        float X(double v) => (float)((v - _od) / (_do - _od)) * r.Width;
        double szer = _do - _od;
        Tasma.Rysuj(c, new RectF(0, 16, r.Width, 58), X, _od, _do, szer > 60 ? 5 : 1, szer > 60 ? 4 : szer > 30 ? 10 : szer > 12 ? 5 : 2);

        c.Font = Tasma.Napisy;
        c.FontSize = 13;
        var zajete = new List<(float a, float b)>();
        foreach (var (wartosc, opis) in _znaczniki)
        {
            float px = X(wartosc), szerokosc = c.GetStringSize(opis, Tasma.Napisy, 13).Width + 6;
            float lewo = Math.Clamp(px - szerokosc / 2, 16, r.Width - 16 - szerokosc);
            if (zajete.Any(z => lewo < z.b + 6 && lewo + szerokosc > z.a - 6)) continue;
            zajete.Add((lewo, lewo + szerokosc));
            c.StrokeColor = Paleta.Przygaszony.Teraz;
            c.StrokeSize = 1.5f;
            c.DrawLine(px, 74, px, 82);
            c.FontColor = Paleta.Przygaszony.Teraz;
            c.DrawString(opis, lewo, 83, szerokosc + 4, 20, HorizontalAlignment.Left, VerticalAlignment.Center);
        }

        float t = X(_teraz);
        c.StrokeColor = c.FillColor = Paleta.Seria.Jasny;
        c.StrokeSize = 3;
        c.DrawLine(t, 9, t, 46);
        c.FillCircle(t, 9, 7);
    }
}
