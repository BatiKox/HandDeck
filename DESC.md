# DESC.md – HandDeck (główne źródło wiedzy o projekcie)

Statusy funkcji: **IMPLEMENTED** (zaimplementowana), **TESTED** (zaimplementowana i przetestowana – automatycznie lub ręcznie na realnym systemie), **IN_PROGRESS**, **PLANNED**, **BLOCKED**.
Wersja dokumentu: odpowiada wersji aplikacji **0.8.0**. Plan: `PLAN.md`, stan prac: `PROGRESS.md`, historia: `CHANGELOG.md`, protokół: `protocol/PROTOCOL.md`.

## 1. Cel projektu
Zamiana telefonu/tabletu z Androidem w panel sterowania komputerem z Windows – bezprzewodowo (Wi-Fi/LAN) lub kablem (USB tethering). Bez konta, subskrypcji, reklam i zewnętrznych serwerów. Własna identyfikacja wizualna (HandDeck – nie mylić z DeskDock / podobnymi).

Dwie niezależne aplikacje:
- **Windows Desktop Companion** (`windows/`, WPF, .NET 10) – działa w System Tray, udostępnia lokalny serwer HTTPS/WSS.
- **Android Controller** (`android/`, Kotlin, Jetpack Compose) – steruje komputerem i wyświetla jego dane.

## 2. Wymagania użytkownika (skrót; pełna treść w pierwotnym zleceniu)
Windows: samodzielny EXE (WinExe, bez konsoli), tray (również w ukrytych ikonach), dwuklik otwiera okno, X ukrywa do tła, „Zakończ” kończy proces, autostart (opcjonalny), start w tle, jedna instancja, bez SDK u użytkownika, bez admina. Komunikacja: Wi-Fi **i** USB (obowiązkowo), auto-wykrywanie, ręczny IP, QR, wiele komputerów, auto-reconnect, opóźnienie, tryby Automatyczny/Tylko Wi-Fi/Tylko USB. Multimedia, dźwięk, monitorowanie, makra, widgety, edytor pulpitu, personalizacja, tryb biurkowy, bezpieczeństwo (TLS, DPAPI, Keystore, tokeny, uprawnienia, rate limit, anty-replay, logi, zapora), wydajność, PL/EN, dokumentacja, instalatory/APK. Etapy 1–5 – `PLAN.md`.

## 3. Funkcjonalności i statusy

