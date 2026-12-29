using FitnesAppka.Services;

namespace FitnesAppka.Wyglad;

/// <summary>Kalorie dzień po dniu. Brak słupka = brak wpisu, a nie zero. Linia przerywana to plan.</summary>
public class WykresDni : GraphicsView, IDrawable
{
    readonly Dictionary<DateTime, double> _dni = new();
    DateTime _od, _do;
    double? _plan;
    DateTime? _wybrany;
    float _szerokosc;

    const float Lewy = 48, Prawy = 6, Gora = 12, Dol = 28;

    public event Action<DateTime>? Wybrano;

    public WykresDni()
    {
        Drawable = this;
        StartInteraction += (_, e) => Wskaz(e.Touches[0].X);
        DragInteraction += (_, e) => Wskaz(e.Touches[0].X);
    }

    /// <param name="do_">Ostatni dzień, włącznie.</param>
    public void Pokaz(IEnumerable<(DateTime dzien, double kcal)> dni, DateTime od, DateTime do_, double? plan)
    {
        (_od, _do, _plan, _wybrany) = (od.Date, do_.Date, plan, null);
        _dni.Clear();
        foreach (var (d, k) in dni)
            if (d.Date >= _od && d.Date <= _do) _dni[d.Date] = k;
        Invalidate();
    }

    int Ile => (_do - _od).Days + 1;

    void Wskaz(float x)
    {
        var d = _od.AddDays(Math.Clamp((int)((x - Lewy) / (_szerokosc - Lewy - Prawy) * Ile), 0, Ile - 1));
        if (d == _wybrany) return;
        _wybrany = d;
        Invalidate();
        Wybrano?.Invoke(d);
    }

    public void Draw(ICanvas c, RectF r)
    {
        _szerokosc = r.Width;
        if (_dni.Count == 0) return;
        float szer = (r.Width - Lewy - Prawy) / Ile, dno = r.Height - Dol;
        var os = Osie.Liczby(0, Math.Max(_dni.Values.Max(), _plan ?? 0), 4);
        float Y(double v) => Gora + (float)((os[^1] - v) / os[^1]) * (dno - Gora);
        float X(DateTime d) => Lewy + (d - _od).Days * szer;

        c.Font = Tasma.Napisy;
        c.FontSize = 13;
        if (_wybrany is DateTime w)
        {
            c.FillColor = Paleta.AkcjaTlo.Teraz;
            c.FillRoundedRectangle(X(w), Gora, szer, dno - Gora, Math.Min(4, szer / 2));
        }
        c.StrokeColor = Paleta.Linia.Teraz;
        c.StrokeSize = 1;
        c.FontColor = Paleta.Przygaszony.Teraz;
        foreach (var v in os)
        {
            c.DrawLine(Lewy, Y(v), r.Width - Prawy, Y(v));
            c.DrawString(Zapis.Kcal(v), 0, Y(v) - 10, Lewy - 8, 20, HorizontalAlignment.Right, VerticalAlignment.Center);
        }
        foreach (var d in Osie.Daty(_od, _do))
        {
            float x = X(d) + szer / 2;
            c.DrawString(d.ToString("d MMM", Zapis.Pl), Math.Clamp(x - 40, 0, r.Width - 80), dno + 6, 80, 20,
                x - 40 > r.Width - 80 ? HorizontalAlignment.Right : HorizontalAlignment.Center, VerticalAlignment.Center);
        }

        c.FillColor = Paleta.Seria.Teraz;
        float odstep = szer > 5 ? 2 : 0.6f, grubosc = Math.Min(szer - odstep, 36);
        foreach (var (d, k) in _dni)
        {
            float h = dno - Y(k), p = Math.Min(Math.Min(4, grubosc / 2), h);
            c.FillRoundedRectangle(X(d) + (szer - grubosc) / 2, dno - h, grubosc, h, p, p, 0, 0);
        }

        if (_plan is double plan)
        {
            c.StrokeColor = Paleta.Atrament.Teraz;
            c.StrokeSize = 1.5f;
            c.StrokeDashPattern = new float[] { 4, 4 };
            c.DrawLine(Lewy, Y(plan), r.Width - Prawy, Y(plan));
            c.StrokeDashPattern = null;
        }
    }
}
