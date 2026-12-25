using FitnesAppka.Models;
using FitnesAppka.Wyglad;
using Microsoft.EntityFrameworkCore;

namespace FitnesAppka.Views;

/// <summary>Zapis notatek na ekranie.</summary>
static class Notatki
{
    public static readonly string[] Powody = { "Urlop", "Choroba", "Dieta", "Trening", "Inne" };

    public static string Opis(Notatka n) => n.Tekst.Length == 0 ? Powody[(int)n.Powod] : n.Powod == Powod.Inne ? n.Tekst : $"{Powody[(int)n.Powod]}, {n.Tekst}";

    public static Grid Wiersz(Notatka n, INavigation nawigacja, bool zData = true)
    {
        var opis = string.Join(", ", new[] { zData ? Zapis.Data(n.Dzien) : "", n.Tekst }.Where(x => x.Length > 0));
        return Ui.Wiersz(Powody[(int)n.Powod], opis.Length > 0 ? opis : null, null, () => nawigacja.PushAsync(new NotatkaPage(n)));
    }
}

/// <summary>Dodanie albo zmiana notatki. Id = 0 oznacza nową.</summary>
public class NotatkaPage : Strona
{
    public NotatkaPage(Notatka n) : base(n.Id == 0 ? "Nowa notatka" : "Notatka")
    {
        Zadanie();
        var data = new DatePicker { Date = n.Dzien, MaximumDate = DateTime.Today, Format = "d MMMM yyyy", FontFamily = Pismo.Srednie, FontSize = 17 }
            .Barwa(DatePicker.TextColorProperty, Paleta.Atrament);
        var powod = n.Powod;
        var wybor = new Przelacznik(Notatki.Powody, (int)powod, przewijany: true);
        wybor.Zmieniono += i => powod = (Powod)i;
        var tekst = new Editor
        {
            Text = n.Tekst, Placeholder = "Szczegóły, jeśli chcesz", MaxLength = 200, FontFamily = Pismo.Zwykle, FontSize = 17,
            AutoSize = EditorAutoSizeOption.TextChanges, MinimumHeightRequest = 96, BackgroundColor = Colors.Transparent,
        }.Barwa(Editor.TextColorProperty, Paleta.Atrament).Barwa(Editor.PlaceholderColorProperty, Paleta.Przygaszony);
        var pole = Ui.Pole(tekst, Paleta.Powierzchnia, 22);
        pole.Padding = new Thickness(14, 4);

        var s = new VerticalStackLayout
        {
            Padding = new Thickness(20, 8, 20, 24), Spacing = 16,
            Children = { new HorizontalStackLayout { Spacing = 12, Children = { Ui.Opis("Dzień", 16), data } }, wybor, pole },
        };
        s.Add(Ui.Glowny("Zapisz notatkę", async () =>
        {
            var t = tekst.Text?.Trim() ?? "";
            if (powod == Powod.Inne && t.Length == 0) throw new FormatException("Wpisz, co się wydarzyło.");
            (n.Dzien, n.Powod, n.Tekst) = ((data.Date ?? DateTime.Today).Date, powod, t);
            using var db = Miejsca.Baza();
            db.Notatki.Update(n);
            await db.SaveChangesAsync();
            await Navigation.PopAsync();
        }));
        if (n.Id != 0)
            s.Add(Ui.Tekstowy("Usuń notatkę", async () =>
            {
                using var db = Miejsca.Baza();
                await db.Notatki.Where(x => x.Id == n.Id).ExecuteDeleteAsync();
                await Navigation.PopAsync();
            }, Paleta.Usun));
        Content = new ScrollView { Content = s };
    }
}
