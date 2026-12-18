# HandDeck

Zamień telefon lub tablet z Androidem w panel sterowania komputerem z Windows — przez **Wi‑Fi** albo **kabel USB (tethering)**. Bez konta, reklam, subskrypcji i serwerów w chmurze. Komunikacja jest lokalna i szyfrowana (HTTPS/WSS, TLS z przypiętym certyfikatem).

**Wersja:** 0.8.0 · **Licencja:** [Apache License 2.0](LICENSE)

| | |
|---|---|
| Opis projektu | [`DESC.md`](DESC.md) |
| Plan / historia | [`PLAN.md`](PLAN.md) · [`CHANGELOG.md`](CHANGELOG.md) |
| Protokół | [`protocol/PROTOCOL.md`](protocol/PROTOCOL.md) |
| Budowanie | [`docs/BUILD.md`](docs/BUILD.md) |
| Bezpieczeństwo | [`docs/SECURITY.md`](docs/SECURITY.md) |
| Testy na sprzęcie | [`docs/TESTING.md`](docs/TESTING.md) |

## Funkcje

**Windows** (tray, bez konsoli, bez uprawnień administratora na co dzień)
- Pulpity – edytor profili telefonu i tabletu, sześć szablonów, import i eksport JSON oraz synchronizacja z Androidem
- Przegląd z wykresami CPU, GPU i RAM, edytor makr z kafelkami, przeszukiwalne ustawienia i dziennik
- Serwer lokalny HTTPS/WSS, parowanie QR/kodem, uprawnienia per telefon
- Głośność, mikser aplikacji, urządzenia audio, multimedia (SMTC)
- Monitoring: CPU, GPU, RAM, dyski, sieć, bateria; opcjonalne czujniki z UAC
- Makra (w tym wybór zatwierdzonego URL/folderu z telefonu), fokus aktywnego okna
- PL / EN, instalator lub pojedynczy `HandDeck.exe`

**Android** (Kotlin, Jetpack Compose)
- Parowanie QR / ręczne / wyszukiwanie w sieci; tryby Auto / Wi‑Fi / USB
- Pulpit widgetów (profile, edytor siatki, personalizacja, tryb biurkowy)
- Odtwarzacz (w tym tryb pełnoekranowy), ambient z okładki, widget aktywnego okna
- Makra, mikser, urządzenia audio, wykresy, zegary, budzik/stoper/minutnik, pogoda

## Jak zaprojektować pulpit w Windows

1. Wybierz **Pulpity → Szablony → Użyj** lub **Nowy profil**. Nadaj nazwę. Kliknij widget lub przeciągnij go na siatkę. Dolny prawy uchwyt zmienia rozmiar zaznaczonego kafelka.
2. Przygotuj osobne układy **Pionowo** i **Poziomo**. Przycisk **＋** pod podglądem dodaje stronę. **Zapisz** zachowuje profil na komputerze.
3. Uruchom HandDeck 0.8.0 na obu urządzeniach. Na Androidzie otwórz połączenie z komputerem. W edytorze wybierz **Synchronizuj**, wskaż urządzenie i kliknij **Wyślij na telefon**. Potwierdź na telefonie w ciągu dwóch minut.
4. Domyślna opcja tworzy i aktywuje kopię. **Zastąp aktywny** usuwa poprzedni układ aktywnego profilu na Androidzie. Wcześniej możesz wybrać **Pobierz z telefonu**, aby zachować kopię w Windows.

Podgląd korzysta z danych przykładowych. Synchronizacja jest ręczna. Szczegóły zawiera [instrukcja edytora](docs/PULPITY.md).

## Instalacja (użytkownik)

1. **Windows:** uruchom instalator z [Releases](../../releases) albo portable `HandDeck.exe` (bez .NET SDK). Ikona pojawia się w zasobniku (także w „ukrytych ikonach”). **X** ukrywa okno; zakończenie: menu ikony → „Zakończ aplikację”.
2. Przy pytaniu o zaporę wybierz **Anuluj**, potem w aplikacji: *Ustawienia → Sieć i zapora → Dodaj reguły zapory* (tylko sieć lokalna).
3. **Android:** zainstaluj APK z Releases (`HandDeck-release.apk` lub debug). Zezwól na instalację spoza sklepu.
4. **Parowanie:** Windows → *Urządzenia* → *Dodaj urządzenie* → QR; telefon → *Dodaj komputer* → skan lub kod ręcznie.
5. **USB:** kabel + „Udostępnianie przez USB” na telefonie; tryb *Automatyczny* lub *Tylko USB*.

## Budowanie (programista)

Wymagania: .NET SDK 10, JDK 17+ (testowano 21), Android SDK — szczegóły w [`docs/BUILD.md`](docs/BUILD.md).

```powershell
powershell -File scripts\build-windows.ps1 -Test     # dist\windows\HandDeck.exe
powershell -File scripts\build-android.ps1 -Test     # dist\android\HandDeck-debug.apk
powershell -File scripts\run-integration.ps1         # Android (JVM) ↔ prawdziwy serwer .NET
powershell -File scripts\scan-secrets.ps1            # skaner sekretów przed pushem
```

Nie commituj `keystore.properties`, `*.jks` / `*.keystore`, `dist/` ani `artifacts/` (są w `.gitignore`).

## Struktura repozytorium

```
windows/     aplikacja Windows (.NET / WPF)
android/     aplikacja Android (Kotlin / Compose)
protocol/    specyfikacja protokołu + wektory testowe
tests/       testy integracyjne
scripts/     build, instalator, skaner sekretów
installer/   Inno Setup
docs/        dokumentacja dla deweloperów
```

## Bezpieczeństwo (skrót)

TLS + pinning certyfikatu, jednorazowy kod parowania (HMAC), tokeny w DPAPI / Android Keystore, uprawnienia per urządzenie, rate limiting, anty-replay, filtr LAN. Makra: telefon wysyła tylko `buttonId` (i ewentualnie `choiceId` z listy zatwierdzonej na PC) — bez dowolnego zdalnego wykonywania poleceń. Szczegóły: [`docs/SECURITY.md`](docs/SECURITY.md).

## Ograniczenia

- Temperatura / taktowanie / moc CPU zwykle wymagają rozszerzonych czujników (UAC) — inaczej „Niedostępne”.
- Instalator Windows bez Authenticode (SmartScreen może ostrzegać).
- USB tethering zależy od telefonu/sterownika; pełna lista: `DESC.md`.

## Licencja

Copyright 2026 HandDeck contributors.

Licensed under the Apache License, Version 2.0. See [`LICENSE`](LICENSE).
