# Protokół HandDeck v1

Specyfikacja komunikacji komputer (Windows) ↔ telefon (Android). Wersja protokołu: **1** (`protocol` w `/api/v1/info` i w komunikacie `hello`). Wektory testowe współdzielone przez obie implementacje: [`test-vectors.json`](test-vectors.json).

## 1. Transport

| Element | Wartość |
|---|---|
| REST | `https://<host>:<port>/api/v1/...` (HTTP/1.1, JSON UTF-8) |
| WebSocket | `wss://<host>:<port>/ws` (tekstowe ramki JSON, max 4096 B) |
| Port domyślny | TCP **47800** (konfigurowalny w Settings) |
| Wykrywanie | UDP **47801** (broadcast) |
| TLS | TLS 1.2/1.3, certyfikat self-signed ECDSA P-256, ważny 10 lat |
| Medium | Wi-Fi / LAN **lub** USB tethering (RNDIS/NCM) – protokół jest identyczny, różni się tylko adres IP |

Serwer przyjmuje połączenia wyłącznie z adresów lokalnych (RFC1918, link-local 169.254/16, loopback, IPv6 ULA fc00::/7 i fe80::/10); pozostałe są odrzucane (`403`) i logowane.

## 2. Tożsamość serwera i parowanie

Certyfikat nie jest podpisany przez CA – klient **przypina odcisk SHA-256** (hex, małe litery) całego certyfikatu DER. Odcisk jest zapamiętywany podczas parowania i sprawdzany przy każdym kolejnym połączeniu (REST i WSS); nazwa hosta nie jest weryfikowana.

### 2.1 Kod QR / URI parowania

```
handdeck://pair?v=1&id=<serverId>&n=<nazwa>&a=<ip1,ip2>&p=<port>&fp=<sha256-hex>&c=<kod-16-znaków>
```

Wszystkie wartości są kodowane procentowo. `c` – jednorazowy sekret (alfabet `ABCDEFGHJKLMNPQRSTUVWXYZ23456789`, 16 znaków = 80 bitów), ważny 2 minuty, unieważniany po pierwszym poprawnym użyciu lub po 5 błędnych próbach. Przy ręcznym parowaniu użytkownik wpisuje adres, port i kod (myślniki są ignorowane).

### 2.2 Dowód parowania

```
proof = hex( HMAC-SHA256( key  = UTF8(normalize(kod)),
                          data = UTF8("handdeck-pair-v1|" + fp + "|" + clientNonce + "|" + deviceId) ) )
```

`fp` – odcisk certyfikatu **widziany przez klienta** w TLS. Sekret nigdy nie jest przesyłany; podstawiony certyfikat (MITM) daje inny `fp`, więc dowód jest odrzucany. `normalize` = usunięcie znaków nie-alfanumerycznych + wielkie litery.

### 2.3 Przebieg

1. Klient łączy się TLS (tryb przechwytywania odcisku) i pobiera `GET /api/v1/info`; jeżeli QR zawierał `fp`, musi być identyczny.
2. Klient liczy `proof` dla zapamiętanego `fp` i wysyła `POST /api/v1/pair` **przez połączenie przypięte do `fp`**.
3. Serwer zwraca jednorazowo `token` (256-bit losowy, base64url). Komputer przechowuje wyłącznie jego SHA-256 (plik chroniony DPAPI), telefon – token zaszyfrowany kluczem z Android Keystore.

## 3. REST API (`/api/v1`)

Uwierzytelnianie: `Authorization: Bearer <token>` (poza `info` i `pair`).
Żądania **modyfikujące** (`POST`, `DELETE`) wymagają dodatkowo nagłówków anty-replay: `X-HD-Nonce` (8–64 znaków `[A-Za-z0-9_-]`, jednorazowy dla urządzenia) i `X-HD-Timestamp` (czas serwera, ms od epoki; tolerancja ±30 s). Brak/zły format → `400`, przeterminowany lub użyty ponownie → `409`.

