# Bezpieczeństwo – model zagrożeń i zabezpieczenia

## Założenia
Aplikacja działa wyłącznie w sieci lokalnej (Wi-Fi/LAN/USB tethering). Nie ma kont ani serwerów zewnętrznych; żaden port nie jest otwierany na routerze. Atakujący: inna osoba w tej samej sieci Wi-Fi (podsłuch, MITM, skanowanie portów, zgadywanie kodów), złośliwa aplikacja na telefonie, kradzież pliku danych z komputera.

## Cykl życia kodu parowania w Windows

Od 0.7.2 użytkownik wybiera „Dodaj urządzenie” lub „Pokaż kod QR” w zasobniku. Samo wyświetlenie urządzeń nie rozpoczyna parowania. Anulowanie, opuszczenie zakładki, minimalizacja i ukrycie okna unieważniają aktywny kod. Uprawnienia pozostają oddzielne dla każdego urządzenia.

## Transfer pojedynczego profilu

Zlecenie tworzy operator Windows dla wybranego urządzenia. Połączenie wykorzystuje dotychczasowe TLS, przypięcie certyfikatu, token i mechanizm anty-replay dla POST. Tylko odpowiedź na aktywne zlecenie wskazanego urządzenia dostaje limit 1 000 000 bajtów. Zlecenie wygasa po dwóch minutach lub rozłączeniu.

Android pyta o zgodę przy każdym transferze. Blokada edycji wyklucza zmianę układu. Eksport obejmuje dane widgetów, ich opcje i nazwy, bez plików makr, lokalizacji z ustawień pogody, tokenów i budzików. Widget makr nadal podlega uprawnieniom komputera. Import do Windows nadaje nowe identyfikatory i nie używa nazwy profilu jako ścieżki.

## Zabezpieczenia
| Zagrożenie | Środek | Status |
|---|---|---|
| Podsłuch/modyfikacja ruchu | TLS 1.2/1.3 (HTTPS/WSS) na obu medium | TESTED |
| MITM przy pierwszym połączeniu | Przypięcie odcisku SHA-256 + dowód HMAC powiązany z odciskiem (sekret nie jest przesyłany); QR zawiera odcisk | TESTED |
| Zgadywanie kodu parowania | 80-bit, TTL 2 min, jednorazowy, 5 prób, limit 5/min/IP, kod widoczny tylko na aktywnej zakładce Urządzenia | TESTED |
| Kradzież tokenu z komputera | Przechowywany tylko SHA-256 tokenu; plik chroniony DPAPI (CurrentUser) | IMPLEMENTED |
| Kradzież tokenu z telefonu | AES-256-GCM, klucz w Android Keystore; wyłączone kopie zapasowe | IMPLEMENTED |
| Klucz prywatny certyfikatu | PFX chroniony DPAPI | IMPLEMENTED |
| Przejęcie sesji / powtórzenie żądania | Token 256-bit; nonce + znacznik czasu (±30 s) dla żądań modyfikujących i poleceń WS | TESTED |
| Nadużycie uprawnień | Uprawnienia per urządzenie (głośność i mikser / multimedia / monitorowanie / urządzenia audio) egzekwowane na serwerze | TESTED |
| Podstawianie identyfikatorów urządzeń/sesji audio | Identyfikatory to 16-znakowe skróty; serwer akceptuje tylko wzorzec `^[0-9a-f]{16}$` i wyłącznie istniejące, aktywne urządzenia/sesje | TESTED |
| Brute force / DoS | Rate limiting (IP, urządzenie), blokada IP po 10 błędach / 5 min, limit ciała 8 KiB (wyjątek dla odpowiedzi na transfer profilu poniżej), ramki WS 4 KiB, max 64 połączeń | TESTED |
| Dostęp spoza LAN | Filtr adresów źródłowych (RFC1918, link-local, loopback, ULA) + reguły zapory ograniczone do podsieci | TESTED (filtr) / IMPLEMENTED (zapora) |
| Wykonanie dowolnych poleceń | Brak takiego endpointu; protokół zawiera wyłącznie ściśle zwalidowane polecenia głośności i multimediów | TESTED |
| Wstrzykiwanie do logów | Usuwanie znaków nowej linii, ograniczenie długości | IMPLEMENTED |
| Podniesione uprawnienia | Aplikacja działa jako zwykły użytkownik (`asInvoker`); jedyna operacja admina (reguły zapory) to osobny, jawny proces `netsh` po zgodzie UAC | IMPLEMENTED |

