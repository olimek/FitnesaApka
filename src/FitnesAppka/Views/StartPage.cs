using FitnesAppka.Models;
using FitnesAppka.Services;
using Microsoft.EntityFrameworkCore;

namespace FitnesAppka.Views;

/// <summary>Ekran główny: masa, talia, zdjęcia, synchronizacja i lista pomiarów.</summary>
public class StartPage : ContentPage
{
    readonly Label _masa = Ui.Tekst("—", 40, true);
    readonly Label _masaOpis = Ui.Tekst("");
    readonly Label _talia = Ui.Tekst("");
    readonly Label _zdjecia = Ui.Tekst("");
    readonly Label _status = Ui.Tekst("", 12);
    readonly CollectionView _lista = new() { SelectionMode = SelectionMode.Single };
    bool _synchronizuje;

    public StartPage()
    {
        Title = "Start";
        _lista.ItemTemplate = new DataTemplate(() =>
        {
            var l = new Label { Padding = new Thickness(4, 10) };
            l.SetBinding(Label.TextProperty, nameof(Wiersz.Opis));
            return l;
        });
        _lista.SelectionChanged += async (_, e) =>
        {
            if (e.CurrentSelection.FirstOrDefault() is not Wiersz w) return;
            _lista.SelectedItem = null;
            await Navigation.PushAsync(new SzacunkiPage(w.Pomiar));
        };

        var gora = new VerticalStackLayout
        {
            Spacing = 4,
            Children =
            {
                _masa, _masaOpis, _talia, _zdjecia,
                Ui.Rzad(
                    Ui.Przycisk("Synchronizuj", () => SynchronizujAsync(pros: true)),
                    Ui.Przycisk("Import CSV", ImportAsync)),
                _status,
            },
        };
        var siatka = new Grid { Padding = 16, RowDefinitions = { new(GridLength.Auto), new(GridLength.Star) } };
        siatka.Add(gora, 0, 0);
        siatka.Add(_lista, 0, 1);
        Content = siatka;
    }

    record Wiersz(Pomiar Pomiar, string Opis);

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            await OdswiezAsync();
            // Cicha synchronizacja przy wejściu, tylko gdy zgoda już jest.
            if (HealthConnectService.Dostepny() && HealthConnectService.Nadana(ZgodyZdrowia.Masa))
                await SynchronizujAsync(pros: false);
        }
        catch (Exception ex) { _status.Text = ex.Message; }
    }

    async Task OdswiezAsync()
    {
        using var db = Miejsca.Baza();
        var pomiary = await db.Pomiary.OrderByDescending(p => p.Czas).ToListAsync();
        var talie = await db.Obwody.Where(o => o.Talia != null).OrderByDescending(o => o.Czas).Take(1).ToListAsync();
        var liczbaZdjec = await db.Zdjecia.CountAsync();

        var ostatni = pomiary.FirstOrDefault();
        _masa.Text = Ui.Liczba(ostatni?.MasaKg, "kg", "0.00");
        if (ostatni is null)
            _masaOpis.Text = "Brak pomiarów. Zsynchronizuj lub zaimportuj CSV.";
        else
        {
            var miesiac = pomiary.FirstOrDefault(p => p.Czas <= ostatni.Czas.AddDays(-30));
            _masaOpis.Text = $"{ostatni.Czas:dd.MM.yyyy HH:mm}" +
                             (miesiac is null ? "" : $" · {ostatni.MasaKg - miesiac.MasaKg:+0.0;-0.0;0.0} kg od {miesiac.Czas:dd.MM}");
        }
        _talia.Text = talie.Count == 0 ? "Talia: —" : $"Talia: {talie[0].Talia:0.0} cm ({talie[0].Czas:dd.MM.yyyy})";
        _zdjecia.Text = $"Zdjęcia: {liczbaZdjec}";
        _lista.ItemsSource = pomiary.Select(p => new Wiersz(p,
            $"{p.Czas:dd.MM.yyyy HH:mm}    {p.MasaKg:0.00} kg    {Ui.Liczba(p.TluszczProc, "%")}")).ToList();
    }

    async Task SynchronizujAsync(bool pros)
    {
        if (_synchronizuje) return;
        _synchronizuje = true;
        try
        {
            if (!HealthConnectService.Dostepny())
            {
                _status.Text = "Health Connect niedostępny na tym telefonie.";
                return;
            }
            if (pros) await HealthConnectService.PoprosOZgodyAsync();
            if (!HealthConnectService.Nadana(ZgodyZdrowia.Masa))
            {
                _status.Text = "Brak zgody na odczyt masy. Nadaj ją w Health Connect → Uprawnienia aplikacji.";
                return;
            }
            var pomiary = await HealthConnectService.OdczytajAsync();
            using var db = Miejsca.Baza();
            var (dodane, scalone) = await Scalanie.ZapiszAsync(db, pomiary);
            _status.Text = $"Health Connect: odczytano {pomiary.Count}, nowych {dodane}, znanych {scalone}." +
                           (HealthConnectService.Nadana(ZgodyZdrowia.Historia) ? "" : " Bez zgody na historię: tylko 30 dni.");
            await OdswiezAsync();
        }
        catch (Exception ex) { _status.Text = $"Błąd synchronizacji: {ex.Message}"; }
        finally { _synchronizuje = false; }
    }

    async Task ImportAsync()
    {
        var plik = await FilePicker.Default.PickAsync(new PickOptions { PickerTitle = "Plik CSV z Renpho Health" });
        if (plik is null) return;
        using var strumien = await plik.OpenReadAsync();
        using var czytnik = new StreamReader(strumien);
        var pomiary = CsvImport.Parsuj(await czytnik.ReadToEndAsync());
        using var db = Miejsca.Baza();
        var (dodane, scalone) = await Scalanie.ZapiszAsync(db, pomiary);
        _status.Text = $"CSV: wierszy {pomiary.Count}, nowych {dodane}, scalonych {scalone}.";
        await OdswiezAsync();
    }
}
