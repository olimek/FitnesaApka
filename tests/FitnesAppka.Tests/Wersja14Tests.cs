using FitnesAppka.Models;
using FitnesAppka.Services;
using Xunit;

namespace FitnesAppka.Tests;

/// <summary>Zastój i skład zmiany masy. Wszystkie dane są zmyślone.</summary>
public class Wersja14Tests
{
    static readonly DateTime T0 = new(2030, 1, 7, 8, 0, 0);
    static Punkt P(double dzien, double v) => new(T0.AddDays(dzien), v);
    /// <summary>Powtarzalne wahania ±0,3 kg.</summary>
    static double Szum(int i) => new[] { 0.3, -0.2, 0.1, -0.3, 0.2, -0.1 }[i % 6];

    [Fact]
    public void Zastoj_zaczyna_sie_tam_gdzie_konczy_sie_spadek()
    {
        // 6 tygodni spadku po 0,7 kg na tydzień, potem 4 tygodnie bez zmian, ważenie co 3 dni.
        var p = Enumerable.Range(0, 24).Select(i => P(i * 3, 90 - 0.1 * Math.Min(i * 3, 42) + Szum(i))).ToList();
        var z = Zastoj.Licz(p)!;
        Assert.InRange((z.Od - T0).TotalDays, 33, 46);
        Assert.Equal(p[^1].Czas, z.Do);
    }

    [Fact]
    public void Spadek_nawet_powolny_to_nie_zastoj()
    {
        Assert.Null(Zastoj.Licz(Enumerable.Range(0, 20).Select(i => P(i * 3, 90 - 0.3 * i * 3 / 7 + Szum(i)))));
        Assert.Null(Zastoj.Licz(Array.Empty<Punkt>()));
    }

    [Fact]
    public void Zastoj_wymaga_trzech_tygodni_i_pieciu_dni()
    {
        Assert.Null(Zastoj.Licz(Enumerable.Range(0, 7).Select(i => P(i * 3, 90))));      // 18 dni
        Assert.Null(Zastoj.Licz(Enumerable.Range(0, 4).Select(i => P(i * 8, 90))));      // 4 ważenia
        Assert.Equal(24, Zastoj.Licz(Enumerable.Range(0, 5).Select(i => P(i * 6, 90)))!.Dni);
        // Przerwa ponad 30 dni zaczyna liczenie od nowa.
        Assert.Null(Zastoj.Licz(Enumerable.Range(0, 5).Select(i => P(i * 6, 90)).Append(P(70, 90))));
    }

    [Fact]
    public void Talia_w_czasie_zastoju()
    {
        var z = new Zastoj(T0, T0.AddDays(28));
        Assert.Equal(-2, z.ZmianaTalii(new[] { P(-10, 100), P(20, 98) }));
        Assert.Null(z.ZmianaTalii(new[] { P(-60, 100), P(20, 98) }));
        Assert.Null(z.ZmianaTalii(new[] { P(-10, 100) }));
    }

    [Fact]
    public void Sklad_dzieli_mase_i_zna_wplyw_centymetra()
    {
        var o = new[] { new Obwod { Czas = T0, Talia = 95, Szyja = 40 }, new Obwod { Czas = T0.AddDays(40), Talia = 90 } };
        var s = Assert.Single(Sylwetka.Sklady(o, Plec.Mezczyzna, 180, new[] { P(1, 90) })); // drugi pomiar bez masy
        Assert.Equal(90, s.Tluszcz + s.Reszta, 6);
        var oCm = Sylwetka.Sklady(new[] { new Obwod { Czas = T0, Talia = 96, Szyja = 40 } }, Plec.Mezczyzna, 180, new[] { P(1, 90) })[0];
        Assert.Equal(oCm.Tluszcz - s.Tluszcz, s.NaCm, 6);
        Assert.InRange(s.NaCm, 0.3, 1.2);
    }

    static ZmianaSkladu Z(double tluszcz, double reszta) => new(new(T0, 20, 70, 0.6), new(T0.AddDays(30), 20 + tluszcz, 70 + reszta, 0.6));

    [Theory]
    [InlineData(-0.4, 0.3, Jakosc.WGranicachBledu)]
    [InlineData(-2, -0.3, Jakosc.TluszczUbylResztaZostala)]
    [InlineData(-2, -1, Jakosc.UbyloObu)]
    [InlineData(0.2, -1.5, Jakosc.UbylaReszta)]
    [InlineData(1, -1.5, Jakosc.UbylaReszta)]
    [InlineData(-1.5, 1, Jakosc.TluszczUbylResztaPrzybyla)]
    [InlineData(1.5, 0.2, Jakosc.PrzybyloTluszczu)]
    [InlineData(1.5, 0.9, Jakosc.PrzybyloTluszczu)]
    [InlineData(0.1, 1.2, Jakosc.PrzybyloReszty)]
    public void Ocena_zmiany(double tluszcz, double reszta, Jakosc oczekiwana) => Assert.Equal(oczekiwana, Z(tluszcz, reszta).Ocena);

    [Fact]
    public void Udzial_tluszczu_i_wybor_miesiaca()
    {
        Assert.Equal(70, Z(-2, -1).UdzialTluszczu);
        var s = new[] { new Sklad(new(2030, 1, 20), 22, 70, 0.6), new Sklad(new(2030, 2, 25), 20, 69.5, 0.6) };
        Assert.Equal(-2, ZmianaSkladu.Licz(s, new(2030, 2, 1))!.Tluszcz);
        Assert.Null(ZmianaSkladu.Licz(s, new(2030, 1, 1)));
    }
}
