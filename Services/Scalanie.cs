using FitnesAppka.Data;
using FitnesAppka.Models;
using Microsoft.EntityFrameworkCore;

namespace FitnesAppka.Services;

/// <summary>Zapis pomiarów. Pomiary w odstępie ≤ 60 s od istniejącego są scalane, nie dublowane.</summary>
public static class Scalanie
{
    public const int OknoSekund = 60;

    public static async Task<(int dodane, int scalone)> ZapiszAsync(AppDb db, IEnumerable<Pomiar> nowe)
    {
        int dodane = 0, scalone = 0;

        foreach (var p in nowe.OrderBy(x => x.Czas))
        {
            var istniejacy = await db.Pomiary
                .Where(x => x.Czas >= p.Czas.AddSeconds(-OknoSekund) && x.Czas <= p.Czas.AddSeconds(OknoSekund))
                .OrderBy(x => x.Czas)
                .FirstOrDefaultAsync();

            if (istniejacy is null)
            {
                db.Pomiary.Add(p);
                dodane++;
            }
            else
            {
                // Uzupełnij tylko brakujące pola, nie nadpisuj istniejących.
                istniejacy.TluszczProc ??= p.TluszczProc;
                istniejacy.Bmi ??= p.Bmi;
                if (!istniejacy.Zrodlo.Split('+').Contains(p.Zrodlo))
                    istniejacy.Zrodlo = $"{istniejacy.Zrodlo}+{p.Zrodlo}";
                scalone++;
            }
            await db.SaveChangesAsync();
        }
        return (dodane, scalone);
    }
}