| Metoda i ścieżka | Auth | Uprawnienie | Opis |
|---|---|---|---|
| `GET /info` | – | – | `{app:"HandDeck", protocol, serverId, name, pairingActive}` |
| `POST /pair` | – | – | body `{deviceId, deviceName, clientNonce, proof}` → `{token, serverId, serverName, permissions[], fingerprint}`; błędy: `400`, `403` (`error`: `NoActiveCode`/`Expired`/`InvalidProof`/`TooManyAttempts`), `429` |
| `DELETE /pair` | tak | – | urządzenie usuwa własne parowanie (unieważnia token) |
| `GET /ping` | tak | – | `{t: <czas serwera ms>}` – pomiar opóźnienia i różnicy zegarów |
| `GET /state` | tak | per sekcja | `{volume, media, stats}` (sekcja bez uprawnienia → wartości puste/null) |
| `POST /volume` | tak | `volume` | `{level?: 0..100, muted?: bool}` (co najmniej jedno) → `VolumeState` |
| `GET /macros` | tak | `macros` | `MacroCatalog` – profile, foldery i przyciski (tylko wygląd i flagi; **bez treści akcji**; opcjonalnie etykiety wyboru) |
| `POST /macros/run` | tak | `macros` | `{buttonId: 32 znaki hex, confirmed: bool, choiceId?: 32 hex}` → `202 {status:"started"}`; `choiceId` wymagane gdy przycisk ma listę wyboru (URL/folder zatwierdzone na PC); `409 confirmation_required`, `404 macro_not_found`, `429 busy`/`rate_limited`, `503 macros_disabled`, `422 invalid_macro` / `choice_required` / `invalid_choice` |
| `GET /focus` | tak | `monitor` | `FocusState` – okno na pierwszym planie (tytuł, proces, PID) |
| `GET /macros/icon/{id}` | tak | `macros` | własna ikona przycisku (PNG ≤ 256 KB, ≤ 512×512 px), `id` = `MacroButton.iconId` |
| `GET /audio/devices` | tak | `audiodevices` | `AudioDevicesState` – aktywne urządzenia wyjściowe i wejściowe z oznaczeniem domyślnego |
| `POST /audio/devices/default` | tak | `audiodevices` | `{flow: "output"\|"input", deviceId}` (`deviceId` = 16 znaków hex) – ustawia urządzenie domyślne (wszystkie role) → `AudioDevicesState`; `404` gdy urządzenie nie istnieje/nie jest aktywne |
| `GET /mixer` | tak | `volume` | `MixerState` – aplikacje odtwarzające dźwięk (mikser głośności) |
| `POST /mixer/session` | tak | `volume` | `{sessionId, level?: 0..100, muted?: bool}` (co najmniej jedno; `sessionId` = 16 znaków hex) → `MixerState`; `404` gdy aplikacja już nie gra |
| `GET /mixer/icon/{id}` | tak | `volume` | ikona aplikacji (`image/png`, 48×48), `id` = `MixerSession.iconId` |
| `POST /media/command` | tak | `media` | `{command: play\|pause\|toggle\|next\|previous\|seek, positionMs?}` → `MediaState`; `409` gdy aplikacja źródłowa nie obsługuje polecenia |
| `GET /media/thumbnail/{id}` | tak | `media` | okładka (`image/png`/`image/jpeg`), `id` = hex 8–64 znaków z `MediaState.thumbnailId` |

Kody błędów: `401` brak/nieprawidłowy token, `403` brak uprawnienia lub adres spoza LAN, `404`, `429` limit żądań lub blokada adresu, `503` urządzenie audio niedostępne. Domyślny limit ciała żądania wynosi 8 KiB. Wyjątkiem jest odpowiedź urządzenia na aktywny transfer pulpitu.

### Pulpity od 0.8.0

