using FitnesAppka.Data;
using FitnesAppka.Models;
using FitnesAppka.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

namespace FitnesAppka.Tests;

/// <summary>Dieta i raport dla dietetyczki. Wszystkie dane są zmyślone.</summary>
public sealed class Wersja17Tests : IDisposable
{
    readonly string _katalog = Directory.CreateTempSubdirectory("fit").FullName;

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(_katalog, recursive: true);
    }

    static readonly DateTime T0 = new(2030, 1, 7); // poniedziałek
    static DzienDiety D(int dzien, double kcal) => new() { Dzien = T0.AddDays(dzien), Kcal = kcal };

    async Task<AppDb> BazaAsync(string nazwa = "t.db3")
    {
        var db = new AppDb(Path.Combine(_katalog, nazwa));
        await db.Database.MigrateAsync();
        return db;
    }

    [Fact]
    public async Task Ponowny_zapis_zastepuje_wpis_dnia()
    {
        using var db = await BazaAsync();
        await Dieta.ZapiszAsync(db, D(0, 1000));
        await Dieta.ZapiszAsync(db, D(0, 1500));
        await Dieta.ZapiszAsync(db, D(1, 2100));
        Assert.Equal(new double?[] { 1500, 2100 }, await db.Dieta.OrderBy(x => x.Dzien).Select(x => x.Kcal).ToListAsync());
    }

    [Fact]
    public void Srednie_pomijaja_dni_bez_wpisu_i_dzisiaj()
    {
        // Pn–pt 2000, sob. i niedz. 2700, dzisiaj (poniedziałek) dopiero 300.
        var dni = Enumerable.Range(0, 5).Select(i => D(i, 2000)).Concat(new[] { D(5, 2700), D(6, 2700), D(7, 300) }).ToList();
        dni.RemoveAt(1);
        var o = Dieta.Licz(dni, T0, T0.AddDays(7), T0.AddDays(7), plan: 1900);
        Assert.Equal((6, 4), (o.Dni, o.WPlanie));
        Assert.Equal((4 * 2000 + 2 * 2700) / 6.0, o.Kcal!.Value, 6);
        Assert.Equal((2000, 2700), (o.KcalRobocze!.Value, o.KcalWeekend!.Value));
        Assert.Null(o.Bialko);
        var malo = Dieta.Licz(dni, T0, T0.AddDays(2), T0.AddDays(7), null);
        Assert.Equal((2, null, null), (malo.Dni, malo.Kcal, malo.WPlanie));
    }

    [Fact]
    public void Zapotrzebowanie_z_bilansu_i_tempa()
    {
        var pelny = Dieta.Licz(Enumerable.Range(0, 28).Select(i => D(i, 2000)), T0, T0.AddDays(27), T0.AddDays(40), null);
        Assert.Equal(2550, Dieta.Zapotrzebowanie(pelny, -0.5, 28)!.Value, 6);
        Assert.Null(Dieta.Zapotrzebowanie(pelny, null, 28));
        Assert.Null(Dieta.Zapotrzebowanie(pelny, -0.5, 91)); // wpisy tylko w 31% dni
        Assert.Null(Dieta.Zapotrzebowanie(pelny with { Dni = 7 }, -0.5, 7));
    }

    [Fact]
    public async Task Migracja_z_1_6_i_kopia_zachowuja_dane()
    {
        using var db = new AppDb(Path.Combine(_katalog, "stara.db3"));
        await db.GetService<IMigrator>().MigrateAsync("Wersja15");
        await db.Database.ExecuteSqlRawAsync("INSERT INTO Pomiary (Czas, MasaKg, Zrodlo, Stan) VALUES ('2030-01-01 08:00:00', 80, 'HC', 0)");
        await db.Database.MigrateAsync();
        Assert.Equal(80, (await db.Pomiary.SingleAsync()).MasaKg);
        await Dieta.ZapiszAsync(db, D(0, 1500));

        var zip = new MemoryStream();
        await Kopia.UtworzAsync(db, _katalog, zip);
        using var nowa = await BazaAsync("nowa.db3");
        for (int i = 0; i < 2; i++)
        {
            zip.Position = 0;
            await Kopia.OdtworzAsync(nowa, _katalog, zip);
        }
        var d = await nowa.Dieta.SingleAsync();
        Assert.Equal((T0, 1500), (d.Dzien, d.Kcal!.Value));
    }
}
