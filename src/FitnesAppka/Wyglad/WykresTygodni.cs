using FitnesAppka.Services;

namespace FitnesAppka.Wyglad;

/// <summary>Dwa wykresy na wspólnej osi czasu: u góry masa, pod nią tygodniowe słupki aktywności. Każdy ma własną skalę.</summary>
public class WykresTygodni : GraphicsView, IDrawable
{
    List<Tydzien> _tygodnie = new();
    List<Punkt> _masa = new();
    List<List<Punkt>> _linie = new();
    string _podpis = "";
    int _wybrany = -1;

    const float Lewy = 40, Prawy = 6, Dol = 26, Tytul = 24;

    public event Action<Tydzien>? Wybrano;

    public WykresTygodni()
    {
        Drawable = this;
        HeightRequest = 340;
        StartInteraction += (_, e) => Wskaz(e.Touches[0].X);
        DragInteraction += (_, e) => Wskaz(e.Touches[0].X);
    }

    /// <param name="podpis">Co pokazują słupki i w jakiej jednostce.</param>
    public void Pokaz(List<Tydzien> tygodnie, List<Punkt> masa, string podpis)
    {
        (_tygodnie, _podpis, _wybrany) = (tygodnie, podpis, -1);
        var od = tygodnie[0].Od;
        _masa = masa.Where(p => p.Czas >= od).ToList();
        _linie = Trend.Okresy(masa).Select(o => Trend.Linia(o).Where(p => p.Czas >= od).ToList()).Where(l => l.Count > 1).ToList();
        Invalidate();
    }

    void Wskaz(float x)
    {
        if (_tygodnie.Count == 0) return;
        int nr = Math.Clamp((int)((x - Lewy) / ((float)Width - Lewy - Prawy) * _tygodnie.Count), 0, _tygodnie.Count - 1);
        if (nr == _wybrany) return;
        _wybrany = nr;
        Invalidate();
        Wybrano?.Invoke(_tygodnie[nr]);
    }

    public void Draw(ICanvas c, RectF r)
    {
        if (_tygodnie.Count == 0) return;
        float szer = (r.Width - Lewy - Prawy) / _tygodnie.Count;
        var od = _tygodnie[0].Od;
        float X(DateTime t) => Lewy + (float)((t - od).TotalDays / 7) * szer;
        float srodek = (r.Height - Dol) * 0.52f;
        c.Font = Tasma.Napisy;
        c.FontSize = 13;

        if (_wybrany >= 0)
        {
            c.FillColor = Paleta.AkcjaTlo.Teraz;
            c.FillRoundedRectangle(Lewy + _wybrany * szer, 0, szer, r.Height - Dol, 4);
        }

        void Os(List<double> os, Func<double, float> y)
        {
            int miejsca = os.All(v => Math.Abs(v - Math.Round(v)) < 1e-6) ? 0 : 1;
            c.StrokeColor = Paleta.Linia.Teraz;
            c.StrokeSize = 1;
            c.FontColor = Paleta.Przygaszony.Teraz;
            foreach (var v in os)
            {
                c.DrawLine(Lewy, y(v), r.Width - Prawy, y(v));
                c.DrawString(Zapis.Liczba(v, miejsca), 0, y(v) - 10, Lewy - 8, 20, HorizontalAlignment.Right, VerticalAlignment.Center);
            }
        }
        void Naglowek(string t, float y)
        {
            c.FontColor = Paleta.Atrament.Teraz;
            c.DrawString(t, Lewy, y, r.Width - Lewy, 20, HorizontalAlignment.Left, VerticalAlignment.Center);
        }

        var seria = Paleta.Seria.Teraz;
        Naglowek("Masa, kg", 0);
        var wartosci = _masa.Select(p => p.Wartosc).Concat(_linie.SelectMany(l => l.Select(p => p.Wartosc))).ToList();
        if (wartosci.Count > 0)
        {
            var os = Osie.Liczby(wartosci.Min(), wartosci.Max(), 3);
            float gora = Tytul + 8, dol = srodek - 14;
            float Y(double v) => gora + (float)((os[^1] - v) / (os[^1] - os[0])) * (dol - gora);
            Os(os, Y);
            c.FillColor = seria.WithAlpha(0.55f);
            foreach (var p in _masa) c.FillCircle(X(p.Czas), Y(p.Wartosc), 3.5f);
            c.StrokeColor = seria;
            c.StrokeSize = 2.5f;
            c.StrokeLineCap = LineCap.Round;
            c.StrokeLineJoin = LineJoin.Round;
            foreach (var l in _linie)
            {
                var s = new PathF();
                s.MoveTo(X(l[0].Czas), Y(l[0].Wartosc));
                foreach (var p in l.Skip(1)) s.LineTo(X(p.Czas), Y(p.Wartosc));
                c.DrawPath(s);
            }
        }
        else
        {
            c.FontColor = Paleta.Przygaszony.Teraz;
            c.DrawString("Brak ważeń w tym okresie", Lewy, Tytul, r.Width - Lewy, srodek - Tytul, HorizontalAlignment.Center, VerticalAlignment.Center);
        }

        Naglowek(_podpis, srodek);
        var slupki = _tygodnie.Where(t => t.Srednia is not null).ToList();
        if (slupki.Count > 0)
        {
            var os = Osie.Liczby(0, slupki.Max(t => t.Srednia!.Value), 3);
            float gora = srodek + Tytul + 8, dol = r.Height - Dol;
            float Y(double v) => gora + (float)((os[^1] - v) / os[^1]) * (dol - gora);
            Os(os, Y);
            c.FillColor = seria;
            for (int i = 0; i < _tygodnie.Count; i++)
                if (_tygodnie[i].Srednia is > 0 and double v)
                {
                    float h = dol - Y(v), p = Math.Min(4, h);
                    c.FillRoundedRectangle(Lewy + i * szer + 1, dol - h, szer - 2, h, p, p, 0, 0);
                }
        }

        c.FontColor = Paleta.Przygaszony.Teraz;
        foreach (var d in Osie.Daty(od, _tygodnie[^1].Od.AddDays(7), 4))
        {
            float x = X(d);
            c.DrawString(d.ToString("d MMM", Zapis.Pl), Math.Clamp(x - 40, 0, r.Width - 80), r.Height - Dol + 5, 80, 20,
                x - 40 > r.Width - 80 ? HorizontalAlignment.Right : HorizontalAlignment.Center, VerticalAlignment.Center);
        }
    }
}
