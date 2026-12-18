# Kompilacja i dystrybucja

Wymagania dla **programisty** (użytkownik końcowy nie potrzebuje żadnego z nich):

| Narzędzie | Wersja zweryfikowana |
|---|---|
| .NET SDK | 10.0.300 |
| JDK | 21 (Temurin) |
| Android SDK | cmdline-tools 24.0, platform-tools 37.0.3, build-tools 36.0.0, platformy android-36 i android-37.1 (w `E:\Android\sdk`) |
| Gradle | 9.9.3 (wrapper `android/gradlew`; samodzielna kopia w `E:\Android\gradle-9.9.3`) |

Zmienne środowiskowe: `ANDROID_HOME=E:\Android\sdk` (ustawiona na poziomie użytkownika). Android Studio nie jest potrzebne.

## Wersjonowanie

Dla 0.8.0 wersje w windows/Directory.Build.props, HandDeck.App.csproj, installer/HandDeck.iss i android/app/build.gradle.kts są zgodne. Android ma versionCode 23. Przy wydaniu sprawdź również README, DESC, CHANGELOG i PROGRESS. Przed podmianą EXE zamknij działającą kopię przez menu zasobnika.

## Windows

```powershell
dotnet build windows\HandDeck.slnx                       # kompilacja
dotnet test windows\HandDeck.Tests                       # testy jednostkowe
dotnet test tests\HandDeck.IntegrationTests              # testy integracyjne serwera (prawdziwy Kestrel, loopback)
powershell -File scripts\build-windows.ps1 [-Test]       # dist\windows\HandDeck.exe (self-contained, pojedynczy plik, ~80 MB)
```

`HandDeck.exe` jest aplikacją okienkową (`WinExe`) – nie otwiera konsoli, nie wymaga .NET ani uprawnień administratora (manifest `asInvoker`). Wersja portable = ten sam plik; dane użytkownika są w `%LOCALAPPDATA%\HandDeck` (`settings.json`, `devices.bin`, `server-cert.bin` – oba chronione DPAPI, `logs\`).

### Instalator (Inno Setup 6)
```powershell
winget install JRSoftware.InnoSetup                     # jednorazowo
powershell -File scripts\build-installer.ps1            # dist\windows\HandDeck-Setup-<wersja>.exe
```
Skrypt publikuje EXE do `artifacts\publish` (nie koliduje z działającym `dist\windows\HandDeck.exe`) i kompiluje `installer\HandDeck.iss`. Instalacja wymaga administratora (Program Files); autostart włącza się w Ustawieniach aplikacji. Instalator nie jest podpisany certyfikatem kodu (SmartScreen może ostrzegać).

### Skaner sekretów
`powershell -File scripts\scan-secrets.ps1` – wykrywa przypadkowo zapisane klucze, hasła i tokeny (kod 1 = znaleziono).

## Android

```powershell
powershell -File scripts\build-android.ps1 [-Test]            # dist\android\HandDeck-debug.apk
powershell -File scripts\build-android.ps1 -Release           # dist\android\HandDeck-release.apk
```
lub ręcznie: `cd android; .\gradlew.bat assembleDebug testDebugUnitTest`.

### Podpisany APK release
1. Wygeneruj klucz (jednorazowo, przechowuj go i hasła **poza repozytorium**):
   `keytool -genkeypair -v -keystore handdeck-release.jks -alias handdeck -keyalg RSA -keysize 4096 -validity 10000`
2. Utwórz `android\keystore.properties` (jest w `.gitignore`):
   ```
   storeFile=../handdeck-release.jks
   storePassword=...
   keyAlias=handdeck
   keyPassword=...
   ```
3. `scripts\build-android.ps1 -Release` (R8 i podpis v2; wynik ~3 MB). Zachowaj plik klucza i hasła w bezpiecznym miejscu – bez nich nie wydasz aktualizacji. Bez pliku `keystore.properties` APK release powstaje **niepodpisany** (skrypt wypisuje ostrzeżenie).

### Instalacja APK bez Google Play
Skopiuj `HandDeck-debug.apk` (lub release) na telefon, otwórz plik i zezwól na „Instalację z nieznanych źródeł” dla używanego menedżera plików. Debugowanie USB ani ADB nie są potrzebne.

### Uwagi
- `compileSdk` = 37.1 (wymagany przez zależności Compose 1.13 / core-ktx 1.19), `targetSdk` = 36, `minSdk` = 26.
- Wersja `targetSdk` 37 (Android 17) wprowadza uprawnienie czasu wykonania do dostępu do sieci lokalnej – przed podniesieniem `targetSdk` trzeba je dodać i obsłużyć w UI.
- Minifikacja R8 jest włączona dla wydania release (reguły w ndroid/app/proguard-rules.pro); po zmianach w modelach @Serializable przetestuj APK release na telefonie.

## Testy międzyplatformowe
`powershell -File scripts\run-integration.ps1` – uruchamia prawdziwy serwer .NET (`tests\HandDeck.TestServer`, loopback, atrapy usług systemowych) i wykonuje testy klienta Kotlin (parowanie HMAC, pinning TLS, REST, WSS, tryby połączenia Auto/Wi-Fi/USB z atrapami mediów).

## Narzędzia pomocnicze
- `scripts\make-icon.ps1` – generuje własną ikonę (`.ico`, PNG 512 px).
- `tests\HandDeck.PlatformSmoke` – ręczny test dymny głośności, SMTC i czujników na prawdziwym Windows: `dotnet run --project tests\HandDeck.PlatformSmoke`.
