# PROGRESS.md – HandDeck

Aktualizowany po każdym etapie. Statusy: IMPLEMENTED, TESTED, IN_PROGRESS, PLANNED, BLOCKED. Szczegóły funkcji: `DESC.md` §3.

## Pulpity 0.8.0
- IN_PROGRESS – edytor Windows i synchronizacja Androida.

## Stan ogólny
**Etap 1 – MVP: zakończony (v0.1.1). Na telefonie potwierdzone ręcznie (Wi-Fi): parowanie, połączenie, Dashboard oraz działanie w zasobniku po zamknięciu okna (X). Do przetestowania później: USB tethering i przełączanie trybu Automatycznego** (instrukcja: `docs/TESTING.md`). Etap 2–3 zakończone, etap 4 zakończony i potwierdzony przez użytkownika (v0.4.0), etap 5 zakończony i potwierdzony przez użytkownika (v0.5.0). Do sprawdzenia później: USB tethering na realnym telefonie.

## Margines pod floating chrome (v0.7.4)
| Funkcja | Status |
|---|---|
| Floating chrome w scrollu siatki (scrolluje z widgetami) | IMPLEMENTED (bez bumpa wersji; do potwierdzenia na telefonie) |

## GUI Windows (v0.7.2)
Stan na 2026-12-18. Etap 6.
- IMPLEMENTED – Przegląd, Urządzenia, Makra, Ustawienia i Dziennik. Wersje Windows, instalatora i Androida 0.7.2 (Android versionCode 20); Android UI polish 0.7.4.
- TESTED – 73 testy jednostkowe .NET, 66 integracyjnych .NET, 49 testów JVM bez serwera i 9 z lokalnym serwerem .NET. Brak niepowodzeń. W pierwszym przebiegu Gradle dziewięć testów wymagało osobnego uruchomienia przez skrypt integracyjny.
- Sprawdzono wizualnie pięć widoków w uruchomionym EXE przed poprawkami i po nich. Konfiguracja PL, motyw ciemny, bez urządzeń i profili. Po poprawkach zbudowano EXE i instalator, sprawdzono numery wersji oraz zgodność EXE z wejściem instalatora. Zbudowano APK debug.
- Do weryfikacji ręcznej zgodnie z docs/TESTING.md pozostają m.in. skrót QR z zasobnika, parowanie z telefonu, USB, makra w wypełnionym profilu, motywy systemowy i jasny oraz instalacja. Nie zmieniano wersji protokołu.

## Profil Dashboard (v0.7.1)
| Funkcja | Status |
|---|---|
| Szablon Dashboard (mockup pulpitu PC) | IMPLEMENTED |

## Rebrand HandDeck (v0.7.0)
| Funkcja | Status |
|---|---|
| Zmiana nazwy DockDesk → HandDeck (kod, protokół, docs, instalator) | IMPLEMENTED |

## Funkcje 4/8/9/13 (v0.6.3)
| Funkcja | Status |
|---|---|
| Widget aktywne okno + kanał `focus` + wycisz z miksera | IMPLEMENTED |
| Ambient z okładki na pulpicie | IMPLEMENTED |
| Tryb tylko odtwarzacz | IMPLEMENTED |
| Makra url_pick/folder_pick (choiceId, edytor PC) | IMPLEMENTED (testy jednostkowe walidacji/katalogu) |

## UI polish Androida (v0.5.1)
| Funkcja | Status |
|---|---|
| Gęstość, styl paneli, gotowe wyglądy, kontrast jasnego motywu | IMPLEMENTED (APK debug; do sprawdzenia na telefonie) |
| Chowanie paska, kropka statusu, pola widgetów, siatka fine, long-press, animacje | IMPLEMENTED (do sprawdzenia na telefonie) |
| Testy jednostkowe (UiPolish + GridEngine) | TESTED |

