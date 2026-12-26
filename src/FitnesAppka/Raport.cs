using Android.Graphics;
using Android.Graphics.Pdf;
using Android.Text;
using FitnesAppka.Models;
using FitnesAppka.Services;
using FitnesAppka.Views;
using FitnesAppka.Wyglad;
using Microsoft.Maui.Graphics.Platform;
using Microsoft.Maui.Platform;
using Path = System.IO.Path;

namespace FitnesAppka;

/// <summary>Raport PDF w formacie A4: podsumowanie, wykresy i tabela miesięcy.</summary>
public static class Raport
{
    /// <param name="od">Początek okresu; null = od pierwszego ważenia.</param>
    /// <returns>Ścieżka pliku w pamięci podręcznej.</returns>
    public static async Task<string> UtworzAsync(DateTime? od, bool zAktywnoscia, bool zNotatkami)
    {
        var pomiary = await Dane.PomiaryAsync();
        var obwody = await Dane.ObwodyAsync();
        var aktywnosci = zAktywnoscia ? await Dane.AktywnosciAsync() : new();
        var notatki = zNotatkami ? await Dane.NotatkiAsync() : new();
        var masa = Dane.Masa(pomiary);
        var start = od ?? masa.FirstOrDefault().Czas;
        if (!masa.Any(p => p.Czas >= start)) throw new InvalidOperationException("W tym okresie nie ma ważeń. Wybierz dłuższy.");

        var sciezka = Path.Combine(FileSystem.CacheDirectory, $"raport_{DateTime.Today:yyyy-MM-dd}.pdf");
        Kolor.ZawszeJasny = true;
        try
        {
            using var s = new Skladacz();
            Tresc(s, start, masa, obwody, aktywnosci.Where(a => a.Dzien >= start.Date && a.Dzien < DateTime.Today).ToList(),
                notatki.Where(n => n.Dzien >= start.Date).Reverse().ToList());
            using var plik = File.Create(sciezka);
            s.Zapisz(plik);
        }
        finally { Kolor.ZawszeJasny = false; }
        return sciezka;
    }