Windows rejestruje jedną operację na urządzenie na maksymalnie 120 s. Android odczytuje identyfikator z pola `dashboard` w WSS `pong` (32 małe cyfry szesnastkowe). Obie trasy korzystają z Bearer przypisanego do wskazanego urządzenia.

- `GET /api/v1/dashboard/{id}` zwraca `{id,action,file}`. Inne urządzenie lub brak operacji daje 404. Dla `add` i `replace` plik pochodzi z Windows. Dla `pull` plik ma wartość null.
- Po potwierdzeniu Android ponownie pobiera żądanie. Przy zapisie sprawdza blokadę i zgodność aktywnego profilu z wersją pokazaną użytkownikowi.
- `POST /api/v1/dashboard/{id}` wymaga nonce i znacznika czasu. Zwracany dokument ma postać `{id,status,file}`. Statusy to `ok`, `declined` i `error`. Plik jest wymagany tylko dla `pull` zakończonego `ok`. Limit ciała tej odpowiedzi wynosi 1 000 000 bajtów. Przyjęcie kończy operację (200). Nieaktywna operacja daje 409, błędna odpowiedź 422.
- Format pliku to `{version:1,fine:boolean,profile:{id,name,portrait,landscape}}`. Oba układy zawierają `pages`, a każda strona `id,name,widgets`. Widget zawiera `id,type,col,row,w,h,options`. Opcje są słownikiem tekstowym. Kolor wykresu to opcjonalny `color` w formacie #RRGGBB.
- Rozłączenie usuwa zlecenie. Utrata potwierdzenia po zapisie na telefonie nie cofa zapisu. Przed ponowieniem sprawdź stan urządzenia.

### Limity
- 300 żądań / 10 s na adres IP; 5 prób parowania / min na IP; 40 poleceń WS / s na urządzenie.
- 10 nieudanych uwierzytelnień / 5 min z jednego IP → blokada adresu na 5 min (`429`).

## 4. Modele danych (JSON, camelCase, wartości niedostępne = `null`)

