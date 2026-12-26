using FitnesAppka.Data;
using FitnesAppka.Models;
using Microsoft.EntityFrameworkCore;

namespace FitnesAppka.Services;

/// <summary>Zapis pomiarów. Pomiar w odstępie ≤ 60 s od istniejącego jest scalany, nie dublowany.</summary>
public static class Scalanie
{
    public const int OknoSekund = 60;
    /// <summary>Starsze ważenia to uzupełniana historia: o nie nie pytamy.</summary>
    const int SwiezeDni = 7;

    /// <param name="sprawdzaj">Nowe ważenie, które nie pasuje do poprzednich, czeka na decyzję użytkownika.</param>
    public static async Task<(int dodane, int scalone)> ZapiszAsync(AppDb db, IEnumerable<Pomiar> nowe, bool sprawdzaj = false)
    {
        int dodane = 0, scalone = 0;
        var baza = await db.Pomiary.IgnoreQueryFilters().ToListAsync();
        var przyjete = Punkty(baza);
        // Bez 3 dni z ważeniem nie wiadomo, co jest typowe.
        sprawdzaj &= przyjete.Select(p => p.Czas.Date).Distinct().Count() >= 3;
        var od = sprawdzaj ? przyjete.Max(p => p.Czas).AddDays(-SwiezeDni) : default;

        foreach (var p in nowe.OrderBy(x => x.Czas))
        {
            var istniejacy = baza.FirstOrDefault(x => Math.Abs((x.Czas - p.Czas).TotalSeconds) <= OknoSekund);
            if (istniejacy is null)
            {
                if (sprawdzaj && p.Czas >= od && Kontrola.Masa(przyjete, new(p.Czas, p.MasaKg)) is not null)
                    p.Stan = StanPomiaru.DoSprawdzenia;
                else przyjete.Add(new(p.Czas, p.MasaKg));
                db.Pomiary.Add(p);
                baza.Add(p);
                dodane++;
            }
            else
            {
                // Uzupełnij tylko brakujące pola.
                istniejacy.TluszczProc ??= p.TluszczProc;
                istniejacy.Bmi ??= p.Bmi;
                istniejacy.Dodatkowe ??= p.Dodatkowe;
                if (!istniejacy.Zrodlo.Split('+').Contains(p.Zrodlo))
                    istniejacy.Zrodlo = $"{istniejacy.Zrodlo}+{p.Zrodlo}";
                scalone++;
            }
        }
        await db.SaveChangesAsync();
        return (dodane, scalone);
    }

    static List<Punkt> Punkty(IEnumerable<Pomiar> p) =>
        p.Where(x => x.Stan == StanPomiaru.Przyjety).Select(x => new Punkt(x.Czas, x.MasaKg)).ToList();

    /// <summary>Decyzja użytkownika. Po przyjęciu zwalnia też inne czekające ważenia, które teraz pasują.</summary>
    public static async Task RozstrzygnijAsync(AppDb db, int id, bool przyjmij)
    {
        var baza = await db.Pomiary.IgnoreQueryFilters().ToListAsync();
        if (baza.FirstOrDefault(p => p.Id == id) is not { } wybrany) return;
        wybrany.Stan = przyjmij ? StanPomiaru.Przyjety : StanPomiaru.Odrzucony;
        if (przyjmij)
            foreach (var p in baza.Where(p => p.Stan == StanPomiaru.DoSprawdzenia).OrderBy(p => p.Czas))
                if (Kontrola.Masa(Punkty(baza), new(p.Czas, p.MasaKg)) is null) p.Stan = StanPomiaru.Przyjety;
        await db.SaveChangesAsync();
    }
}
