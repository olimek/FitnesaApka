using FitnesAppka.Models;
using FitnesAppka.Services;
using Xunit;

namespace FitnesAppka.Tests;

/// <summary>Porównanie okresów i kamienie milowe. Wszystkie dane są zmyślone.</summary>
public class Wersja16Tests
{
    static readonly DateTime T0 = new(2030, 1, 7, 8, 0, 0);
    static Punkt P(double dzien, double v) => new(T0.AddDays(dzien), v);
    static DateTime D(int dzien) => T0.Date.AddDays(dzien);

    [Fact]
    public void Okres_liczy_srednie_z_obu_krancow_wlacznie()
    {
        var masa = new[] { P(-1, 200), P(0, 90), P(7, 89), P(14, 88), P(15, 200) };
        var talia = new[] { P(3, 96), P(14, 94), P(20, 50) };
        var akt = Enumerable.Range(0, 15).Select(i => new Aktywnosc { Dzien = D(i), Kroki = i < 14 ? 8000 : 100, SenMin = 420, Treningi = i % 7 == 0 ? 1 : null }).ToList();
        var o = Okres.Licz(masa, talia, akt, D(0), D(14), dzis: D(14)); // ostatni dzień jeszcze trwa
        Assert.Equal(3, o.DniWazenia);
        Assert.Equal(89, o.Masa!.Value, 6);
        Assert.Equal(-1, o.Tempo!.Value, 6);
        Assert.Equal(95, o.Talia!.Value, 6);
        Assert.Equal(8000, o.Kroki!.Value, 6);
        Assert.Equal(420, o.SenMin!.Value, 6);
        Assert.Equal(1, o.Treningi!.Value, 6);
    }

    [Fact]
    public void Okres_bez_danych_daje_braki_a_nie_zera()
    {
        var akt = new[] { new Aktywnosc { Dzien = D(50), Treningi = 1, Kroki = 5000 } };
        var o = Okres.Licz(new[] { P(0, 90), P(5, 89) }, Array.Empty<Punkt>(), akt, D(0), D(20), D(100));
        Assert.Equal(89.5, o.Masa!.Value, 6);
        Assert.Null(o.Tempo);
        Assert.Null(o.Talia);
        Assert.Null(o.Kroki);
        Assert.Null(o.Treningi); // przed pierwszym wpisem nie wiadomo, czy treningów nie było
        Assert.Equal(0, Okres.Licz(Array.Empty<Punkt>(), Array.Empty<Punkt>(), akt, D(51), D(70), D(100)).Treningi);
    }

    [Fact]
    public void Rekord_pojawia_sie_raz_a_nie_przy_kazdym_wazeniu()
    {
        // Dołek 80 kg w dniu 0, wzrost, potem spadek poniżej dołka w dniu 120.
        var p = new List<Punkt> { P(-100, 84), P(0, 80), P(60, 85), P(110, 81), P(120, 79.8) };
        Kamien? R(double dzien) => Kamienie.Licz(p, P(-500, 80), true, T0.AddDays(dzien)).SingleOrDefault(k => k.Rodzaj == RodzajKamienia.Rekord);
        var r = R(120)!;
        Assert.Equal(79.8, r.Wartosc, 6);
        Assert.Equal(P(0, 80), r.Poprzedni);
        Assert.True(r.CalaHistoria);
        p.Add(P(123, 79.5));
        Assert.Equal(r.Id, R(123)!.Id); // dalszy spadek to wciąż ten sam rekord
        Assert.Null(R(140));
    }

    [Fact]
    public void Rekord_z_ostatniego_roku_pomija_starsze_wyniki()
    {
        var p = new[] { P(-800, 70), P(-300, 85), P(-200, 80), P(0, 79) };
        var r = Assert.Single(Kamienie.Licz(p, P(-900, 80), true, T0), k => k.Rodzaj == RodzajKamienia.Rekord);
        Assert.False(r.CalaHistoria);
    }

    [Fact]
    public void Krotka_historia_nie_daje_rekordu() =>
        Assert.Empty(Kamienie.Licz(new[] { P(0, 80), P(40, 79) }, null, true, T0.AddDays(40)));

    [Fact]
    public void Kolejne_5_kg_wymaga_mediany_z_trzech_dni()
    {
        var p = new List<Punkt> { P(0, 100), P(2, 99), P(4, 98), P(6, 94), P(8, 97) };
        List<Kamien> K() => Kamienie.Licz(p, P(0, 100), true, T0.AddDays(30));
        Assert.Empty(K());
        p.AddRange(new[] { P(26, 95), P(28, 94.8) }); // dzień 26: mediana z 94, 97 i 95
        var k = Assert.Single(K());
        Assert.Equal((5, P(26, 0).Czas, 100), (k.Wartosc, k.Kiedy, k.Poprzedni.Wartosc));
        p.Add(P(30, 94)); // ten sam próg, ta sama data
        Assert.Equal(k, Assert.Single(K()));
    }

    [Fact]
    public void Bez_celu_startem_jest_najwyzsza_masa_a_przy_przybieraniu_znak_sie_odwraca()
    {
        var spadek = Enumerable.Range(0, 30).Select(i => P(i * 2, 100 - i * 0.2)).ToList();
        var k = Assert.Single(Kamienie.Licz(spadek, null, true, spadek[^1].Czas));
        Assert.Equal((5, 99.8), (k.Wartosc, k.Poprzedni.Wartosc));

        var wzrost = spadek.Select(p => p with { Wartosc = 150 - p.Wartosc }).ToList();
        var w = Assert.Single(Kamienie.Licz(wzrost, P(0, 50), false, wzrost[^1].Czas));
        Assert.Equal((5, 50), (w.Wartosc, w.Poprzedni.Wartosc));
        Assert.Empty(Kamienie.Licz(wzrost, P(0, 50), true, wzrost[^1].Czas));
    }
}