### Makra i sterowanie systemem (etap 3)
| Zagrożenie | Środek | Status |
|---|---|---|
| Zdalne wykonanie dowolnego polecenia | Brak takiego endpointu: telefon wysyła **tylko identyfikator przycisku** (`POST /macros/run`); treść akcji istnieje wyłącznie na komputerze | TESTED |
| Ukryte dane makr | Katalog dla telefonu nie zawiera ścieżek, adresów, argumentów ani skrótów (test sprawdza surowy JSON) | TESTED |
| Wstrzyknięcie polecenia przez dane makra | Zatwierdzona lista 12 typów akcji; programy tylko `.exe/.lnk/.bat/.cmd` pod pełną ścieżką (bez cudzysłowów i znaków specjalnych); adresy tylko `http/https`; skróty tylko kody klawiszy 8–254 (max 6); opóźnienie 0–60 s; wyłączenie/restart/wylogowanie to stałe wywołania `shutdown.exe` bez danych użytkownika | TESTED |
| Przypadkowe lub złośliwe wyłączenie komputera | Potwierdzenie przycisku jest **wymuszane przez serwer** (`409 confirmation_required`); dla akcji wyłączenia/restartu/wylogowania domyślnie włączone; telefon musi jawnie wysłać `confirmed=true` po zatwierdzeniu w oknie dialogowym | TESTED |
| Nadużycie uprawnienia | Osobne uprawnienie `macros`, **domyślnie wyłączone** dla nowo sparowanych telefonów (włączane ręcznie w zakładce Urządzenia) | TESTED |
| Zalanie makrami | 20 uruchomień/min/urządzenie, jedna instancja przycisku naraz, maks. 3 makra jednocześnie, limit 5 min na sekwencję, maks. 50 akcji | TESTED |
| Awaria/zagrożenie – szybkie odcięcie | Wyłącznik awaryjny „Zezwalaj urządzeniom na uruchamianie makr” w zakładce Makra (`503 macros_disabled`) | TESTED |
| Zmiana makra w trakcie wykonywania | Uruchomiona sekwencja pracuje na kopii przycisku | TESTED |
| Ikony jako wektor ataku | Tylko PNG ≤ 256 KB i ≤ 512×512 px (sprawdzana sygnatura i nagłówek), identyfikator = skrót SHA-256 (blokada `../`) | TESTED |
| Powtórzenie żądania | Nonce + znacznik czasu jak dla pozostałych poleceń | TESTED |

### Pomocnik czujników z uprawnieniami administratora (opcjonalny)
Włączany w Ustawieniach; monit UAC pojawia się wyłącznie na prośbę użytkownika. Podniesiony jest tylko osobny proces pomocniczy (ten sam plik EXE, `--sensor-helper`); główna aplikacja i serwer sieciowy nie mają uprawnień administratora, a telefon nie ma żadnego sposobu na wydanie pomocnikowi polecenia.
| Zagrożenie | Środek |
|---|---|
| Obcy proces łączy się z pomocnikiem | losowa nazwa potoku, ACL tylko dla użytkownika, weryfikacja PID klienta = proces macierzysty (TESTED) |
| Podstawiony potok (pipe squatting) | klient sprawdza PID serwera lub ścieżkę jego pliku EXE (TESTED) |
| Nadużycie pomocnika do czegoś więcej niż odczyt | protokół ma tylko `start <250–60000>`, `stop`, `quit`; linie > 32 znaki i inne polecenia są ignorowane (TESTED) |
| Pozostawiony proces z uprawnieniami | pomocnik kończy się po `quit`, rozłączeniu i zamknięciu procesu macierzystego |
| Podmiana pliku EXE | wersja portable w katalogu użytkownika jest zapisywalna; instalator umieszcza plik w Program Files (zapis tylko dla administratora) |

### Testy odporności i higiena (etap 5)
| Obszar | Środek | Status |
|---|---|---|
| Zniekształcone dane wejściowe | Fuzzing wszystkich endpointów modyfikujących (losowy JSON/bajty, głębokie zagnieżdżenie, złe typy): zawsze odpowiedź < 500, serwer pozostaje sprawny | TESTED |
| Ucieczka z przestrzeni identyfikatorów | `../`, `%2e%2e`, `%00`, zła wielkość liter i długość w identyfikatorach ikon i miniatur → 400/403/404 | TESTED |
| Obejście uwierzytelniania | Brak/pusty/zniekształcony/obcy token odrzucany na każdym chronionym endpoincie | TESTED |
| Niedozwolone metody i nagłówki | PUT/PATCH/DELETE/TRACE nie są obsługiwane; przesadnie duże nagłówki odrzucane | TESTED |
| WebSocket | Losowe ramki nie powodują awarii serwera; nowe połączenia nadal działają | TESTED |
| Wycieki zasobów | Wielokrotne odczyty miksera/urządzeń/statystyk nie zwiększają liczby uchwytów (usługa działa całymi dniami) | TESTED |
| Sekrety w repozytorium | `scripts\scan-secrets.ps1`; klucz podpisu APK i hasła tylko w `android\keystore.properties` (w `.gitignore`) i poza repozytorium | TESTED |
| Wydanie Android | R8 (minifikacja, usuwanie nieużywanego kodu), podpis APK schema v2 | IMPLEMENTED |

Nie wykonano zewnętrznego audytu ani testów penetracyjnych przez niezależną stronę – testy powyżej są automatyczne i własne.

## Rejestrowanie
Zakładka Logi (kategoria Bezpieczeństwo) i plik `%LOCALAPPDATA%\HandDeck\logs\handdeck-RRRRMMDD.log`: nieautoryzowane próby, nieudane parowania, odrzucone adresy, blokady IP, odrzucone replay, próby użycia niedozwolonych uprawnień.

## Znane ograniczenia
- Zmiana certyfikatu serwera (usunięcie `server-cert.bin`) wymaga ponownego sparowania telefonów (zmienia się odcisk).
- Zegary komputera i telefonu mogą się różnić – klient koryguje czas na podstawie komunikatu `hello`/`/ping`.
- Czujniki wymagające sterownika (temperatura/moc/taktowanie CPU) wymagają administratora i są oznaczone „Niedostępne”; izolowany proces z podwyższonymi uprawnieniami – etap 2 (po konsultacji).
- Sieć USB tethering bywa klasyfikowana przez Windows jako publiczna – dlatego osobna reguła zapory ograniczona do wykrytej podsieci.
- Android 17 (targetSdk 37) wprowadza uprawnienie do sieci lokalnej – obecnie `targetSdk` = 36.
- Audyt zewnętrzny i testy penetracyjne przez niezależną stronę nie zostały wykonane (testy własne – patrz wyżej).
