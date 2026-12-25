namespace FitnesAppka.Services;

/// <summary>Podziałki osi wykresu: okrągłe liczby i początki miesięcy.</summary>
public static class Osie
{
    /// <summary>Podziałki co 1, 2 lub 5 × 10ⁿ obejmujące cały zakres, ok. <paramref name="ile"/> odstępów.</summary>
    /// <param name="najmniej">Najmniejsza rozpiętość osi, żeby drobne wahania nie wyglądały na duże.</param>
    public static List<double> Liczby(double min, double max, int ile = 4, double najmniej = 1)
    {
        if (max - min < najmniej) { double s = (min + max) / 2; min = s - najmniej / 2; max = s + najmniej / 2; }
        double surowy = (max - min) / ile, rzad = Math.Pow(10, Math.Floor(Math.Log10(surowy)));
        double krok = new[] { 1.0, 2, 5, 10 }.First(m => m * rzad >= surowy * 0.999) * rzad;
        long od = (long)Math.Floor(min / krok + 1e-9), do_ = (long)Math.Ceiling(max / krok - 1e-9);
        return Enumerable.Range(0, (int)(do_ - od) + 1).Select(i => Math.Round((od + i) * krok, 6)).ToList();
    }

    /// <summary>Podziałki czasu: początki miesięcy (co 1, 2, 3, 6 lub 12), a dla krótkich zakresów równe odstępy dni.</summary>
    public static List<DateTime> Daty(DateTime od, DateTime do_, int najwyzej = 5)
    {
        double dni = (do_ - od).TotalDays;
        if (dni <= 62)
        {
            int krok = new[] { 1, 2, 7, 14, 21 }.First(k => dni / k <= najwyzej || k == 21);
            var lista = new List<DateTime>();
            for (var d = do_.Date; d >= od; d = d.AddDays(-krok)) lista.Insert(0, d);
            return lista;
        }
        int[] kroki = { 1, 2, 3, 6, 12, 24, 60, 120 };
        foreach (var k in kroki)
        {
            var lista = new List<DateTime>();
            for (var m = new DateTime(od.Year, 1, 1); m <= do_; m = m.AddMonths(k))
                if (m >= od) lista.Add(m);
            if (lista.Count <= najwyzej) return lista;
        }
        return new() { od, do_ };
    }
}
