# FitnesAppka

Aplikacja na Androida (14+) do śledzenia postępów: masa i % tłuszczu z Health Connect, obwody, zdjęcia, wykresy, kopia zapasowa. Dane są tylko na telefonie.

C#, .NET 10 MAUI, SQLite (Entity Framework Core).

## Funkcje

| Ekran | Co robi |
|---|---|
| Start | ostatnia masa, talia, liczba zdjęć, synchronizacja Health Connect, import CSV, lista pomiarów; dotknięcie pomiaru pokazuje szacunki |
| Wykresy | masa i obwody, zakresy 30/90/365 dni i wszystko, linia trendu, średnia 7 dni przy ≥ 3 pomiarach w tygodniu |
| Obwody | talia, klatka, biodra, ramię, udo, łydka |
| Zdjęcia | przód/bok/tył, półprzezroczysty szablon poprzedniego zdjęcia, samowyzwalacz 10 s, suwak przed/po |
| Kopia | kopia ZIP (dane i zdjęcia), odtworzenie, eksport CSV, wzrost |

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
