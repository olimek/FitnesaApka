using CommunityToolkit.Maui.Core;
using CommunityToolkit.Maui.Views;
using FitnesAppka.Models;
using FitnesAppka.Wyglad;
using Microsoft.Maui.Controls.Shapes;

namespace FitnesAppka.Views;

/// <summary>Aparat z półprzezroczystym szablonem poprzedniego zdjęcia i samowyzwalaczem 10 s.</summary>
public class AparatPage : ContentPage
{
    readonly CameraView _aparat = new();
    readonly Label _licznik = new() { FontSize = 120, FontFamily = Pismo.Liczby, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center, TextColor = Colors.White };
    readonly Ujecie _ujecie;
    IReadOnlyList<CameraInfo> _kamery = new List<CameraInfo>();
    bool _zajety, _zamkniety;

    public AparatPage(Ujecie ujecie, Zdjecie? poprzednie)
    {
        _ujecie = ujecie;
        Title = "Nowe zdjęcie";
        BackgroundColor = Colors.Black;
        SafeAreaEdges = new SafeAreaEdges(SafeAreaRegions.Container);
        Shell.SetTabBarIsVisible(this, false);
        Shell.SetTitleView(this, Ui.Tekst(Title, 21, Pismo.Mocne));

        var siatka = new Grid { RowDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
        var podglad = new Grid { Children = { _aparat } };
        if (poprzednie is not null)
        {
            var szablon = new Image
            {
                Source = ImageSource.FromFile(System.IO.Path.Combine(Miejsca.Zdjecia, poprzednie.Plik)),
                Opacity = 0.35, Aspect = Aspect.AspectFit, InputTransparent = true,
            };
            podglad.Add(szablon);
        }
        podglad.Add(_licznik);
        siatka.Add(podglad, 0, 0);

        var spust = new Border
        {
            WidthRequest = 76, HeightRequest = 76, StrokeThickness = 5, Stroke = Colors.White, BackgroundColor = Colors.White, Padding = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 38 }, HorizontalOptions = LayoutOptions.Center,
        };
        SemanticProperties.SetDescription(spust, "Zrób zdjęcie");
        Ui.Dotyk(spust, () => ZrobAsync(0));

        var dol = new Grid
        {
            ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto), new(GridLength.Star) }, Padding = new Thickness(20, 18, 20, 28),
        };
        dol.Add(Narzedzie("samowyzwalacz.png", "Za 10 s", () => ZrobAsync(10)), 0);
        dol.Add(spust, 1);
        dol.Add(Narzedzie("zmien_aparat.png", "Zmień aparat", ZmienAsync), 2);
        siatka.Add(dol, 0, 1);
        Content = siatka;
    }

    static View Narzedzie(string ikona, string opis, Func<Task> akcja)
    {
        var v = new VerticalStackLayout
        {
            Spacing = 4, VerticalOptions = LayoutOptions.Center, HorizontalOptions = LayoutOptions.Center, MinimumHeightRequest = 48,
            Children =
            {
                new Image { Source = ikona, WidthRequest = 28, HeightRequest = 28 },
                new Label { Text = opis, FontSize = 14, FontFamily = Pismo.Srednie, TextColor = Colors.White, HorizontalOptions = LayoutOptions.Center },
            },
        };
        SemanticProperties.SetDescription(v, opis);
        Ui.Dotyk(v, akcja);
        return v;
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
            await using (var plik = File.Create(System.IO.Path.Combine(Miejsca.Zdjecia, nazwa)))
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
