# Testowanie komunikacji Windows ↔ Android

## Automatyczne
| Zestaw | Polecenie | Zakres |
|---|---|---|
| Jednostkowe Windows | `dotnet test windows\HandDeck.Tests` | parowanie, TTL i limit prób, rejestr/tokeny, rate limit, anty-replay, filtr LAN, certyfikat, wektory wspólne, SensorHub |
| Integracyjne serwera | `dotnet test tests\HandDeck.IntegrationTests` | prawdziwy Kestrel: REST, WSS, uprawnienia, replay, rozmiary, blokady, unieważnianie |
| Jednostkowe Android | `cd android; .\gradlew.bat testDebugUnitTest` | wektory wspólne, parser QR, klasyfikacja interfejsów, pinning TLS (MockWebServer) |
| Międzyplatformowe | `scripts\run-integration.ps1` | klient Kotlin ↔ serwer .NET, tryby Auto / Tylko Wi-Fi / Tylko USB |

## Ręczne – na prawdziwych urządzeniach
Przygotowanie: `scripts\build-windows.ps1` i `scripts\build-android.ps1`, zainstaluj APK na telefonie (`docs\BUILD.md`).

### Pulpity 0.8.0

1. Otwórz Gaming, porównaj oba układy, przesuń widget w wolne miejsce i zmień rozmiar uchwytem. Sprawdź odmowę przy kolizji, cofanie, ponawianie, dodatkową stronę i zapis po ponownym uruchomieniu.
2. Zmień kolor wykresu, wyeksportuj JSON i zaimportuj go na Androidzie. Sprawdź nową kopię i zachowanie ustawień globalnych. Wykonaj też import pełnego eksportu Androida na PC.
3. Połącz oba urządzenia w wersji 0.8.0 przez Wi-Fi i USB. Sprawdź wysyłkę do konkretnego telefonu, odmowę, nowy profil, pobranie kopii i zastąpienie wyłącznie na profilu testowym. Zweryfikuj pion, poziom, zmianę gęstości i obie wersje językowe.
4. Sprawdź blokadę edycji, limit 12 profili, zerwanie połączenia, wygaśnięcie zlecenia oraz brak zmian na drugim urządzeniu. Potwierdź, że makra nadal wymagają osobnego uprawnienia.
5. Testy automatyczne obejmują LayoutTests w obu projektach .NET, LayoutTransferTest w JVM oraz dashboardRoundTrip w skrypcie run-integration.ps1.

### Interfejs Windows od 0.7.2
1. Sprawdź pięć widoków w PL i EN, okno minimalne i zmaksymalizowane. W Przeglądzie sprawdź start wykresów po dwóch odczytach i ponowne otwarcie z zasobnika.
2. Otwórz Urządzenia bez generowania kodu. Sprawdź parowanie z Przeglądu, listy i zasobnika. Anuluj, zmień kartę i zminimalizuj okno w osobnych próbach. Poprzedni kod powinien przestać działać.
3. Na testowym profilu dodaj folder i przycisk, zmień nazwę, kolor i ikonę PNG, sprawdź kolejność oraz automatyczny i ręczny zapis po ponownym uruchomieniu. Do testu użyj nieszkodliwej akcji.
4. Sprawdź wyszukiwanie ustawień, oba motywy i tryb systemowy, sześć akcentów i trwałość wyboru. Przywróć ustawienia początkowe.
5. Przy ponad 12 zdarzeniach sprawdź strony, kategorie, frazę, „Dzisiaj”, pusty wynik, pełny eksport i niezależność ostatnich zdarzeń w Przeglądzie.

