using FitnesAppka.Data;
using FitnesAppka.Models;
using FitnesAppka.Services;
using Microsoft.EntityFrameworkCore;

namespace FitnesAppka.Views;

public partial class MainPage : ContentPage
{
    readonly AppDb _db;

    public MainPage(AppDb db)
    {
        InitializeComponent();
        _db = db;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _db.Database.EnsureCreatedAsync();
        await OdswiezAsync();
    }

    async Task OdswiezAsync()
    {
        var pomiary = await _db.Pomiary.OrderByDescending(p => p.Czas).ToListAsync();
        ListaPomiarow.ItemsSource = pomiary;
        EtykietaInfo.Text = $"Pomiarów: {pomiary.Count}";
    }

    async void OnOdczytajHc(object? sender, EventArgs e)
    {
        try
        {
            var status = HealthConnectService.Status();
            if (status != 1) // SDK_AVAILABLE
            {
                EtykietaStatusu.Text = $"Health Connect niedostępny (status {status}).";
                return;
            }
            var pomiary = await HealthConnectService.OdczytajAsync(dniWstecz: 365);
            var (dodane, scalone) = await Scalanie.ZapiszAsync(_db, pomiary);
            EtykietaStatusu.Text = $"Health Connect: odczytano {pomiary.Count}, dodano {dodane}, scalono {scalone}.";
            await OdswiezAsync();
        }
        catch (Exception ex)
        {
            EtykietaStatusu.Text = $"Błąd Health Connect: {ex.Message}";
        }
    }

    async void OnImportCsv(object? sender, EventArgs e)
    {
        try
        {
            var plik = await FilePicker.Default.PickAsync(new PickOptions { PickerTitle = "Wybierz plik CSV z Renpho" });
            if (plik is null) return;

            var tekst = await File.ReadAllTextAsync(plik.FullPath);
            var pomiary = CsvImport.Parsuj(tekst);
            var (dodane, scalone) = await Scalanie.ZapiszAsync(_db, pomiary);
            EtykietaStatusu.Text = $"CSV: wierszy {pomiary.Count}, dodano {dodane}, scalono {scalone}.";
            await OdswiezAsync();
        }
        catch (Exception ex)
        {
            EtykietaStatusu.Text = $"Błąd importu CSV: {ex.Message}";
        }
    }

    void OnZgody(object? sender, EventArgs e) => HealthConnectService.OtworzZgody();
}
