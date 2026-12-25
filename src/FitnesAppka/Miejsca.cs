using FitnesAppka.Data;

namespace FitnesAppka;

/// <summary>Ścieżki danych aplikacji.</summary>
public static class Miejsca
{
    public static string PlikBazy => Path.Combine(FileSystem.AppDataDirectory, "fitnes.db3");

    public static string Zdjecia
    {
        get
        {
            var k = Path.Combine(FileSystem.AppDataDirectory, "zdjecia");
            Directory.CreateDirectory(k);
            return k;
        }
    }

    public static AppDb Baza() => new(PlikBazy);
}
