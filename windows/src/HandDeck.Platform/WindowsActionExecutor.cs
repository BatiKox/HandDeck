using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using HandDeck.Core.Macros;

namespace HandDeck.Platform;

/// <summary>
/// Wykonawca akcji makr w systemie Windows. Wszystkie akcje pochodzą z listy zatwierdzonych typów
/// (<see cref="MacroActionTypes"/>) i są walidowane przed wywołaniem; polecenia systemowe (wyłączenie, restart,
/// wylogowanie) to stałe wywołania shutdown.exe bez parametrów pochodzących z danych użytkownika.
/// Ograniczenie: wstrzykiwanie klawiszy (SendInput) nie działa w oknach uruchomionych z wyższymi uprawnieniami (UIPI)
/// ani na pulpicie logowania.
/// </summary>
public sealed class WindowsActionExecutor : IActionExecutor
{
    private readonly string _screenshotDir;

    public WindowsActionExecutor(string? screenshotDir = null)
    {
        _screenshotDir = screenshotDir ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "HandDeck", "Screenshots");
    }

    public Task<string?> ExecuteAsync(MacroAction a, CancellationToken ct) => a.Type switch
    {
        MacroActionTypes.Launch => Task.FromResult<string?>(Launch(a)),
        MacroActionTypes.Folder or MacroActionTypes.FolderPick => Task.FromResult<string?>(OpenFolder(a)),
        MacroActionTypes.Url or MacroActionTypes.UrlPick => Task.FromResult<string?>(OpenUrl(a)),
        MacroActionTypes.Keys => Task.FromResult<string?>(Keys(a.Keys!)),
        MacroActionTypes.Desktop => Task.FromResult<string?>(Keys([KeyboardInjector.VkLWin, 0x44])), // Win+D
        MacroActionTypes.Lock => Task.FromResult<string?>(Lock()),
        MacroActionTypes.Sleep => Task.FromResult<string?>(Sleep()),
        MacroActionTypes.LogOff or MacroActionTypes.Shutdown or MacroActionTypes.Restart => Task.FromResult<string?>(Power(a.Type)),
        MacroActionTypes.Screenshot => Task.Run<string?>(Screenshot, ct),
        _ => throw new MacroActionException("unknown_action_type"),
    };

    private static string Launch(MacroAction a)
    {
        if (!File.Exists(a.Path)) throw new MacroActionException("program_not_found");
        try
        {
            using var p = Process.Start(new ProcessStartInfo(a.Path!)
            {
                UseShellExecute = true,
                Arguments = a.Args ?? "",
                WorkingDirectory = Path.GetDirectoryName(a.Path)!,
            });
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            throw new MacroActionException($"launch_failed: {ex.Message}");
        }
        return Path.GetFileName(a.Path);
    }

    private static string OpenFolder(MacroAction a)
    {
        if (!Directory.Exists(a.Path)) throw new MacroActionException("folder_not_found");
        using var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), $"\"{a.Path}\"") { UseShellExecute = false });
        return a.Path!;
    }

    private static string OpenUrl(MacroAction a)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo(a.Url!) { UseShellExecute = true });
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            throw new MacroActionException($"open_url_failed: {ex.Message}");
        }
        return new Uri(a.Url!).Host;
    }

    private static string Keys(IReadOnlyList<int> vks)
    {
        if (!KeyboardInjector.Press(vks)) throw new MacroActionException("sendinput_blocked");
        return string.Join("+", vks.Select(KeyboardInjector.Name));
    }

    private static string Lock()
    {
        if (!LockWorkStation()) throw new MacroActionException("lock_failed");
        return "";
    }

    private static string Sleep()
    {
        if (!SetSuspendState(false, false, false)) throw new MacroActionException("sleep_failed");
        return "";
    }

    /// <summary>Stałe wywołania shutdown.exe (bez danych pochodzących od użytkownika lub telefonu).</summary>
    public static (string File, string Arguments) PowerCommand(string type) => type switch
    {
        MacroActionTypes.Shutdown => (Path.Combine(Environment.SystemDirectory, "shutdown.exe"), "/s /t 0"),
        MacroActionTypes.Restart => (Path.Combine(Environment.SystemDirectory, "shutdown.exe"), "/r /t 0"),
        MacroActionTypes.LogOff => (Path.Combine(Environment.SystemDirectory, "shutdown.exe"), "/l"),
        _ => throw new MacroActionException("unknown_action_type"),
    };

    private static string Power(string type)
    {
        var (file, args) = PowerCommand(type);
        using var p = Process.Start(new ProcessStartInfo(file, args) { UseShellExecute = false, CreateNoWindow = true })
                      ?? throw new MacroActionException("power_command_failed");
        return "";
    }

    private string Screenshot()
    {
        var x = GetSystemMetrics(76);
        var y = GetSystemMetrics(77);
        var w = GetSystemMetrics(78);
        var h = GetSystemMetrics(79);
        if (w <= 0 || h <= 0) throw new MacroActionException("screenshot_failed");
        Directory.CreateDirectory(_screenshotDir);
        var path = Path.Combine(_screenshotDir, $"Screenshot {DateTime.Now:yyyyMMdd-HHmmss-fff}.png");
        try
        {
            using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(x, y, 0, 0, new Size(w, h));
            bmp.Save(path, ImageFormat.Png);
        }
        catch (Exception ex) when (ex is ExternalException or IOException or UnauthorizedAccessException)
        {
            throw new MacroActionException($"screenshot_failed: {ex.Message}");
        }
        return path;
    }

    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool LockWorkStation();

    [DllImport("powrprof.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool SetSuspendState([MarshalAs(UnmanagedType.U1)] bool hibernate, [MarshalAs(UnmanagedType.U1)] bool forceCritical, [MarshalAs(UnmanagedType.U1)] bool disableWakeEvent);
}

/// <summary>Symulacja kombinacji klawiszy (SendInput): naciśnięcie w podanej kolejności, zwolnienie w odwrotnej.</summary>
public static class KeyboardInjector
{
    public const int VkLWin = 0x5B;

    private const uint InputKeyboard = 1;
    private const uint KeyEventExtended = 0x0001;
    private const uint KeyEventKeyUp = 0x0002;

    public static bool Press(IReadOnlyList<int> vks)
    {
        var inputs = new List<Input>();
        foreach (var vk in vks) inputs.Add(Key(vk, up: false));
        foreach (var vk in vks.Reverse()) inputs.Add(Key(vk, up: true));
        var arr = inputs.ToArray();
        var sent = SendInput((uint)arr.Length, arr, Marshal.SizeOf<Input>());
        return sent == arr.Length;
    }

    private static Input Key(int vk, bool up)
    {
        var flags = (up ? KeyEventKeyUp : 0u) | (IsExtended(vk) ? KeyEventExtended : 0u);
        return new Input { Type = InputKeyboard, U = new InputUnion { Ki = new KeyboardInput { Vk = (ushort)vk, Flags = flags } } };
    }

    // klawisze rozszerzone: PgUp..Down, Insert, Delete, Win, Apps, Print Screen, numeryczny Enter/ukośnik, prawy Ctrl/Alt
    private static bool IsExtended(int vk) => vk is (>= 0x21 and <= 0x28) or 0x2C or 0x2D or 0x2E or 0x5B or 0x5C or 0x5D or 0xA3 or 0xA5 or 0x6F or 0x90;

    public static string Name(int vk) => vk switch
    {
        0x11 or 0xA2 or 0xA3 => "Ctrl",
        0x10 or 0xA0 or 0xA1 => "Shift",
        0x12 or 0xA4 or 0xA5 => "Alt",
        0x5B or 0x5C => "Win",
        >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5A => ((char)vk).ToString(),
        >= 0x70 and <= 0x87 => $"F{vk - 0x6F}",
        _ => $"VK{vk:X2}",
    };

    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        public uint Type;
        public InputUnion U;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public MouseInput Mi;
        [FieldOffset(0)] public KeyboardInput Ki;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput
    {
        public int Dx, Dy;
        public uint MouseData, Flags, Time;
        public IntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput
    {
        public ushort Vk, Scan;
        public uint Flags, Time;
        public IntPtr ExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, Input[] inputs, int size);
}