### 3.1 Windows (etap 1)
| Funkcja | Status | Uwagi |
|---|---|---|
| Aplikacja WinExe bez konsoli, `asInvoker`, self-contained pojedynczy plik (~80 MB) | TESTED | uruchomienie `dist\windows\HandDeck.exe` bez SDK; działa bez terminala |
| Ikona w zasobniku (H.NotifyIcon), menu: Otwórz / Status serwera / Połączone urządzenia / Pokaż QR / Uruchom ponownie serwer / Ustawienia / Zakończ | IMPLEMENTED | dwuklik otwiera okno; menu nie było klikane ręcznie w testach |
| X ukrywa okno (domyślnie), opcja „Zakończ”; „Zakończ aplikację” zatrzymuje serwer i proces | IMPLEMENTED | działanie w tle zweryfikowane (`--background`, brak okna, serwer odpowiada) |
| Jedna instancja (Mutex + zdarzenie) – drugi start pokazuje okno pierwszej | TESTED | ręcznie |
| Autostart po zalogowaniu (HKCU Run, `--background`), start w tle | IMPLEMENTED | start w tle TESTED; zapis rejestru nie testowany automatycznie |
| Serwer HTTPS/WSS (Kestrel, TLS 1.2/1.3), REST + WebSocket | TESTED | `tests/HandDeck.IntegrationTests` (24 testy) |
| Parowanie QR / ręczne (kod 80-bit, TTL 2 min, 5 prób, dowód HMAC + pinning) | TESTED | jednostkowe + integracyjne + wektory wspólne z Androidem |
| Tokeny (SHA-256, DPAPI), uprawnienia per urządzenie, unieważnianie | TESTED / IMPLEMENTED | DPAPI nie jest testowane automatycznie (w testach `NullSecretProtector`) |
| Rate limiting, blokada IP, anty-replay, filtr LAN, limity rozmiarów, logi bezpieczeństwa | TESTED | |
| Wykrywanie UDP 47801 | TESTED | odpowiedź zweryfikowana na realnej sieci (PowerShell) |
| Wykrywanie USB tethering (adapter RNDIS/NCM/192.168.42.x) i etykieta medium | IMPLEMENTED | niesprawdzone z fizycznym telefonem |
| Reguły zapory (UAC, `netsh`, Private + `remoteip=localsubnet`, osobna reguła USB) | IMPLEMENTED | przycisk w Ustawieniach; nie uruchamiano UAC w testach |
| Głośność główna i wyciszenie (Core Audio / NAudio), powiadomienia o zmianie | TESTED | odczyt na realnym urządzeniu (test dymny); zapis przez testy z atrapą |
| Multimedia (SMTC): tytuł, wykonawca, album, okładka, czas, pozycja, sterowanie, seek, źródło | TESTED (odczyt) | odczyt sesji przeglądarki Brave na realnym Windows; polecenia przez atrapę |
| CPU (nazwa, użycie, rdzenie), RAM, czas pracy; „Niedostępne” gdy brak czujnika | TESTED | realne wartości; temperatura/taktowanie/moc CPU = `null` bez admina |
| Makra: profile, foldery, przyciski, sekwencje 12 typów akcji (program, folder, strona, skrót, opóźnienie, blokada, wylogowanie, uśpienie, wyłączenie, restart, pulpit, zrzut ekranu); walidacja, limity, potwierdzenia wymuszane przez serwer, uprawnienie `macros` (domyślnie wyłączone), wyłącznik awaryjny – serwer, protokół, wykonawca | TESTED (logika, serwer, protokół, zrzut ekranu i SendInput na sprzęcie) / IMPLEMENTED (akcje zasilania – niewykonywane w testach) | |
| Edytor makr w aplikacji Windows (zakładka Makra: profile, foldery, przyciski, akcje, kolory, ikony, test) | IMPLEMENTED | uruchamia się i ładuje widok; obsługa ręczna do sprawdzenia |
| Karta „Makra” w aplikacji Android (profile, kafelki, foldery, potwierdzenia, ikony) | IMPLEMENTED | protokół TESTED (Kotlin ↔ serwer .NET); UI na telefonie do sprawdzenia |
| Dyski (model, pojemność, wolne miejsce, odczyt/zapis, temperatura S.M.A.R.T.), sieć (prędkości, ilość danych), bateria – serwer, protokół, UI Windows i Android | TESTED (Windows: dyski i sieć na sprzęcie; bateria logika) / IMPLEMENTED (UI Android; temperatura dysków wymaga rozszerzonych czujników – niesprawdzona) | |
| GPU: użycie, temperatura, taktowanie (rdzeń/pamięć), VRAM, moc, wentylator (NVIDIA/AMD/Intel, bez administratora) – serwer, protokół, UI Windows i Android | TESTED (Windows, AMD RX 6600) / IMPLEMENTED (UI Android) | selektor testowany na prawdziwych nazwach AMD i danych syntetycznych NVIDIA/Intel; UI telefonu do sprawdzenia |
| Przełączanie urządzeń audio (wyjście i wejście, IPolicyConfig), uprawnienie `audiodevices` – serwer, REST/WS | TESTED | prawdziwe urządzenia: lista i ustawienie bieżącego; zmiana na inne urządzenie – testy z atrapą |
| Mikser głośności aplikacji (grupowanie, nazwy, ikony, głośność, wyciszenie) – serwer, REST/WS | TESTED | odczyt prawdziwych sesji na tym komputerze + testy integracyjne z atrapą |
| Rozszerzone czujniki: opcja w Ustawieniach, osobny pomocnik z uprawnieniami administratora (UAC), potok z weryfikacją PID, fallback do odczytu bez uprawnień | TESTED | potwierdzone ręcznie z UAC na AMD Ryzen 7 5800X (temperatura, taktowanie, moc); protokół pomocnika – testy automatyczne |
| Okno: Przegląd / Urządzenia / Pulpity / Makra / Ustawienia / Dziennik | IMPLEMENTED | WPF, stała nawigacja, stan serwera i wersja |
| Pulpity Windows | IMPLEMENTED | Biblioteka lokalna, sześć szablonów, edytor dwóch orientacji i stron, podgląd, import i eksport JSON. Instrukcja w docs/PULPITY.md |
| Synchronizacja profilu z Androidem | IMPLEMENTED | Ręczne dodanie, zastąpienie aktywnego albo pobranie kopii, z potwierdzeniem na telefonie |
| Przegląd: serwer i restart, adresy, port, połączenia, dwa ostatnie zdarzenia, statystyki lokalne i wykresy CPU/GPU/RAM do 60 próbek | IMPLEMENTED | statystyki tylko przy widocznym oknie |
| Urządzenia: parowanie na żądanie, lista, transport, dostępne opóźnienie, cofanie dostępu | IMPLEMENTED | Pięć uprawnień na urządzenie. Protokół nie podaje baterii telefonu |
| Makra: zakładki profili, kafelki przycisków i folderów, ikony PNG, edytor akcji i test | IMPLEMENTED | Automatyczny zapis oraz ręczny zapis przyciskiem |
| Ustawienia: wyszukiwarka sekcji, autostart, w tle, zamknięcie, port, nazwa, wykrywanie, interwał (0,5–5 s), motyw ciemny/jasny/systemowy, sześć akcentów, język, zapora | IMPLEMENTED | |
| Dziennik: kategorie, wyszukiwanie w czasie i treści, filtr „Dzisiaj”, strony po 12 wpisów | IMPLEMENTED | Widok do 500 wyników. Eksport TXT/JSON obejmuje cały bufor |
| Język PL/EN (przełączany w locie) | IMPLEMENTED | |

