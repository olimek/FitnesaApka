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
        await Kopia.UtworzAsync(db, zdjecia, zip);

        using var nowa = Baza("nowa.db3");
        var zdjecia2 = Path.Combine(_katalog, "z2");
        zip.Position = 0;
        await Kopia.OdtworzAsync(nowa, zdjecia2, zip);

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

    [Fact]
    public void Trend_i_srednia_7_dni()
    {
        var prosta = Trend.Regresja(new[] { (0.0, 1.0), (1.0, 3.0), (2.0, 5.0) });
        Assert.Equal(2, prosta!.Value.a, 6);
        var rzadkie = new[] { 0, 14, 28 }.Select(d => (DateTime.Today.AddDays(d), 80.0)).ToList();
        Assert.Empty(Trend.Srednia7(rzadkie));
        var czeste = new[] { 0, 2, 4, 6 }.Select(d => (DateTime.Today.AddDays(d), 80.0)).ToList();
        Assert.Equal(4, Trend.Srednia7(czeste).Count);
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
