# CHANGELOG – HandDeck

Format: Semantic Versioning (MAJOR.MINOR.PATCH). Wpisy nie są usuwane.

## [0.8.0] – 2026-12-18 – Pulpity

### Dodano
- Windows – biblioteka profili, miniatury, wyszukiwarka, sześć szablonów, 22 typy widgetów, edytor stron i orientacji, zmiana rozmiaru, siatka standardowa i gęsta, cofanie oraz ponawianie.
- Windows i Android – ręczny transfer jednego profilu przez istniejące połączenie lokalne z potwierdzeniem na Androidzie. Wymiana plików JSON również bez połączenia.
- Android – obsługa koloru linii wykresu z edytora Windows. Dotychczasowy import pełnej konfiguracji pozostaje dostępny.

### Wersje
- Windows, instalator i Android 0.8.0, Android versionCode 23. Rozszerzenie protokołu v1 nie wymaga ponownego parowania z wersją 0.7.x. Obie strony muszą mieć 0.8.0 do synchronizacji.

## [0.7.4] – 2026-12-18 – floating chrome w scrollu siatki

### Naprawiono
- Android: przy ukrytym pasku chip i przyciski (player/profile/wygląd) są w nagłówku scrolla strony – nie zasłaniają widgetów i znikają przy przewijaniu w dół.
- `versionName` 0.7.4 (`versionCode` 22).

## [0.7.3] – 2026-12-18 – margines pod schowanym paskiem

### Naprawiono
- Android: przy ukrytym pasku górnym siatka widgetów ma górny margines, żeby chip „pokaż pasek” i przyciski nie zasłaniały widgetów.
- `versionName` 0.7.3 (`versionCode` 21).

## [0.7.2] – 2026-12-18 – przebudowa interfejsu Windows

### Zmieniono
- Nawigacja z ikonami, stanem serwera i wersją. Przegląd pokazuje wykresy CPU, GPU i RAM, połączenia oraz ostatnie zdarzenia.
- Parowanie przez „Dodaj urządzenie” w Przeglądzie lub Urządzeniach albo „Pokaż kod QR” w zasobniku. Samo otwarcie listy nie generuje kodu. Uprawnienia są rozwijane przy urządzeniu.
- Edytor makr zawiera zakładki profili, siatkę kafelków, podgląd ikon i ręczny zapis obok automatycznego.
- Ustawienia zawierają wyszukiwarkę, przełączniki, motyw systemowy i sześć kolorów akcentu. Dziennik obsługuje wyszukiwanie, filtr dnia, kolorowe kategorie i stronicowanie.
- Windows, instalator i Android mają wersję 0.7.2. Android otrzymał versionCode 20. Nie zmieniono protokołu ani interfejsu telefonu.

## [0.7.1] – 2026-12-18 – profil Dashboard

### Dodano
- Szablon profilu **Dashboard**: zegar + pogoda, media, CPU/GPU/RAM, makra i głośność (układ jak mockup `docs/handdeck-dashboard-mockup.jpg`).
- `versionName` 0.7.1 (`versionCode` 19).

## [0.7.0] – 2026-12-11 – zmiana nazwy na HandDeck

### Zmieniono
- Nazwa projektu, produktu i marki: **DockDesk → HandDeck** (uniknięcie podobieństwa do innej aplikacji).
- Identyfikatory protokołu: `HANDDECK_DISCOVER_V1`, `handdeck-pair-v1`, URI `handdeck://pair`, nagłówki `X-HD-*`, `app:"HandDeck"`.
- Android `applicationId` / namespace: `app.handdeck` (wymaga odinstalowania starej aplikacji przy aktualizacji).
- Katalog danych Windows: `%LOCALAPPDATA%\HandDeck`; mutex / reguły zapory / autostart pod nową nazwą.
- `versionName` 0.7.0 (`versionCode` 18).

### Uwaga
- Parowanie ze starym DockDesk nie jest kompatybilne wstecz – trzeba sparować ponownie.

## [0.6.3] – 2026-12-10 – fokus, ambient, odtwarzacz, makra z wyborem

### Dodano
- Widget **Aktywne okno** (`focus`): tytuł/proces + opcjonalne wyciszenie z miksera (PID); kanał WS/`GET /focus`.
- **Ambient z okładki** na całym pulpicie (`albumAmbient`).
- Tryb **tylko odtwarzacz** (pełny ekran bez siatki, szybkie wyjście).
- Makra **url_pick / folder_pick**: lista zatwierdzona na PC, telefon wybiera `choiceId` (bez ścieżek/URL w protokole).

### Zmieniono
- Protokół: `MacroButton.choices`, `MacroRunRequest.choiceId`, kanał `focus`.
- `versionName` 0.6.3 (`versionCode` 17).

## [0.6.2] – 2026-12-09 – UI w trybie poziomym

### Zmieniono
- Odtwarzacz (`layout=player`): w landscape okładka | meta+seek+transport.
- Dedykowane układy landscape dla szablonów Now Playing, Music, Gaming, Hardware, Nightstand, Productivity, Pełny.
- `versionName` 0.6.2 (`versionCode` 16).