### A. Wi-Fi
1. Komputer i telefon w tej samej sieci Wi-Fi/LAN. Uruchom `dist\windows\HandDeck.exe`. Przy pierwszym uruchomieniu Windows zapyta o zaporę – wybierz **Anuluj** i użyj Ustawienia → Sieć i zapora → „Dodaj reguły zapory” (UAC), co dopuszcza ruch wyłącznie z lokalnej podsieci w sieciach prywatnych.
2. Zakładka **Urządzenia** → **Dodaj urządzenie** → pojawia się kod QR i kod tekstowy.
3. Telefon → „Dodaj komputer” → zakładka QR → zeskanuj kod. Alternatywnie zakładka „Ręcznie” → „Szukaj w sieci” → wybierz komputer → wpisz kod.
4. Dashboard w telefonie: chip „Wi-Fi”, opóźnienie, „Uwierzytelniono”; przesuń suwak głośności (zmienia się na komputerze i odwrotnie), uruchom muzykę (Spotify/przeglądarka/VLC) – tytuł, okładka, pasek postępu, przyciski; CPU/RAM.
4a. Karta „Mikser głośności”: lista aplikacji grających na komputerze (ikona, nazwa); suwak zmienia głośność tej aplikacji w mikserze Windows (i odwrotnie), ikona głośnika wycisza aplikację; po uruchomieniu nowej aplikacji z dźwiękiem pojawia się na liście.
4b. Karta „Urządzenia audio”: wybierz inne wyjście (np. słuchawki) – na komputerze zmienia się urządzenie domyślne, a głośność główna przełącza się na nowe urządzenie; to samo dla wejścia (mikrofon). Jeśli karta pokazuje „brak uprawnienia”, włącz „Urządzenia audio” dla tego telefonu w zakładce Urządzenia w aplikacji Windows (telefony sparowane przed wersją 0.2.1).
4c. **Makra:** (1) Windows → Makra: dodaj profil i przycisk, dodaj akcje (np. „Otwórz stronę internetową”, „Zrzut ekranu”, „Skrót klawiszowy”), użyj „Testuj przycisk”. (2) Windows → Urządzenia: włącz „Makra” dla telefonu. (3) Telefon → Dashboard → „Makra”: dotknij przycisku. Przycisk z akcją wyłączenia/restartu/wylogowania pokazuje okno potwierdzenia – testuj z pustym pulpitem. Wyłącznik awaryjny w zakładce Makra natychmiast blokuje wykonywanie z telefonu.
5. Zamknij okno aplikacji Windows (X) – ikona w zasobniku zostaje, telefon nadal jest połączony. „Zakończ aplikację” z menu ikony zatrzymuje serwer (telefon przechodzi w „Ponowne łączenie…”).
6. W zakładce Urządzenia usuń telefon – sesja zostaje zerwana, telefon pokazuje „Uwierzytelnianie nie powiodło się”.

### B. USB tethering
1. Połącz telefon kablem, w Androidzie włącz „Udostępnianie przez USB”. Poczekaj, aż Windows utworzy kartę sieciową (Ethernet / „Remote NDIS” / „USB Ethernet”).
2. Na komputerze: Dashboard pokazuje adres z etykietą „USB (tethering)” (np. 192.168.42.x).
3. Ustawienia (Windows) → „Dodaj reguły zapory” przy włączonym tetheringu (adapter USB bywa klasyfikowany jako sieć publiczna – reguła USB obejmuje tylko wykrytą podsieć).
4. Telefon: Ustawienia → tryb „Tylko USB” → połącz; chip „USB”. Wyłącz Wi-Fi w telefonie, aby upewnić się, że działa wyłącznie kabel.
5. Tryb „Automatyczny”: połączony przez USB → wyjmij kabel → powinno przełączyć się na Wi-Fi → włóż kabel i włącz tethering → powrót na USB.

### C. Etap 4 – pulpit (ręcznie na telefonie)
1. Edycja: ołówek → przeciągnij widget, uchwytem w rogu zmień rozmiar, X usuwa; „+” dodaje widget; menu ⋮ → strony, profile, kopiowanie układu z drugiej orientacji. Obróć telefon i sprawdź osobny układ poziomy.
2. Wygląd (menu ⋮ → Wygląd): motyw, akcent, tło ze zdjęcia, przezroczystość, czcionka, kształt, skala; eksport i import JSON.
3. Tryb biurkowy (ikona księżyca): ekran nie gaśnie, po bezczynności przyciemnia się, dotyk wybudza; harmonogram nocny ustawia jasność.
4. Budzik/minutnik: ustaw na najbliższą minutę przy otwartej aplikacji – pojawi się okno z dźwiękiem; po zamknięciu aplikacji nie zadzwoni (ograniczenie D23).
5. Pogoda: widget → „Ustaw miasto” (wymaga internetu). Kalendarz: opcje widgetu → wydarzenia → zgoda systemowa.
6. Wykres historii: ustaw interwał 250 ms w Wyglądzie i sprawdź płynność; komputer stosuje najkrótszy interwał żądany przez telefony.

### Znane ograniczenia testów
Obsługa kamery/QR, USB tethering na realnych telefonach, ikona w zasobniku i autostart nie są objęte testami automatycznymi (patrz `PROGRESS.md`).
