using CommunityToolkit.Maui.Core;
using CommunityToolkit.Maui.Views;
using FitnesAppka.Models;
using FitnesAppka.Wyglad;
using Microsoft.Maui.Controls.Shapes;

namespace FitnesAppka.Views;

/// <summary>Aparat z półprzezroczystym szablonem poprzedniego zdjęcia i samowyzwalaczem 10 s. Szablon można zmienić, przygasić albo wyłączyć.</summary>
public class AparatPage : ContentPage
{
    readonly CameraView _aparat = new();
    readonly Label _licznik = new() { FontSize = 120, FontFamily = Pismo.Liczby, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center, TextColor = Colors.White };
    readonly Ujecie _ujecie;
    readonly List<Zdjecie> _dotad;
    readonly Image _szablon = new() { Aspect = Aspect.AspectFit, InputTransparent = true };
    readonly Label _opisSzablonu = new() { FontSize = 15, FontFamily = Pismo.Srednie, TextColor = Colors.White, VerticalOptions = LayoutOptions.Center };
    readonly Slider _moc = new()
    {
        Minimum = 0, Maximum = 0.8, MinimumTrackColor = Paleta.Akcja.Ciemny, MaximumTrackColor = Color.FromArgb("#5A6670"),
        ThumbColor = Paleta.Akcja.Ciemny, VerticalOptions = LayoutOptions.Center,
    };
    IReadOnlyList<CameraInfo> _kamery = new List<CameraInfo>();
    bool _zajety, _zamkniety;
    const string KluczMocy = "szablon_moc";

    public AparatPage(Ujecie ujecie, List<Zdjecie> dotad)
    {
        _ujecie = ujecie;
        _dotad = dotad;
        Title = "Nowe zdjęcie";
        BackgroundColor = Colors.Black;
        SafeAreaEdges = new SafeAreaEdges(SafeAreaRegions.Container);
        Shell.SetTabBarIsVisible(this, false);
        Shell.SetTitleView(this, Ui.Tekst(Title, 21, Pismo.Mocne));

        var siatka = new Grid { RowDefinitions = { new(GridLength.Star), new(GridLength.Auto), new(GridLength.Auto) } };
        var podglad = new Grid { Children = { _aparat, _szablon } };
        podglad.Add(_licznik);
        siatka.Add(podglad, 0, 0);
        if (dotad.Count > 0) siatka.Add(PasekSzablonu(), 0, 1);
        // Podgląd przedniego aparatu jest lustrzany, a zapisane zdjęcie nie. Szablon musi pasować do podglądu.
        _aparat.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CameraView.SelectedCamera))
                _szablon.ScaleX = _aparat.SelectedCamera?.Position == CameraPosition.Front ? -1 : 1;
        };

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
        siatka.Add(dol, 0, 2);
        Content = siatka;
    }

    View PasekSzablonu()
    {
        _moc.ValueChanged += (_, e) => _szablon.Opacity = e.NewValue;
        _moc.DragCompleted += (_, _) => Preferences.Default.Set(KluczMocy, _moc.Value);
        _moc.Value = Preferences.Default.Get(KluczMocy, 0.35);
        SemanticProperties.SetDescription(_moc, "Widoczność szablonu");
        var wybor = new ContentView { Content = _opisSzablonu, MinimumHeightRequest = 48 };
        Ui.Dotyk(wybor, WybierzSzablonAsync);
        var g = new Grid { ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star) }, ColumnSpacing = 12, Padding = new Thickness(20, 8, 20, 0) };
        g.Add(wybor, 0);
        g.Add(_moc, 1);
        Szablon(_dotad[^1]);
        return g;
    }

    void Szablon(Zdjecie? z)
    {
        _szablon.Source = z is null ? null : ImageSource.FromFile(System.IO.Path.Combine(Miejsca.Zdjecia, z.Plik));
        _szablon.IsVisible = _moc.IsVisible = z is not null;
        _opisSzablonu.Text = (z is null ? "Bez szablonu" : $"Szablon: {Zapis.Data(z.Czas)}") + "  ›";
        SemanticProperties.SetDescription(_opisSzablonu, z is null ? "Bez szablonu. Dotknij, aby wybrać zdjęcie." : $"Szablon ze zdjęcia {Zapis.DataPelna(z.Czas)}. Dotknij, aby zmienić.");
    }

    async Task WybierzSzablonAsync()
    {
        const string bez = "Bez szablonu";
        var opcje = _dotad.Select(z => z.Czas.ToString("d MMM yyyy, HH:mm", Zapis.Pl)).Reverse().ToArray();
        var wybor = await DisplayActionSheetAsync("Zdjęcie jako szablon", "Anuluj", null, opcje.Prepend(bez).ToArray());
        int nr = Array.IndexOf(opcje, wybor);
        if (wybor == bez) Szablon(null);
        else if (nr >= 0) Szablon(_dotad[_dotad.Count - 1 - nr]);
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
