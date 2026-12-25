namespace FitnesAppka.Models;

/// <summary>Jeden zestaw obwodów w centymetrach. Puste pole = nie mierzono.</summary>
public class Obwod
{
    public int Id { get; set; }
    public DateTime Czas { get; set; }
    public double? Talia { get; set; }
    public double? Szyja { get; set; }
    public double? Klatka { get; set; }
    public double? Biodra { get; set; }
    public double? Ramie { get; set; }
    public double? Udo { get; set; }
    public double? Lydka { get; set; }
}
