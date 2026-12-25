using FitnesAppka.Data;
using FitnesAppka.Models;
using FitnesAppka.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace FitnesAppka.Tests;

/// <summary>Wszystkie dane w testach są zmyślone.</summary>
public sealed class RdzenTests : IDisposable
{
    readonly string _katalog = Directory.CreateTempSubdirectory("fit").FullName;

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(_katalog, recursive: true);
    }

    AppDb Baza(string nazwa = "t.db3")
    {
        var db = new AppDb(Path.Combine(_katalog, nazwa));
        db.Database.Migrate();
        return db;
    }

    const string Probka = """
        data;godzina;masa_kg;bmi;tluszcz_proc
        2030.01.01;08:00:00;80.00;24.7;20.0
        2030.01.08;08:00:00;79.00;24.4;19.7
        2030.01.08;08:00:07;79.00;24.4;19.7
        2030.01.15;08:00:00;78.00;24.1;--
        """;

    [Fact]
    public void Csv_czyta_braki_i_liczby()
    {
        var p = CsvImport.Parsuj(Probka);
        Assert.Equal(4, p.Count);
        Assert.Equal(80.0, p[0].MasaKg);
        Assert.Equal(new DateTime(2030, 1, 1, 8, 0, 0), p[0].Czas);
        Assert.Null(p[3].TluszczProc);
    }

    [Fact]
    public void Csv_z_przecinkiem_cudzyslowem_i_dodatkowa_kolumna()
    {
        var p = CsvImport.Parsuj("\"Data\",\"Czas\",\"Waga(kg)\",\"BMI\",\"Tłuszcz(%)\",\"Tłuszcz trzewny\"\n\"2030.02.01\",\"07:30:00\",\"81.5\",\"25.2\",\"21.0\",\"9\"");
        Assert.Equal(81.5, p[0].MasaKg);
        Assert.Equal(21.0, p[0].TluszczProc);
        Assert.Contains("\"9\"", p[0].Dodatkowe);
    }

    [Fact]
    public async Task Dziesiec_synchronizacji_bez_duplikatow()
    {
        using var db = Baza();
        for (int i = 0; i < 10; i++)
            await Scalanie.ZapiszAsync(db, CsvImport.Parsuj(Probka));
        Assert.Equal(3, await db.Pomiary.CountAsync());
    }

    [Fact]
    public async Task Scalanie_uzupelnia_tluszcz_i_zrodlo()
    {
        using var db = Baza();
        var t = new DateTime(2030, 1, 1, 8, 0, 0);
        await Scalanie.ZapiszAsync(db, new[] { new Pomiar { Czas = t, MasaKg = 80, Zrodlo = "HC" } });
        await Scalanie.ZapiszAsync(db, new[] { new Pomiar { Czas = t.AddSeconds(60), MasaKg = 80, TluszczProc = 20, Zrodlo = "CSV" } });
        await Scalanie.ZapiszAsync(db, new[] { new Pomiar { Czas = t.AddSeconds(121), MasaKg = 81, Zrodlo = "HC" } });
        var wszystkie = await db.Pomiary.OrderBy(p => p.Czas).ToListAsync();
        Assert.Equal(2, wszystkie.Count);
        Assert.Equal(20, wszystkie[0].TluszczProc);
        Assert.Equal("HC+CSV", wszystkie[0].Zrodlo);
    }

    [Fact]
    public async Task Kopia_odtwarza_wszystko_na_czystej_bazie()
    {
        var zdjecia = Path.Combine(_katalog, "z1");
        Directory.CreateDirectory(zdjecia);
        File.WriteAllBytes(Path.Combine(zdjecia, "a.jpg"), new byte[] { 1, 2, 3 });
        using var db = Baza();
        await Scalanie.ZapiszAsync(db, CsvImport.Parsuj(Probka));
        db.Obwody.Add(new Obwod { Czas = DateTime.Today, Talia = 90 });
        db.Zdjecia.Add(new Zdjecie { Czas = DateTime.Today, Ujecie = Ujecie.Bok, Plik = "a.jpg" });
        await db.SaveChangesAsync();

        var zip = new MemoryStream();
        await Kopia.UtworzAsync(db, zdjecia, zip, new() { ["cel_kg"] = 75 });

        using var nowa = Baza("nowa.db3");
        var zdjecia2 = Path.Combine(_katalog, "z2");
        zip.Position = 0;
        var odtworzone = await Kopia.OdtworzAsync(nowa, zdjecia2, zip);
        Assert.Equal(75, odtworzone.Ustawienia!["cel_kg"]);

        Assert.Equal(3, await nowa.Pomiary.CountAsync());
        Assert.Equal(90, (await nowa.Obwody.SingleAsync()).Talia);
        Assert.Equal(Ujecie.Bok, (await nowa.Zdjecia.SingleAsync()).Ujecie);
        Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(Path.Combine(zdjecia2, "a.jpg")));
    }

    [Fact]
    public async Task Eksport_csv_daje_sie_zaimportowac()
    {
        using var db = Baza();
        await Scalanie.ZapiszAsync(db, CsvImport.Parsuj(Probka));
        var z = CsvImport.Parsuj(await Kopia.CsvAsync(db));
        Assert.Equal(3, z.Count);
    }

    static readonly DateTime T0 = new(2030, 1, 1, 8, 0, 0);
    static Punkt P(double dzien, double v) => new(T0.AddDays(dzien), v);

    [Fact]
    public void Tempo_nie_laczy_okresow_przez_przerwe()
    {
        // Spadek, 120 dni przerwy i skok o 8, potem znów spadek 0,7 na tydzień.
        var p = new[] { P(0, 80), P(7, 79.5), P(14, 79), P(134, 87), P(141, 86.3), P(148, 85.6) };
        Assert.Equal(2, Trend.Okresy(p).Count);
        var t = Trend.LiczTempo(p)!;
        Assert.Equal(-0.7, t.NaTydzien, 6);
        Assert.Equal(3, t.Pomiary);
    }

    [Fact]
    public void Tempo_odporne_na_jeden_odstajacy_pomiar()
    {
        var p = Enumerable.Range(0, 7).Select(i => P(i * 5, i == 3 ? 95 : 80 - 0.1 * i * 5)).ToList();
        Assert.Equal(-0.7, Trend.LiczTempo(p)!.NaTydzien, 1);
    }

    [Fact]
    public void Tempo_wymaga_trzech_dni_i_dwoch_tygodni()
    {
        Assert.Null(Trend.LiczTempo(Array.Empty<Punkt>()));
        Assert.Null(Trend.LiczTempo(new[] { P(0, 80), P(20, 79) }));
        Assert.Null(Trend.LiczTempo(new[] { P(0, 80), P(3, 79), P(6, 78) }));
        // Trzy ważenia, ale tylko dwa dni.
        Assert.Null(Trend.LiczTempo(new[] { P(0, 80), P(0.1, 80), P(20, 79) }));
    }

    [Fact]
    public void Linia_odtwarza_prosta_i_nie_wychodzi_poza_okres()
    {
        var p = Enumerable.Range(0, 8).Select(i => P(i * 7, 80 - i * 0.5)).ToList();
        var l = Trend.Linia(p);
        Assert.Equal(p[0].Czas, l[0].Czas);
        Assert.Equal(p[^1].Czas, l[^1].Czas);
        Assert.All(l, x => Assert.Equal(80 - (x.Czas - T0).TotalDays / 14, x.Wartosc, 6));
        Assert.Empty(Trend.Linia(p.Take(2).ToList()));
    }

    [Fact]
    public void Data_celu_tylko_gdy_tempo_prowadzi_do_celu()
    {
        var spadek = new Tempo(-0.5, T0, T0.AddDays(21), 4);
        Assert.Equal(T0.AddDays(21 + 28), Trend.DataCelu(80, 78, spadek));
        Assert.Null(Trend.DataCelu(80, 82, spadek));
        Assert.Null(Trend.DataCelu(80, 20, spadek));
        Assert.Null(Trend.DataCelu(80, 78, spadek with { NaTydzien = -0.05 }));
    }

    [Fact]
    public void Osie_maja_okragle_podzialki()
    {
        Assert.Equal(new double[] { 76, 78, 80, 82, 84 }, Osie.Liczby(76.4, 83.1));
        Assert.True(Osie.Liczby(80, 80).Count >= 2);
        var daty = Osie.Daty(new(2030, 2, 10), new(2031, 1, 20));
        Assert.All(daty, d => Assert.Equal(1, d.Day));
        Assert.InRange(daty.Count, 2, 5);
        Assert.InRange(Osie.Daty(new(2030, 2, 1), new(2030, 3, 2)).Count, 2, 6);
    }

    [Fact]
    public void Szacunki_nie_powtarzaja_wartosci_z_csv()
    {
        var s = Wzory.Licz(new Pomiar { MasaKg = 80, TluszczProc = 25 }, null, 1.8);
        var bez = Wzory.BezPowtorzen(s, new[] { "Woda w organizmie(%)", "BMR(kcal)" });
        Assert.DoesNotContain(bez, x => x.Nazwa is "Woda" or "BMR");
        Assert.Contains(bez, x => x.Nazwa == "Białko");
    }

    [Fact]
    public void Wzory_dopasowanie_i_wzrost()
    {
        var p = Enumerable.Range(0, 6).Select(i => new Pomiar { MasaKg = 70 + i, TluszczProc = 0.3 * (70 + i), Bmi = (70 + i) / (1.7 * 1.7) }).ToList();
        Assert.Equal(0.3, Wzory.Dopasuj(p)!.A, 6);
        Assert.Equal(1.7, Wzory.WzrostZBmi(p));
        var bmr = Wzory.Licz(new Pomiar { MasaKg = 80, TluszczProc = 25 }, null, 1.8).Single(s => s.Nazwa == "BMR");
        Assert.Equal(370 + 21.6 * 60, bmr.Wartosc!.Value, 6);
    }
}
