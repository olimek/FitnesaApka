using FitnesAppka.Data;
using FitnesAppka.Models;
using Microsoft.EntityFrameworkCore;

namespace FitnesAppka.Services;

/// <summary>Średnie dzienne z dni, w których coś zapisano. Null przy mniej niż 4 dniach.</summary>
/// <param name="Dni">Dni z wpisaną kalorycznością.</param>
/// <param name="WPlanie">Dni w granicach 10% planu. Null bez planu.</param>
public record OkresDiety(int Dni, double? Kcal, double? Bialko, double? Tluszcz, double? Weglowodany, double? Blonnik,
    double? KcalRobocze, double? KcalWeekend, int? WPlanie);

public static class Dieta
{
    /// <summary>Energia odpowiadająca zmianie masy o 1 kg. Uproszczenie: zakłada, że zmienia się głównie tkanka tłuszczowa.</summary>
    public const double KcalNaKg = 7700;
    public const double TolerancjaPlanu = 0.10;
    /// <summary>Szacunek zapotrzebowania ma sens, gdy wpisy są w co najmniej tylu dniach okresu.</summary>
    public const double MinUdzialDni = 0.7;

    /// <summary>Jeden wpis na dzień, zastępuje poprzedni.</summary>
    public static async Task ZapiszAsync(AppDb db, DzienDiety n)
    {
        var dzien = n.Dzien.Date;
        var d = await db.Dieta.FirstOrDefaultAsync(x => x.Dzien == dzien);
        if (d is null) db.Dieta.Add(d = new DzienDiety { Dzien = dzien });
        (d.Kcal, d.Bialko, d.Tluszcz, d.Weglowodany, d.Blonnik) = (n.Kcal, n.Bialko, n.Tluszcz, n.Weglowodany, n.Blonnik);
        await db.SaveChangesAsync();
    }

    /// <param name="do_">Ostatni dzień, włącznie.</param>
    /// <param name="dzis">Dzisiejsze jedzenie jeszcze trwa, więc go nie liczymy.</param>
    public static OkresDiety Licz(IEnumerable<DzienDiety> dieta, DateTime od, DateTime do_, DateTime dzis, double? plan)
    {
        var dni = dieta.Where(d => d.Dzien.Date >= od.Date && d.Dzien.Date <= do_.Date && d.Dzien.Date < dzis.Date).ToList();
        double? Srednia(Func<DzienDiety, double?> pole, int min = Ruch.MinDni, Func<DzienDiety, bool>? ktore = null)
        {
            var v = dni.Where(d => ktore is null || ktore(d)).Select(pole).OfType<double>().ToList();
            return v.Count >= min ? v.Average() : null;
        }
        var kcal = dni.Select(d => d.Kcal).OfType<double>().ToList();
        return new(kcal.Count, Srednia(d => d.Kcal), Srednia(d => d.Bialko), Srednia(d => d.Tluszcz), Srednia(d => d.Weglowodany), Srednia(d => d.Blonnik),
            Srednia(d => d.Kcal, ktore: d => !Weekend(d.Dzien)), Srednia(d => d.Kcal, 2, d => Weekend(d.Dzien)),
            plan is double p ? kcal.Count(k => Math.Abs(k - p) <= p * TolerancjaPlanu) : null);
    }

    public static bool Weekend(DateTime d) => d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

    /// <summary>
    /// Ile kalorii dziennie utrzymałoby masę: zjedzone minus energia z tempa zmiany masy. Null, gdy brakuje danych.
    /// </summary>
    /// <param name="tempo">Zmiana masy w kg na tydzień.</param>
    public static double? Zapotrzebowanie(OkresDiety o, double? tempo, int dniOkresu) =>
        o.Kcal is double k && tempo is double t && dniOkresu >= 28 && o.Dni >= dniOkresu * MinUdzialDni ? k - t * KcalNaKg / 7 : null;
}
