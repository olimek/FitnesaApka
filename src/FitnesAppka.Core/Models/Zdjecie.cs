namespace FitnesAppka.Models;

public enum Ujecie { Przod, Bok, Tyl }

/// <summary>Zdjęcie sylwetki. Plik leży w katalogu zdjęć aplikacji, baza trzyma samą nazwę.</summary>
public class Zdjecie
{
    public int Id { get; set; }
    public DateTime Czas { get; set; }
    public Ujecie Ujecie { get; set; }
    public string Plik { get; set; } = "";
}
