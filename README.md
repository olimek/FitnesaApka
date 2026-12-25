# FitnesAppka

Aplikacja na Androida (14+) do śledzenia postępów: masa i % tłuszczu z Health Connect, obwody, zdjęcia, wykresy, kopia zapasowa. Dane są tylko na telefonie.

C#, .NET 10 MAUI, SQLite (Entity Framework Core).

## Funkcje

| Ekran | Co robi |
|---|---|
| Masa | ostatnia masa, wykres z trendem (miesiąc / 3 miesiące / rok / całość, odczyt dotykiem), tempo na tydzień, droga do celu, ostatnie ważenia; pociągnięcie w dół synchronizuje Health Connect |
| Obwody | talia, klatka, biodra, ramię, udo, łydka: zmiana od poprzedniego razu, wykres każdego, mierzenie na jednym ekranie z taśmą |
| Zdjęcia | przód/bok/tył, półprzezroczysty szablon poprzedniego zdjęcia, samowyzwalacz 10 s, suwak przed/po |
| Ustawienia | cel, wzrost, Health Connect, import CSV, kopia ZIP i jej odtworzenie, eksport CSV |

Wygląd: Material 3 (`UseMaterial3`), własna paleta w `Wyglad/Styl.cs` i `Platforms/Android/Resources/values/colors.xml`.

Trend to lokalna regresja liniowa z wagami Gaussa, liczona osobno dla okresów rozdzielonych przerwą ponad 30 dni.
Tempo to mediana nachyleń (Theil–Sen) z ostatnich 42 dni; wymaga 3 dni z pomiarem w ciągu co najmniej 14 dni.

Pomiary w odstępie do 60 s są scalane.

## Układ

- `src/FitnesAppka.Core` – logika i baza (bez Androida), migracje w `Data/Migracje`
- `src/FitnesAppka` – aplikacja MAUI
- `tests/FitnesAppka.Tests` – testy rdzenia na zmyślonych danych

## Budowanie

```bash
dotnet workload install maui-android
dotnet test tests/FitnesAppka.Tests
ANDROID_HOME=... KEYSTORE=... KEYSTORE_PASS_FILE=... scripts/build-apk.sh FitnesAppka.apk
```

Klucz podpisujący nie jest w repozytorium. Aktualizacja zainstalowanej aplikacji wymaga tego samego klucza.

## Dane osobiste

Repozytorium jest publiczne. Nie dodawaj pomiarów, zdjęć ani kopii (`.gitignore` blokuje CSV, ZIP, JPG).

Krój pisma Barlow: licencja SIL OFL, plik `LICENSE-Barlow-OFL.txt`.
