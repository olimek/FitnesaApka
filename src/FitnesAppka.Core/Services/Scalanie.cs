using FitnesAppka.Data;
using FitnesAppka.Models;
using Microsoft.EntityFrameworkCore;

namespace FitnesAppka.Services;

/// <summary>Zapis pomiarów. Pomiar w odstępie ≤ 60 s od istniejącego jest scalany, nie dublowany.</summary>
public static class Scalanie
{
    public const int OknoSekund = 60;

    public static async Task<(int dodane, int scalone)> ZapiszAsync(AppDb db, IEnumerable<Pomiar> nowe)
    {
        int dodane = 0, scalone = 0;
        var baza = await db.Pomiary.ToListAsync();

        foreach (var p in nowe.OrderBy(x => x.Czas))
        {
            var istniejacy = baza.FirstOrDefault(x => Math.Abs((x.Czas - p.Czas).TotalSeconds) <= OknoSekund);
            if (istniejacy is null)
            {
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
}
