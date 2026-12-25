namespace FitnesAppka.Models;

/// <summary>Suma jednego dnia z Health Connect. Null = brak danych, a nie zero.</summary>
public class Aktywnosc
{
    public int Id { get; set; }
    public DateTime Dzien { get; set; }
    public int? Kroki { get; set; }
    /// <summary>Sen zakończony tego dnia.</summary>
    public int? SenMin { get; set; }
    public int? TreningMin { get; set; }
    public int? Treningi { get; set; }
}
