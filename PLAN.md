# PLAN.md – HandDeck

Plan implementacji, etapy, priorytety i zależności. Aktualny stan: patrz `PROGRESS.md`, opis funkcji: `DESC.md`.

## Środowisko (zweryfikowane 2026-12-05)
- .NET SDK 10.0.300, JDK 21 (Temurin), git 2.53.
- Android SDK (cmdline-tools 24.0 / build-tools 36.0.0 / platform android-36 / platform-tools 37.0.3) w `E:\Android\sdk`, Gradle 9.9.3 w `E:\Android\gradle-9.9.3`. `ANDROID_HOME` ustawiony na poziomie użytkownika. Android Studio nie jest używane.
- Brak Inno Setup / WiX – do doinstalowania w etapie 5.

## Decyzje projektowe
| # | Decyzja | Uzasadnienie |
|---|---------|--------------|
| D1 | USB = **USB Tethering (RNDIS)** jako jedyna metoda USB | Ten sam transport TCP/IP co Wi-Fi; bez ADB, rootowania, sterowników (Windows ma wbudowany RNDIS). AOA odrzucone (WinUSB, złożoność). |
| D2 | Wspólna warstwa transportu `Transport` (Wi-Fi / USB) + `ConnectionManager` z trybami Auto / Tylko Wi-Fi / Tylko USB | Wymóg sekcji 23. Logika aplikacji nie zależy od medium. |
| D3 | TLS z certyfikatem self-signed (ECDSA P-256), klucz chroniony DPAPI, **przypinanie odcisku SHA-256** | Brak zewnętrznych serwerów/CA. |
| D4 | Parowanie: jednorazowy sekret 80-bit (TTL 2 min, max 5 błędnych prób) + dowód HMAC-SHA256 powiązany z odciskiem certyfikatu | Chroni przed MITM także przy ręcznym wpisaniu IP (sekret nigdy nie jest przesyłany). |
| D5 | Tokeny urządzeń: 256-bit losowe; Windows trzyma tylko SHA-256 (plik chroniony DPAPI); Android – Keystore (AES-GCM) | Sekcja 14. |
| D6 | Skanowanie QR na Androidzie: **ZXing core (Apache-2.0) + CameraX**, zamiast ML Kit | Brak zależności od Google Play Services, instalacja bez Google Play, pełna otwartość licencji. |
| D7 | Android: jeden moduł `app` z pakietami (`core`, `data`, `ui`) zamiast wielu modułów Gradle | Mniejszy narzut budowania na etapie MVP; podział logiczny zachowany. |
| D8 | Wykrywanie komputera: UDP broadcast (port 47801) – własny, prosty protokół zamiast mDNS | Brak zależności; działa też na interfejsie USB tethering. |
| D9 | Reguła zapory tworzona przez użytkownika jednorazowo (UAC, `netsh`), profil Private + `remoteip=localsubnet`; osobna reguła dla podsieci USB-tethering (profil Public) | Aplikacja nie działa jako administrator. |
| D10 | MVP Windows: motyw ciemny + jasny przełączany w ustawieniach (Fluent `ThemeMode`); PL/EN | Sekcja 13. |
| D11 | Czas: klient koryguje zegar na podstawie `hello.time` / `/ping` (okno anty-replay ±30 s) | Telefon i PC mogą mieć różne zegary. |
| D12 | `compileSdk` 37.1, `targetSdk` 36 | Wymóg zależności (Compose 1.13, core-ktx 1.19); target 37 wymaga uprawnienia do sieci lokalnej. |
| D13 | Czujniki wymagające administratora: opcjonalny osobny proces pomocniczy (ten sam EXE, `--sensor-helper`), włączany w Ustawieniach, UAC na żądanie; bez zadania harmonogramu i bez podnoszenia całej aplikacji | Decyzja użytkownika (2026-12-05); minimalna powierzchnia ataku. |
| D14 | Zmiana domyślnego urządzenia audio przez nieudokumentowany IPolicyConfig (wszystkie role) | Brak oficjalnego API; decyzja użytkownika (2026-12-05); wersja Windows 10/11 bez administratora; ryzyko zmiany w aktualizacji systemu. |
| D15 | Osobne uprawnienie `audiodevices` per urządzenie (domyślnie włączone dla nowo sparowanych) | Zmiana wyjścia audio jest bardziej inwazyjna niż głośność; decyzja użytkownika. |
| D16 | Mikser korzysta z uprawnienia `volume`; sesje grupowane wg programu; odpytywanie 0,5 s tylko przy subskrypcji | Spójność z systemowym mikserem, oszczędność CPU. |
| D17 | Uprawnienie `macros` domyślnie WYŁĄCZONE dla nowo sparowanych urządzeń | Decyzja użytkownika (2026-12-05); makra mogą wyłączyć komputer. |
| D18 | Potwierdzenie makr na telefonie, domyślnie włączone dla wyłączenia/restartu/wylogowania, wymuszane przez serwer (`409`) | Decyzja użytkownika; telefon nie może go ominąć. |
| D19 | Makra definiowane tylko na komputerze; telefon wysyła wyłącznie identyfikator przycisku; katalog bez treści akcji | Brak endpointu wykonującego dowolne polecenia (wymóg bezpieczeństwa). |
| D28 | UI Android: gęstość Compact/Comfortable/Large, panele card/soft/flat, gotowe wyglądy, chowanie paska, kropka statusu, pola w widgetach, siatka fine 8/16, long-press, animacje | Decyzja użytkownika po etapie 5 (elastyczniejszy wygląd). |
| D27 | Etap 5: instalator Inno Setup (Program Files, administrator), APK release podpisany własnym kluczem z R8, brak przesyłania dźwięku, optymalizacja i testy bezpieczeństwa | Decyzje użytkownika (etap 5). |
| D21 | Pulpit widgetów zastępuje stały Dashboard; domyślny profil „Pełny” zachowuje wszystkie dotychczasowe karty | Brak utraty funkcji, pełna edytowalność. |
| D22 | Pogoda: Open-Meteo (bez klucza), miasto wpisywane ręcznie, widget opcjonalny | Brak uprawnienia lokalizacji; jedyna funkcja wychodząca poza sieć lokalną. |
| D23 | Budziki/minutniki tylko przy uruchomionej aplikacji | Brak usług w tle i uprawnień dokładnych alarmów. |
| D24 | Kalendarz: siatka miesiąca + opcjonalne wydarzenia z telefonu (przełącznik, `READ_CALENDAR` żądane po włączeniu) | Prywatność; uprawnienie tylko na życzenie. |
| D25 | Historia wykresów w pamięci telefonu (~5 min) | Brak zapisu na dysku, małe zużycie zasobów. |
| D26 | Czcionki: rodziny systemowe | Brak dołączania plików czcionek. |
| D20 | Własne ikony przycisków: 24 wbudowane klucze + własny PNG ≤ 256 KB / 512×512 px | Prosty, bezpieczny format; mapowanie kluczy na ikony po stronie telefonu. |