## Etap 5 – instalator, release, optymalizacja, testy bezpieczeństwa (v0.5.0)
| Funkcja | Status |
|---|---|
| Instalator Windows (Inno Setup) `HandDeck-Setup-0.5.0.exe` | VERIFIED (instalacja i odinstalowanie potwierdzone przez użytkownika) |
| APK release: R8 + podpis własnym kluczem (3,2 MB) | VERIFIED (podpis zweryfikowany; działanie po R8 potwierdzone przez użytkownika na telefonie) |
| Testy bezpieczeństwa (fuzzing REST/WS, tokeny, metody, nagłówki, identyfikatory) + skaner sekretów | TESTED (66 integracyjnych .NET) |
| Testy wycieków uchwytów (mikser, urządzenia, statystyki) | TESTED (Windows) |
| Optymalizacja: cache nazw w mikserze, zwalnianie pamięci po ukryciu okna | IMPLEMENTED (zasięg efektu pamięciowego do sprawdzenia po instalacji) |
| Przesyłanie dźwięku | SKIPPED (decyzja użytkownika) |

## Etap 4 – pulpit widgetów, personalizacja, wykresy, tryb biurkowy (v0.4.0)
| Funkcja | Status |
|---|---|
| Silnik siatki, konfiguracja/profile/sanityzacja/JSON, historia, logika nocna, budziki/stoper/minutnik, pogoda (parsowanie) | TESTED (53 testy jednostkowe Androida) |
| `statsIntervalMs` w protokole (serwer: najkrótszy interwał subskrybentów) | TESTED (integracyjny) |
| Pulpit z widgetami, edytor (przeciąganie, rozmiar, strony, profile, układ pion/poziom, blokada) | VERIFIED (potwierdzone przez użytkownika na telefonie) |
| Nowe widgety (zegary, data, kalendarz + wydarzenia, wykres, budzik, stoper, minutnik, pogoda) | VERIFIED (potwierdzone przez użytkownika na telefonie) |
| Personalizacja (motyw, akcent, tło, szkło, czcionki, kształt, skala, kolory z okładki), import/eksport JSON | VERIFIED (potwierdzone przez użytkownika na telefonie) |
| Tryb biurkowy/nocny | VERIFIED (potwierdzone przez użytkownika na telefonie) |

## Etap 3 – makra, własne przyciski, sterowanie systemem, profile (v0.3.0)
| Funkcja | Status |
|---|---|
| Model makr, magazyn, walidacja, serwis uruchamiania z limitami | TESTED (66 testów jednostkowych .NET ogółem, w tym 31 makr) |
| Zatwierdzona lista akcji i wykonawca Windows (program, folder, strona, skrót, opóźnienie, blokada, wylogowanie, uśpienie, wyłączenie, restart, pulpit, zrzut ekranu) | TESTED (zrzut ekranu, SendInput) / IMPLEMENTED (akcje zasilania – niewykonywane w testach) |
| Protokół: `/macros`, `/macros/run`, `/macros/icon`, kanał `macros`; uprawnienie `macros` (domyślnie WYŁĄCZONE); potwierdzenie wymuszane przez serwer | TESTED (integracyjne + Kotlin ↔ .NET) |
| Edytor makr w Windows (profile, foldery, przyciski, akcje, kolory, ikony, test, wyłącznik awaryjny) | IMPLEMENTED (obsługa ręczna do sprawdzenia) |
| Karta „Makra” w Androidzie | IMPLEMENTED (UI do sprawdzenia na telefonie) |

