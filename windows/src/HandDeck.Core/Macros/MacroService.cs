using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using HandDeck.Core.Logging;
using HandDeck.Core.Protocol;

namespace HandDeck.Core.Macros;

// ---------------------------------------------------------------- DTO dla telefonu (bez treści akcji)

/// <summary>Opcja wyboru (telefon widzi tylko etykietę; URL/ścieżka zostaje na PC).</summary>
public sealed record MacroChoiceDto(string Id, string Label);

/// <summary>Przycisk widoczny na telefonie: tylko wygląd i flagi. Ścieżki, adresy i skróty zostają na komputerze.</summary>
public sealed record MacroButtonDto(string Id, string Name, string IconKey, string? IconId, string Color, bool RequireConfirmation, bool Dangerous, MacroChoiceDto[]? Choices = null);

public sealed record MacroFolderDto(string Id, string Name, string IconKey, string Color, MacroButtonDto[] Buttons);

public sealed record MacroProfileDto(string Id, string Name, MacroButtonDto[] Buttons, MacroFolderDto[] Folders);

public sealed record MacroCatalog(string Version, bool Enabled, MacroProfileDto[] Profiles)
{
    public static MacroCatalog Empty { get; } = new("0", true, []);
}

public sealed record MacroRunRequest(string ButtonId, bool Confirmed, string? ChoiceId = null);

public enum MacroRunStatus { Started, NotFound, ConfirmationRequired, Disabled, Busy, Invalid }

/// <summary><see cref="Execution"/> kończy się po wykonaniu całej sekwencji (używane głównie w testach i przy teście z komputera).</summary>
public sealed record MacroRunResult(MacroRunStatus Status, Task? Execution = null, string? Error = null);

// ---------------------------------------------------------------- wykonawca akcji (Platform)

public sealed class MacroActionException(string message) : Exception(message);

public interface IActionExecutor
{
    /// <summary>Wykonuje pojedynczą, już zwalidowaną akcję (poza opóźnieniami). Zwraca opis do dziennika albo rzuca <see cref="MacroActionException"/>.</summary>
    Task<string?> ExecuteAsync(MacroAction action, CancellationToken ct);
}

public interface IMacroService : IDisposable
{
    MacroCatalog Catalog();
    Task<MacroRunResult> RunAsync(string buttonId, bool confirmed, string source, string? choiceId = null);
    byte[]? GetIcon(string iconId);
    event Action? Changed;
}

// ---------------------------------------------------------------- magazyn

/// <summary>Plik <c>macros.json</c> (zapis atomowy) oraz własne ikony PNG w katalogu <c>macro-icons</c>.</summary>
public sealed class MacroStore
{
    public const int MaxIconBytes = 256 * 1024;
    public const int MaxIconPixels = 512;

    private readonly string? _path;
    private readonly string? _iconDir;
    private readonly Dictionary<string, byte[]> _memoryIcons = new();
    private readonly object _lock = new();

    public MacroStore(string? path, string? iconDir)
    {
        _path = path;
        _iconDir = iconDir;
    }

    public MacroLibrary Load()
    {
        try
        {
            if (_path is not null && File.Exists(_path))
            {
                var lib = JsonSerializer.Deserialize<MacroLibrary>(File.ReadAllText(_path), Json.Options) ?? new MacroLibrary();
                lib.Normalize();
                return lib;
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            if (_path is not null && File.Exists(_path)) File.Move(_path, _path + ".corrupt", true);
        }
        return new MacroLibrary();
    }

    public void Save(MacroLibrary library)
    {
        if (_path is null) return;
        lock (_lock)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            var tmp = _path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(library, new JsonSerializerOptions(Json.Options) { WriteIndented = true }));
            File.Move(tmp, _path, true);
        }
    }

    /// <summary>Zapisuje własną ikonę (tylko PNG ≤ 256 KB i ≤ 512×512 px). Zwraca identyfikator lub null przy niepoprawnym pliku.</summary>
    public string? SaveIcon(byte[] png)
    {
        if (!IsValidPng(png)) return null;
        var id = Convert.ToHexString(SHA256.HashData(png))[..32].ToLowerInvariant();
        lock (_lock)
        {
            if (_iconDir is null) { _memoryIcons[id] = png; return id; }
            Directory.CreateDirectory(_iconDir);
            File.WriteAllBytes(Path.Combine(_iconDir, id + ".png"), png);
        }
        return id;
    }

    public byte[]? GetIcon(string id)
    {
        if (!MacroValidator.IsValidIconId(id)) return null; // blokuje ścieżki typu ../
        lock (_lock)
        {
            if (_iconDir is null) return _memoryIcons.GetValueOrDefault(id);
            var file = Path.Combine(_iconDir, id + ".png");
            return File.Exists(file) ? File.ReadAllBytes(file) : null;
        }
    }

    public static bool IsValidPng(byte[] data)
    {
        if (data.Length is < 33 or > MaxIconBytes) return false;
        ReadOnlySpan<byte> magic = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        if (!data.AsSpan(0, 8).SequenceEqual(magic)) return false;
        var width = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(16, 4));
        var height = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(20, 4));
        return width is > 0 and <= MaxIconPixels && height is > 0 and <= MaxIconPixels;
    }
}