### 3.2 Android (etap 1)
| Funkcja | Status | Uwagi |
|---|---|---|
| Kotlin + Compose + Material 3, MVVM, StateFlow, ciemny motyw „Dark Premium + Tech” | IMPLEMENTED | kompilacja i lint OK; uruchomiona na telefonie przez Wi-Fi: parowanie i Dashboard działają |
| Lista komputerów (Room), usuwanie, wiele komputerów | IMPLEMENTED | |
| Parowanie QR (CameraX + ZXing) i ręczne (adres/port/kod), „Szukaj w sieci” (UDP) | IMPLEMENTED | parser QR i protokół TESTED; kamera nie testowana na urządzeniu |
| Tokeny w Android Keystore (AES-GCM), DataStore (ustawienia) | IMPLEMENTED | Keystore nie jest testowany na JVM |
| Pinning TLS + parowanie z dowodem HMAC | TESTED | JVM ↔ prawdziwy serwer .NET |
| Wspólna warstwa transportu (`Transport`: Wi-Fi / USB tethering) + `ConnectionManager` | TESTED | tryby Auto/Wi-Fi/USB i przełączanie – testy z atrapami medium wobec prawdziwego serwera |
| Tryby Automatyczny (preferuje USB, fallback Wi-Fi, powrót na USB) / Tylko Wi-Fi / Tylko USB | TESTED (logika) | rzeczywisty tethering niezweryfikowany |
| Auto-reconnect (backoff 1→8 s), pauza w tle (oszczędność baterii), opóźnienie, status uwierzytelnienia, błędy | TESTED | |
| Głośność (suwak, wyciszenie, synchronizacja dwukierunkowa) | TESTED (protokół) | UI nie testowany na urządzeniu |
| Multimedia: tytuł/wykonawca/album/źródło/okładka, interaktywny pasek (lokalna ekstrapolacja pozycji), prev/play-pause/next | TESTED (protokół) / IMPLEMENTED (UI) | |
| CPU (użycie, temp., taktowanie, moc, rdzenie), RAM, uptime; „Niedostępne” zamiast zmyślonych wartości | TESTED (protokół) / IMPLEMENTED (UI) | |
| Karta „Urządzenia audio” w UI (wybór wyjścia i wejścia) | TESTED | potwierdzone na telefonie; protokół Kotlin ↔ serwer .NET |
| Mikser głośności aplikacji w UI (ikony, suwaki, wyciszenie per aplikacja) | TESTED | potwierdzone na telefonie; protokół Kotlin ↔ serwer .NET |
| Ekran ustawień: tryb połączenia, instrukcja USB, o aplikacji | IMPLEMENTED | |
| Język PL/EN (zasoby `values`, `values-pl`) | IMPLEMENTED | |

