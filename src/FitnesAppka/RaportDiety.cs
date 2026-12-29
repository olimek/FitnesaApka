using FitnesAppka.Models;
using FitnesAppka.Services;
using FitnesAppka.Views;
using FitnesAppka.Wyglad;
using Path = System.IO.Path;

namespace FitnesAppka;

/// <summary>Raport PDF dla dietetyczki: dieta obok masy, z porównaniem do poprzedniego okresu.</summary>
public static class RaportDiety
{
    public static readonly (string nazwa, string tytul, int dni)[] Okresy =
    {
        ("Tydzień", "Raport tygodniowy", 7), ("Miesiąc", "Raport miesięczny", 28), ("3 miesiące", "Raport 3-miesięczny", 91),
    };

    public static (DateTime od, DateTime do_) Zakres(int nr, DateTime koniec) => (koniec.Date.AddDays(1 - Okresy[nr].dni), koniec.Date);

    public static async Task<string> UtworzAsync(int nr, DateTime koniec, bool zNotatkami)
    {
        var (od, do_) = Zakres(nr, koniec);
        var masa = Dane.Masa(await Dane.PomiaryAsync()).Where(p => p.Czas.Date <= do_).ToList();
        var dieta = await Dane.DietaAsync();
        if (!masa.Any(p => p.Czas >= od) && !dieta.Any(d => d.Dzien >= od && d.Dzien <= do_))
            throw new InvalidOperationException("W tym okresie nie ma kalorii ani ważeń. Wybierz inny.");
        var talia = Miara.Wszystkie[0].Seria(await Dane.ObwodyAsync()).Where(p => p.Czas.Date <= do_).ToList();
        var aktywnosci = await Dane.AktywnosciAsync();
        var notatki = zNotatkami ? (await Dane.NotatkiAsync()).Where(n => n.Dzien >= od && n.Dzien <= do_).Reverse().ToList() : new();

        var sciezka = Path.Combine(FileSystem.CacheDirectory, $"dieta_{Okresy[nr].dni}dni_{do_:yyyy-MM-dd}.pdf");
        Kolor.ZawszeJasny = true;
        try
        {
            using var s = new Skladacz();
            Tresc(s, nr, od, do_, masa, talia, dieta, aktywnosci, notatki);
            using var plik = File.Create(sciezka);
            s.Zapisz(plik);
        }
        finally { Kolor.ZawszeJasny = false; }
        return sciezka;
    }