// ---------------------------------------------------------------- usługa

/// <summary>
/// Makra: katalog dla telefonu i bezpieczne uruchamianie. Serwer uruchamia wyłącznie przycisk po identyfikatorze;
/// treść akcji pochodzi z biblioteki zapisanej na komputerze i jest walidowana przed każdym uruchomieniem.
/// Limity: jedna instancja przycisku naraz, maks. 3 jednoczesne makra, maks. 5 minut na sekwencję.
/// </summary>
public sealed class MacroService : IMacroService
{
    private const int MaxConcurrentRuns = 3;

    private readonly MacroStore _store;
    private readonly IActionExecutor _executor;
    private readonly ActivityLog _log;
    private readonly Func<bool> _enabled;
    private readonly ConcurrentDictionary<string, byte> _running = new();
    private readonly object _lock = new();
    private MacroLibrary _library;
    private bool _disposed;
    private readonly CancellationTokenSource _shutdown = new();

    public MacroService(MacroStore store, IActionExecutor executor, ActivityLog log, Func<bool>? enabled = null)
    {
        _store = store;
        _executor = executor;
        _log = log;
        _enabled = enabled ?? (() => true);
        _library = store.Load();
    }

    public event Action? Changed;

    /// <summary>Biblioteka makr do edycji (zmiany zatwierdzane przez <see cref="Save"/>).</summary>
    public MacroLibrary Library
    {
        get { lock (_lock) return _library; }
    }

    public void Save()
    {
        lock (_lock)
        {
            _library.Normalize();
            _store.Save(_library);
        }
        Changed?.Invoke();
    }

    public string? ImportIcon(byte[] png) => _store.SaveIcon(png);

    public byte[]? GetIcon(string iconId) => _store.GetIcon(iconId);