### 3.3 Etap 4 (Android – pulpit, v0.4.0)
- **Pulpit widgetów:** siatka (4 kol. pion / 8 kol. poziom), strony, profile (Pełny, Gaming, Muzyka, Now Playing, Dashboard, Praca, Hardware Monitoring, Szafka nocna, własne), osobne układy pion/poziom, blokada edycji, eksport/import JSON.
- **Profil Dashboard:** kompaktowy układ „pulpit PC” (zegar+pogoda, media, CPU/GPU/RAM, makra, głośność) – wzorowany na mockupie `docs/handdeck-dashboard-mockup.jpg`.
- **Ukryty pasek:** nad siatką zostaje miejsce na chip „pokaż pasek” i szybkie przyciski, żeby nie nachodziły na widgety.
- **Edytor:** przeciąganie z przyciąganiem do siatki, zmiana rozmiaru, dodawanie/usuwanie, strony, profile (z szablonów, nazwa, duplikat, usunięcie), kopiowanie układu z drugiej orientacji, opcje widgetu (sekundy/24 h, metryka wykresu, wydarzenia kalendarza, miasto pogody).
- **Widgety (22 typy):** połączenie, makra, multimedia, głośność, mikser, urządzenia audio, CPU, GPU, RAM, dyski, sieć, bateria PC, wykres historii, zegar cyfrowy/analogowy, data, kalendarz (+wydarzenia z telefonu), budzik, stoper, minutnik, pogoda (Open-Meteo), aktywne okno.
- **Personalizacja (Ustawienia → Wygląd):** motyw jasny/ciemny/AMOLED, akcent (paleta, HEX, z okładki albumu), tło (jednolite/gradient/zdjęcie), przezroczystość, szkło, czcionka systemowa, kształt, rozmiar elementów, częstotliwość statystyk, kopia układu JSON.
- **Tryb biurkowy/nocny:** pełny ekran, ekran włączony, orientacja pozioma, ukryte paski, przyciemnianie po bezczynności, harmonogram nocny, ochrona OLED, profil trybu, opcjonalny autostart przy ładowaniu (aplikacja na pierwszym planie).
- **Protokół:** `subscribe.statsIntervalMs` (patrz `protocol/PROTOCOL.md`).
- **Ograniczenia etapu 4:** budziki/minutniki tylko przy uruchomionej aplikacji; pogoda wymaga internetu (jedyna funkcja poza siecią lokalną, wysyłana jest tylko nazwa miasta); wydarzenia kalendarza wymagają uprawnienia `READ_CALENDAR`, żądanego po włączeniu opcji; historia wykresów tylko w pamięci (~5 min); widgetów nie przenosi się między stronami przeciąganiem; zdjęcie tła nie jest eksportowane; czcionki tylko systemowe.

### 3.3c Funkcje 4/8/9/13 (v0.6.3)
- **Aktywne okno:** widget + protokół `focus` (tytuł, proces, PID); wyciszenie aplikacji przez mikser po PID.
- **Ambient z okładki:** miękkie tło pulpitu z okładki/kolorów albumu (`albumAmbient`).
- **Tylko odtwarzacz:** pełny ekran bez siatki (przycisk nuty), szybki powrót.
- **Makra z parametrem:** typy `url_pick` / `folder_pick` – lista zatwierdzona w edytorze Windows; telefon wybiera etykietę (`choiceId`), ścieżki/URL nie opuszczają PC.

### 3.3b Redesign UI (v0.6.0)
- Wspólny styl paneli na całej siatce (soft/flat/card): własne profile dziedziczą wygląd bez utraty edycji.
- Tryby layout per widget (player / minimal / hero) + szablony startowe Now Playing, Hardware, Nightstand.
### 3.3a UI pulpitu Androida (v0.5.1–0.5.3)
- Gęstość Compact/Comfortable/Large, cele dotykowe, wyższy kontrast w jasnym motywie.
- Style paneli: karty / miękki / płaski; gotowe wyglądy Minimal, Monitor, Biurko.
- Pasek górny: zawsze / chowaj przy scrollu / ukryty; status połączenia jako kropka lub widget.
- Przy ukrytym pasku: chip + przyciski (player/profile/wygląd) w nagłówku scrolla siatki (`safeDrawing` u góry) – przewijają się razem z widgetami.
- Opcje pól w widgetach sprzętowych i multimediów; drobna siatka 8×16; long-press: opcje / edycja / usuń.
- Skala planszy 60–125%; profil Now Playing (odtwarzacz z dużą okładką); opcjonalny pasek statusu systemu (CPU/GPU/RAM/połączenie) na dole. (oddalenie / przybliżenie całej siatki, niezależnie od rozmiaru elementów UI).

