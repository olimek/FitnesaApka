using System.IO.Compression;
using FitnesAppka.Data;
using FitnesAppka.Models;
using FitnesAppka.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

namespace FitnesAppka.Tests;

/// <summary>Funkcje z wersji 1.3. Wszystkie dane są zmyślone.</summary>
public sealed class Wersja13Tests : IDisposable
{
    readonly string _katalog = Directory.CreateTempSubdirectory("fit").FullName;

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(_katalog, recursive: true);
    }

    static readonly DateTime T0 = new(2030, 1, 7, 8, 0, 0); // poniedziałek
    static Punkt P(double dzien, double v) => new(T0.AddDays(dzien), v);

    [Fact]
    public async Task Migracja_z_1_2_zachowuje_dane()
    {
        using var db = new AppDb(Path.Combine(_katalog, "stara.db3"));
        await db.GetService<IMigrator>().MigrateAsync("Poczatek");
        await db.Database.ExecuteSqlRawAsync("INSERT INTO Obwody (Czas, Talia) VALUES ('2030-01-01 08:00:00', 90.5)");
        await db.Database.ExecuteSqlRawAsync("INSERT INTO Pomiary (Czas, MasaKg, Zrodlo) VALUES ('2030-01-01 08:00:00', 80, 'HC')");
        await db.Database.MigrateAsync();
        var o = await db.Obwody.SingleAsync();
        Assert.Equal(90.5, o.Talia);
        Assert.Null(o.Szyja);
        Assert.Equal(80, (await db.Pomiary.SingleAsync()).MasaKg);
        Assert.Empty(await db.Notatki.ToListAsync());
    }

    [Fact]
    public async Task Kopia_sprzed_1_3_bez_notatek_wczytuje_sie()
    {
        var zip = new MemoryStream();
        using (var z = new ZipArchive(zip, ZipArchiveMode.Create, leaveOpen: true))
        using (var w = new StreamWriter(z.CreateEntry("dane.json").Open()))
            w.Write("""{"Wersja":1,"Pomiary":[],"Obwody":[{"Id":1,"Czas":"2030-01-01T08:00:00","Talia":90}],"Zdjecia":[],"Ustawienia":null}""");
        zip.Position = 0;
        using var db = new AppDb(Path.Combine(_katalog, "k.db3"));
        db.Database.Migrate();
        await Kopia.OdtworzAsync(db, Path.Combine(_katalog, "z"), zip);
        Assert.Equal(90, (await db.Obwody.SingleAsync()).Talia);
    }

    [Fact]
    public void Navy_zgodny_z_rownaniem_gestosci()
    {
        // Ręcznie: D = 1,0324 − 0,19077·log10(50) + 0,15456·log10(180) = 1,056858; 495/D − 450 = 18,37.
        Assert.Equal(18.37, Sylwetka.TluszczNavy(Plec.Mezczyzna, 180, 90, 40, null)!.Value, 1);
        // Ręcznie: D = 1,29579 − 0,35004·log10(140) + 0,221·log10(165) = 1,034623; wynik 28,43.
        Assert.Equal(28.43, Sylwetka.TluszczNavy(Plec.Kobieta, 165, 75, 33, 98)!.Value, 1);
        Assert.Null(Sylwetka.TluszczNavy(Plec.Mezczyzna, 180, 38, 40, null));
        Assert.Null(Sylwetka.TluszczNavy(Plec.Kobieta, 165, 75, 33, null));
    }

    [Fact]
    public void Tluszcz_z_obwodow_uzywa_najblizszej_szyi_ale_nie_starej()
    {
        var o = new[]
        {
            new Obwod { Czas = T0, Talia = 95 }, // szyja za daleko w przyszłości
            new Obwod { Czas = T0.AddDays(100), Talia = 92, Szyja = 40 },
            new Obwod { Czas = T0.AddDays(130), Talia = 90 },
        };
        var s = Sylwetka.SeriaTluszczu(o, Plec.Mezczyzna, 180);
        Assert.Equal(2, s.Count);
        Assert.True(s[1].Wartosc < s[0].Wartosc);
    }

    [Theory]
    [InlineData(0.39, StrefaTalii.Ponizej)]
    [InlineData(0.494, StrefaTalii.WNormie)]
    [InlineData(0.496, StrefaTalii.Podwyzszona)] // na ekranie 0,50
    [InlineData(0.59, StrefaTalii.Podwyzszona)]
    [InlineData(0.6, StrefaTalii.Wysoka)]
    public void Strefy_talii(double v, StrefaTalii oczekiwana) => Assert.Equal(oczekiwana, Sylwetka.Strefa(v));

    [Fact]
    public void Prognoza_trafia_w_prosta_i_ma_zakres()
    {
        var p = Enumerable.Range(0, 7).Select(i => P(i * 7, 90 - 0.5 * i)).ToList(); // −0,5 kg/tydz., koniec 87
        var g = Prognoza.Licz(p, 85)!;
        Assert.Equal(28, (g.Data - p[^1].Czas).TotalDays, 3);
        Assert.True(g.Najwczesniej < g.Data);
        Assert.True(g.Najpozniej > g.Data);
    }

    [Fact]
    public void Jeden_odstajacy_pomiar_nie_odbiera_prognozie_konca()
    {
        var p = Enumerable.Range(0, 13).Select(i => P(i * 3, i == 0 ? 99 : 90 - 0.2 * i)).ToList();
        Assert.NotNull(Prognoza.Licz(p, 86)!.Najpozniej);
    }

    [Fact]
    public void Prognoza_przyznaje_ze_nie_wie()
    {
        // Mało i chaotycznie: środek istnieje, ale najpóźniejszej daty nie da się podać.
        var g = Prognoza.Licz(new[] { P(0, 90), P(8, 88), P(16, 89.4) }, 85)!;
        Assert.Null(g.Najpozniej);
        Assert.Null(Prognoza.Licz(new[] { P(0, 90), P(10, 90), P(20, 90) }, 85));       // stabilnie
        Assert.Null(Prognoza.Licz(new[] { P(0, 88), P(10, 89), P(20, 90) }, 85));       // w złą stronę
        Assert.Null(Prognoza.Licz(new[] { P(0, 90), P(10, 89.8), P(20, 89.6) }, 60));   // ponad 2 lata
        Assert.Null(Prognoza.Licz(new[] { P(0, 90), P(10, 89) }, 85));
    }

    [Fact]
    public void Prognoza_dziala_tez_przy_nabieraniu_masy()
    {
        var g = Prognoza.Licz(Enumerable.Range(0, 7).Select(i => P(i * 7, 70 + 0.3 * i)), 73)!;
        Assert.True(g.Najwczesniej < g.Data && g.Data > T0.AddDays(42));
    }

    [Fact]
    public void Etapy_sa_okragle_i_raz_osiagniete_zostaja()
    {
        var e = Etapy.Licz(90.7, 85, 2, 88.9)!;
        Assert.Equal(new double[] { 89, 87, 85 }, e.Progi);
        Assert.Equal((1, 87.0), (e.Osiagniete, e.Nastepny!.Value));
        Assert.Null(Etapy.Licz(90, 85, 5, 85)!.Nastepny);
        Assert.Equal(new double[] { 71, 73 }, Etapy.Licz(70, 73, 2, 70)!.Progi);
        Assert.Null(Etapy.Licz(85, 85, 2, 85));
    }

    [Fact]
    public void Zmiana_miesiaca_liczy_od_ostatniego_pomiaru_przed_nim()
    {
        var p = new[] { new Punkt(new(2030, 1, 30), 80), new(new(2030, 2, 10), 79), new(new(2030, 2, 27), 78), new(new(2030, 6, 5), 85) };
        Assert.Equal(-2, ZmianaMiesiaca.Licz(p, new(2030, 2, 1), 31)!.Zmiana);
        Assert.Null(ZmianaMiesiaca.Licz(p, new(2030, 3, 1), 31)); // brak pomiaru
        Assert.Null(ZmianaMiesiaca.Licz(p, new(2030, 6, 1), 31)); // poprzedni zbyt stary
        // Bez pomiaru sprzed miesiąca startem jest pierwszy w miesiącu.
        Assert.Equal(-1, ZmianaMiesiaca.Licz(p.Skip(1), new(2030, 2, 1), 31)!.Zmiana);
    }

    [Fact]
    public void Nakladajacy_sie_sen_liczy_sie_raz()
    {
        var o = new[] { (T0, T0.AddHours(7)), (T0.AddHours(1), T0.AddHours(6)), (T0.AddHours(6.5), T0.AddHours(8)), (T0.AddHours(13), T0.AddHours(13.5)) };
        Assert.Equal(8 * 60 + 30, Ruch.Minuty(o));
        Assert.Equal(2, Ruch.Osobne(o));
    }

    [Fact]
    public async Task Aktywnosc_aktualizuje_dzien_i_nie_kasuje_brakiem()
    {
        using var db = new AppDb(Path.Combine(_katalog, "a.db3"));
        db.Database.Migrate();
        await Ruch.ZapiszAsync(db, new[] { new Aktywnosc { Dzien = T0.Date, Kroki = 4000, SenMin = 420 } });
        await Ruch.ZapiszAsync(db, new[] { new Aktywnosc { Dzien = T0.Date, Kroki = 9000 } });
        var a = await db.Aktywnosci.SingleAsync();
        Assert.Equal((9000, 420), (a.Kroki, a.SenMin));
    }

    [Fact]
    public void Tygodnie_i_porownanie()
    {
        // 10 tygodni na przemian: 10 tys. kroków i −0,7 kg albo 5 tys. i 0 kg.
        var dni = Enumerable.Range(0, 70).Select(i => new Aktywnosc { Dzien = T0.Date.AddDays(i), Kroki = i / 7 % 2 == 0 ? 10000 : 5000 }).ToList();
        var masa = new List<Punkt>();
        double m = 90;
        for (int i = 0; i <= 70; i++) { masa.Add(P(i, m)); if (i / 7 % 2 == 0) m -= 0.1; }
        var t = Ruch.Tygodnie(dni, a => a.Kroki, masa, T0, T0.AddDays(70));
        Assert.Equal(T0.Date, t[0].Od);
        Assert.Equal(10000, t[0].Srednia);
        var p = Ruch.Porownaj(t)!;
        Assert.True(p.ZmianaPowyzej < p.ZmianaPonizej - 0.2);
        Assert.Null(Ruch.Porownaj(t.Take(7)));
    }

    [Fact]
    public void Tydzien_z_mala_liczba_dni_nie_ma_sredniej_a_brak_treningu_to_zero()
    {
        var dni = new[] { new Aktywnosc { Dzien = T0.Date, Kroki = 9000, TreningMin = 70 } };
        Assert.Null(Ruch.Tygodnie(dni, a => a.Kroki, Array.Empty<Punkt>(), T0, T0.AddDays(8))[0].Srednia);
        Assert.Equal(10, Ruch.Tygodnie(dni, a => a.TreningMin, Array.Empty<Punkt>(), T0, T0.AddDays(8), brakToZero: true)[0].Srednia);
    }

    static readonly PlanPrzypomnien Plan = new(new HashSet<DayOfWeek> { DayOfWeek.Monday, DayOfWeek.Thursday }, 14, 28, TimeSpan.FromHours(7));

    [Fact]
    public void Przypomnienie_o_wadze_znika_po_zwazeniu()
    {
        var plan = Plan with { ObwodyCo = 0, ZdjeciaCo = 0 };
        var pon = T0.Date;
        Assert.Equal(pon.AddHours(7), Przypomnienia.Nastepne(plan, pon.AddHours(6), new Dictionary<Czynnosc, DateTime>(), pon));
        var zwazony = new Dictionary<Czynnosc, DateTime> { [Czynnosc.Waga] = pon.AddHours(6) };
        Assert.Equal(pon.AddDays(3).AddHours(7), Przypomnienia.Nastepne(plan, pon.AddHours(6.5), zwazony, pon));
        Assert.Null(Przypomnienia.Nastepne(plan with { DniWazenia = new HashSet<DayOfWeek>() }, pon, zwazony, pon));
    }

    [Fact]
    public void Obwody_co_14_dni_a_zalegle_raz_na_tydzien()
    {
        var plan = Plan with { DniWazenia = new HashSet<DayOfWeek>(), ZdjeciaCo = 0 };
        var o = new Dictionary<Czynnosc, DateTime> { [Czynnosc.Obwody] = T0 };
        var d = T0.Date;
        Assert.Empty(Przypomnienia.NaDzien(plan, d.AddDays(13), o, d));
        Assert.Equal(new[] { Czynnosc.Obwody }, Przypomnienia.NaDzien(plan, d.AddDays(14), o, d));
        Assert.Empty(Przypomnienia.NaDzien(plan, d.AddDays(15), o, d));
        Assert.Single(Przypomnienia.NaDzien(plan, d.AddDays(21), o, d));
        // Dawno zaległe w chwili włączenia: następnego dnia, nie dopiero po równym tygodniu.
        Assert.Single(Przypomnienia.NaDzien(plan, d.AddDays(101), o, d.AddDays(100)));
    }
}