    static void Tresc(Skladacz s, DateTime od, List<Punkt> cala, List<Obwod> obwody, List<Aktywnosc> aktywnosci, List<Notatka> notatki)
    {
        var teraz = DateTime.Now;
        var masa = cala.Where(p => p.Czas >= od).ToList();
        s.Tekst("Raport: masa i obwody", 22, Pismo.Mocne);
        s.Tekst($"{Zapis.DataPelna(od)} – {Zapis.DataPelna(teraz)}", 12, kolor: Paleta.Przygaszony);
        s.Odstep(14);

        // Zmiany w okresie
        var wzrost = Ustawienia.WzrostCm;
        var talia = Miara.Wszystkie[0].Seria(obwody);
        var wiersze = new List<string[]> { Zakres("Masa", masa, "kg") };
        if (wzrost is double w)
            wiersze.Add(Zakres("BMI", masa.Select(p => p with { Wartosc = p.Wartosc / Math.Pow(w / 100, 2) }).ToList(), ""));
        foreach (var m in Miara.Wszystkie)
            if (m.Seria(obwody).Where(p => p.Czas >= od).ToList() is { Count: > 0 } seria) wiersze.Add(Zakres(m.Nazwa, seria, "cm"));
        if (wzrost is double h && talia.Any(p => p.Czas >= od))
            wiersze.Add(Zakres("Talia do wzrostu", Sylwetka.SeriaTaliaWzrost(obwody, h).Where(p => p.Czas >= od).ToList(), "", 2));
        if (wzrost is double h2 && Ustawienia.Plec is Plec plec
            && Sylwetka.SeriaTluszczu(obwody, plec, h2).Where(p => p.Czas >= od).ToList() is { Count: > 0 } tluszcz)
            wiersze.Add(Zakres("Tłuszcz z obwodów (szacunek)", tluszcz, "%"));
        s.Naglowek("Zmiany w okresie");
        s.Tabela(new[] { "", "Początek", "Koniec", "Zmiana" }, new[] { 0.32f, 0.25f, 0.25f, 0.18f }, wiersze);

        var tempo = Trend.LiczTempo(cala);
        var zdania = new List<string> { $"Ważenia w okresie: {masa.Count}." };
        if (tempo is not null && tempo.Do >= od)
            zdania.Add($"Tempo od {Zapis.DataPelna(tempo.Od)} do {Zapis.DataPelna(tempo.Do)}: {Zapis.Zmiana(tempo.NaTydzien)} kg na tydzień.");
        if (Zastoj.Licz(cala) is { } zastoj && (teraz - zastoj.Do).TotalDays <= 14) zdania.Add($"Masa bez istotnych zmian od {Zapis.DataPelna(zastoj.Od)}.");
        if (Ustawienia.CelKg is double cel) zdania.Add($"Cel: {Zapis.Liczba(cel)} kg.");
        s.Odstep(8);
        s.Tekst(string.Join(" ", zdania), 10.5f);

        s.Naglowek("Masa, kg");
        s.Wykres(new Wykres(), cala, od, teraz, Ustawienia.CelKg);
        if (talia.Any(p => p.Czas >= od))
        {
            s.Naglowek("Talia, cm");
            s.Wykres(new Wykres(), talia, od, teraz, null);
        }

        // Miesiące od najnowszego
        var sklady = Dane.Sklady(obwody, cala);
        string Zm(double? v) => v is double x ? Zapis.Zmiana(x) : "–";
        var miesiace = new List<string[]>();
        for (var m = new DateTime(teraz.Year, teraz.Month, 1); m >= new DateTime(od.Year, od.Month, 1); m = m.AddMonths(-1))
        {
            var wMiesiacu = cala.Where(p => p.Czas >= m && p.Czas < m.AddMonths(1)).ToList();
            var t = ZmianaMiesiaca.Licz(talia, m, MiesiacPage.WsteczObwody);
            if (wMiesiacu.Count == 0 && t is null) continue;
            var sk = ZmianaSkladu.Licz(sklady, m);
            miesiace.Add(new[]
            {
                m.ToString("MMMM yyyy", Zapis.Pl), wMiesiacu.Count > 0 ? Zapis.Liczba(wMiesiacu[^1].Wartosc) : "–",
                Zm(ZmianaMiesiaca.Licz(cala, m, MiesiacPage.WsteczMasa)?.Zmiana), Zm(t?.Zmiana), Zm(sk?.Tluszcz), Zm(sk?.Reszta),
            });
        }
        s.Naglowek("Miesiące");
        s.Tabela(new[] { "", "Masa na koniec, kg", "Zmiana masy, kg", "Zmiana talii, cm", "Tłuszcz, kg", "Reszta, kg" },
            new[] { 0.23f, 0.18f, 0.17f, 0.16f, 0.13f, 0.13f }, miesiace);

        if (aktywnosci.Count > 0)
        {
            var a = new List<string[]>();
            if (aktywnosci.Average(x => x.Kroki) is double k) a.Add(new[] { "Kroki na dobę, średnio", Zapis.Tysiace(k) });
            if (aktywnosci.Average(x => x.SenMin) is double sen) a.Add(new[] { "Sen na dobę, średnio", Zapis.Czas(sen) });
            if (aktywnosci.Sum(x => x.Treningi ?? 0) is > 0 and var ile)
                a.Add(new[] { "Treningi", $"{ile}, łącznie {Zapis.Czas(aktywnosci.Sum(x => x.TreningMin ?? 0))}" });
            if (a.Count > 0)
            {
                s.Naglowek("Aktywność");
                s.Tabela(null, new[] { 0.5f, 0.5f }, a);
            }
        }
        if (notatki.Count > 0)
        {
            s.Naglowek("Notatki");
            foreach (var n in notatki) s.Tekst($"{Zapis.DataPelna(n.Dzien)}: {Notatki.Opis(n)}", 10.5f);
        }

        s.Naglowek("Skąd te liczby");
        s.Tekst("Masa pochodzi z wagi domowej, obwody z pomiaru taśmą. Linia na wykresie to trend; urywa się po 30 dniach bez pomiaru.", 9.5f, kolor: Paleta.Przygaszony);
        s.Tekst("Tłuszcz z obwodów to szacunek metodą US Navy (Hodgdon i Beckett 1984) o typowym błędzie ok. 3,5–3,7 pkt proc. " +
                "Reszta to masa bez tłuszczu: mięśnie, woda i kości.", 9.5f, kolor: Paleta.Przygaszony);
    }

    static string[] Zakres(string nazwa, List<Punkt> p, string jednostka, int miejsca = 1)
    {
        string W(Punkt x) => $"{Zapis.Liczba(x.Wartosc, miejsca)} {jednostka}".Trim() + $" ({x.Czas:d.MM.yyyy})";
        return new[] { nazwa, W(p[0]), p.Count > 1 ? W(p[^1]) : "–", p.Count > 1 ? $"{Zapis.Zmiana(p[^1].Wartosc - p[0].Wartosc, miejsca)} {(jednostka == "%" ? "pkt proc." : jednostka)}".Trim() : "–" };
    }

    /// <summary>Układa elementy od góry do dołu i sam przechodzi na następną stronę.</summary>
    sealed class Skladacz : IDisposable
    {
        const int Szer = 595, Wys = 842; // A4 w punktach
        const float Margines = 40, Dol = 48, Tresc = Szer - 2 * Margines;
        const float WysWykresu = 145, WysNaglowka = 40;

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
        public void Naglowek(string t)
        {
            float pod = t.StartsWith("Masa,") || t.StartsWith("Talia,") ? WysWykresu : 60;
            Miejsce(WysNaglowka + pod);
            _y += 16;
            Tekst(t, 13, Pismo.Mocne);
            _y += 3;
        }

        public void Wykres(Wykres w, List<Punkt> seria, DateTime od, DateTime do_, double? cel)
        {
            Miejsce(WysWykresu);
            w.Pokaz(seria, od, do_, cel);
            w.BezWyboru();
            // Rysunek jest zaprojektowany na ekran; na papierze zmniejszamy go razem z napisami.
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
}