    static void Tresc(Skladacz s, int nr, DateTime od, DateTime do_, List<Punkt> masa, List<Punkt> talia, List<DzienDiety> dieta, List<Aktywnosc> aktywnosci, List<Notatka> notatki)
    {
        var dzis = DateTime.Today;
        int dni = Okresy[nr].dni;
        var plan = Ustawienia.PlanKcal;
        OkresDiety D(DateTime a, DateTime b) => Dieta.Licz(dieta, a, b, dzis, plan);
        Okres O(DateTime a, DateTime b) => Okres.Licz(masa, talia, aktywnosci, a, b, dzis);
        var (d, dp) = (D(od, do_), D(od.AddDays(-dni), od.AddDays(-1)));
        var (o, op) = (O(od, do_), O(od.AddDays(-dni), od.AddDays(-1)));

        s.Tekst($"{Okresy[nr].tytul}: dieta i masa", 22, Pismo.Mocne);
        s.Tekst($"{Zapis.DataPelna(od)} – {Zapis.DataPelna(do_)}, {dni} dni", 12, kolor: Paleta.Przygaszony);
        s.Odstep(6);

        s.Naglowek("Średnie w okresie");
        var wiersze = new List<string[]>();
        void Dodaj(string nazwa, double krok, double? teraz, double? przed, Func<double, string> zapis, Func<double, string> zmiana)
        {
            if (teraz is null && przed is null) return;
            // Zmiana z wartości zaokrąglonych, żeby zgadzała się z tym, co widać obok.
            double? Z(double? v) => v is double w ? Math.Round(w / krok) * krok : null;
            wiersze.Add(new[] { nazwa, Z(przed) is double p ? zapis(p) : "–", Z(teraz) is double t ? zapis(t) : "–", Z(teraz) - Z(przed) is double r ? zmiana(r) : "–" });
        }
        Func<double, string> gramy = v => $"{v:0} g", zmianaG = v => $"{Zapis.Zmiana(v, 0)} g";
        Dodaj("Kalorie na dobę", 10, d.Kcal, dp.Kcal, v => $"{Zapis.Kcal(v)} kcal", v => $"{ZnakKcal(v)} kcal");
        Dodaj("Białko na dobę", 1, d.Bialko, dp.Bialko, gramy, zmianaG);
        Dodaj("Białko na kg masy", 0.1, d.Bialko / o.Masa, dp.Bialko / op.Masa, v => $"{Zapis.Liczba(v)} g", v => $"{Zapis.Zmiana(v)} g");
        Dodaj("Tłuszcz na dobę", 1, d.Tluszcz, dp.Tluszcz, gramy, zmianaG);
        Dodaj("Węglowodany na dobę", 1, d.Weglowodany, dp.Weglowodany, gramy, zmianaG);
        Dodaj("Błonnik na dobę", 1, d.Blonnik, dp.Blonnik, gramy, zmianaG);
        Dodaj("Masa", 0.1, o.Masa, op.Masa, v => $"{Zapis.Liczba(v)} kg", v => $"{Zapis.Zmiana(v)} kg");
        Dodaj("Talia", 0.1, o.Talia, op.Talia, v => $"{Zapis.Liczba(v)} cm", v => $"{Zapis.Zmiana(v)} cm");
        Dodaj("Kroki na dobę", 100, o.Kroki, op.Kroki, Zapis.Tysiace, v => v == 0 ? "0" : (v > 0 ? "+" : "−") + Zapis.Tysiace(Math.Abs(v)));
        Dodaj("Sen na dobę", 1, o.SenMin, op.SenMin, Zapis.Czas, v => v == 0 ? "0" : (v > 0 ? "+" : "−") + Zapis.Czas(Math.Abs(v)));
        Dodaj("Treningi na tydzień", 0.1, o.Treningi, op.Treningi, v => Zapis.Liczba(v), v => Zapis.Zmiana(v));
        s.Tabela(new[] { "", $"Poprzednie {dni} dni", "Ten okres", "Zmiana" }, new[] { 0.34f, 0.22f, 0.22f, 0.22f }, wiersze);

        s.Odstep(8);
        s.Tekst(string.Join(" ", Wnioski(d, o, masa, do_, dni, plan)), 10.5f);

        var kcal = dieta.Where(x => x.Kcal is not null && x.Dzien < dzis).Select(x => (x.Dzien, x.Kcal!.Value)).ToList();
        if (kcal.Any(k => k.Dzien >= od && k.Dzien <= do_))
        {
            s.Naglowek("Kalorie w kolejnych dniach, kcal" + (plan is double p ? $" (linia: plan {Zapis.Kcal(p)})" : ""), Skladacz.WysWykresu);
            var w = new WykresDni();
            w.Pokaz(kcal, od, do_, plan);
            s.Rysunek(w);
        }
        // Tydzień jest za krótki, żeby odróżnić zmianę masy od wahań wody.
        var odMasy = dni < 28 ? do_.AddDays(-27) : od;
        if (masa.Any(x => x.Czas >= odMasy))
        {
            s.Naglowek("Masa, kg" + (dni < 28 ? " (ostatnie 4 tygodnie)" : ""), Skladacz.WysWykresu);
            var w = new Wykres();
            w.Pokaz(masa, odMasy, do_.AddDays(1), Ustawienia.CelKg);
            w.BezWyboru();
            s.Rysunek(w);
        }

        int krok = dni == 7 ? 1 : 7;
        s.Naglowek(krok == 1 ? "Dzień po dniu" : "Tydzień po tygodniu, średnio na dobę");
        Szczegoly(s, od, do_, krok, masa, dieta, aktywnosci, D, O);

        if (notatki.Count > 0)
        {
            s.Naglowek("Notatki");
            foreach (var n in notatki) s.Tekst($"{Zapis.DataPelna(n.Dzien)}: {Notatki.Opis(n)}", 10.5f);
        }

        s.Naglowek("Skąd te liczby");
        void Uwaga(string t) => s.Tekst(t, 9.5f, kolor: Paleta.Przygaszony);
        var wOkresie = dieta.Where(x => x.Dzien >= od && x.Dzien <= do_ && x.Dzien < dzis && x.Kcal is not null).ToList();
        if (wOkresie.Count > 0)
        {
            Uwaga($"Kalorie i makroskładniki: wpisywane ręcznie, suma z dnia. Dni bez wpisu są pominięte, a nie liczone jako zero. Średnia wymaga co najmniej {Ruch.MinDni} dni.");
        }
        Uwaga("Masa pochodzi z wagi domowej, talia z pomiaru taśmą, kroki, sen i treningi z telefonu lub zegarka. Linia na wykresie masy to trend.");
        if (Dieta.Zapotrzebowanie(d, o.Tempo, dni) is not null)
            Uwaga("Zapotrzebowanie to zjedzone kalorie minus energia z tempa zmiany masy, przyjęte 7700 kcal na 1 kg. Niezapisane jedzenie zaniża ten wynik, a zmiany ilości wody go zniekształcają.");
    }