## [0.6.1] – 2026-12-09 – szybka zmiana profilu

### Dodano
- Przy ukrytym pasku menu: przycisk profili obok zębatki (bez wysuwania paska).

### Zmieniono
- `versionName` 0.6.1 (`versionCode` 15).

## [0.6.0] – 2026-12-09 – wizualny redesign paneli + tryby layout

### Dodano
- Wspólny styl paneli (soft domyślnie): mniej ramek, miękkie tła, cieńsze metryki.
- `DockSlider` – cienki suwak (seek / głośność) zamiast grubego Material Slider.
- Tryby layout widgetów: media `player`, volume `minimal`, CPU/RAM `hero` (wybór w opcjach widgetu).
- Szablony Now Playing / Hardware / Nightstand pod nowy język wizualny.

### Zmieniono
- Domyślny motyw: gradient, soft panels, sans, album colors, ukryty pasek.
- `versionName` 0.6.0 (`versionCode` 14).
## [0.5.8] – 2026-12-09 – profil Now Playing

### Dodano
- Profil przykładowy **Now Playing**: duża okładka, tytuł/artysta, seek, duże sterowanie, głośność na dole (układ jak na zrzucie).
- Tryb widgetu mediów `layout=player` (pełnoekranowy odtwarzacz).

### Zmieniono
- `versionName` 0.5.8 (`versionCode` 13).

## [0.5.7] – 2026-12-08 – zębatka przy ukrytym pasku

### Dodano
- Przy ukrytym pasku menu: ikona zębatki w prawym górnym rogu → od razu Wygląd.

### Zmieniono
- Domyślny pasek menu: **zawsze ukryty** (`hideTopBar = always`).
- `versionName` 0.5.7 (`versionCode` 12).

## [0.5.6] – 2026-12-08 – ukrywanie paska powiadomień

### Zmieniono
- Opcja ukrywania pasków systemowych na pulpicie chowa też **pasek powiadomień** (nie tylko nawigację).
- `versionName` 0.5.6 (`versionCode` 11).

## [0.5.5] – 2026-12-08 – ukrywanie nawigacji Androida na pulpicie

### Dodano
- Na pulpicie domyślnie chowane są przyciski systemowe (Wstecz / Home / Ostatnie); gest od krawędzi pokazuje je chwilowo. Przełącznik w Wygląd → Dashboard.

### Zmieniono
- `versionName` 0.5.5 (`versionCode` 10).

## [0.5.4] – 2026-12-08 – pasek statusu systemu

### Dodano
- Opcjonalny mini-pasek na dole pulpitu (i w trybie biurkowym): CPU %, GPU %, RAM % oraz status połączenia / opóźnienie.
- Przełącznik w Wygląd → Dashboard.

### Zmieniono
- `versionName` 0.5.4 (`versionCode` 9).

## [0.5.3] – 2026-12-08 – skala planszy pulpitu

### Dodano
- Skala całej planszy: 60% / 75% / 90% / 100% / 125% (Wygląd → Dashboard), niezależna od skali elementów UI.

### Zmieniono
- `versionName` 0.5.3 (`versionCode` 8).

## [0.5.2] – 2026-12-08 – poprawki UI: pasek, opcje, płynność

### Naprawiono
- Pasek górny: chowanie przy przewijaniu przez Material `enterAlwaysScrollBehavior`.
- Tryb „ukryty”: reaktywne podejrzenie paska.
- Opcje widgetu w poziomie: snapshot orientacji + przewijany bottom sheet (AlertDialog gubił układ i obcinał listę).
- Pola widgetu: niezależne przełączniki z lokalnym stanem (wiele naraz).

### Zmieniono
- Mniej animacji na pulpicie.
- `versionName` 0.5.2 (`versionCode` 7).
## [0.5.1] – 2026-12-08 – Android: elastyczniejszy i mniej sztywny UI pulpitu

### Dodano
- **Gęstość Compact / Comfortable / Large** oraz większe cele dotykowe w trybie Large (dostępność).
- **Styl paneli:** karty / miękki / płaski (mniej ramek, typografia na pierwszym planie).
- **Gotowe wyglądy:** Minimal, Monitor, Biurko (szybki zestaw kolorów, gęstości, paska i siatki).
- **Chowanie paska górnego:** zawsze widoczny / przy przewijaniu / ukryty (dotyk = podejrzenie).
- **Status połączenia jako kropka** w pasku (pełny widget nadal dostępny).
- **Pola w widgetach** (CPU, GPU, RAM, sieć, dyski, bateria, media, głośność, połączenie): włączanie/wyłączanie poszczególnych wierszy w opcjach widgetu lub przez długie przytrzymanie.
- **Drobniejsza siatka** 8/16 kolumn (istniejące układy skalowane ×2 / ÷2).
- **Szybkie akcje** długim przytrzymaniem widgetu: opcje, edycja układu, usuń.
- **Animacje** paska górnego i kropek stron.

