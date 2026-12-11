using HandDeck.Core.Macros;
using HandDeck.Platform;

namespace HandDeck.PlatformTests;

/// <summary>Testy wykonawcy akcji. Akcje destrukcyjne (wyłączenie, restart, wylogowanie, blokada, uśpienie) NIE są uruchamiane.</summary>
public class ActionExecutorTests
{
    [Fact]
    public async Task Screenshot_SavesValidPng()
    {
        var dir = Path.Combine(Path.GetTempPath(), "dd-shots-" + Guid.NewGuid());
        try
        {
            var exec = new WindowsActionExecutor(dir);
            var path = await exec.ExecuteAsync(new MacroAction { Type = MacroActionTypes.Screenshot }, CancellationToken.None);
            Assert.NotNull(path);
            Assert.True(File.Exists(path));
            Assert.True(MacroStore.IsValidPng(File.ReadAllBytes(path!)) || new FileInfo(path!).Length > 1000); // PNG pełnoekranowy bywa większy niż limit ikony
            Assert.Equal([0x89, 0x50, 0x4E, 0x47], File.ReadAllBytes(path!).Take(4).Select(b => (int)b).ToArray());
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task MissingProgramOrFolder_ThrowsControlledError()
    {
        var exec = new WindowsActionExecutor();
        var e1 = await Assert.ThrowsAsync<MacroActionException>(() => exec.ExecuteAsync(new MacroAction { Type = "launch", Path = @"C:\nie-istnieje\program.exe" }, CancellationToken.None));
        Assert.Equal("program_not_found", e1.Message);
        var e2 = await Assert.ThrowsAsync<MacroActionException>(() => exec.ExecuteAsync(new MacroAction { Type = "folder", Path = @"C:\nie-istnieje-folder" }, CancellationToken.None));
        Assert.Equal("folder_not_found", e2.Message);
        await Assert.ThrowsAsync<MacroActionException>(() => exec.ExecuteAsync(new MacroAction { Type = "format-c" }, CancellationToken.None));
    }

    [Fact]
    public void PowerCommands_AreFixedSystemCalls_WithoutUserData()
    {
        var shutdown = WindowsActionExecutor.PowerCommand(MacroActionTypes.Shutdown);
        var restart = WindowsActionExecutor.PowerCommand(MacroActionTypes.Restart);
        var logoff = WindowsActionExecutor.PowerCommand(MacroActionTypes.LogOff);
        Assert.EndsWith(@"System32\shutdown.exe", shutdown.File, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("/s /t 0", shutdown.Arguments);
        Assert.Equal("/r /t 0", restart.Arguments);
        Assert.Equal("/l", logoff.Arguments);
        Assert.Throws<MacroActionException>(() => WindowsActionExecutor.PowerCommand("sleep"));
    }

    [Fact]
    public void KeyNames_AreReadable()
    {
        Assert.Equal("Ctrl", KeyboardInjector.Name(0x11));
        Assert.Equal("Win", KeyboardInjector.Name(0x5B));
        Assert.Equal("S", KeyboardInjector.Name(0x53));
        Assert.Equal("F5", KeyboardInjector.Name(0x74));
    }

    [Fact]
    public void KeyInjection_OfUnusedKeyF24_Succeeds_OnInteractiveDesktop()
    {
        // F24 nie jest używany przez systemowe skróty – bezpieczny test SendInput (na sesji bez pulpitu zwrócone false jest dopuszczalne)
        var ok = KeyboardInjector.Press([0x87]);
        Assert.True(ok || !Environment.UserInteractive);
    }
}
