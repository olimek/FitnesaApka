namespace FitnesAppka.Models;

/// <summary>Zjedzone w ciągu dnia: kalorie i gramy. Null = nie wiadomo, a nie zero.</summary>
public class DzienDiety
{
    public int Id { get; set; }
    public DateTime Dzien { get; set; }
    public double? Kcal { get; set; }
    public double? Bialko { get; set; }
    public double? Tluszcz { get; set; }
    public double? Weglowodany { get; set; }
    public double? Blonnik { get; set; }
}
