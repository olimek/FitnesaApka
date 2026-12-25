using FitnesAppka.Models;
using Microsoft.EntityFrameworkCore;

namespace FitnesAppka.Views;

/// <summary>Zdjęcia sylwetki: nowe zdjęcie z szablonem i porównanie "przed/po" suwakiem.</summary>
public class ZdjeciaPage : ContentPage
{
    static readonly string[] Ujecia = { "Przód", "Bok", "Tył" };

    readonly Picker _ujecie = new() { ItemsSource = Ujecia, SelectedIndex = 0, Title = "Ujęcie" };
    readonly Picker _przed = new() { Title = "Przed" };
    readonly Picker _po = new() { Title = "Po" };
    readonly Image _obrazPrzed = new() { Aspect = Aspect.AspectFit };
    readonly Image _obrazPo = new() { Aspect = Aspect.AspectFit };
    readonly Slider _suwak = new() { Minimum = 0, Maximum = 1, Value = 0.5 };
    readonly Label _opis = Ui.Tekst("", 12);
    List<Zdjecie> _zdjecia = new();
    bool _laduje;

    public ZdjeciaPage()
    {
        Title = "Zdjęcia";
        _ujecie.SelectedIndexChanged += async (_, _) => await OdswiezAsync();
        _przed.SelectedIndexChanged += (_, _) => Pokaz();
        _po.SelectedIndexChanged += (_, _) => Pokaz();
        _suwak.ValueChanged += (_, _) => Przytnij();
        _obrazPo.SizeChanged += (_, _) => Przytnij();

        var siatka = new Grid
        {
            Padding = 16,
            RowDefinitions =
            {
                new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Auto),
                new(GridLength.Star), new(GridLength.Auto), new(GridLength.Auto),
            },
        };
        siatka.Add(_ujecie, 0, 0);
        siatka.Add(Ui.Rzad(Ui.Przycisk("Nowe zdjęcie", NoweAsync), Ui.Przycisk("Usuń \"po\"", UsunAsync)), 0, 1);
        var daty = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star) }, ColumnSpacing = 8 };
        daty.Add(_przed, 0, 0);
        daty.Add(_po, 1, 0);
        siatka.Add(daty, 0, 2);
        var porownanie = new Grid();
        porownanie.Add(_obrazPrzed);
        porownanie.Add(_obrazPo);
        siatka.Add(porownanie, 0, 3);
        siatka.Add(_suwak, 0, 4);
        siatka.Add(_opis, 0, 5);
        Content = siatka;
    }

    Ujecie Wybrane => (Ujecie)Math.Max(0, _ujecie.SelectedIndex);

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await OdswiezAsync();
    }

    async Task OdswiezAsync()
    {
        _laduje = true;
        using var db = Miejsca.Baza();
        var u = Wybrane;
        _zdjecia = await db.Zdjecia.AsNoTracking().Where(z => z.Ujecie == u).OrderBy(z => z.Czas).ToListAsync();
        var opisy = _zdjecia.Select(z => z.Czas.ToString("dd.MM.yyyy HH:mm")).ToList();
        _przed.ItemsSource = opisy;
        _po.ItemsSource = opisy.ToList();
        _przed.SelectedIndex = _zdjecia.Count > 0 ? 0 : -1;
        _po.SelectedIndex = _zdjecia.Count - 1;
        _laduje = false;
        Pokaz();
    }

    static ImageSource? Zrodlo(Zdjecie? z) =>
        z is null ? null : ImageSource.FromFile(Path.Combine(Miejsca.Zdjecia, z.Plik));

    Zdjecie? Z(Picker p) => p.SelectedIndex >= 0 && p.SelectedIndex < _zdjecia.Count ? _zdjecia[p.SelectedIndex] : null;

    void Pokaz()
    {
        if (_laduje) return;
        _obrazPrzed.Source = Zrodlo(Z(_przed));
        _obrazPo.Source = Zrodlo(Z(_po));
        _opis.Text = _zdjecia.Count == 0 ? "Brak zdjęć w tym ujęciu." : "Suwak: z lewej \"przed\", z prawej \"po\".";
        Przytnij();
    }

    /// <summary>Zdjęcie "po" widać tylko na prawo od suwaka, "przed" tylko na lewo.</summary>
    void Przytnij()
    {
        double w = _obrazPo.Width, h = _obrazPo.Height;
        if (w <= 0 || h <= 0) return;
        double x = w * _suwak.Value;
        _obrazPrzed.Clip = new Microsoft.Maui.Controls.Shapes.RectangleGeometry(new Rect(0, 0, x, h));
        _obrazPo.Clip = new Microsoft.Maui.Controls.Shapes.RectangleGeometry(new Rect(x, 0, w - x, h));
    }

    async Task NoweAsync()
    {
        var zgoda = await Permissions.RequestAsync<Permissions.Camera>();
        if (zgoda != PermissionStatus.Granted)
        {
            await DisplayAlertAsync("Aparat", "Brak zgody na aparat.", "OK");
            return;
        }
        await Navigation.PushAsync(new AparatPage(Wybrane, _zdjecia.LastOrDefault()));
    }

    async Task UsunAsync()
    {
        var z = Z(_po);
        if (z is null || !await DisplayAlertAsync("Usunąć zdjęcie?", $"{z.Czas:dd.MM.yyyy HH:mm}", "Usuń", "Anuluj")) return;
        using var db = Miejsca.Baza();
        await db.Zdjecia.Where(x => x.Id == z.Id).ExecuteDeleteAsync();
        File.Delete(Path.Combine(Miejsca.Zdjecia, z.Plik));
        await OdswiezAsync();
    }
}