### 3.4 Etap 5 (v0.5.0)
- **Instalator Windows** (Inno Setup 6, `installer\HandDeck.iss`): Program Files, skrót w menu Start, opcjonalny skrót na pulpicie, PL/EN, odinstalowanie usuwa reguły zapory (dane w `%LOCALAPPDATA%\HandDeck` zostają). Bez podpisu kodu (SmartScreen może ostrzegać).
- **APK release:** R8 (minifikacja + usuwanie zasobów), podpis własnym kluczem (v2), 3,2 MB; klucz poza repozytorium (`%USERPROFILE%\.handdeck-signing`, ścieżka i hasła w `android\keystore.properties` z `.gitignore`).
- **Optymalizacja:** cache nazw programów w mikserze (mniej CPU), zwalnianie pamięci po ukryciu okna do zasobnika, brak wycieków uchwytów (testy).
- **Bezpieczeństwo:** testy odporności (fuzzing REST/WebSocket, tokeny, metody HTTP, nagłówki, identyfikatory), skaner sekretów; szczegóły w `docs/SECURITY.md`.
- **Ograniczenia etapu 5:** brak podpisu Authenticode instalatora; zmiana klucza podpisu APK wymaga odinstalowania aplikacji; brak niezależnego audytu/pentestu; przesyłanie dźwięku pominięte.

### 3.5 Funkcje pominięte lub niezrealizowane
Pominięte na prośbę użytkownika: wentylatory (poza GPU), mikrofon (głośność/wyciszenie), przesyłanie dźwięku. Niezrealizowane: AOA (odrzucone – patrz decyzje), instalator MSI, podpis Authenticode, niezależny pentest. Szczegóły: `PLAN.md`.

## 4. Architektura

```
windows/
  src/HandDeck.Core      logika i protokół (bez zależności od UI/OS): DTO, parowanie, rejestr urządzeń, rate limit,
                         anty-replay, certyfikat, LAN filter, ActivityLog, ustawienia, SensorHub, interfejsy usług
  src/HandDeck.Server    ASP.NET Core (Kestrel) – REST, WebSocket, wykrywanie UDP; zależy tylko od Core
  src/HandDeck.Platform  integracja z Windows: Core Audio (NAudio), SMTC (WinRT), LibreHardwareMonitor, DPAPI, zapora, autostart
  src/HandDeck.App       WPF (MVVM, CommunityToolkit.Mvvm), tray (H.NotifyIcon), lokalizacja, motywy
  HandDeck.Tests         testy jednostkowe
android/app (pakiety)    core.protocol (DTO, dowód, URI) · core.net (TLS, REST, WebSocket, transporty, ConnectionManager, Pairer)
                         · data (Room, Keystore, DataStore) · ui (Compose, ViewModele)
protocol/                PROTOCOL.md + test-vectors.json (wspólne wektory C#/Kotlin)
tests/                   IntegrationTests (xUnit), TestSupport (atrapy + host), TestServer (dla testów Kotlin), PlatformSmoke
scripts/                 build-windows.ps1, build-android.ps1, run-integration.ps1, make-icon.ps1
docs/                    BUILD.md, TESTING.md, SECURITY.md, ikona
```

Rozdzielenie warstw: logika biznesowa (Core / `core.protocol`) ← komunikacja (Server / `core.net`) ← integracja z OS (Platform) ← UI (App / `ui`). Usługi systemowe są ukryte za interfejsami (`IVolumeService`, `IMediaService`, `ISensorService`), więc serwer i testy działają z atrapami.

**Wspólna warstwa transportu:** po stronie Windows serwer nasłuchuje na wszystkich interfejsach (adres źródłowy filtrowany do LAN), a medium rozpoznaje po adresie lokalnym połączenia. Po stronie Androida `Transport` (Wi-Fi/USB tethering) odpowiada tylko za znalezienie osiągalnego adresu (zapisane adresy z podsieci medium → wykrywanie UDP w tej podsieci); `DeskSession` (WSS) i `DeskApi` (REST) są identyczne dla obu mediów. `ConnectionManager` realizuje tryby i przełączanie.