### Zmieniono
- Jaśniejszy motyw: wyższy kontrast tekstu.
- `versionName` 0.5.1 (`versionCode` 6).

## [0.5.0] – 2026-12-06 – Etap 5: instalator, APK release, optymalizacja, testy bezpieczeństwa

### Dodano
- **Instalator Windows (Inno Setup 6):** `installer\HandDeck.iss`, budowanie `scripts\build-installer.ps1` → `dist\windows\HandDeck-Setup-0.5.0.exe` (instalacja w Program Files, skrót w menu Start, opcjonalny skrót na pulpicie, PL/EN, zamykanie działającej aplikacji, odinstalowanie usuwa reguły zapory HandDeck; dane użytkownika w `%LOCALAPPDATA%\HandDeck` zostają). Autostart nadal włącza się w Ustawieniach aplikacji (wpis per użytkownik).
- **APK release:** minifikacja i usuwanie zasobów R8 (`isMinifyEnabled`, `isShrinkResources`), podpis własnym kluczem (v2) z `android\keystore.properties` (poza repozytorium); `versionName` 0.5.0 (`versionCode` 5). Rozmiar: 27 MB (debug) → 3,2 MB (release).
- **Testy bezpieczeństwa (`SecurityTests`, 15 przypadków):** fuzzing wszystkich punktów modyfikujących (losowy JSON, bajty, zagnieżdżenie 3000, złe typy) – brak odpowiedzi 5xx; próby ucieczki z przestrzeni identyfikatorów ikon/miniatur; brak/zły/obcy token na każdym chronionym endpoincie; niedozwolone metody HTTP; losowe ramki WebSocket; nadmiarowe nagłówki. Skaner sekretów `scripts\scan-secrets.ps1`.
- **Testy zasobów (`ResourceLeakTests`, Windows):** wielokrotne odczyty miksera, urządzeń audio i statystyk nie zwiększają liczby uchwytów ani pamięci.

### Zmieniono (optymalizacja)
- Mikser: **naprawiony wyciek uchwytów** – obiekty sesji audio nie były zwalniane po każdym odczycie (co 500 ms przy otwartym mikserze), przez co długo działająca aplikacja miała ponad 3000 uchwytów; teraz są zwalniane (test ResourceLeakTests).
- Mikser: nazwa programu z zasobów EXE jest buforowana (odczyt co 500 ms nie czyta już pliku za każdym razem; ok. 3–4× mniej CPU podczas subskrypcji miksera); `Process` zwalniany po użyciu.
- Windows: po ukryciu okna do zasobnika (po 5 s) jednorazowe pełne odśmiecanie z kompaktowaniem i zmniejszenie zestawu roboczego (`MemoryTrimmer`).
- Windows: wersja pliku 0.5.0 (właściwości EXE).