## Etap 2 – postęp (kolejność ustalona z użytkownikiem: mikser → przełączanie urządzeń → GPU)
| Funkcja | Status |
|---|---|
| Mikser głośności aplikacji (Windows + protokół + Android UI) – v0.2.0 | TESTED (potwierdzone na telefonie) |
| Przełączanie urządzeń audio (wyjście/wejście, IPolicyConfig, uprawnienie `audiodevices`) – v0.2.1 | TESTED (potwierdzone na telefonie: wyjście i wejście) |
| GPU (użycie, temperatura, taktowanie, VRAM, moc, wentylator) – v0.2.2 | IMPLEMENTED (Windows TESTED na AMD RX 6600; UI telefonu do sprawdzenia) |
| Dyski (pojemność, wolne miejsce, odczyt/zapis, model, temperatura), sieć (prędkości, dane), bateria laptopa – v0.2.3 | IMPLEMENTED (Windows: dyski i sieć TESTED na sprzęcie; bateria – logika TESTED; temperatura dysków wymaga rozszerzonych czujników; UI telefonu do sprawdzenia) |
| Mikrofon (głośność, wyciszenie), pozostałe wentylatory | POMINIĘTE na prośbę użytkownika (PLANNED) |

## Etap 1 – lista funkcji
| Obszar | Funkcja | Status |
|---|---|---|
| Środowisko | .NET 10, JDK 21, Android SDK + Gradle 9.9.3 w `E:\Android` | IMPLEMENTED |
| Repo | Monorepo + dokumentacja + wspólne wektory testowe | IMPLEMENTED |
| Windows | WinExe, brak konsoli, `asInvoker`, self-contained EXE | TESTED |
| Windows | Tray + menu, X → tło, „Zakończ”, dwuklik | IMPLEMENTED |
| Windows | Jedna instancja, start w tle | TESTED |
| Windows | Autostart (HKCU) | IMPLEMENTED |
| Windows | Serwer HTTPS/WSS (REST + WS) | TESTED |
| Windows | Parowanie, tokeny, uprawnienia, unieważnianie | TESTED |
| Windows | Rate limit, blokada IP, anty-replay, filtr LAN, logi | TESTED |
| Windows | Wykrywanie UDP | TESTED |
| Windows | Wykrywanie adaptera USB, reguły zapory (UAC) | IMPLEMENTED |
| Windows | Głośność (Core Audio) | TESTED (odczyt na sprzęcie) |
| Windows | Multimedia (SMTC) | TESTED (odczyt na sprzęcie) |
| Windows | CPU (użycie/rdzenie), RAM, uptime | TESTED (sprzęt) |
| Windows | UI: Dashboard / Devices / Settings / Logs, PL/EN, motywy | IMPLEMENTED |
| Windows | Zakładka Macros | PLANNED (etap 3, placeholder oznaczony) |
| Windows | Rozszerzone czujniki (opcja + pomocnik z UAC) – v0.1.2 | TESTED (UAC, temperatura, taktowanie i moc potwierdzone na AMD Ryzen 7 5800X) |
| Android | UI Compose/M3, MVVM, lista komputerów, ustawienia | IMPLEMENTED |
| Android | Parowanie QR (CameraX+ZXing) / ręczne / szukanie w sieci | IMPLEMENTED (parser i protokół TESTED) |
| Android | Pinning TLS, dowód HMAC, REST/WSS | TESTED |
| Android | Transport Wi-Fi/USB, `ConnectionManager`, tryby Auto/Wi-Fi/USB, reconnect, pauza w tle | TESTED (z atrapami medium) |
| Android | Głośność, multimedia, CPU/RAM w UI | IMPLEMENTED (protokół TESTED) |
| Android | Keystore, Room, DataStore | IMPLEMENTED |
| Testy | 35 jednostkowych + 24 integracyjne (.NET), 11 Kotlin + 6 międzyplatformowych | TESTED |
| Dystrybucja | `dist\windows\HandDeck.exe` (portable), `dist\android\HandDeck-debug.apk` | IMPLEMENTED |