**Wydajność:** czujniki pracują tylko, gdy ktoś subskrybuje `stats` (serwer) lub widoczny jest Przegląd (okno); `SensorHub` łączy odbiorców i zatrzymuje LibreHardwareMonitor, gdy nikt nie słucha. WebSocket wysyła zmiany zdarzeniowo (głośność, multimedia) z kolejką z odrzucaniem najstarszych. Android zamyka połączenie w tle i subskrybuje statystyki tylko na ekranie Dashboard. Pomiar (wydanie, tło): ~110 MB pamięci prywatnej, ~31 wątków.

## 5. Technologie, wersje i licencje (zweryfikowane 2026-12-05)

| Komponent | Wersja | Licencja |
|---|---|---|
| .NET / ASP.NET Core (Kestrel) / WPF | 10.0 (SDK 10.0.300) | MIT |
| NAudio (Core Audio) | 3.3.0 | MIT |
| LibreHardwareMonitorLib | 0.9.6 | MPL-2.0 (linkowana dynamicznie przez NuGet; **do weryfikacji przed dystrybucją: licencje sterownika/zależności dołączonych do biblioteki – etap 5**) |
| H.NotifyIcon.Wpf | 2.4.1 | MIT |
| QRCoder | 1.9.0 | MIT |
| CommunityToolkit.Mvvm | 8.4.2 | MIT |
| System.Security.Cryptography.ProtectedData | 10.0.15 | MIT |
| xUnit / Microsoft.NET.Test.Sdk | 2.9.3 / 17.14.1 | Apache-2.0 / MIT |
| Android Gradle Plugin / Gradle / Kotlin / KSP | 9.5.3 / 9.9.3 / 2.4.21 / 2.3.15 | Apache-2.0 |
| Compose BOM (Material 3, ikony) | 2026.12.00 | Apache-2.0 |
| AndroidX: core-ktx 1.19.1, activity-compose 1.13.0, lifecycle 2.11.1, Room 2.8.5, DataStore 1.3.0, CameraX 1.7.0 | – | Apache-2.0 |
| OkHttp (HTTP + WebSocket) | 5.5.1 | Apache-2.0 |
| kotlinx-coroutines / kotlinx-serialization | 1.11.0 / 1.13.0 | Apache-2.0 |
| ZXing core (skaner QR) | 3.5.4 | Apache-2.0 |
| JUnit 4 / MockWebServer3 / okhttp-tls (testy) | 4.13.2 / 5.5.1 | EPL-1.0 / Apache-2.0 |

Zmiana względem założeń: **ZXing zamiast ML Kit** (decyzja D6 – brak zależności od Google Play Services, instalacja bez Google Play, licencja Apache-2.0).

## 6. API i komunikacja
Pełna specyfikacja REST, WebSocket, wykrywania UDP i modeli: **`protocol/PROTOCOL.md`**. Skrót: `https://host:47800/api/v1/{info,pair,ping,state,volume,media/command,media/thumbnail/{id}}`, `wss://host:47800/ws` (komunikaty `hello`, `volume`, `media`, `stats`, `permissions`, `pong`, `ack`; polecenia `subscribe`, `ping`, `latency`, `cmd`), UDP 47801.

### Wi-Fi i USB
- **Wi-Fi/LAN:** adres z QR/ręczny/wykrywania; TLS z pinningiem.
- **USB:** wyłącznie **USB tethering (RNDIS/NCM)** (decyzja D1) – bez ADB, rootowania i debugowania USB; telefon ładuje się podczas pracy. Użytkownik musi sam włączyć „Udostępnianie przez USB” (Android nie pozwala aplikacji zrobić tego programowo). Windows tworzy adapter automatycznie (wbudowane sterowniki RNDIS/NCM; na niektórych konfiguracjach może być potrzebny sterownik producenta). Adapter bywa klasyfikowany jako sieć publiczna – reguła zapory USB obejmuje tylko wykrytą podsieć. Porównanie metod (tethering vs AOA vs ADB reverse) i uzasadnienie – `PLAN.md` (D1).
- Tryby w aplikacji mobilnej: Automatyczny / Tylko Wi-Fi / Tylko USB; status: rodzaj połączenia, faza, opóźnienie, uwierzytelnienie, błędy (ekran Dashboard; po stronie Windows – Przegląd/Urządzenia).

