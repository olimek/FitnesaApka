namespace FitnesAppka.Models;

public enum Powod { Urlop, Choroba, Dieta, Trening, Inne }

/// <summary>Zdarzenie z jednego dnia, które tłumaczy zmianę masy.</summary>
public class Notatka
{
    public int Id { get; set; }
    public DateTime Dzien { get; set; }
    public Powod Powod { get; set; }
    public string Tekst { get; set; } = "";
}