### Ograniczenia
- Instalator nie jest podpisany certyfikatem Authenticode – SmartScreen może ostrzegać przy pierwszym uruchomieniu (certyfikaty kodu są płatne).
- APK release ma inny klucz podpisu niż debug: instalacja obok/na wersji debug wymaga odinstalowania (utrata sparowanych komputerów na telefonie). Klucz (`%USERPROFILE%\.handdeck-signing\`) trzeba zachować – bez niego nie da się wydać aktualizacji nad zainstalowanym APK.
- Przesyłanie dźwięku z komputera na telefon – pominięte na prośbę użytkownika.

## [0.4.0] – 2026-12-06 – Etap 4: pulpit z widgetami, edytor, personalizacja, wykresy, tryb biurkowy

### Dodano
- **Pulpit z widgetów (zastępuje stały Dashboard, D21):** siatka 4 kolumn (pion) / 8 kolumn (poziom), wiele stron (przesuwanie), profile pulpitu. Domyślny profil „Pełny” zawiera wszystkie dotychczasowe karty; szablony: Gaming, Muzyka, Praca, Hardware Monitoring, Szafka nocna; profil pusty.
- **Edytor:** dodawanie i usuwanie widgetów, przeciąganie z przyciąganiem do siatki i podglądem miejsca, zmiana rozmiaru uchwytem, rozpychanie kolidujących widgetów, zmiana kolejności, strony (dodaj/usuń), profile (nowy z szablonu, zmiana nazwy, duplikat, usunięcie), osobne układy pionowy i poziomy (kopiowanie z drugiej orientacji), blokada edycji, eksport/import układu do JSON (limit 1 MB, walidacja i sanityzacja).
- **Widgety:** połączenie, makra, multimedia, głośność, mikser, urządzenia audio, CPU, GPU, RAM, dyski, sieć, bateria komputera, wykres historii (CPU/GPU/RAM/sieć/temperatury), zegar cyfrowy (sekundy, 12/24 h) i analogowy, data, kalendarz (siatka miesiąca + opcjonalnie wydarzenia z telefonu, D24), budziki, stoper, minutnik (D23), pogoda (Open-Meteo, miasto ręcznie, D22).
- **Personalizacja:** motyw jasny/ciemny/AMOLED, kolory akcentu (paleta + HEX), akcent z okładki albumu (Palette), tło: jednolite / gradient / własne zdjęcie (kopiowane do pamięci aplikacji, ≤ 1920 px), przezroczystość widgetów, efekt szkła, czcionki systemowe (D26), kształt przycisków, rozmiar elementów.
- **Wykresy historii:** ok. 5 min w pamięci telefonu (D25), konfigurowalna częstotliwość odświeżania (250 ms – 5 s).
- **Tryb biurkowy/nocny:** pełny ekran, ekran nie gaśnie, ukryte paski, opcjonalnie orientacja pozioma, automatyczne przyciemnianie po bezczynności, harmonogram nocny (także przez północ), duży zegar (widget skaluje się do komórki), ochrona OLED (powolne przesuwanie), osobny profil, opcjonalne uruchamianie po podłączeniu ładowarki (tylko gdy aplikacja jest na pierwszym planie).
- **Protokół:** opcjonalne pole `statsIntervalMs` w `subscribe` (250–10000 ms); serwer stosuje najkrótszy interwał spośród subskrybentów statystyk i przywraca wolniejszy po rozłączeniu najszybszego.
- **Testy:** 53 testy jednostkowe Androida (siatka, konfiguracja, historia, logika trybu nocnego, budziki/stoper/minutnik, parsowanie pogody), 51 integracyjnych serwera (w tym interwał statystyk).

### Zmieniono
- Android: cały interfejs korzysta z dynamicznego motywu (`DockColors`); karta CPU i RAM rozdzielone na osobne widgety; `DockCard` może wypełniać komórkę siatki.
- Manifest Androida: `READ_CALENDAR` (żądane dopiero po włączeniu wydarzeń w widgecie), `VIBRATE` (budzik).

### Ograniczenia
- Budziki i minutniki działają tylko przy uruchomionej aplikacji (D23).
- Widgety nie przenoszą się między stronami przeciąganiem (zmiana strony: usuń i dodaj ponownie).
- Zdjęcie tła nie jest częścią eksportu JSON.

## [0.3.0] – 2026-12-05 – Etap 3: makra, własne przyciski, sterowanie systemem, profile

### Dodano
- **Model makr (Core):** profile → foldery → przyciski → sekwencje akcji, zapisywane w `%LOCALAPPDATA%\HandDeck\macros.json` (zapis atomowy, uszkodzony plik jest odkładany jako `.corrupt`); własne ikony PNG w `macro-icons`.
- **Zatwierdzona lista akcji (12 typów):** uruchom program (`.exe/.lnk/.bat/.cmd`, stałe argumenty), otwórz folder, otwórz stronę (http/https), skrót klawiszowy (SendInput), opóźnienie, zablokuj komputer, wyloguj, uśpij, wyłącz, uruchom ponownie, pokaż pulpit (Win+D), zrzut ekranu (PNG do `Obrazy\HandDeck\Screenshots`).
- **Bezpieczeństwo makr:** telefon wysyła wyłącznie identyfikator przycisku; katalog dla telefonu nie zawiera treści akcji; walidacja wszystkich pól przy każdym uruchomieniu; potwierdzenie wymuszane przez serwer (`409 confirmation_required`), domyślnie włączone dla wyłączenia/restartu/wylogowania; nowe uprawnienie `macros` **domyślnie wyłączone** (decyzje D17, D18); limity: 20 uruchomień/min, 1 instancja przycisku, 3 makra naraz, 5 min, 50 akcji; wyłącznik awaryjny w zakładce Makra; sekwencja pracuje na kopii przycisku.
- **Protokół:** `GET /api/v1/macros`, `POST /api/v1/macros/run`, `GET /api/v1/macros/icon/{id}`, kanał WebSocket `macros`.
- **Windows – edytor makr (zakładka Makra):** profile, foldery, przyciski (zmiana kolejności), nazwa, kolor (paleta + #RRGGBB), ikona (24 wbudowane + własny PNG), edytor sekwencji akcji (dodawanie, usuwanie, kolejność, parametry zależne od typu, wybór programu/folderu, skrót z modyfikatorami), walidacja z komunikatami, **test przycisku** (z potwierdzeniem dla groźnych), wyłącznik awaryjny; uprawnienie „Makra” w zakładce Urządzenia; wszystkie akcje w Logach.
- **Android:** karta „Makra” na Dashboardzie: chipy profili, kafelki przycisków (ikona, kolor, nazwa), foldery rozwijane, okno potwierdzenia, komunikat o wyniku, własne ikony z komputera; PL/EN.
- **Testy:** 31 jednostkowych (walidacja, magazyn, serwis, limity, brak wycieku treści akcji), 7 integracyjnych serwera, 4 na prawdziwym Windows (zrzut ekranu, SendInput F24, polecenia zasilania – bez ich wykonywania), 3 Kotlin + 1 międzyplatformowy.

### Znane problemy
- **Edytor makr i karta „Makra” nie były jeszcze obsługiwane ręcznie** (aplikacja startuje i poprawnie wczytuje widok; zachowanie edytora – do sprawdzenia).
- Akcje blokady, uśpienia, wyłączenia, restartu i wylogowania nie były uruchamiane w testach (wyłącznie ich stałe polecenia i logika).
- Wstrzykiwanie klawiszy (SendInput) nie działa w oknach uruchomionych z wyższymi uprawnieniami (UIPI) ani na ekranie logowania.
- Uśpienie przez `SetSuspendState` – gdy włączona jest hibernacja, zachowanie zależy od ustawień zasilania systemu.
- Limit pozwala tylko na jedną instancję danego przycisku i trzy makra jednocześnie; przerwanie działającego makra z telefonu nie jest dostępne.
- Zmiana kolejności elementów odbywa się przyciskami ▲▼ (przeciąganie – etap 4).

## [0.2.3] – 2026-12-05 – Etap 2 (część 4): dyski, sieć i bateria

### Dodano
- **Windows (`SystemStatsReader`, bez administratora):**
  - **Dyski:** dla każdego woluminu stałego litera, etykieta, **model** fizycznego dysku (IOCTL na uchwycie woluminu), pojemność, wolne miejsce oraz **prędkość odczytu i zapisu** (liczniki wydajności PDH z angielskimi nazwami – niezależne od języka systemu).
  - **Sieć:** prędkość pobierania/wysyłania i łączna ilość przesłanych danych dla każdej aktywnej karty (rodzaj: Wi-Fi / Ethernet / USB); pseudo-interfejsy sterowników filtrujących (WFP, QoS, Npcap) są pomijane.
  - **Bateria:** poziom, ładowanie / zasilanie sieciowe / praca na baterii, szacowany czas pracy; dla komputera stacjonarnego `hasBattery = false` („Brak baterii”).
- **Temperatura dysków (S.M.A.R.T.):** odczyt przez LibreHardwareMonitor z przypisaniem do woluminów (po literze, a gdy biblioteka jej nie udostępnia – po modelu, tylko gdy jednoznacznie). Bez uprawnień administratora brak danych → „Niedostępne”; z rozszerzonymi czujnikami (pomocnik) powinna się pojawić.
- **Protokół:** opcjonalne pola `StatsSnapshot.disks[]`, `network[]`, `battery` (zgodne wstecz).
- **Windows UI:** karta „Dyski / Sieć / Bateria” w Dashboardzie (formatowanie jednostek `Fmt`).
- **Android:** karty „Dyski” (pasek zajętości, wolne miejsce, odczyt/zapis, temperatura), „Sieć” (pobieranie, wysyłanie, ilość danych, pozostałe karty skrótowo) i „Bateria komputera”; PL/EN; `Units` (formatowanie bajtów i prędkości).
- **Testy:** 15 jednostkowych logiki (bateria, prędkości, modele dysków, filtr pseudo-interfejsów, dopasowanie temperatur) + test na prawdziwych woluminach i interfejsach; 3 jednostkowe Kotlin (`Units`); rozszerzone testy integracyjne i międzyplatformowe.

### Znane problemy
- **Bateria:** logika przetestowana jednostkowo na wartościach z API systemu; na laptopie z baterią niesprawdzona (ten komputer jest stacjonarny).
- **Temperatura dysków:** nie została sprawdzona z uprawnieniami administratora (nazwy sensorów i przypisanie do liter niezweryfikowane na sprzęcie); bez rozszerzonych czujników zawsze „Niedostępne”.
- **Sieć:** „ilość przesłanych danych” to liczniki od uruchomienia interfejsu/systemu, nie od uruchomienia aplikacji.
- Wykresy historyczne i konfigurowalna częstotliwość per sekcja – etap 4.

## [0.2.2] – 2026-12-05 – Etap 2 (część 3): monitorowanie GPU

### Dodano
- **Windows:** odczyt kart graficznych (NVIDIA / AMD / Intel) przez LibreHardwareMonitor: użycie, temperatura, taktowanie rdzenia i pamięci, VRAM (użyta/całkowita), pobór mocy, obroty wentylatora. Działa **bez uprawnień administratora** (potwierdzone na AMD Radeon RX 6600). `GpuSensorSelector` rozpoznaje nazewnictwo różnych producentów; odczyty 0 °C / 0 W / spoza zakresu = „Niedostępne”; VRAM dotyczy pamięci dedykowanej (nie współdzielonej); karty dedykowane są przed zintegrowanymi.
- **Protokół:** `StatsSnapshot.gpus[]` (pole opcjonalne, zgodne wstecz – starsi klienci je ignorują).
- **Windows UI:** w Dashboardzie użycie, temperatura i VRAM GPU.
- **Android:** karta „Karta graficzna (GPU)” z użyciem, temperaturą, taktowaniem (rdzeń/pamięć), mocą, wentylatorem i paskiem VRAM; „Niedostępne” dla brakujących czujników; PL/EN.
- **Testy:** 5 jednostkowych selektora GPU (AMD z prawdziwymi nazwami, NVIDIA, zintegrowana Intel, wartości niepoprawne), rozszerzone testy integracyjne i międzyplatformowe (GPU w statystykach).

### Znane problemy
- Wartości GPU na telefonie nie były jeszcze sprawdzone ręcznie (na komputerze: odczyt prawdziwej karty potwierdzony testem dymnym).
- Przy karcie NVIDIA/Intel nazwy czujników zostały dopasowane na podstawie dokumentacji biblioteki i testów z syntetycznymi danymi – nie testowano na takim sprzęcie.
- Pozostałe wentylatory (CPU/obudowa), dyski, sieć i bateria – nadal PLANNED.

## [0.2.1] – 2026-12-05 – Etap 2 (część 2): przełączanie urządzeń audio

### Dodano
- **Windows:** `AudioDeviceService` – lista aktywnych urządzeń wyjściowych i wejściowych (z oznaczeniem domyślnego) oraz zmiana urządzenia domyślnego (wszystkie role: Console, Multimedia, Communications) przez nieudokumentowany interfejs COM `IPolicyConfig` – decyzja użytkownika (D14); nie wymaga administratora. Zmiany są zgłaszane zdarzeniami systemowymi (bez odpytywania, scalane 250 ms).
- **Protokół:** `GET /api/v1/audio/devices`, `POST /api/v1/audio/devices/default`, kanał WebSocket `devices`, polecenie `audio.setDefault`. Identyfikatory urządzeń to 16-znakowe skróty (surowe ID punktów końcowych nie są ujawniane); serwer przyjmuje wyłącznie identyfikatory istniejących, aktywnych urządzeń.
- **Bezpieczeństwo:** nowe, osobne uprawnienie `audiodevices` („Urządzenia audio”) – domyślnie nadawane nowo sparowanym urządzeniom, do wyłączenia w zakładce Urządzenia (decyzja D15). Urządzenia sparowane wcześniej nie mają go automatycznie – trzeba je włączyć w zakładce Urządzenia.
- **Android:** karta „Urządzenia audio” na Dashboardzie (wyjście i wejście, wybór dotknięciem); subskrypcja kanału `devices` tylko na widocznym Dashboardzie.
- **Testy:** 4 integracyjne (REST, walidacja, uprawnienie, WebSocket), 3 testy na prawdziwych urządzeniach (lista, odrzucanie niepoprawnych danych, ustawienie bieżącego urządzenia przez IPolicyConfig), 1 międzyplatformowy Kotlin ↔ serwer .NET.

### Zmodyfikowane
- Testy międzyplatformowe współdzielą jedno parowanie (serwer ogranicza parowanie do 5/min na IP).

### Znane problemy
- `IPolicyConfig` jest nieudokumentowany – po aktualizacji Windows może przestać działać (zmiana zwróci błąd i wpis w Logach; reszta aplikacji działa).
- Podczas ręcznego testu dymnego na tym komputerze ustawiłem bieżące urządzenie wyjściowe jako domyślne dla wszystkich ról; jeśli rola „Komunikacja” wskazywała wcześniej inne urządzenie, została ujednolicona.
- Brak. Mikser głośności (0.2.0) i przełączanie urządzeń wejścia/wyjścia (0.2.1) potwierdzone ręcznie z telefonu przez użytkownika.

## [0.2.0] – 2026-12-05 – Etap 2 (część 1): mikser głośności aplikacji

### Dodano
- **Windows:** `AudioMixerService` – mikser sesji audio domyślnego urządzenia wyjściowego (Core Audio): nazwa programu (opis pliku EXE), ikona (PNG 48×48), głośność, wyciszenie, stan „gra”; sesje tego samego programu są grupowane jak w systemowym mikserze, „Dźwięki systemowe” osobno. Odpytywanie (0,5 s) działa wyłącznie przy subskrypcji kanału `mixer`.
- **Protokół:** `GET /api/v1/mixer`, `POST /api/v1/mixer/session`, `GET /api/v1/mixer/icon/{id}`, kanał WebSocket `mixer`, polecenie `mixer.set`; uprawnienie `volume`; pełna walidacja (id = 16 znaków hex, poziom 0–100), anty-replay jak dla pozostałych poleceń.
- **Android:** karta „Mikser głośności” na Dashboardzie (ikona, nazwa, suwak z ograniczaniem częstotliwości wysyłania, wyciszenie dla każdej aplikacji); subskrypcja miksera tylko, gdy Dashboard jest widoczny; ikony pobierane leniwie; PL/EN.
- **Testy:** 7 integracyjnych (REST, walidacja, uprawnienia, WebSocket, start/stop odpytywania) + 1 międzyplatformowy Kotlin ↔ serwer .NET.

### Znane problemy
- Mikser na telefonie nie był jeszcze sprawdzony ręcznie (komputer: odczyt prawdziwych sesji, nazw i ikon potwierdzony testem dymnym – Brave, LightBurn, Spotify, Steam itd.).
- Aplikacje bez klasycznego pliku EXE (część aplikacji UWP) mogą nie mieć ikony – telefon pokazuje wtedy pierwszą literę nazwy.
- Mikser dotyczy domyślnego urządzenia wyjściowego (przełączanie urządzeń – kolejny krok etapu 2).

## [0.1.3] – 2026-12-05 – taktowanie i moc CPU (AMD)

### Naprawione błędy
- Taktowanie i pobór mocy CPU były „Niedostępne” mimo działającego pomocnika z uprawnieniami: wybór czujników zakładał nazewnictwo Intela („CPU Core #n”, „CPU Package”), a LibreHardwareMonitor dla AMD Ryzen używa „Core #n” (taktowanie) i „Package” (moc). Wybór czujników przeniesiono do `CpuSensorSelector` – rozpoznaje Intel i AMD, taktowanie liczy jako średnią z rdzeni („Core #n”, bez „(Effective)”, z awaryjną średnią efektywną), a odczyty 0 / null / poza zakresem traktuje jako niedostępne.

### Dodano
- Testy `CpuSensorSelectorTests` (AMD, Intel, brak/niepoprawne odczyty, fallback) – razem 10 testów w `tests/HandDeck.PlatformTests`.
- `tests\HandDeck.PlatformSmoke -- --sensors` wypisuje wszystkie czujniki CPU (nazwa, typ, wartość) – do diagnozy; uruchomiony w konsoli administratora pokazuje czujniki wymagające uprawnień.

### Znane problemy
- Brak. Poprawka potwierdzona ręcznie przez użytkownika (AMD Ryzen 7 5800X): taktowanie i pobór mocy CPU są widoczne po włączeniu rozszerzonych czujników.

## [0.1.2] – 2026-12-05 – rozszerzone czujniki (opcjonalny pomocnik z uprawnieniami administratora)

### Dodano
- Windows: w Ustawieniach opcja „Rozszerzone czujniki (administrator)”. Po włączeniu aplikacja uruchamia **osobny proces pomocniczy** (ten sam plik EXE z argumentem `--sensor-helper`, `runas`) i prosi o zgodę UAC; odmowa cofa przełącznik. Pomocnik dostarcza czujniki wymagające uprawnień (temperatura, taktowanie, moc CPU). Gdy zgody brak lub pomocnik zakończy pracę, aplikacja wraca do odczytu bez uprawnień. Wyłączenie opcji zamyka pomocnika.
- Bezpieczeństwo pomocnika: główna aplikacja nadal działa jako zwykły użytkownik; pomocnik tylko odczytuje czujniki (polecenia `start <ms>` / `stop` / `quit`, reszta ignorowana), potok o losowej nazwie z ACL tylko dla użytkownika, serwer akceptuje wyłącznie proces macierzysty (weryfikacja PID klienta), klient akceptuje wyłącznie uruchomiony przez siebie proces (PID lub ścieżka pliku), pomocnik kończy się razem z aplikacją.
- Testy: `tests/HandDeck.PlatformTests` (6 testów protokołu potoku i trybu awaryjnego).

### Zmodyfikowane
- Czujniki są dostarczane przez `AdaptiveSensorService` (odczyt bez uprawnień zawsze działa natychmiast; pomocnik przejmuje odczyty po uruchomieniu). Pomocnik uruchamia się leniwie (przy pierwszym użyciu czujników) po włączeniu opcji; po odrzuceniu UAC nie jest ponawiany w tej sesji.

### Znane problemy
- Monit UAC i rzeczywiste wartości temperatury/taktowania/mocy z procesu z uprawnieniami nie były testowane (potwierdzono tryb pomocnika, potok i protokół bez podnoszenia uprawnień). Dostępność poszczególnych czujników zależy od sprzętu i sterownika LibreHardwareMonitor.
- Plik EXE uruchamiany z podniesionymi uprawnieniami powinien leżeć w katalogu niedostępnym do zapisu dla zwykłego użytkownika (instalator – etap 5); wersja portable w katalogu użytkownika może zostać podmieniona przez kogoś z dostępem do tego katalogu.

## [0.1.1] – 2026-12-05 – poprawki po pierwszym teście na telefonie (Wi-Fi)

### Naprawione błędy
- Android: `NetworkOnMainThreadException` – odczyt ciała odpowiedzi REST (parowanie, stan, okładka) odbywał się na wątku głównym; teraz na `Dispatchers.IO`. Objaw: „Nie można połączyć się z komputerem” przy parowaniu.
- Android: usunięto sprawdzanie okresu ważności przypiętego certyfikatu (różnica zegarów telefon/komputer mogła blokować połączenie; tożsamość zapewnia odcisk SHA-256).
- Ekran parowania pokazuje szczegóły techniczne błędu połączenia (klasa wyjątku i komunikat dla każdego adresu).

### Dodano
- Windows: nieudane uzgodnienia TLS Kestrel są zapisywane w zakładce Logi (kategoria Błędy).

### Testy
- Potwierdzone ręcznie: parowanie i połączenie telefonu z komputerem przez Wi-Fi działa. Testy automatyczne bez zmian (35 + 24 + Kotlin + 6 międzyplatformowych).
- Niezweryfikowane nadal: USB tethering na realnym telefonie.
## [0.1.0] – 2026-12-05 – Etap 1 (MVP)

### Dodano
- **Monorepo**: `windows/`, `android/`, `protocol/`, `docs/`, `tests/`, `scripts/` + dokumentacja (README, DESC, PLAN, PROGRESS, CHANGELOG, `protocol/PROTOCOL.md`, `docs/BUILD|TESTING|SECURITY.md`).
- **Windows**: aplikacja WPF (`WinExe`, bez konsoli, `asInvoker`), ikona w System Tray z menu (Otwórz, Status serwera, Połączone urządzenia, Pokaż QR, Uruchom ponownie serwer, Ustawienia, Zakończ), X ukrywa do tła, jedna instancja, start w tle (`--background`), autostart (HKCU), okno z zakładkami Dashboard / Devices / Macros (PLANNED) / Settings / Logs, PL/EN, motyw ciemny/jasny, własna ikona.
- **Serwer lokalny** (Kestrel): REST `/api/v1` + WebSocket `/ws` po HTTPS/WSS, wykrywanie UDP 47801.
- **Bezpieczeństwo**: certyfikat self-signed ECDSA P-256 (klucz DPAPI), pinning odcisku, parowanie jednorazowym kodem 80-bit z dowodem HMAC, tokeny 256-bit (SHA-256 + DPAPI), uprawnienia per urządzenie, rate limiting, blokada IP, anty-replay (nonce + znacznik czasu), filtr LAN, limity rozmiarów, dziennik zdarzeń z eksportem, reguły zapory (UAC, `netsh`, profil Private + podsieć USB).
- **Funkcje**: głośność główna i wyciszenie (Core Audio), multimedia (SMTC: metadane, okładka, pozycja, sterowanie, seek), CPU/RAM/uptime (LibreHardwareMonitor + WinAPI) z „Niedostępne” zamiast zmyślonych wartości; czujniki działają tylko przy subskrypcji.
- **Android**: Kotlin + Compose + Material 3 (MVVM, StateFlow), Room, DataStore, Android Keystore, OkHttp (REST + WSS), CameraX + ZXing (QR), wspólna warstwa transportu (Wi-Fi / USB tethering), `ConnectionManager` z trybami Automatyczny / Tylko Wi-Fi / Tylko USB, auto-reconnect, pauza w tle, ekrany: komputery, parowanie, dashboard (połączenie, głośność, multimedia, CPU/RAM), ustawienia; PL/EN; własna ikona adaptacyjna.
- **Testy**: 35 jednostkowych (Windows), 24 integracyjne (prawdziwy Kestrel), testy Kotlin (wektory wspólne, QR, interfejsy, pinning TLS) oraz 6 testów międzyplatformowych klient Kotlin ↔ serwer .NET (parowanie, REST, WSS, tryby połączeń).
- **Skrypty**: `build-windows.ps1`, `build-android.ps1`, `run-integration.ps1`, `make-icon.ps1`.

### Zmodyfikowane
- Brak (pierwsze wydanie). Decyzje projektowe D1–D10 zapisane w `PLAN.md` (m.in. USB = tethering, ZXing zamiast ML Kit, jeden moduł Androida).

### Naprawione błędy (w trakcie etapu)
- Pierwszy odczyt obciążenia CPU po otwarciu LibreHardwareMonitor był niemiarodajny – pomijany; temperatura „0 °C” bez admina jest traktowana jako niedostępna.
- Wyścig stanów przy zmianie trybu połączenia (stara sesja zamykana synchronicznie przed startem nowej pętli).
- Testy serwera wywoływały monit Zapory Windows – serwer testowy nasłuchuje wyłącznie na loopback.

### Usunięte
- Brak.

### Bezpieczeństwo
- Pełna lista zabezpieczeń: `docs/SECURITY.md`. Brak sekretów w kodzie źródłowym i dokumentacji; pliki kluczy (`*.jks`, `keystore.properties`) w `.gitignore`.

### Znane problemy
- Aplikacja Android nie była uruchamiana na fizycznym telefonie; USB tethering, skaner QR, ikona w zasobniku, autostart i reguły zapory nie zostały przetestowane na sprzęcie.
- Temperatura/taktowanie/moc CPU wymagają uprawnień administratora (wyświetlane jako „Niedostępne”).
- Brak instalatora Windows i podpisanego APK release (etap 5); minifikacja R8 wyłączona.
- Licencje sterownika dołączanego do LibreHardwareMonitorLib wymagają weryfikacji przed dystrybucją.

### Testy
- `dotnet test` – 35/35 (jednostkowe), 24/24 (integracyjne); `gradlew testDebugUnitTest` – testy Kotlin; `scripts\run-integration.ps1` – 6/6; `assembleDebug` i `lintDebug` bez błędów.
- Ręcznie na Windows: start w tle, jedna instancja, serwer HTTPS, odpowiedź UDP, odczyt głośności/SMTC/CPU/RAM, publikacja self-contained.

## [0.1.0-dev] – 2026-12-05 (przygotowanie)
### Dodano
- Szkielet repo, dokumentacja początkowa, środowisko Android (SDK + Gradle w `E:\Android`).