### Porównanie metod komunikacji USB (podstawa decyzji D1)
| Metoda | Zalety | Wady / ograniczenia |
|---|---|---|
| **USB tethering (RNDIS/NCM)** – wybrana | Zwykłe TCP/IP: ten sam kod REST/WSS/TLS co Wi-Fi; bez ADB, rootowania, debugowania USB; ładowanie telefonu; działa bez Wi-Fi/internetu | Użytkownik sam włącza tethering; zależność od producenta/operatora; Windows może sklasyfikować adapter jako publiczny; adres z DHCP telefonu |
| AOA (Android Open Accessory) | Czysty kanał USB niezależny od sieci | Wymaga sterownika WinUSB (Zadig/instalator), zgody przy każdym połączeniu, własnego transportu + TLS; znika MTP; znacznie większa złożoność – odrzucone (ewentualne rozszerzenie) |
| ADB reverse/forward | Najprostsza implementacja | Wymaga debugowania USB i ADB – sprzeczne z wymaganiami – odrzucone |

## Etap 6 – GUI Windows (0.7.2)
- Pięć ekranów zgodnie z koncepcją HandDeck. Wspólna nawigacja, motywy, wykresy, parowanie na żądanie, kafelki makr i filtrowanie dziennika.
- D29. Zachowujemy WPF, MVVM, PL/EN i protokół. Korzystamy z dostępnych danych urządzeń. Bez fikcyjnych pomiarów i bez zmian uprawnień.
- Weryfikacja obejmuje kompilację, testy regresji, przegląd ekranów i zgodność wersji dystrybucyjnych.

## Etap 7 – Pulpity (0.8.0)
- Biblioteka lokalna, szablony, siatki obu orientacji, strony, edycja i podgląd WPF.
- D30. Synchronicznie przekazujemy jeden profil na żądanie użytkownika, po potwierdzeniu na Androidzie. Nowa kopia jest domyślną operacją. Zachowujemy osobno profile makr, lokalny motyw i ustawienia prywatne.
- D31. Rozszerzenie protokołu v1. Powiadomienia korzystają z istniejącego WSS, treść z uwierzytelnionego HTTPS. Brak trwałej kolejki przy rozłączeniu.

## Etapy
1. **Etap 1 – MVP** (ZAKOŃCZONY implementacyjnie, v0.1.0; oczekuje testu na telefonie): Windows (tray, serwer, parowanie, głośność, SMTC, CPU/RAM), Android (QR, ręczne IP, tryby Wi-Fi/USB, głośność, muzyka, CPU/RAM), testy.
2. Etap 2: GPU i temperatury (możliwy izolowany proces z podwyższonymi uprawnieniami – konsultacja), mikser audio, przełączanie urządzeń audio, zaawansowane multimedia.
3. Etap 3: makra, własne przyciski, sterowanie systemem (lista zatwierdzonych akcji), profile.
4. Etap 4: edytor widgetów, personalizacja, wykresy, tryb biurkowy/nocny.
5. Etap 5: optymalizacja, testy bezpieczeństwa, instalatory (self-contained EXE, MSI/Inno), APK release z podpisem, opcjonalne audio streaming.

## Zależności
Protokół (`/protocol`) → Core (Windows) i `core` (Android) → serwer/klient → UI. Parowanie i TLS są wymagane przed jakąkolwiek funkcją sterującą. ConnectionManager (Android) jest wymagany przed widgetami etapu 4.
