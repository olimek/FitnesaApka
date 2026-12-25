using CommunityToolkit.Maui;
using FitnesAppka.Wyglad;

namespace FitnesAppka;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>().UseMauiCommunityToolkitCamera().ConfigureFonts(f =>
        {
            f.AddFont("Barlow-Regular.ttf", Pismo.Zwykle);
            f.AddFont("Barlow-Medium.ttf", Pismo.Srednie);
            f.AddFont("Barlow-SemiBold.ttf", Pismo.Mocne);
            f.AddFont("BarlowSemiCondensed-SemiBold.ttf", Pismo.Liczby);
        });
        // Na x64 (emulator) nieustawione minimum (NaN) rzutuje się na int.MaxValue zamiast 0 i rozciąga każdy element.
        Microsoft.Maui.Handlers.ViewHandler.ViewMapper.AppendToMapping(nameof(IView.MinimumWidth), (h, v) =>
        {
            if (double.IsNaN(v.MinimumWidth)) (h.PlatformView as Android.Views.View)?.SetMinimumWidth(0);
        });
        Microsoft.Maui.Handlers.ViewHandler.ViewMapper.AppendToMapping(nameof(IView.MinimumHeight), (h, v) =>
        {
            if (double.IsNaN(v.MinimumHeight)) (h.PlatformView as Android.Views.View)?.SetMinimumHeight(0);
        });
        return builder.Build();
    }
}