    static IEnumerable<string> Wnioski(OkresDiety d, Okres o, List<Punkt> masa, DateTime do_, int dni, double? plan)
    {
        yield return $"Dni z zapisanymi kaloriami: {d.Dni} z {dni}. Dni z ważeniem: {o.DniWazenia}.";
        if (plan is double p)
        {
            yield return $"Plan: {Zapis.Kcal(p)} kcal" + (d.Kcal is double k ? $", średnio {DietaPage.Roznica(k - p)}." : ".");
            if (d.Dni > 0) yield return $"W granicach 10% planu: {d.WPlanie} z {d.Dni} dni.";
        }
        if (d.KcalRobocze is double r && d.KcalWeekend is double w) yield return $"Dni robocze średnio {Zapis.Kcal(r)} kcal, weekendy {Zapis.Kcal(w)} kcal.";
        // W 7 dniach tempa nie da się policzyć, więc podajemy je z ostatnich 6 tygodni.
        if (dni >= 28 ? o.Tempo is double : false) yield return $"Tempo zmiany masy: {Zapis.Zmiana(o.Tempo!.Value)} kg na tydzień.";
        else if (Trend.LiczTempo(masa) is { } t && (do_ - t.Do.Date).TotalDays <= 14) yield return $"Tempo zmiany masy od {Zapis.DataPelna(t.Od)}: {Zapis.Zmiana(t.NaTydzien)} kg na tydzień.";
        if (Dieta.Zapotrzebowanie(d, o.Tempo, dni) is double z) yield return $"Szacowane zapotrzebowanie, przy którym masa stałaby w miejscu: ok. {Zapis.Kcal(Math.Round(z / 50) * 50)} kcal na dobę.";
        if (Ustawienia.CelKg is double cel) yield return $"Cel: {Zapis.Liczba(cel)} kg.";
    }

    static void Szczegoly(Skladacz s, DateTime od, DateTime do_, int krok, List<Punkt> masa, List<DzienDiety> dieta, List<Aktywnosc> aktywnosci,
        Func<DateTime, DateTime, OkresDiety> D, Func<DateTime, DateTime, Okres> O)
    {
        // Kolumny bez żadnej wartości znikają.
        var kolumny = new List<(string nazwa, List<string?> pola)>();
        void Kolumna(string nazwa, Func<DateTime, string?> pole)
        {
            var v = new List<string?>();
            for (var t = od; t <= do_; t = t.AddDays(krok)) v.Add(pole(t));
            if (v.Any(x => x is not null)) kolumny.Add((nazwa, v));
        }
        string? G(double? v) => v is double x ? $"{x:0}" : null;
        DzienDiety? Dz(DateTime t) => dieta.FirstOrDefault(x => x.Dzien == t && x.Dzien < DateTime.Today);
        Aktywnosc? Ak(DateTime t) => aktywnosci.FirstOrDefault(x => x.Dzien == t && x.Dzien < DateTime.Today);
        OkresDiety Td(DateTime t) => D(t, t.AddDays(6));
        Okres To(DateTime t) => O(t, t.AddDays(6));
        bool dzien = krok == 1;

        Kolumna("kcal", t => (dzien ? Dz(t)?.Kcal : Td(t).Kcal) is double v ? Zapis.Kcal(v) : null);
        if (!dzien) Kolumna("Dni z wpisem", t => $"{Td(t).Dni}");
        Kolumna("Białko, g", t => G(dzien ? Dz(t)?.Bialko : Td(t).Bialko));
        Kolumna("Tłuszcz, g", t => G(dzien ? Dz(t)?.Tluszcz : Td(t).Tluszcz));
        Kolumna("Węgl., g", t => G(dzien ? Dz(t)?.Weglowodany : Td(t).Weglowodany));
        Kolumna("Masa, kg", t => (dzien ? O(t, t) : To(t)).Masa is double v ? Zapis.Liczba(v) : null);
        Kolumna("Kroki", t => (dzien ? Ak(t)?.Kroki : To(t).Kroki) is double v ? Zapis.Tysiace(v) : null);
        Kolumna("Sen, h:min", t => (dzien ? Ak(t)?.SenMin : To(t).SenMin) is double v ? $"{(int)Math.Round(v) / 60}:{(int)Math.Round(v) % 60:00}" : null);
        Kolumna("Treningi", t => dzien ? Ak(t)?.Treningi?.ToString() : To(t).Treningi is double v ? $"{v:0}" : null);

        const float Pierwsza = 0.18f;
        var udzialy = new[] { Pierwsza }.Concat(kolumny.Select(_ => (1 - Pierwsza) / kolumny.Count)).ToArray();
        var wiersze = new List<string[]>();
        int i = 0;
        for (var t = od; t <= do_; t = t.AddDays(krok), i++)
            wiersze.Add(new[] { dzien ? t.ToString("ddd, d MMM", Zapis.Pl) : $"{t:d.MM} – {t.AddDays(6):d.MM}" }.Concat(kolumny.Select(k => k.pola[i] ?? "–")).ToArray());
        s.Tabela(new[] { "" }.Concat(kolumny.Select(k => k.nazwa)).ToArray(), udzialy, wiersze);
    }

    static string ZnakKcal(double v) => v == 0 ? "0" : (v > 0 ? "+" : "−") + Zapis.Kcal(Math.Abs(v));
}
