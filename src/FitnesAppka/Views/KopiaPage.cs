using System.Globalization;
using FitnesAppka.Services;

namespace FitnesAppka.Views;

/// <summary>Kopia zapasowa, odtworzenie, eksport CSV i wzrost do BMI.</summary>
public class KopiaPage : ContentPage
{
    readonly Entry _wzrost = new() { Keyboard = Keyboard.Numeric, Placeholder = "puste = z BMI w CSV" };
    readonly Label _status = Ui.Tekst("", 12);

    public KopiaPage()
    {
        Title = "Kopia";
        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = 16, Spacing = 8,
                Children =
                {
                    Ui.Tekst("Dane są tylko na telefonie. Odinstalowanie aplikacji je usuwa.", 12),
                    Ui.Przycisk("Utwórz kopię (ZIP)", KopiaAsync),
                    Ui.Przycisk("Odtwórz z kopii", OdtworzAsync),
                    Ui.Przycisk("Eksportuj CSV", EksportAsync),
                    Ui.Tekst("Wzrost [cm]", 16, true), _wzrost,
                    Ui.Przycisk("Zapisz wzrost", ZapiszWzrostAsync),
                    _status,
                },
            },
        };
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        var cm = Preferences.Default.Get("wzrost_cm", 0.0);
        _wzrost.Text = cm > 0 ? cm.ToString("0") : "";
    }

    Task ZapiszWzrostAsync()
    {
        var t = _wzrost.Text?.Trim().Replace(',', '.');
        if (string.IsNullOrEmpty(t)) Preferences.Default.Remove("wzrost_cm");
        else if (double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var cm) && cm is > 100 and < 250)
            Preferences.Default.Set("wzrost_cm", cm);
        else throw new FormatException("Podaj wzrost w cm (100–250).");
        _status.Text = "Zapisano.";
        return Task.CompletedTask;
    }

    static Task UdostepnijAsync(string sciezka) =>
        Share.Default.RequestAsync(new ShareFileRequest { Title = "Zapisz plik", File = new ShareFile(sciezka) });

    async Task KopiaAsync()
    {
        var sciezka = Path.Combine(FileSystem.CacheDirectory, $"fitnesappka_{DateTime.Now:yyyyMMdd_HHmm}.zip");
        using (var db = Miejsca.Baza())
        await using (var plik = File.Create(sciezka))
            await Kopia.UtworzAsync(db, Miejsca.Zdjecia, plik);
        await UdostepnijAsync(sciezka);
    }

    async Task OdtworzAsync()
    {
        var wybrany = await FilePicker.Default.PickAsync(new PickOptions { PickerTitle = "Kopia ZIP" });
        if (wybrany is null) return;
        if (!await DisplayAlertAsync("Odtworzyć kopię?", "Obecne dane w aplikacji zostaną zastąpione.", "Zastąp", "Anuluj")) return;

        // ZIP wymaga strumienia z przewijaniem.
        using var pamiec = new FileStream(Path.Combine(FileSystem.CacheDirectory, "odtwarzanie.zip"), FileMode.Create,
            FileAccess.ReadWrite, FileShare.None, 4096, FileOptions.DeleteOnClose);
        await using (var zrodlo = await wybrany.OpenReadAsync())
            await zrodlo.CopyToAsync(pamiec);
        pamiec.Position = 0;

        using var db = Miejsca.Baza();
        var dane = await Kopia.OdtworzAsync(db, Miejsca.Zdjecia, pamiec);
        _status.Text = $"Odtworzono: pomiary {dane.Pomiary.Count}, obwody {dane.Obwody.Count}, zdjęcia {dane.Zdjecia.Count}.";
    }

    async Task EksportAsync()
    {
        var sciezka = Path.Combine(FileSystem.CacheDirectory, $"pomiary_{DateTime.Now:yyyyMMdd}.csv");
        using (var db = Miejsca.Baza())
            await File.WriteAllTextAsync(sciezka, await Kopia.CsvAsync(db));
        await UdostepnijAsync(sciezka);
    }
}