## 7. Bezpieczeństwo
Szczegóły i tabela zagrożeń: **`docs/SECURITY.md`**. W skrócie: TLS 1.2/1.3 z przypiętym certyfikatem (ECDSA P-256, klucz chroniony DPAPI); parowanie jednorazowym 80-bitowym kodem (TTL 2 min, 5 prób) z dowodem HMAC powiązanym z odciskiem certyfikatu; tokeny 256-bit (komputer: tylko SHA-256, DPAPI; telefon: Android Keystore); uprawnienia per urządzenie; rate limiting + blokada IP; nonce/timestamp na żądaniach wrażliwych; logi prób nieautoryzowanych; filtr adresów LAN; brak endpointu wykonującego dowolne polecenia; reguły zapory ograniczone do podsieci; aplikacja bez uprawnień administratora (podniesienie tylko dla `netsh`). Nie otwieramy portów na routerze.

## 8. Wymagania systemowe i uprawnienia
- **Windows:** 10 (1903, build 19041) lub nowszy, x64. Brak wymagań instalacyjnych (self-contained). Uprawnienia: zwykły użytkownik; UAC tylko dla jednorazowego dodania reguł zapory (opcjonalne).
- **Android:** 8.0 (API 26) lub nowszy. Uprawnienia: `INTERNET`, `ACCESS_NETWORK_STATE`, `CAMERA` (tylko do skanowania QR; aplikacja działa bez aparatu przy parowaniu ręcznym).

## 9. Kompilacja, instalacja, konfiguracja
Kompilacja i podpisywanie: `docs/BUILD.md`. Testy i scenariusze na urządzeniach: `docs/TESTING.md`. Instalacja Windows: uruchom `HandDeck.exe` (portable); dane: `%LOCALAPPDATA%\HandDeck`. Instalacja Android: skopiuj APK i zezwól na instalację z nieznanych źródeł. Konfiguracja: Windows → Ustawienia; telefon → ekran Ustawienia (tryb połączenia). Instalator MSI/EXE – PLANNED.

## 10. Decyzje projektowe
Tabela D1–D10 w `PLAN.md` (USB = tethering; transport; TLS + pinning; parowanie HMAC; tokeny; ZXing; jeden moduł Androida; wykrywanie UDP; zapora; motywy). Dodatkowe: protokół czasu (hello/ping) do korekty zegara; interfejs WPF z motywem Fluent (`ThemeMode`, API eksperymentalne WPF .NET 9+); Windows: statystyki lokalne w Przeglądzie tylko przy widocznym oknie.

## 11. Ograniczenia techniczne
- USB wymaga ręcznego włączenia tetheringu w Androidzie; zachowanie zależy od producenta/operatora; adres PC w sieci USB nadaje DHCP telefonu.
- Temperatura/taktowanie/moc CPU i inne czujniki sprzętowe wymagają sterownika i uprawnień administratora – domyślnie „Niedostępne”; po włączeniu „Rozszerzone czujniki” w Ustawieniach dostarcza je osobny pomocnik z uprawnieniami (po zgodzie UAC). Dostępność zależy od sprzętu i sterownika.
- SMTC: sterowanie i seek działają tylko, jeśli aplikacja źródłowa je udostępnia (`canSeek`, `canNext` itd.).
- Ikona w zasobniku Windows 11 może trafić do „ukrytych ikon” – użytkownik może przypiąć ją w ustawieniach paska zadań.
- Pierwsze uruchomienie wywołuje monit Zapory Windows – zalecane „Anuluj” i użycie przycisku reguł w Ustawieniach.
- Zmiana certyfikatu serwera wymaga ponownego parowania.
- Android: `compileSdk` 37.1 (wymóg zależności), `targetSdk` 36; Android 17 wymaga uprawnienia do sieci lokalnej przy `targetSdk` 37.
- Pomiary pamięci (wydanie): ~110 MB prywatnej (WPF + Kestrel); optymalizacje – etap 5.

## 12. Znane problemy
Patrz `PROGRESS.md` (sekcja „Znane problemy”).

## 13. Planowane funkcjonalności
Etapy 1–7 zaimplementowane; możliwe rozszerzenia: podpis Authenticode, MSI, niezależny audyt, przesyłanie dźwięku.