    public MacroCatalog Catalog()
    {
        MacroProfileDto[] profiles;
        lock (_lock)
        {
            profiles = _library.Profiles.Select(p => new MacroProfileDto(p.Id, p.Name,
                p.Buttons.Select(ToDto).ToArray(),
                p.Folders.Select(f => new MacroFolderDto(f.Id, f.Name, f.IconKey, f.Color, f.Buttons.Select(ToDto).ToArray())).ToArray())).ToArray();
        }
        var json = JsonSerializer.Serialize(profiles, Json.Options);
        var version = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json)))[..12].ToLowerInvariant();
        return new MacroCatalog(version, _enabled(), profiles);
    }

    private static MacroButtonDto ToDto(MacroButton b)
    {
        var pick = b.FindPickAction();
        MacroChoiceDto[]? choices = pick?.Choices is { Count: > 0 } list
            ? list.Select(c => new MacroChoiceDto(c.Id, c.Label)).ToArray()
            : null;
        return new(b.Id, b.Name, b.IconKey, b.CustomIconId, b.Color, b.RequireConfirmation, b.IsDangerous, choices);
    }

    public Task<MacroRunResult> RunAsync(string buttonId, bool confirmed, string source, string? choiceId = null)
    {
        if (!_enabled()) return Task.FromResult(new MacroRunResult(MacroRunStatus.Disabled));
        MacroButton? button;
        lock (_lock) button = _library.FindButton(buttonId);
        if (button is null) return Task.FromResult(new MacroRunResult(MacroRunStatus.NotFound));
        if (button.RequireConfirmation && !confirmed) return Task.FromResult(new MacroRunResult(MacroRunStatus.ConfirmationRequired)); // wymuszane po stronie serwera

        var error = MacroValidator.ValidateButton(button);
        if (error is not null)
        {
            _log.Add(LogCategory.Error, $"Makro \"{button.Name}\" odrzucone: {error}");
            return Task.FromResult(new MacroRunResult(MacroRunStatus.Invalid, null, error));
        }

        var pick = button.FindPickAction();
        MacroChoice? chosen = null;
        if (pick is not null)
        {
            if (string.IsNullOrWhiteSpace(choiceId) || choiceId.Length != 32)
                return Task.FromResult(new MacroRunResult(MacroRunStatus.Invalid, null, "choice_required"));
            chosen = pick.Choices?.FirstOrDefault(c => string.Equals(c.Id, choiceId, StringComparison.OrdinalIgnoreCase));
            if (chosen is null)
                return Task.FromResult(new MacroRunResult(MacroRunStatus.Invalid, null, "invalid_choice"));
        }
        else if (!string.IsNullOrWhiteSpace(choiceId))
        {
            return Task.FromResult(new MacroRunResult(MacroRunStatus.Invalid, null, "unexpected_choice"));
        }

        if (_running.Count >= MaxConcurrentRuns || !_running.TryAdd(button.Id, 0))
            return Task.FromResult(new MacroRunResult(MacroRunStatus.Busy));

        // kopia przycisku – edycja biblioteki w trakcie wykonywania nie zmienia uruchomionej sekwencji
        var snapshot = Clone(button);
        ApplyChoice(snapshot, chosen);
        var execution = Task.Run(() => ExecuteAsync(snapshot, source));
        return Task.FromResult(new MacroRunResult(MacroRunStatus.Started, execution));
    }

    /// <summary>Wstawia zatwierdzoną opcję w akcję pick (URL/ścieżka nigdy nie pochodzi z telefonu).</summary>
    private static void ApplyChoice(MacroButton button, MacroChoice? choice)
    {
        if (choice is null) return;
        foreach (var a in button.Actions.Where(x => MacroActionTypes.IsPick(x.Type)))
        {
            if (a.Type == MacroActionTypes.UrlPick) a.Url = choice.Url;
            else if (a.Type == MacroActionTypes.FolderPick) a.Path = choice.Path;
        }
    }

    private static MacroButton Clone(MacroButton b) =>
        JsonSerializer.Deserialize<MacroButton>(JsonSerializer.Serialize(b, Json.Options), Json.Options)!;

    private async Task ExecuteAsync(MacroButton button, string source)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(_shutdown.Token);
        cts.CancelAfter(TimeSpan.FromMilliseconds(MacroValidator.MaxTotalMs + 30_000));
        _log.Add(LogCategory.Action, $"\"{source}\": uruchomiono makro \"{button.Name}\" ({button.Actions.Count} akcji)");
        try
        {
            foreach (var action in button.Actions)
            {
                cts.Token.ThrowIfCancellationRequested();
                var err = MacroValidator.ValidateAction(action);
                if (err is not null) throw new MacroActionException(err);
                if (action.Type == MacroActionTypes.Delay)
                {
                    await Task.Delay(action.DelayMs, cts.Token);
                    continue;
                }
                var detail = await _executor.ExecuteAsync(action, cts.Token);
                _log.Add(LogCategory.Action, $"Makro \"{button.Name}\": {action.Type}" + (string.IsNullOrEmpty(detail) ? "" : $" – {detail}"));
            }
            _log.Add(LogCategory.Action, $"Makro \"{button.Name}\" zakończone.");
        }
        catch (OperationCanceledException)
        {
            _log.Add(LogCategory.Error, $"Makro \"{button.Name}\" przerwane (limit czasu lub zamknięcie aplikacji).");
        }
        catch (MacroActionException ex)
        {
            _log.Add(LogCategory.Error, $"Makro \"{button.Name}\" zatrzymane: {ex.Message}");
        }
        catch (Exception ex)
        {
            _log.Add(LogCategory.Error, $"Makro \"{button.Name}\" zatrzymane (błąd): {ex.Message}");
        }
        finally
        {
            _running.TryRemove(button.Id, out _);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _shutdown.Cancel();
        _shutdown.Dispose();
    }
}
