namespace FitnesAppka.Models;

/// <summary>Jeden pomiar wagi. Czas w czasie lokalnym telefonu.</summary>
public class Pomiar
{
    public int Id { get; set; }
    public DateTime Czas { get; set; }
    public double MasaKg { get; set; }
    /// <summary>Tłuszcz [%]. Null, gdy waga nie podała wartości.</summary>
    public double? TluszczProc { get; set; }
    public double? Bmi { get; set; }
    /// <summary>Źródło: "CSV", "HC" (Health Connect) lub połączone, np. "CSV+HC".</summary>
    public string Zrodlo { get; set; } = "";
}
