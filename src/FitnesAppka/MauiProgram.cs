using FitnesAppka.Data;

namespace FitnesAppka;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();
        builder.Services.AddSingleton(_ => new AppDb(Path.Combine(FileSystem.AppDataDirectory, "fitnes.db3")));
        builder.Services.AddSingleton<Views.MainPage>();
        return builder.Build();
    }
}
