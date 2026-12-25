using FitnesAppka.Services;
using Microsoft.EntityFrameworkCore;

namespace FitnesAppka.Views;

/// <summary>Wykres masy lub obwodu z linią trendu, zakresy 30/90/365 dni.</summary>
public class WykresyPage : ContentPage
{
    static readonly string[] Serie = { "Masa [kg]", "Talia [cm]", "Klatka [cm]", "Biodra [cm]", "Ramię [cm]", "Udo [cm]", "Łydka [cm]" };

    readonly Picker _seria = new() { ItemsSource = Serie, SelectedIndex = 0, Title = "Seria" };
    readonly Wykres _wykres = new();
    readonly GraphicsView _widok;
    readonly Label _opis = Ui.Tekst("", 12);
    int _dni = 365;

    public WykresyPage()
    {
        Title = "Wykresy";
        _widok = new GraphicsView { Drawable = _wykres };
        _seria.SelectedIndexChanged += async (_, _) => await OdswiezAsync();

        Button Zakres(string t, int dni) => Ui.Przycisk(t, async () => { _dni = dni; await OdswiezAsync(); });

        var siatka = new Grid
        {
            Padding = 16,
            RowDefinitions = { new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) },
        };
        siatka.Add(_seria, 0, 0);
        siatka.Add(Ui.Rzad(Zakres("30 dni", 30), Zakres("90 dni", 90), Zakres("365 dni", 365), Zakres("Wszystko", 0)), 0, 1);
        siatka.Add(_widok, 0, 2);
        siatka.Add(_opis, 0, 3);
        Content = siatka;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await OdswiezAsync();
    }

    async Task OdswiezAsync()
    {
        using var db = Miejsca.Baza();
        List<(DateTime, double)> dane;
        if (_seria.SelectedIndex <= 0)
            dane = (await db.Pomiary.AsNoTracking().ToListAsync()).Select(p => (p.Czas, p.MasaKg)).ToList();
        else
            dane = (await db.Obwody.AsNoTracking().ToListAsync())
                .Select(o => (o.Czas, w: _seria.SelectedIndex switch
                {
                    1 => o.Talia, 2 => o.Klatka, 3 => o.Biodra, 4 => o.Ramie, 5 => o.Udo, _ => o.Lydka,
                }))
                .Where(x => x.w is not null).Select(x => (x.Czas, x.w!.Value)).ToList();

        var od = _dni == 0 ? DateTime.MinValue : DateTime.Now.AddDays(-_dni);
        _wykres.Punkty = dane.Where(d => d.Item1 >= od).OrderBy(d => d.Item1).ToList();
        _wykres.Srednia = Trend.Srednia7(_wykres.Punkty);
        _widok.Invalidate();

        var zakres = _dni == 0 ? "wszystko" : $"{_dni} dni";
        var p = _wykres.Punkty;
        var tydzien = p.Count < 2 ? null : Trend.Regresja(p.Select(x => ((x.czas - p[0].czas).TotalDays, x.wartosc)).ToList());
        _opis.Text = $"Zakres: {zakres}, punktów: {p.Count}." +
                     (tydzien is null ? "" : $" Trend: {tydzien.Value.a * 7:+0.00;-0.00;0.00} na tydzień (linia przerywana).") +
                     (_wykres.Srednia.Count > 0 ? " Linia ciągła: średnia 7 dni." : "");
    }

    /// <summary>Rysuje punkty, trend i średnią. Oś czasu jest proporcjonalna do dat.</summary>
    class Wykres : IDrawable
    {
        public List<(DateTime czas, double wartosc)> Punkty = new();
        public List<(DateTime czas, double wartosc)> Srednia = new();

        public void Draw(ICanvas c, RectF r)
        {
            var kolor = Application.Current?.RequestedTheme == AppTheme.Dark ? Colors.White : Colors.Black;
            c.FontColor = kolor;
            c.FontSize = 11;
            if (Punkty.Count == 0)
            {
                c.DrawString("Brak danych w tym zakresie", r, HorizontalAlignment.Center, VerticalAlignment.Center);
                return;
            }

            const float lewy = 40, dol = 20, gora = 10, prawy = 10;
            double min = Punkty.Min(p => p.wartosc), max = Punkty.Max(p => p.wartosc);
            double zapas = Math.Max(0.5, (max - min) * 0.1);
            min -= zapas; max += zapas;
            var t0 = Punkty[0].czas;
            double dni = Math.Max(1, (Punkty[^1].czas - t0).TotalDays);

            float X(DateTime t) => lewy + (float)((t - t0).TotalDays / dni) * (r.Width - lewy - prawy);
            float Y(double v) => gora + (float)((max - v) / (max - min)) * (r.Height - gora - dol);

            c.StrokeColor = Colors.Gray.WithAlpha(0.4f);
            c.StrokeSize = 1;
            for (int i = 0; i <= 4; i++)
            {
                var v = min + (max - min) * i / 4;
                c.DrawLine(lewy, Y(v), r.Width - prawy, Y(v));
                c.DrawString(v.ToString("0.0"), 0, Y(v) - 8, lewy - 4, 16, HorizontalAlignment.Right, VerticalAlignment.Center);
            }
            c.DrawString(t0.ToString("dd.MM.yy"), lewy, r.Height - 16, 80, 16, HorizontalAlignment.Left, VerticalAlignment.Center);
            c.DrawString(Punkty[^1].czas.ToString("dd.MM.yy"), r.Width - 90, r.Height - 16, 80, 16, HorizontalAlignment.Right, VerticalAlignment.Center);

            c.FillColor = Color.FromArgb("#2E9E87");
            foreach (var p in Punkty)
                c.FillCircle(X(p.czas), Y(p.wartosc), 3.5f);

            c.StrokeColor = Color.FromArgb("#2E9E87");
            c.StrokeSize = 2;
            for (int i = 1; i < Srednia.Count; i++)
                c.DrawLine(X(Srednia[i - 1].czas), Y(Srednia[i - 1].wartosc), X(Srednia[i].czas), Y(Srednia[i].wartosc));

            var prosta = Trend.Regresja(Punkty.Select(p => ((p.czas - t0).TotalDays, p.wartosc)).ToList());
            if (prosta is null) return;
            var (a, b) = prosta.Value;
            c.StrokeColor = Color.FromArgb("#E0803A");
            c.StrokeDashPattern = new float[] { 6, 4 };
            c.SaveState();
            c.ClipRectangle(lewy, gora, r.Width - lewy - prawy, r.Height - gora - dol);
            c.DrawLine(X(t0), Y(b), X(Punkty[^1].czas), Y(a * dni + b));
            c.RestoreState();
            c.StrokeDashPattern = null;
        }
    }
}
