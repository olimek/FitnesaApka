using Android.Graphics;
using Android.Graphics.Pdf;
using Android.Text;
using FitnesAppka.Wyglad;
using Microsoft.Maui.Graphics.Platform;
using Microsoft.Maui.Platform;

namespace FitnesAppka;

/// <summary>Układa elementy od góry do dołu i sam przechodzi na następną stronę.</summary>
sealed class Skladacz : IDisposable
{
    const int Szer = 595, Wys = 842; // A4 w punktach
    const float Margines = 40, Dol = 48, Tresc = Szer - 2 * Margines;
    const float WysNaglowka = 40;
    public const float WysWykresu = 145;

    readonly PdfDocument _pdf = new();
    readonly Dictionary<string, Typeface> _kroje = new();
    PdfDocument.Page? _strona;
    Canvas _c = null!;
    float _y;
    int _nr;

    public Skladacz() => Nowa();

    void Nowa()
    {
        Zamknij();
        _strona = _pdf.StartPage(new PdfDocument.PageInfo.Builder(Szer, Wys, ++_nr).Create())!;
        _c = _strona.Canvas!;
        _y = Margines;
    }

    void Zamknij()
    {
        if (_strona is null) return;
        using var p = Pedzel(9, Pismo.Zwykle, Paleta.Przygaszony);
        _c.DrawText($"FitnesAppka, {Zapis.DataPelna(DateTime.Today)}, strona {_nr}", Margines, Wys - 24, p);
        _pdf.FinishPage(_strona);
        _strona = null;
    }

    void Miejsce(float h) { if (_y + h > Wys - Dol) Nowa(); }

    TextPaint Pedzel(float rozmiar, string pismo, Kolor kolor)
    {
        if (!_kroje.TryGetValue(pismo, out var kroj))
        {
            var plik = pismo switch { Pismo.Srednie => "Barlow-Medium.ttf", Pismo.Mocne => "Barlow-SemiBold.ttf", _ => "Barlow-Regular.ttf" };
            _kroje[pismo] = kroj = Typeface.CreateFromAsset(Android.App.Application.Context.Assets, plik)!;
        }
        var p = new TextPaint(PaintFlags.AntiAlias | PaintFlags.SubpixelText) { TextSize = rozmiar, Color = kolor.Teraz.ToPlatform() };
        p.SetTypeface(kroj);
        return p;
    }

    static StaticLayout Uklad(string t, TextPaint p, float szer, Android.Text.Layout.Alignment wyrownanie) =>
        StaticLayout.Builder.Obtain(t, 0, t.Length, p, (int)szer)!.SetAlignment(wyrownanie)!.SetLineSpacing(0, 1.1f)!.Build()!;

    void Rysuj(StaticLayout u, float x, float y)
    {
        _c.Save();
        _c.Translate(x, y);
        u.Draw(_c);
        _c.Restore();
    }

    public void Odstep(float h) => _y += h;

    public void Tekst(string t, float rozmiar, string pismo = Pismo.Zwykle, Kolor? kolor = null)
    {
        using var p = Pedzel(rozmiar, pismo, kolor ?? Paleta.Atrament);
        var u = Uklad(t, p, Tresc, Android.Text.Layout.Alignment.AlignNormal!);
        Miejsce(u.Height);
        Rysuj(u, Margines, _y);
        _y += u.Height + 3;
    }

    /// <summary>Nagłówek nie zostaje sam na końcu strony: liczy też miejsce na początek tego, co pod nim.</summary>
    public void Naglowek(string t, float pod = 60)
    {
        Miejsce(WysNaglowka + pod);
        _y += 16;
        Tekst(t, 13, Pismo.Mocne);
        _y += 3;
    }

    /// <summary>Wykres z ekranu. Na papierze zmniejszamy go razem z napisami.</summary>
    public void Rysunek(IDrawable w)
    {
        Miejsce(WysWykresu);
        const float Skala = 0.72f;
        _c.Save();
        _c.Translate(Margines, _y);
        _c.Scale(Skala, Skala);
        using (var plotno = new PlatformCanvas(Android.App.Application.Context) { Canvas = _c })
            w.Draw(plotno, new Microsoft.Maui.Graphics.RectF(0, 0, Tresc / Skala, WysWykresu / Skala));
        _c.Restore();
        _y += WysWykresu;
    }

    public void Tabela(string[]? naglowki, float[] udzialy, List<string[]> wiersze)
    {
        void Wiersz(string[] pola, bool naglowek)
        {
            using var p = Pedzel(naglowek ? 9 : 10.5f, naglowek ? Pismo.Srednie : Pismo.Zwykle, naglowek ? Paleta.Przygaszony : Paleta.Atrament);
            // Pierwsza kolumna do lewej, liczby do prawej.
            var u = pola.Select((t, i) => Uklad(t, p, udzialy[i] * Tresc - (i == 0 ? 0 : 6),
                i == 0 ? Android.Text.Layout.Alignment.AlignNormal! : Android.Text.Layout.Alignment.AlignOpposite!)).ToList();
            float h = u.Max(x => x.Height) + 5;
            if (_y + h > Wys - Dol)
            {
                Nowa();
                if (!naglowek && naglowki is not null) Wiersz(naglowki, true);
            }
            float x = Margines;
            for (int i = 0; i < u.Count; i++)
            {
                Rysuj(u[i], x + (i == 0 ? 0 : 6), _y + 2.5f + (naglowek ? h - 5 - u[i].Height : 0));
                x += udzialy[i] * Tresc;
            }
            _y += h;
            using var linia = new Android.Graphics.Paint { Color = Paleta.Linia.Teraz.ToPlatform(), StrokeWidth = 0.7f };
            _c.DrawLine(Margines, _y, Szer - Margines, _y, linia);
        }
        if (naglowki is not null) Wiersz(naglowki, true);
        foreach (var w in wiersze) Wiersz(w, false);
    }

    public void Zapisz(Stream plik)
    {
        Zamknij();
        _pdf.WriteTo(plik);
    }

    public void Dispose()
    {
        _pdf.Close();
        _pdf.Dispose();
    }
}
