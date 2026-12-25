using FitnesAppka.Models;
using FitnesAppka.Wyglad;
using Microsoft.EntityFrameworkCore;
using Microsoft.Maui.Controls.Shapes;

namespace FitnesAppka.Views;

/// <summary>Porównanie dwóch zdjęć tego samego ujęcia: przesuń palcem po zdjęciu.</summary>
public class ZdjeciaPage : Strona
{
    readonly Przelacznik _wybor = new(new[] { "Przód", "Bok", "Tył" }, 0);
    readonly Grid _srodek = new();
    readonly Button _nowe;
    Ujecie _ujecie;
    List<Zdjecie> _zdjecia = new();
    Zdjecie? _przed, _po;

    public ZdjeciaPage() : base("Zdjęcia")
    {
        _wybor.Zmieniono += async i => { _ujecie = (Ujecie)i; _przed = _po = null; await Ui.Bezpiecznie(OdswiezAsync); };
        _nowe = Ui.Glowny("Zrób zdjęcie", NoweAsync);
        var g = new Grid
        {
            Padding = new Thickness(20, 12, 20, 16), RowSpacing = 12,
            RowDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) },
        };
        g.Add(_wybor, 0, 0);
        g.Add(_srodek, 0, 1);
        g.Add(_nowe, 0, 2);
        Content = g;
    }

    protected override async Task OdswiezAsync()
    {
        using var db = Miejsca.Baza();
        var u = _ujecie;
        _zdjecia = await db.Zdjecia.AsNoTracking().Where(z => z.Ujecie == u).OrderBy(z => z.Czas).ToListAsync();
        // Wybór użytkownika zostaje, dopóki zdjęcie istnieje. Domyślnie pierwsze i ostatnie.
        _przed = _zdjecia.FirstOrDefault(z => z.Id == _przed?.Id) ?? _zdjecia.FirstOrDefault();
        _po = _zdjecia.FirstOrDefault(z => z.Id == _po?.Id) ?? _zdjecia.LastOrDefault();
        Pokaz();
    }

    static Image Obraz(Zdjecie z) => new() { Source = ImageSource.FromFile(System.IO.Path.Combine(Miejsca.Zdjecia, z.Plik)), Aspect = Aspect.AspectFit };

    void Pokaz()
    {
        _srodek.Children.Clear();
        _srodek.RowDefinitions.Clear();
        if (_zdjecia.Count == 0)
        {
            var opis = _ujecie switch { Ujecie.Przod => "przodem", Ujecie.Bok => "bokiem", _ => "tyłem" };
            _srodek.Add(Ui.Pusto($"Pierwsze zdjęcie {opis}",
                "Postaw telefon na wysokości pasa, 2–3 m od siebie, i włącz samowyzwalacz. Przy następnym zdjęciu poprzednie będzie widać jako szablon."));
            return;
        }
        _srodek.RowDefinitions.Add(new(GridLength.Star));
        _srodek.RowDefinitions.Add(new(GridLength.Auto));

        if (_zdjecia.Count == 1)
        {
            _srodek.Add(Obraz(_zdjecia[0]), 0, 0);
            _srodek.Add(Ui.Wiersz(Zapis.DataPelna(_zdjecia[0].Czas), "Po drugim zdjęciu porównasz je tutaj", null, () => WybierzAsync(false)), 0, 1);
            return;
        }

        var (a, b) = (Obraz(_przed!), Obraz(_po!));
        var uchwyt = new BoxView { WidthRequest = 3, HorizontalOptions = LayoutOptions.Start, Color = Paleta.Tasma.Jasny, InputTransparent = true };
        var galka = new Border
        {
            WidthRequest = 40, HeightRequest = 40, StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 20 },
            BackgroundColor = Paleta.Tasma.Jasny, HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Center, InputTransparent = true,
            Content = new Label { Text = "‹ ›", FontSize = 18, TextColor = Paleta.NaTasmie.Jasny, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center },
        };
        double udzial = 0.5, start = 0;
        var ramka = new Grid { Children = { a, b, uchwyt, galka }, BackgroundColor = Colors.Transparent };
        void Przytnij()
        {
            double w = ramka.Width, h = ramka.Height;
            if (w <= 0 || h <= 0) return;
            double x = w * udzial;
            a.Clip = new RectangleGeometry(new Rect(0, 0, x, h));
            b.Clip = new RectangleGeometry(new Rect(x, 0, w - x, h));
            uchwyt.TranslationX = x - 1.5;
            galka.TranslationX = x - 20;
        }
        ramka.SizeChanged += (_, _) => Przytnij();
        var ruch = new PanGestureRecognizer();
        ruch.PanUpdated += (_, e) =>
        {
            if (e.StatusType == GestureStatus.Started) start = udzial;
            if (e.StatusType != GestureStatus.Running) return;
            udzial = Math.Clamp(start + e.TotalX / ramka.Width, 0, 1);
            Przytnij();
        };
        ramka.GestureRecognizers.Add(ruch);
        SemanticProperties.SetDescription(ramka, $"Porównanie: z lewej {Zapis.DataPelna(_przed!.Czas)}, z prawej {Zapis.DataPelna(_po!.Czas)}");
        _srodek.Add(ramka, 0, 0);

        var daty = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star) }, ColumnSpacing = 10, Margin = new Thickness(0, 10, 0, 0) };
        daty.Add(Ui.Drugi(Zapis.Data(_przed!.Czas), () => WybierzAsync(true)), 0);
        daty.Add(Ui.Drugi(Zapis.Data(_po!.Czas), () => WybierzAsync(false)), 1);
        _srodek.Add(daty, 0, 1);
    }

    /// <summary>Wybór zdjęcia z listy dat albo usunięcie bieżącego.</summary>
    async Task WybierzAsync(bool przed)
    {
        var obecne = (przed ? _przed : _po)!;
        var usun = $"Usuń zdjęcie z {Zapis.Data(obecne.Czas)}";
        var opcje = _zdjecia.Select(z => z.Czas.ToString("d MMM yyyy, HH:mm", Zapis.Pl)).Reverse().ToArray();
        var wybor = await DisplayActionSheetAsync(przed ? "Zdjęcie po lewej" : "Zdjęcie po prawej", "Anuluj", usun, opcje);
        if (wybor == usun)
        {
            if (!await DisplayAlertAsync("Usunąć zdjęcie?", "Tego nie da się cofnąć.", "Usuń", "Anuluj")) return;
            using var db = Miejsca.Baza();
            await db.Zdjecia.Where(x => x.Id == obecne.Id).ExecuteDeleteAsync();
            File.Delete(System.IO.Path.Combine(Miejsca.Zdjecia, obecne.Plik));
            await OdswiezAsync();
            return;
        }
        int nr = Array.IndexOf(opcje, wybor);
        if (nr < 0) return;
        var nowe = _zdjecia[_zdjecia.Count - 1 - nr];
        if (przed) _przed = nowe; else _po = nowe;
        Pokaz();
    }

    async Task NoweAsync()
    {
        if (await Permissions.RequestAsync<Permissions.Camera>() != PermissionStatus.Granted)
        {
            if (await DisplayAlertAsync("Brak zgody na aparat", "Zezwól na aparat w ustawieniach aplikacji.", "Otwórz ustawienia", "Nie teraz"))
                AppInfo.ShowSettingsUI();
            return;
        }
        _po = null; // Po powrocie pokaż najnowsze.
        await Navigation.PushAsync(new AparatPage(_ujecie, _zdjecia.LastOrDefault()));
    }
}
