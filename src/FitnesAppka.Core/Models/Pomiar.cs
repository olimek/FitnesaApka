namespace FitnesAppka.Models;

/// <summary>Czy ważenie liczy się do wyników.</summary>
public enum StanPomiaru { Przyjety, DoSprawdzenia, Odrzucony }

/// <summary>Jeden pomiar wagi. Czas lokalny telefonu.</summary>
public class Pomiar
{
    public int Id { get; set; }
    public DateTime Czas { get; set; }
    public double MasaKg { get; set; }
    /// <summary>Tłuszcz [%]. Null, gdy źródło nie podało wartości.</summary>
    public double? TluszczProc { get; set; }
    public double? Bmi { get; set; }
    /// <summary>Pozostałe kolumny z CSV (nagłówek → wartość) jako JSON.</summary>
    public string? Dodatkowe { get; set; }
    /// <summary>"CSV", "HC" (Health Connect) lub "CSV+HC".</summary>
    public string Zrodlo { get; set; } = "";
    /// <summary>Odrzucone zostają w bazie, żeby synchronizacja nie dodała ich ponownie.</summary>
    public StanPomiaru Stan { get; set; }
}
