using FitnesAppka.Data;
using FitnesAppka.Models;
using FitnesAppka.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

namespace FitnesAppka.Tests;

/// <summary>Kontrola pomiaru. Wszystkie dane są zmyślone.</summary>
public sealed class Wersja15Tests : IDisposable
{
    readonly string _katalog = Directory.CreateTempSubdirectory("fit").FullName;

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(_katalog, recursive: true);
    }

    static readonly DateTime T0 = new(2030, 1, 7, 8, 0, 0);
    static Punkt P(double dzien, double v) => new(T0.AddDays(dzien), v);
    static Pomiar W(double dzien, double v) => new() { Czas = T0.AddDays(dzien), MasaKg = v, Zrodlo = "HC" };
    /// <summary>10 ważeń co 2 dni, od 90 kg w dół po 0,1 kg na dzień.</summary>
    static IEnumerable<Punkt> Seria => Enumerable.Range(0, 10).Select(i => P(i * 2, 90 - i * 0.2));

    async Task<AppDb> BazaAsync(string nazwa = "t.db3")
    {
        var db = new AppDb(Path.Combine(_katalog, nazwa));
        await db.Database.MigrateAsync();
        return db;
    }

    [Fact]
    public void Literowka_i_cudze_wazenie_odstaja_a_zwykle_wahanie_nie()
    {
        Assert.Null(Kontrola.Masa(Seria, P(19, 90.5)));
        Assert.Null(Kontrola.Masa(Seria, P(19, 86)));
        var o = Kontrola.Masa(Seria, P(19, 68))!;
        Assert.Equal(88.6, o.Typowa, 6);
        Assert.Equal(-20.6, o.Roznica, 6);
        Assert.NotNull(Kontrola.Masa(Seria, P(19, 98)));
        // Wpis wstecz porównujemy z sąsiadami z tamtego czasu.
        Assert.NotNull(Kontrola.Masa(Seria, P(1, 80)));
        Assert.Null(Kontrola.Masa(Array.Empty<Punkt>(), P(0, 80)));
    }

    [Fact]
    public void Jeden_zly_pomiar_nie_psuje_wzorca()
    {
        var z = Seria.Append(P(19, 60)).ToList();
        Assert.Null(Kontrola.Masa(z, P(20, 88)));
        Assert.NotNull(Kontrola.Masa(z, P(20, 70)));
    }

    [Fact]
    public void Po_przerwie_prog_rosnie_ale_najwyzej_do_10_kg()
    {
        Assert.NotNull(Kontrola.Masa(Seria, P(20, 83)));
        Assert.Null(Kontrola.Masa(Seria, P(18 + 42, 83)));      // 6 tygodni: próg 8 kg
        Assert.NotNull(Kontrola.Masa(Seria, P(18 + 365, 77)));
    }

    [Fact]
    public void Obwody_maja_nizszy_prog_dla_malych()
    {
        Assert.NotNull(Kontrola.Obwod(new[] { P(0, 40) }, P(7, 44)));
        Assert.Null(Kontrola.Obwod(new[] { P(0, 90) }, P(7, 94)));
        Assert.NotNull(Kontrola.Obwod(new[] { P(0, 90) }, P(28, 100)));
    }

    [Fact]
    public async Task Odstajace_z_synchronizacji_czeka_a_odrzucone_nie_wraca()
    {
        using var db = await BazaAsync();
        await Scalanie.ZapiszAsync(db, Seria.Select(p => new Pomiar { Czas = p.Czas, MasaKg = p.Wartosc, Zrodlo = "HC" }), sprawdzaj: true);
        Assert.Equal(10, await db.Pomiary.CountAsync());

        await Scalanie.ZapiszAsync(db, new[] { W(19, 60), W(20, 88) }, sprawdzaj: true);
        Assert.Equal(11, await db.Pomiary.CountAsync());
        var obcy = await db.Pomiary.IgnoreQueryFilters().SingleAsync(p => p.Stan == StanPomiaru.DoSprawdzenia);
        Assert.Equal(60, obcy.MasaKg);

        await Scalanie.RozstrzygnijAsync(db, obcy.Id, przyjmij: false);
        var (dodane, scalone) = await Scalanie.ZapiszAsync(db, new[] { W(19, 60) }, sprawdzaj: true);
        Assert.Equal((0, 1), (dodane, scalone));
        Assert.Equal(11, await db.Pomiary.CountAsync());

        await Scalanie.RozstrzygnijAsync(db, obcy.Id, przyjmij: true);
        Assert.Equal(12, await db.Pomiary.CountAsync());
    }

    [Fact]
    public async Task Potwierdzenie_zwalnia_podobne_i_nie_pyta_dalej()
    {
        using var db = await BazaAsync();
        await Scalanie.ZapiszAsync(db, Seria.Select(p => new Pomiar { Czas = p.Czas, MasaKg = p.Wartosc, Zrodlo = "HC" }));
        await Scalanie.ZapiszAsync(db, new[] { W(19, 80), W(20, 80.4) }, sprawdzaj: true);
        Assert.Equal(10, await db.Pomiary.CountAsync());
        var pierwszy = await db.Pomiary.IgnoreQueryFilters().FirstAsync(p => p.MasaKg == 80);
        await Scalanie.RozstrzygnijAsync(db, pierwszy.Id, przyjmij: true);
        Assert.Equal(12, await db.Pomiary.CountAsync());
        await Scalanie.ZapiszAsync(db, new[] { W(21, 80.1) }, sprawdzaj: true);
        Assert.Equal(13, await db.Pomiary.CountAsync());
    }

    [Fact]
    public async Task Uzupelniana_historia_nie_wywoluje_pytan()
    {
        using var db = await BazaAsync();
        await Scalanie.ZapiszAsync(db, Seria.Select(p => new Pomiar { Czas = p.Czas, MasaKg = p.Wartosc, Zrodlo = "HC" }));
        await Scalanie.ZapiszAsync(db, new[] { W(-20, 110) }, sprawdzaj: true);
        Assert.Equal(11, await db.Pomiary.CountAsync());
    }

    [Fact]
    public async Task Migracja_z_1_4_przyjmuje_stare_wazenia_a_kopia_pamieta_odrzucone()
    {
        using var db = new AppDb(Path.Combine(_katalog, "stara.db3"));
        await db.GetService<IMigrator>().MigrateAsync("Wersja13");
        await db.Database.ExecuteSqlRawAsync("INSERT INTO Pomiary (Czas, MasaKg, Zrodlo) VALUES ('2030-01-01 08:00:00', 80, 'HC'), ('2030-01-02 08:00:00', 50, 'HC')");
        await db.Database.MigrateAsync();
        Assert.Equal(2, await db.Pomiary.CountAsync());

        await Scalanie.RozstrzygnijAsync(db, (await db.Pomiary.SingleAsync(p => p.MasaKg == 50)).Id, przyjmij: false);
        var zip = new MemoryStream();
        await Kopia.UtworzAsync(db, _katalog, zip);
        zip.Position = 0;
        using var nowa = await BazaAsync("nowa.db3");
        await Kopia.OdtworzAsync(nowa, _katalog, zip);
        zip.Position = 0;
        await Kopia.OdtworzAsync(nowa, _katalog, zip); // drugi raz: odrzucone też muszą zostać zastąpione
        Assert.Equal(80, (await nowa.Pomiary.SingleAsync()).MasaKg);
        Assert.Equal(2, await nowa.Pomiary.IgnoreQueryFilters().CountAsync());
    }
}
