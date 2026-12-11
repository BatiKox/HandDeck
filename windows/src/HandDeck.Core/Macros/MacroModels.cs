using System.Text.RegularExpressions;

namespace HandDeck.Core.Macros;

/// <summary>Zatwierdzona lista typów akcji. Telefon nigdy nie przesyła treści akcji – tylko identyfikator przycisku.</summary>
public static class MacroActionTypes
{
    public const string Launch = "launch";
    public const string Folder = "folder";
    public const string Url = "url";
    public const string Keys = "keys";
    public const string Delay = "delay";
    public const string Lock = "lock";
    public const string LogOff = "logoff";
    public const string Sleep = "sleep";
    public const string Shutdown = "shutdown";
    public const string Restart = "restart";
    public const string Desktop = "desktop";
    public const string Screenshot = "screenshot";
    /// <summary>Telefon wybiera jedną z zatwierdzonych stron (lista tylko na PC).</summary>
    public const string UrlPick = "url_pick";
    /// <summary>Telefon wybiera jeden z zatwierdzonych folderów (lista tylko na PC).</summary>
    public const string FolderPick = "folder_pick";

    public static readonly string[] All = [Launch, Folder, Url, Keys, Delay, Lock, LogOff, Sleep, Shutdown, Restart, Desktop, Screenshot, UrlPick, FolderPick];

    /// <summary>Akcje kończące sesję/pracę komputera – wymagają potwierdzenia (domyślnie włączonego).</summary>
    public static readonly string[] Power = [LogOff, Shutdown, Restart];

    public static bool IsPick(string type) => type is UrlPick or FolderPick;
}

/// <summary>Opcja zatwierdzona na komputerze; telefon widzi tylko Id + Label.</summary>
public sealed class MacroChoice
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Label { get; set; } = "";
    public string? Url { get; set; }
    public string? Path { get; set; }
}

/// <summary>Pojedyncza akcja makra; używane są tylko pola właściwe dla danego typu.</summary>
public sealed class MacroAction
{
    public string Type { get; set; } = "";
    /// <summary>launch: pełna ścieżka programu (.exe/.lnk/.bat/.cmd); folder / folder_pick: ścieżka katalogu.</summary>
    public string? Path { get; set; }
    /// <summary>launch: stałe argumenty zdefiniowane na komputerze (nie pochodzą z telefonu).</summary>
    public string? Args { get; set; }
    public string? Url { get; set; }
    /// <summary>keys: kody klawiszy wirtualnych (najpierw modyfikatory, na końcu klawisz główny).</summary>
    public List<int>? Keys { get; set; }
    public int DelayMs { get; set; }
    /// <summary>url_pick / folder_pick: lista zatwierdzonych opcji (ścieżki/URL tylko na PC).</summary>
    public List<MacroChoice>? Choices { get; set; }
}

public sealed class MacroButton
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    /// <summary>Klucz wbudowanej ikony (np. "power", "music") – klient mapuje go na ikonę.</summary>
    public string IconKey { get; set; } = "star";
    /// <summary>Własna ikona (PNG) – identyfikator pliku z <see cref="MacroStore"/>.</summary>
    public string? CustomIconId { get; set; }
    public string Color { get; set; } = "#19D3C5";
    public bool RequireConfirmation { get; set; }
    public List<MacroAction> Actions { get; set; } = [];

    public bool IsDangerous => Actions.Any(a => MacroActionTypes.Power.Contains(a.Type));
}

public sealed class MacroFolder
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string IconKey { get; set; } = "folder";
    public string Color { get; set; } = "#3884FF";
    public List<MacroButton> Buttons { get; set; } = [];
}

public sealed class MacroProfile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public List<MacroButton> Buttons { get; set; } = [];
    public List<MacroFolder> Folders { get; set; } = [];

    public IEnumerable<MacroButton> AllButtons => Buttons.Concat(Folders.SelectMany(f => f.Buttons));
}

public sealed class MacroLibrary
{
    public List<MacroProfile> Profiles { get; set; } = [];

    public IEnumerable<MacroButton> AllButtons => Profiles.SelectMany(p => p.AllButtons);

    public MacroButton? FindButton(string id) => AllButtons.FirstOrDefault(b => b.Id == id);

    /// <summary>Naprawia strukturę po deserializacji (null → puste listy, powtórzone identyfikatory).</summary>
    public void Normalize()
    {
        Profiles ??= [];
        var seen = new HashSet<string>();
        string Unique(string? id) => string.IsNullOrWhiteSpace(id) || !seen.Add(id) ? NewId(seen) : id;
        static string NewId(HashSet<string> seen) { string id; do id = Guid.NewGuid().ToString("N"); while (!seen.Add(id)); return id; }
        foreach (var p in Profiles)
        {
            p.Id = Unique(p.Id);
            p.Buttons ??= [];
            p.Folders ??= [];
            foreach (var b in p.Buttons) NormalizeButton(b, Unique);
            foreach (var f in p.Folders)
            {
                f.Id = Unique(f.Id);
                f.Buttons ??= [];
                foreach (var b in f.Buttons) NormalizeButton(b, Unique);
            }
        }

        static void NormalizeButton(MacroButton b, Func<string?, string> unique)
        {
            b.Id = unique(b.Id);
            b.Actions ??= [];
            foreach (var a in b.Actions)
            {
                a.Choices ??= [];
                foreach (var c in a.Choices) c.Id = unique(c.Id);
            }
        }
    }
}

public static class MacroButtonExtensions
{
    /// <summary>Pierwsza akcja typu wybór (url_pick/folder_pick), jeśli jest.</summary>
    public static MacroAction? FindPickAction(this MacroButton b) =>
        b.Actions.FirstOrDefault(a => MacroActionTypes.IsPick(a.Type));
}

