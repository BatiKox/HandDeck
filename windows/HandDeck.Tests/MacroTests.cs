using System.Text.Json;
using HandDeck.Core.Logging;
using HandDeck.Core.Macros;
using HandDeck.Core.Protocol;

namespace HandDeck.Tests;

internal sealed class RecordingExecutor : IActionExecutor
{
    public readonly List<string> Executed = [];
    public Func<MacroAction, Task>? Gate { get; set; }
    public string? FailOn { get; set; }

    public async Task<string?> ExecuteAsync(MacroAction action, CancellationToken ct)
    {
        if (Gate is not null) await Gate(action);
        if (action.Type == FailOn) throw new MacroActionException("boom");
        lock (Executed) Executed.Add(action.Type + (action.Path is not null ? ":" + action.Path : ""));
        return null;
    }
}

public class MacroValidatorTests
{
    private static MacroAction Launch(string path) => new() { Type = "launch", Path = path };

    [Theory]
    [InlineData(@"C:\Windows\notepad.exe", true)]
    [InlineData(@"C:\Users\x\skrot.lnk", true)]
    [InlineData(@"C:\a\run.cmd", true)]
    [InlineData(@"C:\a\script.ps1", false)]   // niezatwierdzony typ
    [InlineData(@"C:\a\x.dll", false)]
    [InlineData(@"notepad.exe", false)]       // ścieżka względna
    [InlineData(@"C:\a\"" & calc.exe", false)] // wstrzyknięcie cudzysłowu
    [InlineData("", false)]
    public void LaunchPaths_AreRestricted(string path, bool ok) =>
        Assert.Equal(ok, MacroValidator.ValidateAction(Launch(path)) is null);

    [Theory]
    [InlineData("https://example.com/a?b=1", true)]
    [InlineData("http://192.168.1.5:8080", true)]
    [InlineData("file:///C:/Windows/System32/cmd.exe", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("ms-settings:", false)]
    [InlineData("calc", false)]
    [InlineData("", false)]
    public void Urls_AreLimitedToHttp(string url, bool ok) =>
        Assert.Equal(ok, MacroValidator.ValidateAction(new MacroAction { Type = "url", Url = url }) is null);

    [Fact]
    public void Keys_Delay_AndTypes_AreValidated()
    {
        Assert.Null(MacroValidator.ValidateAction(new MacroAction { Type = "keys", Keys = [0x11, 0x10, 0x1B] }));
        Assert.NotNull(MacroValidator.ValidateAction(new MacroAction { Type = "keys", Keys = [] }));
        Assert.NotNull(MacroValidator.ValidateAction(new MacroAction { Type = "keys", Keys = [1] }));      // klawisz myszy
        Assert.NotNull(MacroValidator.ValidateAction(new MacroAction { Type = "keys", Keys = [255] }));
        Assert.NotNull(MacroValidator.ValidateAction(new MacroAction { Type = "keys", Keys = [65, 65, 65, 65, 65, 65, 65] }));
        Assert.Null(MacroValidator.ValidateAction(new MacroAction { Type = "delay", DelayMs = 60_000 }));
        Assert.NotNull(MacroValidator.ValidateAction(new MacroAction { Type = "delay", DelayMs = 60_001 }));
        Assert.NotNull(MacroValidator.ValidateAction(new MacroAction { Type = "delay", DelayMs = -1 }));
        Assert.NotNull(MacroValidator.ValidateAction(new MacroAction { Type = "cmd" }));
        Assert.NotNull(MacroValidator.ValidateAction(new MacroAction { Type = "powershell", Path = "x" }));
        foreach (var t in new[] { "lock", "logoff", "sleep", "shutdown", "restart", "desktop", "screenshot" })
            Assert.Null(MacroValidator.ValidateAction(new MacroAction { Type = t }));
    }

    [Fact]
    public void Buttons_AreValidated()
    {
        var ok = new MacroButton { Name = "Test", Actions = [new MacroAction { Type = "lock" }] };
        Assert.Null(MacroValidator.ValidateButton(ok));
        Assert.NotNull(MacroValidator.ValidateButton(new MacroButton { Name = "", Actions = [new MacroAction { Type = "lock" }] }));
        Assert.NotNull(MacroValidator.ValidateButton(new MacroButton { Name = new string('a', 41), Actions = [new MacroAction { Type = "lock" }] }));
        Assert.NotNull(MacroValidator.ValidateButton(new MacroButton { Name = "x", Color = "red", Actions = [new MacroAction { Type = "lock" }] }));
        Assert.NotNull(MacroValidator.ValidateButton(new MacroButton { Name = "x", IconKey = "../../x", Actions = [new MacroAction { Type = "lock" }] }));
        Assert.NotNull(MacroValidator.ValidateButton(new MacroButton { Name = "x", CustomIconId = "..\\evil", Actions = [new MacroAction { Type = "lock" }] }));
        Assert.NotNull(MacroValidator.ValidateButton(new MacroButton { Name = "x", Actions = [] }));
        Assert.NotNull(MacroValidator.ValidateButton(new MacroButton { Name = "x", Actions = Enumerable.Repeat(new MacroAction { Type = "lock" }, 51).ToList() }));
        var tooLong = new MacroButton { Name = "x", Actions = Enumerable.Repeat(new MacroAction { Type = "delay", DelayMs = 60_000 }, 6).ToList() };
        Assert.Equal("sequence_too_long", MacroValidator.ValidateButton(tooLong));
    }

    [Fact]
    public void PowerActions_MarkButtonAsDangerous()
    {
        Assert.True(new MacroButton { Actions = [new MacroAction { Type = "shutdown" }] }.IsDangerous);
        Assert.True(new MacroButton { Actions = [new MacroAction { Type = "delay" }, new MacroAction { Type = "restart" }] }.IsDangerous);
        Assert.True(new MacroButton { Actions = [new MacroAction { Type = "logoff" }] }.IsDangerous);
        Assert.False(new MacroButton { Actions = [new MacroAction { Type = "lock" }, new MacroAction { Type = "sleep" }] }.IsDangerous);
    }

    [Fact]
    public void UrlPick_RequiresApprovedChoices()
    {
        var ok = new MacroAction
        {
            Type = "url_pick",
            Choices = [new MacroChoice { Id = new string('a', 32), Label = "Docs", Url = "https://example.com" }],
        };
        Assert.Null(MacroValidator.ValidateAction(ok));
        Assert.NotNull(MacroValidator.ValidateAction(new MacroAction { Type = "url_pick", Choices = [] }));
        Assert.NotNull(MacroValidator.ValidateAction(new MacroAction
        {
            Type = "url_pick",
            Choices = [new MacroChoice { Id = new string('b', 32), Label = "Bad", Url = "file:///c:/x" }],
        }));
    }
}

public class MacroStoreTests
{
    private static byte[] Png(int w, int h, int extra = 0)
    {
        var data = new byte[33 + extra];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(data, 0);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(16), w);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(20), h);
        return data;
    }

    [Fact]
    public void Library_RoundTripsAndNormalizes()
    {
        var path = Path.Combine(Path.GetTempPath(), "dd-macros-" + Guid.NewGuid() + ".json");
        try
        {
            var store = new MacroStore(path, null);
            var lib = new MacroLibrary();
            var b = new MacroButton { Name = "A", Actions = [new MacroAction { Type = "lock" }] };
            var dup = new MacroButton { Id = b.Id, Name = "B" }; // zduplikowany identyfikator
            lib.Profiles.Add(new MacroProfile { Name = "P", Buttons = [b, dup] });
            store.Save(lib);
            var loaded = store.Load();
            Assert.Single(loaded.Profiles);
            Assert.Equal("A", loaded.Profiles[0].Buttons[0].Name);
            Assert.NotEqual(loaded.Profiles[0].Buttons[0].Id, loaded.Profiles[0].Buttons[1].Id);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void CorruptedFile_IsMovedAside_AndEmptyLibraryReturned()
    {
        var path = Path.Combine(Path.GetTempPath(), "dd-macros-" + Guid.NewGuid() + ".json");
        try
        {
            File.WriteAllText(path, "{ not json");
            Assert.Empty(new MacroStore(path, null).Load().Profiles);
            Assert.True(File.Exists(path + ".corrupt"));
        }
        finally { File.Delete(path); File.Delete(path + ".corrupt"); }
    }

    [Fact]
    public void Icons_AcceptOnlySmallValidPng_AndRejectTraversal()
    {
        var store = new MacroStore(null, null);
        var id = store.SaveIcon(Png(64, 64));
        Assert.NotNull(id);
        Assert.NotNull(store.GetIcon(id!));
        Assert.Null(store.SaveIcon([1, 2, 3]));                              // nie PNG
        Assert.Null(store.SaveIcon(Png(2000, 2000)));                        // za duża rozdzielczość
        Assert.Null(store.SaveIcon(Png(64, 64, MacroStore.MaxIconBytes)));   // za duży plik
        Assert.Null(store.SaveIcon(Png(0, 10)));
        Assert.Null(store.GetIcon(@"..\..\Windows\win"));
        Assert.Null(store.GetIcon("abc"));
    }

    [Fact]
    public void Icons_ArePersistedToDisk()
    {
        var dir = Path.Combine(Path.GetTempPath(), "dd-icons-" + Guid.NewGuid());
        try
        {
            var store = new MacroStore(null, dir);
            var id = store.SaveIcon(Png(32, 32))!;
            Assert.True(File.Exists(Path.Combine(dir, id + ".png")));
            Assert.Equal(33, store.GetIcon(id)!.Length);
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }
}

public class MacroServiceTests
{
    private static (MacroService svc, RecordingExecutor exec, ActivityLog log, MacroButton button) Create(Action<MacroButton>? tweak = null, Func<bool>? enabled = null)
    {
        var exec = new RecordingExecutor();
        var log = new ActivityLog();
        var svc = new MacroService(new MacroStore(null, null), exec, log, enabled);
        var button = new MacroButton
        {
            Name = "Test",
            Actions =
            [
                new MacroAction { Type = "launch", Path = @"C:\Windows\notepad.exe" },
                new MacroAction { Type = "delay", DelayMs = 50 },
                new MacroAction { Type = "keys", Keys = [0x11, 0x53] },
            ],
        };
        tweak?.Invoke(button);
        svc.Library.Profiles.Add(new MacroProfile { Name = "P", Buttons = [button] });
        return (svc, exec, log, button);
    }

    [Fact]
    public async Task Run_ExecutesActionsInOrder_WithDelays()
    {
        var (svc, exec, log, b) = Create();
        var r = await svc.RunAsync(b.Id, false, "Telefon");
        Assert.Equal(MacroRunStatus.Started, r.Status);
        await r.Execution!;
        Assert.Equal([@"launch:C:\Windows\notepad.exe", "keys"], exec.Executed);
        Assert.Contains(log.Snapshot(), e => e.Message.Contains("zakończone"));
    }

    [Fact]
    public async Task Run_UnknownButton_NotFound_AndDisabled_IsBlocked()
    {
        var (svc, exec, _, b) = Create();
        Assert.Equal(MacroRunStatus.NotFound, (await svc.RunAsync("nope", true, "x")).Status);
        var (svc2, exec2, _, b2) = Create(enabled: () => false);
        Assert.Equal(MacroRunStatus.Disabled, (await svc2.RunAsync(b2.Id, true, "x")).Status);
        Assert.Empty(exec2.Executed);
        Assert.False(svc2.Catalog().Enabled);
    }

    [Fact]
    public async Task Confirmation_IsEnforcedOnTheServer()
    {
        var (svc, exec, _, b) = Create(x => { x.RequireConfirmation = true; x.Actions = [new MacroAction { Type = "shutdown" }]; });
        var denied = await svc.RunAsync(b.Id, confirmed: false, "Telefon");
        Assert.Equal(MacroRunStatus.ConfirmationRequired, denied.Status);
        Assert.Empty(exec.Executed);
        var ok = await svc.RunAsync(b.Id, confirmed: true, "Telefon");
        Assert.Equal(MacroRunStatus.Started, ok.Status);
        await ok.Execution!;
        Assert.Equal(["shutdown"], exec.Executed);
    }

    [Fact]
    public async Task InvalidButton_IsRejected_BeforeAnythingRuns()
    {
        var (svc, exec, _, b) = Create(x => x.Actions = [new MacroAction { Type = "lock" }, new MacroAction { Type = "launch", Path = @"C:\x\evil.ps1" }]);
        var r = await svc.RunAsync(b.Id, true, "x");
        Assert.Equal(MacroRunStatus.Invalid, r.Status);
        Assert.Empty(exec.Executed); // także pierwsza, poprawna akcja nie została wykonana
    }

    [Fact]
    public async Task SameButton_CannotRunTwiceConcurrently_AndLimitIsEnforced()
    {
        var gate = new TaskCompletionSource();
        var (svc, exec, _, b) = Create(x => x.Actions = [new MacroAction { Type = "lock" }]);
        exec.Gate = _ => gate.Task;
        var first = await svc.RunAsync(b.Id, false, "x");
        Assert.Equal(MacroRunStatus.Started, first.Status);
        Assert.Equal(MacroRunStatus.Busy, (await svc.RunAsync(b.Id, false, "x")).Status);

        // limit jednoczesnych makr (3)
        var others = new List<MacroButton>();
        for (var i = 0; i < 3; i++) { var o = new MacroButton { Name = "o" + i, Actions = [new MacroAction { Type = "lock" }] }; others.Add(o); svc.Library.Profiles[0].Buttons.Add(o); }
        Assert.Equal(MacroRunStatus.Started, (await svc.RunAsync(others[0].Id, false, "x")).Status);
        Assert.Equal(MacroRunStatus.Started, (await svc.RunAsync(others[1].Id, false, "x")).Status);
        Assert.Equal(MacroRunStatus.Busy, (await svc.RunAsync(others[2].Id, false, "x")).Status);

        gate.SetResult();
        await first.Execution!;
        Assert.Equal(MacroRunStatus.Started, (await svc.RunAsync(b.Id, false, "x")).Status); // po zakończeniu znowu można
    }

    [Fact]
    public async Task ActionFailure_StopsTheSequence_AndIsLogged()
    {
        var (svc, exec, log, b) = Create(x => x.Actions = [new MacroAction { Type = "lock" }, new MacroAction { Type = "sleep" }, new MacroAction { Type = "desktop" }]);
        exec.FailOn = "sleep";
        var r = await svc.RunAsync(b.Id, false, "x");
        await r.Execution!;
        Assert.Equal(["lock"], exec.Executed);
        Assert.Contains(log.Snapshot(LogCategory.Error), e => e.Message.Contains("boom"));
        // po błędzie przycisk można uruchomić ponownie (znacznik "w trakcie" zwolniony)
        exec.FailOn = null;
        Assert.Equal(MacroRunStatus.Started, (await svc.RunAsync(b.Id, false, "x")).Status);
    }

    [Fact]
    public void Catalog_DoesNotLeakActionDetails_AndVersionTracksChanges()
    {
        var (svc, _, _, b) = Create(x =>
        {
            x.Actions = [new MacroAction { Type = "launch", Path = @"C:\Tajne\program.exe", Args = "--haslo=123" }, new MacroAction { Type = "url", Url = "https://tajna.example/x" }, new MacroAction { Type = "shutdown" }];
            x.RequireConfirmation = true;
        });
        var catalog = svc.Catalog();
        var json = JsonSerializer.Serialize(catalog, Json.Options);
        Assert.DoesNotContain("Tajne", json);
        Assert.DoesNotContain("haslo", json);
        Assert.DoesNotContain("tajna.example", json);
        var dto = catalog.Profiles[0].Buttons[0];
        Assert.True(dto.Dangerous);
        Assert.True(dto.RequireConfirmation);
        Assert.Equal(b.Id, dto.Id);

        var v1 = catalog.Version;
        b.Name = "Zmieniona";
        Assert.NotEqual(v1, svc.Catalog().Version);
    }

    [Fact]
    public async Task UrlPick_RequiresChoiceId_AndDoesNotLeakUrls()
    {
        var choiceId = new string('c', 32);
        var (svc, exec, _, b) = Create(x =>
        {
            x.Actions =
            [
                new MacroAction
                {
                    Type = "url_pick",
                    Choices = [new MacroChoice { Id = choiceId, Label = "Docs", Url = "https://secret.example/docs" }],
                },
            ];
        });
        var catalog = svc.Catalog();
        var json = JsonSerializer.Serialize(catalog, Json.Options);
        Assert.DoesNotContain("secret.example", json);
        Assert.Contains("Docs", json);
        Assert.NotNull(catalog.Profiles[0].Buttons[0].Choices);
        Assert.Equal(MacroRunStatus.Invalid, (await svc.RunAsync(b.Id, false, "phone")).Status);
        Assert.Equal(MacroRunStatus.Invalid, (await svc.RunAsync(b.Id, false, "phone", new string('d', 32))).Status);
        var ok = await svc.RunAsync(b.Id, false, "phone", choiceId);
        Assert.Equal(MacroRunStatus.Started, ok.Status);
        await ok.Execution!;
        Assert.Contains(exec.Executed, e => e.StartsWith("url_pick"));
    }

    [Fact]
    public void Save_RaisesChanged()
    {
        var (svc, _, _, _) = Create();
        var n = 0;
        svc.Changed += () => n++;
        svc.Save();
        Assert.Equal(1, n);
    }

    [Fact]
    public async Task Run_UsesSnapshot_EditingDuringRunDoesNotChangeRunningSequence()
    {
        var gate = new TaskCompletionSource();
        var (svc, exec, _, b) = Create(x => x.Actions = [new MacroAction { Type = "lock" }, new MacroAction { Type = "sleep" }]);
        exec.Gate = a => a.Type == "lock" ? gate.Task : Task.CompletedTask;
        var r = await svc.RunAsync(b.Id, false, "x");
        b.Actions.Clear();
        b.Actions.Add(new MacroAction { Type = "shutdown" });
        gate.SetResult();
        await r.Execution!;
        Assert.Equal(["lock", "sleep"], exec.Executed);
    }
}