```jsonc
VolumeState { "level": 0-100, "muted": bool, "available": bool, "deviceName": string|null }
MediaState  { "hasSession": bool, "source": string|null, "title": ..., "artist": ..., "album": ...,
              "playbackStatus": "playing|paused|stopped", "positionMs": long, "durationMs": long,
              "updatedAtMs": long /* czas serwera, moment pomiaru positionMs */,
              "canPlayPause": bool, "canNext": bool, "canPrevious": bool, "canSeek": bool,
              "thumbnailId": string|null }
StatsSnapshot { "timestamp": long, "uptimeSeconds": long,
  "cpu": { "name": string|null, "usagePercent": double|null, "temperatureC": double|null,
           "clockMhz": double|null, "powerW": double|null, "coreUsage": [double] },
  "ram": { "totalBytes": long|null, "usedBytes": long|null, "availableBytes": long|null, "usagePercent": double|null },
  "gpus": [ { "name": string, "usagePercent": double|null, "temperatureC": double|null, "clockMhz": double|null,
              "memoryClockMhz": double|null, "vramUsedBytes": long|null, "vramTotalBytes": long|null,
              "powerW": double|null, "fanRpm": double|null } ] /* karty dedykowane (z VRAM) przed zintegrowanymi; może być null/puste */,
  "disks": [ { "name": "C:", "label": string|null, "model": string|null, "totalBytes": long|null, "freeBytes": long|null,
               "readBytesPerSec": double|null, "writeBytesPerSec": double|null,
               "temperatureC": double|null /* S.M.A.R.T.; zwykle tylko z rozszerzonymi czujnikami (administrator) */ } ],
  "network": [ { "name": string, "kind": "wifi|ethernet|usb|other", "downBytesPerSec": double|null, "upBytesPerSec": double|null,
                 "totalReceivedBytes": long|null, "totalSentBytes": long|null } ] /* sterowniki filtrujące (WFP, QoS, Npcap) pomijane; najpierw największy ruch */,
  "battery": { "hasBattery": bool /* false = komputer stacjonarny */, "percent": int|null, "isCharging": bool|null,
               "isPluggedIn": bool|null, "remainingMinutes": int|null /* tylko przy pracy na baterii */ } }
```
Pola `gpus`, `disks`, `network`, `battery` są opcjonalne (zgodność wsteczna). Prędkości dysków i sieci to wartości chwilowe z ostatniego interwału; pierwsza ramka po rozpoczęciu subskrypcji może mieć je jako null.
```jsonc
MixerState   { "sessions": [MixerSession] }
MixerSession { "id": "16 znaków hex" /* stabilny skrót grupy sesji jednego programu */, "name": string,
               "processId": int, "volume": 0-100, "muted": bool, "active": bool /* aktualnie gra */,
               "isSystem": bool /* dźwięki systemowe */, "iconId": string|null }
```
```jsonc
MacroCatalog { "version": string /* skrót zawartości */, "enabled": bool /* wyłącznik awaryjny */, "profiles": [MacroProfile] }
MacroProfile { "id": "32 hex", "name": string, "buttons": [MacroButton], "folders": [MacroFolder] }
MacroFolder  { "id", "name", "iconKey": string, "color": "#RRGGBB", "buttons": [MacroButton] }
MacroButton  { "id": "32 hex", "name": string, "iconKey": string /* np. power, music, lock */, "iconId": string|null,
               "color": "#RRGGBB", "requireConfirmation": bool, "dangerous": bool /* zawiera wyłączenie/restart/wylogowanie */,
               "choices": [{ "id": "32 hex", "label": string }] | null /* lista wyboru URL/folderu – bez ścieżek */ }
FocusState   { "available": bool, "title": string|null, "processName": string|null, "processId": int }
```
**Makra nie przenoszą żadnego polecenia**: akcje (uruchom program, otwórz folder/stronę, wybór strony/folderu z listy, skrót klawiszowy, opóźnienie, blokada, wylogowanie, uśpienie, wyłączenie, restart, pokaż pulpit, zrzut ekranu) są definiowane wyłącznie w aplikacji Windows (zakładka Makra) i walidowane przed każdym uruchomieniem; telefon wysyła tylko identyfikator przycisku oraz ewentualnie `choiceId` z listy zatwierdzonej na PC. Kanał WebSocket `macros` przesyła zmieniony katalog po edycji na komputerze. Uprawnienie `macros` jest **domyślnie wyłączone** dla nowo sparowanych urządzeń.

**Fokus**: kanał WS `focus` (uprawnienie `monitor`) – odpytywanie okna na pierwszym planie tylko gdy ktoś subskrybuje; PID pozwala dopasować sesję miksera (wyciszenie aplikacji).

```jsonc
AudioDevicesState { "output": [AudioDevice], "input": [AudioDevice] }
AudioDevice       { "id": "16 znaków hex" /* skrót identyfikatora punktu końcowego */, "name": string, "isDefault": bool }
```
Przełączanie urządzeń wymaga osobnego uprawnienia `audiodevices` (domyślnie nadawane nowo sparowanym urządzeniom; można je wyłączyć w zakładce Urządzenia).

Sesje audio tego samego programu (np. wiele procesów przeglądarki) są grupowane jak w mikserze Windows; zmiana głośności/wyciszenia dotyczy całej grupy. Uprawnienie: `volume`.

Klient interpoluje pozycję utworu: `pos = positionMs + (teraz + offsetZegarów − updatedAtMs)` gdy `playing`.

## 5. WebSocket (`/ws`)

Uwierzytelnienie: nagłówek `Authorization: Bearer <token>` w żądaniu upgrade (`401` przy błędzie). Bezczynność > 90 s zamyka połączenie; klient wysyła `ping` co ~4 s.

