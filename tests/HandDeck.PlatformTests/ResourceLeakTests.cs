using System.Diagnostics;
using HandDeck.Platform;

namespace HandDeck.PlatformTests;

/// <summary>
/// Testy zasobów (etap 5): wielokrotne odpytywanie usług Windows nie może zwiększać liczby uchwytów procesu
/// ani pamięci zarządzanej (aplikacja działa w zasobniku całymi dniami). Liczą uchwyty całego procesu, więc kolekcja
/// działa bez równoległości (inne testy zaburzałyby pomiar).
/// </summary>
[CollectionDefinition("Zasoby", DisableParallelization = true)]
public class ResourceCollection;

[Collection("Zasoby")]
public class ResourceLeakTests
{
    private static int Handles()
    {
        for (var i = 0; i < 3; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); }
        using var p = Process.GetCurrentProcess();
        return p.HandleCount;
    }

    [Fact]
    public void MixerPolling_DoesNotLeakHandles()
    {
        using var svc = new AudioMixerService();
        for (var i = 0; i < 20; i++) svc.Get(); // rozgrzewka (ikony, cache)
        var before = Handles();
        var managedBefore = GC.GetTotalMemory(true);
        for (var i = 0; i < 400; i++) svc.Get();
        var after = Handles();
        var managedAfter = GC.GetTotalMemory(true);
        Assert.True(after - before < 40, $"Uchwyty: {before} -> {after} po 400 odczytach miksera");
        Assert.True(managedAfter - managedBefore < 8 * 1024 * 1024, $"Pamięć zarządzana: {managedBefore} -> {managedAfter}");
    }

    [Fact]
    public void DeviceListing_DoesNotLeakHandles()
    {
        using var svc = new AudioDeviceService();
        for (var i = 0; i < 10; i++) svc.Get();
        var before = Handles();
        for (var i = 0; i < 300; i++) svc.Get();
        var after = Handles();
        Assert.True(after - before < 40, $"Uchwyty: {before} -> {after} po 300 odczytach urządzeń");
    }

    [Fact]
    public void SystemStatsReading_DoesNotLeakHandles()
    {
        using var reader = new SystemStatsReader();
        {
            for (var i = 0; i < 10; i++) reader.Read(null);
            var before = Handles();
            for (var i = 0; i < 300; i++) reader.Read(null);
            var after = Handles();
            Assert.True(after - before < 40, $"Uchwyty: {before} -> {after} po 300 odczytach statystyk");
        }
    }
}