## Wyniki testów (2026-12-05)
- `dotnet build windows\HandDeck.slnx` – 0 błędów, 0 ostrzeżeń.
- `dotnet test windows\HandDeck.Tests` – 35/35. `dotnet test tests\HandDeck.IntegrationTests` – 24/24.
- `gradlew testDebugUnitTest` – 11/11 (6 międzyplatformowych pomijanych bez serwera); `scripts\run-integration.ps1` – 6/6 przeciwko prawdziwemu serwerowi .NET.
- `assembleDebug`, `lintDebug` – bez błędów.
- Ręcznie (Windows): start w tle bez okna, druga instancja pokazuje okno, odpowiedź HTTPS i UDP, odczyt głośności/SMTC (Brave)/CPU/RAM, publikacja self-contained (80 MB, ~110 MB pamięci prywatnej).

## Znane problemy
1. Na telefonie potwierdzone: parowanie i połączenie przez Wi-Fi. **Niezweryfikowane**: rzeczywisty USB tethering (nazwy interfejsów `rndis*/ncm*`, routing do podsieci tetheringu), Dashboard (głośność, multimedia, statystyki) i zasobnik – potwierdzone przez użytkownika.
2. Temperatura/taktowanie/moc CPU: bez opcji „Rozszerzone czujniki” niedostępne. Opcja „Rozszerzone czujniki” (v0.1.3, pomocnik z UAC) działa – potwierdzone ręcznie (temperatura, taktowanie, moc).
3. Ikona w zasobniku, menu kontekstowe, autostart i dodawanie reguł zapory nie były uruchamiane w testach automatycznych ani klikane ręcznie.
4. Pierwsze uruchomienie `HandDeck.exe` wywołuje monit Zapory Windows (system); zalecany przycisk reguł w Ustawieniach.
5. Instalator nie ma podpisu Authenticode; brak niezależnego pentestu (patrz docs/SECURITY.md).
6. Licencje sterownika w LibreHardwareMonitorLib do weryfikacji przed dystrybucją.
7. `compileSdk` 37.1 wymagany przez zależności; podniesienie `targetSdk` do 37 wymaga uprawnienia do sieci lokalnej.

## Następne kroki (etap 3 – do sprawdzenia przez użytkownika)
1. Windows → Makra: utwórz profil, przycisk i kilka akcji (np. „Otwórz stronę”, „Zrzut ekranu”), użyj „Testuj przycisk”.
2. Windows → Urządzenia: włącz uprawnienie „Makra” dla telefonu (domyślnie wyłączone).
3. Telefon → Dashboard → „Makra”: uruchom przycisk; sprawdź okno potwierdzenia dla przycisku z wyłączeniem/restartem (UWAGA: nie testuj na ważnej pracy).
4. Etap 4: edytor widgetów i pulpitu, personalizacja, wykresy, tryb biurkowy i nocny.

## Następne kroki (etap 2 – zakończone)
1. Sprawdzić na telefonie: „Mikser głośności” i „Urządzenia audio” (dla wcześniej sparowanego telefonu włączyć uprawnienie „Urządzenia audio” w zakładce Urządzenia w aplikacji Windows).
2. Sprawdzić na telefonie karty „Dyski”, „Sieć”, „Bateria komputera”. Z rozszerzonymi czujnikami sprawdzić temperaturę dysków (jeśli „Niedostępne”, uruchomić w konsoli administratora `dotnet run --project tests\HandDeck.PlatformSmoke -- --sensors` i przesłać wynik).
3. Etap 2 jest w zasadzie zamknięty (pominięto mikrofon i wentylatory). Następny: etap 3 (makra, własne przyciski, sterowanie systemem, profile) – wymaga ustaleń z użytkownikiem (patrz konwersacja).

## Następne kroki (historyczne – etap 1)
1. Test USB tethering i przełączania Auto na telefonie (`docs/TESTING.md` §B) – odłożony na później na prośbę użytkownika; problemy naprawić, gdy zostanie wykonany.
2. Etap 2: GPU/temperatury (decyzja o izolowanym procesie z uprawnieniami – **wymaga konsultacji**), mikser audio, przełączanie urządzeń audio, rozszerzone multimedia.
