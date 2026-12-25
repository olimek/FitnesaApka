using CommunityToolkit.Maui.Core;
using CommunityToolkit.Maui.Views;
using FitnesAppka.Models;

namespace FitnesAppka.Views;

/// <summary>Aparat z półprzezroczystym szablonem poprzedniego zdjęcia i samowyzwalaczem 10 s.</summary>
public class AparatPage : ContentPage
{
    readonly CameraView _aparat = new();
    readonly Label _licznik = new() { FontSize = 72, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center, TextColor = Colors.White };
    readonly Ujecie _ujecie;
    IReadOnlyList<CameraInfo> _kamery = new List<CameraInfo>();
    bool _zajety, _zamkniety;

    public AparatPage(Ujecie ujecie, Zdjecie? poprzednie)
    {
        _ujecie = ujecie;
        Title = "Nowe zdjęcie";

        var podglad = new Grid();
        podglad.Add(_aparat);
        if (poprzednie is not null)
            podglad.Add(new Image
            {
                Source = ImageSource.FromFile(Path.Combine(Miejsca.Zdjecia, poprzednie.Plik)),
                Opacity = 0.35, Aspect = Aspect.AspectFit, InputTransparent = true,
            });
        podglad.Add(_licznik);

        var siatka = new Grid { RowDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
        siatka.Add(podglad, 0, 0);
        var przyciski = Ui.Rzad(
            Ui.Przycisk("Zdjęcie", () => ZrobAsync(0)),
            Ui.Przycisk("Za 10 s", () => ZrobAsync(10)),
            Ui.Przycisk("Zmień aparat", ZmienAsync));
        przyciski.Padding = 8;
        siatka.Add(przyciski, 0, 1);
        Content = siatka;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _zamkniety = false;
        try { _kamery = await _aparat.GetAvailableCameras(CancellationToken.None); }
        catch (Exception ex) { await DisplayAlertAsync("Aparat", ex.Message, "OK"); }
    }

    protected override void OnDisappearing()
    {
        _zamkniety = true;
        base.OnDisappearing();
    }

    async Task ZmienAsync()
    {
        if (_kamery.Count < 2) return;
        var i = _kamery.ToList().FindIndex(k => k.Position != _aparat.SelectedCamera?.Position);
        if (i < 0) return;
        _aparat.SelectedCamera = _kamery[i];
        await Task.CompletedTask;
    }

    async Task ZrobAsync(int sekundy)
    {
        if (_zajety) return;
        _zajety = true;
        try
        {
            for (int s = sekundy; s > 0; s--)
            {
                _licznik.Text = s.ToString();
                await Task.Delay(1000);
                if (_zamkniety) return;
            }
            _licznik.Text = "";

            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            using var obraz = await _aparat.CaptureImage(limit.Token);
            var nazwa = $"{DateTime.Now:yyyyMMdd_HHmmss}_{_ujecie}.jpg";
            await using (var plik = File.Create(Path.Combine(Miejsca.Zdjecia, nazwa)))
                await obraz.CopyToAsync(plik);

            using var db = Miejsca.Baza();
            db.Zdjecia.Add(new Zdjecie { Czas = DateTime.Now, Ujecie = _ujecie, Plik = nazwa });
            await db.SaveChangesAsync();
            await Navigation.PopAsync();
        }
        finally
        {
            _licznik.Text = "";
            _zajety = false;
        }
    }
}
