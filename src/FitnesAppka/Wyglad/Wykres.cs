using FitnesAppka.Services;

namespace FitnesAppka.Wyglad;

/// <summary>Punkty = pomiary, linia = trend. Linia urywa się na przerwach dłuższych niż 30 dni.</summary>
public class Wykres : GraphicsView, IDrawable
{
    List<Punkt> _punkty = new();
    List<List<Punkt>> _linie = new();
    DateTime _od, _do;
    double? _cel;
    int _wybrany = -1;

    const float Lewy = 40, Prawy = 14, Gora = 12, Dol = 28;

    /// <summary>Punkt pod palcem.</summary>
    public event Action<Punkt>? Wybrano;

    public Wykres()
    {
        Drawable = this;
        StartInteraction += (_, e) => Wskaz(e.Touches[0]);
        DragInteraction += (_, e) => Wskaz(e.Touches[0]);
    }

    /// <param name="wszystkie">Cała seria: trend liczymy z całości, żeby nie zmieniał się przy zmianie zakresu.</param>
    public void Pokaz(List<Punkt> wszystkie, DateTime od, DateTime do_, double? cel)
    {
        (_od, _do, _cel) = (od, do_, cel);
        _punkty = wszystkie.Where(p => p.Czas >= od).OrderBy(p => p.Czas).ToList();
        _linie = Trend.Okresy(wszystkie).Select(o => Trend.Linia(o).Where(p => p.Czas >= od).ToList()).Where(l => l.Count > 1).ToList();
        _wybrany = _punkty.Count - 1;
        Invalidate();
    }

    public bool MaTrend => _linie.Count > 0;
    public int Przerwy => Math.Max(0, Trend.Okresy(_punkty).Count - 1);

    float X(DateTime t) => Lewy + (float)((t - _od).TotalDays / Math.Max(1, (_do - _od).TotalDays)) * ((float)Width - Lewy - Prawy);

    void Wskaz(PointF palec)
    {
        if (_punkty.Count == 0) return;
        int nr = Enumerable.Range(0, _punkty.Count).MinBy(i => Math.Abs(X(_punkty[i].Czas) - palec.X));
        if (nr == _wybrany) return;
        _wybrany = nr;
        Invalidate();
        Wybrano?.Invoke(_punkty[nr]);
    }

    public void Draw(ICanvas c, RectF r)
    {
        if (_punkty.Count == 0) return;
        var wartosci = _punkty.Select(p => p.Wartosc).Concat(_linie.SelectMany(l => l.Select(p => p.Wartosc))).ToList();
        double min = wartosci.Min(), max = wartosci.Max();
        // Cel pokazujemy, gdy jest blisko; daleki ścisnąłby wykres do kreski.
        bool celWidoczny = _cel is double g && g > min - (max - min + 2) && g < max + (max - min + 2);
        if (celWidoczny) { min = Math.Min(min, _cel!.Value); max = Math.Max(max, _cel!.Value); }
        var os = Osie.Liczby(min, max);
        (min, max) = (os[0], os[^1]);
        float Y(double v) => Gora + (float)((max - v) / (max - min)) * (r.Height - Gora - Dol);

        c.Font = Tasma.Napisy;
        c.FontSize = 13;
        c.FontColor = Paleta.Przygaszony.Teraz;
        c.StrokeColor = Paleta.Linia.Teraz;
        c.StrokeSize = 1;
        int miejsca = os.All(v => Math.Abs(v - Math.Round(v)) < 1e-6) ? 0 : 1;
        foreach (var v in os)
        {
            c.DrawLine(Lewy, Y(v), r.Width - Prawy, Y(v));
            c.DrawString(Zapis.Liczba(v, miejsca), 0, Y(v) - 10, Lewy - 8, 20, HorizontalAlignment.Right, VerticalAlignment.Center);
        }
        bool dlugi = (_do - _od).TotalDays > 62, lata = false;
        foreach (var d in Osie.Daty(_od, _do))
        {
            float x = X(d);
            c.DrawLine(x, r.Height - Dol, x, r.Height - Dol + 5);
            // Rok przy pierwszej etykiecie i przy styczniu.
            var opis = !dlugi ? d.ToString("d MMM", Zapis.Pl) : d.ToString(!lata || d.Month == 1 ? "MMM yyyy" : "MMM", Zapis.Pl);
            lata = true;
            c.DrawString(opis, Math.Clamp(x - 40, 0, r.Width - 80), r.Height - Dol + 6, 80, 20,
                x - 40 > r.Width - 80 ? HorizontalAlignment.Right : HorizontalAlignment.Center, VerticalAlignment.Center);
        }

        if (celWidoczny)
        {
            float y = Y(_cel!.Value);
            c.StrokeColor = Paleta.Atrament.Teraz;
            c.StrokeSize = 1.5f;
            c.StrokeDashPattern = new float[] { 4, 4 };
            c.DrawLine(Lewy, y, r.Width - Prawy, y);
            c.StrokeDashPattern = null;
            c.FontColor = Paleta.Atrament.Teraz;
            c.DrawString($"cel {Zapis.Liczba(_cel.Value)}", Lewy + 4, y - 20, 90, 18, HorizontalAlignment.Left, VerticalAlignment.Center);
        }

        var seria = Paleta.Seria.Teraz;
        if (_wybrany >= 0)
        {
            c.StrokeColor = Paleta.Przygaszony.Teraz;
            c.StrokeSize = 1;
            float x = X(_punkty[_wybrany].Czas);
            c.DrawLine(x, Gora, x, r.Height - Dol);
        }
        bool jestTrend = _linie.Count > 0;
        c.FillColor = seria.WithAlpha(jestTrend ? 0.55f : 1f);
        foreach (var p in _punkty) c.FillCircle(X(p.Czas), Y(p.Wartosc), 4);

        c.StrokeColor = seria;
        c.StrokeSize = 2.5f;
        c.StrokeLineCap = LineCap.Round;
        c.StrokeLineJoin = LineJoin.Round;
        foreach (var l in _linie)
        {
            var sciezka = new PathF();
            sciezka.MoveTo(X(l[0].Czas), Y(l[0].Wartosc));
            foreach (var p in l.Skip(1)) sciezka.LineTo(X(p.Czas), Y(p.Wartosc));
            c.DrawPath(sciezka);
        }

        if (_wybrany >= 0)
        {
            var p = _punkty[_wybrany];
            c.FillColor = Paleta.Tlo.Teraz;
            c.FillCircle(X(p.Czas), Y(p.Wartosc), 8);
            c.FillColor = seria;
            c.FillCircle(X(p.Czas), Y(p.Wartosc), 6);
        }
    }
}