/// <summary>Walidacja wszystkich danych makr (po stronie edytora i przy każdym uruchomieniu).</summary>
public static partial class MacroValidator
{
    public const int MaxNameLength = 40;
    public const int MaxActions = 50;
    public const int MaxDelayMs = 60_000;
    public const int MaxTotalMs = 300_000;
    public const int MaxProfiles = 20;
    public const int MaxButtonsPerProfile = 100;
    public const int MaxFolders = 30;

    private static readonly string[] LaunchExtensions = [".exe", ".lnk", ".bat", ".cmd"];

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")] private static partial Regex ColorRegex();
    [GeneratedRegex("^[a-z0-9_]{1,24}$")] private static partial Regex IconKeyRegex();
    [GeneratedRegex("^[0-9a-f]{32}$")] private static partial Regex IconIdRegex();

    public static bool IsValidColor(string? c) => c is not null && ColorRegex().IsMatch(c);

    public static bool IsValidIconId(string? id) => id is not null && IconIdRegex().IsMatch(id);

    public static string? ValidateAction(MacroAction a)
    {
        if (a is null || !MacroActionTypes.All.Contains(a.Type)) return "unknown_action_type";
        switch (a.Type)
        {
            case MacroActionTypes.Launch:
                if (!ValidPath(a.Path)) return "invalid_path";
                if (!LaunchExtensions.Contains(System.IO.Path.GetExtension(a.Path!), StringComparer.OrdinalIgnoreCase)) return "program_type_not_allowed";
                if (a.Args is { } args && (args.Length > 512 || args.Contains('\n') || args.Contains('\r'))) return "invalid_arguments";
                return null;
            case MacroActionTypes.Folder:
                return ValidPath(a.Path) ? null : "invalid_path";
            case MacroActionTypes.Url:
                return ValidateUrl(a.Url);
            case MacroActionTypes.UrlPick:
            case MacroActionTypes.FolderPick:
                return ValidateChoices(a);
            case MacroActionTypes.Keys:
                if (a.Keys is not { Count: >= 1 and <= 6 } keys) return "invalid_keys";
                return keys.All(k => k is >= 8 and <= 254) ? null : "invalid_keys";
            case MacroActionTypes.Delay:
                return a.DelayMs is >= 0 and <= MaxDelayMs ? null : "invalid_delay";
            default:
                return null;
        }
    }

    public const int MaxChoices = 20;

    private static string? ValidateUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || url.Length > 2048) return "invalid_url";
        return Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme is "http" or "https" && !string.IsNullOrEmpty(u.Host) ? null : "invalid_url";
    }

    private static string? ValidateChoices(MacroAction a)
    {
        if (a.Choices is not { Count: >= 1 and <= MaxChoices }) return "invalid_choices";
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var c in a.Choices)
        {
            if (c is null || string.IsNullOrWhiteSpace(c.Label) || c.Label.Length > MaxNameLength) return "invalid_choices";
            if (string.IsNullOrWhiteSpace(c.Id) || c.Id.Length != 32 || !c.Id.All(ch => char.IsAsciiHexDigit(ch))) return "invalid_choices";
            if (!ids.Add(c.Id.ToLowerInvariant())) return "invalid_choices";
            if (a.Type == MacroActionTypes.UrlPick)
            {
                var err = ValidateUrl(c.Url);
                if (err is not null) return err;
            }
            else if (!ValidPath(c.Path)) return "invalid_path";
        }
        return null;
    }

    private static bool ValidPath(string? p) =>
        !string.IsNullOrWhiteSpace(p) && p.Length <= 500 && System.IO.Path.IsPathRooted(p) && !p.Contains('"') && p.IndexOfAny(['\r', '\n', '\0', '|', '<', '>', '*', '?']) < 0;

    public static string? ValidateButton(MacroButton b)
    {
        if (string.IsNullOrWhiteSpace(b.Name) || b.Name.Length > MaxNameLength) return "invalid_name";
        if (!IsValidColor(b.Color)) return "invalid_color";
        if (!IconKeyRegex().IsMatch(b.IconKey ?? "")) return "invalid_icon";
        if (b.CustomIconId is not null && !IsValidIconId(b.CustomIconId)) return "invalid_icon";
        if (b.Actions is not { Count: >= 1 and <= MaxActions }) return "invalid_action_count";
        long total = 0;
        foreach (var a in b.Actions)
        {
            var err = ValidateAction(a);
            if (err is not null) return err;
            total += a.Type == MacroActionTypes.Delay ? a.DelayMs : 0;
        }
        return total <= MaxTotalMs ? null : "sequence_too_long";
    }

    public static string? ValidateLibrary(MacroLibrary lib)
    {
        if (lib.Profiles.Count > MaxProfiles) return "too_many_profiles";
        foreach (var p in lib.Profiles)
        {
            if (string.IsNullOrWhiteSpace(p.Name) || p.Name.Length > MaxNameLength) return "invalid_name";
            if (p.Buttons.Count > MaxButtonsPerProfile || p.Folders.Count > MaxFolders) return "too_many_items";
            foreach (var f in p.Folders)
            {
                if (string.IsNullOrWhiteSpace(f.Name) || f.Name.Length > MaxNameLength || !IsValidColor(f.Color) || !IconKeyRegex().IsMatch(f.IconKey ?? "")) return "invalid_folder";
                if (f.Buttons.Count > MaxButtonsPerProfile) return "too_many_items";
            }
            foreach (var b in p.AllButtons)
            {
                var err = ValidateButton(b);
                if (err is not null) return err;
            }
        }
        return null;
    }
}
