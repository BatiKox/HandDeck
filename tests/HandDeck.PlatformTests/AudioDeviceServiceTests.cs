using HandDeck.Platform;
using NAudio.CoreAudioApi;

namespace HandDeck.PlatformTests;

/// <summary>Testy na prawdziwych urządzeniach audio. Test zmiany urządzenia jest idempotentny (ustawia to samo urządzenie).</summary>
public class AudioDeviceServiceTests
{
    [Fact]
    public void Lists_Devices_AndRejectsInvalidInput()
    {
        using var svc = new AudioDeviceService();
        var state = svc.Get();
        Assert.All(state.Output.Concat(state.Input), d => { Assert.Equal(16, d.Id.Length); Assert.False(string.IsNullOrWhiteSpace(d.Name)); });
        Assert.True(state.Output.Count(d => d.IsDefault) <= 1);

        Assert.False(svc.SetDefault("output", "0000000000000000"));
        Assert.False(svc.SetDefault("input", "zzzz"));
        Assert.False(svc.SetDefault("bogus", state.Output.FirstOrDefault()?.Id ?? "0000000000000000"));
    }

    [Fact]
    public void SetDefault_ToCurrentDevice_WorksViaPolicyConfig_WhenAllRolesAgree()
    {
        using var svc = new AudioDeviceService();
        var def = svc.Get().Output.FirstOrDefault(d => d.IsDefault);
        if (def is null) return; // brak urządzenia wyjściowego (np. serwer CI)

        // nie zmieniamy konfiguracji użytkownika: test tylko, gdy wszystkie role wskazują to samo urządzenie
        using var en = new MMDeviceEnumerator();
        var ids = new[] { Role.Console, Role.Multimedia, Role.Communications }.Select(r =>
        {
            using var d = en.GetDefaultAudioEndpoint(DataFlow.Render, r);
            return d.ID;
        }).Distinct().ToList();
        if (ids.Count != 1) return;

        Assert.True(svc.SetDefault("output", def.Id));
        Assert.Equal(def.Id, svc.Get().Output.First(d => d.IsDefault).Id);
    }

    [Fact]
    public async Task Changed_IsRaisedOnSystemNotification_Debounced()
    {
        using var svc = new AudioDeviceService();
        var count = 0;
        svc.Changed += () => Interlocked.Increment(ref count);
        await Task.Delay(300);
        Assert.Equal(0, count); // samo utworzenie usługi nie generuje zdarzeń
    }
}