### Serwer → klient
| `type` | Treść |
|---|---|
| `hello` | `data: {serverId, name, protocol, permissions[], transport:"wifi\|ethernet\|usb\|other", time}` – `time` = czas serwera (ms), podstawa korekty zegara |
| `macros` | `data: MacroCatalog` – po zmianie makr na komputerze (i po subskrypcji) |
| `devices` | `data: AudioDevicesState` – po zmianie listy urządzeń lub urządzenia domyślnego (zdarzenia systemowe, bez odpytywania) |
| `volume` / `media` / `stats` / `mixer` / `focus` | `data:` odpowiedni model; wysyłane po zmianie (stats co interwał; mixer/focus – tylko przy subskrypcji) |
| `permissions` | `data: [..]` – zmiana uprawnień w trakcie sesji |
| `pong` | echo `t` z `ping` oraz opcjonalne `dashboard` – ID oczekującej wymiany lub null |
| `ack` | `{id, ok, error}` – wynik polecenia `cmd` |
| `error` | `data:{error}` – np. `unknown_message`, `invalid_json` |

### Klient → serwer
```jsonc
{"type":"ping","t":<dowolna liczba>}
{"type":"latency","ms":<RTT>}                                  // raportowanie opóźnienia do okna Dashboard
{"type":"subscribe","channels":["volume","media","stats","mixer","devices","macros","focus"],"statsIntervalMs":1000} // lista zastępuje poprzednią; po subskrypcji serwer wysyła aktualny stan; statsIntervalMs opcjonalne (250–10000, domyślnie 1000) – serwer używa najkrótszego z żądań wszystkich subskrybentów statystyk
{"type":"cmd","id":"<nonce>","ts":<czas serwera ms>,"action":"volume.set","level":40,"muted":false}
{"type":"cmd","id":"<nonce>","ts":..., "action":"media.command","command":"seek","positionMs":12000}
{"type":"cmd","id":"<nonce>","ts":..., "action":"audio.setDefault","flow":"output","deviceId":"<16 hex>"}
{"type":"cmd","id":"<nonce>","ts":..., "action":"mixer.set","sessionId":"<16 hex>","level":40,"muted":false}
```
`id` (nonce) i `ts` podlegają tym samym regułom anty-replay co nagłówki REST. Czujniki na komputerze pracują wyłącznie, gdy co najmniej jedno urządzenie subskrybuje `stats`; sesje audio (mikser) i fokus okna są odpytywane (co 0,5 s) wyłącznie, gdy ktoś subskrybuje `mixer` / `focus`.

### Zamykanie
Odebranie ramki > 4096 B → zamknięcie `MessageTooBig`. Unieważnienie urządzenia w aplikacji Windows natychmiast zrywa jego sesję; kolejne połączenie dostaje `401`.

## 6. Wykrywanie (UDP 47801)

Klient wysyła `HANDDECK_DISCOVER_V1` (ASCII) na adres broadcast podsieci interfejsu (Wi-Fi lub USB tethering). Serwer odpowiada unicastem:
```json
{"app":"HandDeck","protocol":1,"serverId":"…","name":"…","port":47800,"fingerprint":"…","addresses":["192.168.1.10"]}
```
Odpowiedź zawiera wyłącznie dane publiczne. Odpowiedzi są ograniczane do 10 / 5 s na IP i tylko dla adresów lokalnych. Wynik wykrywania **nie** zastępuje weryfikacji odcisku – klient łączy się z przypiętym certyfikatem.

## 7. Połączenie USB (tethering)

Po włączeniu „Udostępniania przez USB” telefon tworzy sieć (zwykle `192.168.42.0/24`; interfejs `rndis0`/`ncm0`), a komputer dostaje adres z DHCP telefonu. Dalej obowiązuje ten sam protokół: klient znajduje komputer (zapisane adresy z podsieci USB lub wykrywanie UDP na tej podsieci) i otwiera sesję WSS. Kod aplikacji nie rozróżnia mediów poza etykietą i regułami wyboru (tryby Automatyczny / Tylko Wi-Fi / Tylko USB).
