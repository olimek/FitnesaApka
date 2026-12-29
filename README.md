# FitnesAppka

Aplikacja na Androida (14+) do śledzenia postępów: masa i % tłuszczu z Health Connect, obwody, zdjęcia, wykresy, kopia zapasowa. Dane są tylko na telefonie.

C#, .NET 10 MAUI, SQLite (Entity Framework Core).

## Funkcje

| Ekran | Co robi |
|---|---|
| Masa | ostatnia masa, wykres z trendem i notatkami, tempo na tydzień, cel z etapami i prognozą, ostatnie ważenia; pociągnięcie w dół synchronizuje Health Connect |
| Podsumowanie miesiąca | zmiana masy i obwodów, podział zmiany na tłuszcz i resztę, aktywność, zdjęcia obok siebie, notatki |
| Kroki, sen i treningi | tygodniowe średnie z Health Connect pod wykresem masy, porównanie tygodni z większą i mniejszą aktywnością |
| Dieta | kalorie i makroskładniki wpisywane raz dziennie, plan, zestawienie z masą |
| Raport dla dietetyczki | PDF z 7, 28 lub 91 dni: średnie obok poprzedniego okresu, wykresy, tabela dni lub tygodni |
| Porównaj okresy | średnia masa, tempo, talia, kroki, sen i treningi w dwóch dowolnych zakresach dat |
| Obwody | 7 obwodów: zmiana, wykres, mierzenie na jednym ekranie; tłuszcz metodą US Navy, talia do wzrostu |
| Zdjęcia | przód/bok/tył, półprzezroczysty szablon wybranego zdjęcia z suwakiem widoczności, samowyzwalacz 10 s, suwak przed/po |
| Raport PDF | wykresy masy i talii, zmiany, tabela miesięcy, aktywność, notatki; wybór okresu |
| Ustawienia | cel, wzrost, płeć (do wzoru), przypomnienia, zgody Health Connect i synchronizacja w tle, kopia ZIP, CSV |

Wygląd: Material 3 (`UseMaterial3`), własna paleta w `Wyglad/Styl.cs` i `Platforms/Android/Resources/values/colors.xml`.

Trend to lokalna regresja liniowa z wagami Gaussa, liczona osobno dla okresów rozdzielonych przerwą ponad 30 dni.
Tempo to mediana nachyleń (Theil–Sen) z ostatnich 42 dni; wymaga 3 dni z pomiarem w ciągu co najmniej 14 dni.

Prognoza celu: prosta o tym tempie i pas niepewności średniej z regresji (80%, wahania dobowe przyjęte jako co najmniej 0,5 kg). Zakres dat to przecięcia brzegów pasa z celem.
Zastój: przez co najmniej 21 dni (5 dni z ważeniem) trend zmienił się łącznie o mniej niż 0,5 kg.
Tłuszcz z obwodów: równania gęstości [Hodgdon i Beckett 1984](https://apps.dtic.mil/sti/pdfs/ADA143890.pdf) ([kobiety](https://apps.dtic.mil/sti/pdfs/ADA146456.pdf)) i wzór Siriego. Progi talii do wzrostu: [NICE NG246](https://www.nice.org.uk/guidance/NG246/chapter/Identifying-and-assessing-overweight-obesity-and-central-adiposity).

Synchronizacja w tle (JobScheduler, co ok. 6 h) wymaga zgody Health Connect na odczyt w tle.

Pomiary w odstępie do 60 s są scalane.

Dieta: dni bez wpisu są pomijane. Zapotrzebowanie = średnie kalorie − tempo masy × 7700 kcal/kg ÷ 7, tylko dla co najmniej 28 dni z wpisami w 70% dni.

Kamienie milowe: najniższa masa od roku (gdy poprzedni rekord ma co najmniej 30 dni) i każde 5 kg od startu celu, potwierdzone medianą 3 dni ważenia. Przy celu powyżej masy startowej odwrotnie.

Kontrola pomiaru: wynik porównujemy z medianą do 5 najbliższych dni pomiarowych. Aplikacja pyta przy różnicy ponad 3 kg, 5 cm lub 3 cm (obwody poniżej 50 cm); po przerwie w pomiarach próg rośnie. Ważenie z Health Connect, które odstaje, czeka na decyzję i nie liczy się do wyników.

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
