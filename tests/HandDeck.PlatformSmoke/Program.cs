// Ręczny test dymny usług systemowych Windows (nie jest częścią testów automatycznych).
//   dotnet run --project tests\HandDeck.PlatformSmoke              – głośność, multimedia, czujniki
//   dotnet run --project tests\HandDeck.PlatformSmoke -- --sensors – wypisuje WSZYSTKIE czujniki CPU (nazwa, typ, wartość);
//                                                                     uruchom z konsoli administratora, aby zobaczyć czujniki wymagające uprawnień
using System.Text.Json;
using HandDeck.Core.Logging;
using HandDeck.Core.Protocol;
using HandDeck.Platform;
using LibreHardwareMonitor.Hardware;

if (args.Contains("--sensors"))
{
    var computer = new Computer { IsCpuEnabled = true, IsGpuEnabled = true, IsStorageEnabled = true };
    computer.Open();
    foreach (var hw in computer.Hardware)
    {
        hw.Update();
        await Task.Delay(1000);
        hw.Update(); // moc/obciążenie liczone są z różnicy między odczytami
        Console.WriteLine($"== {hw.HardwareType}: {hw.Name}");
        if (hw.GetType().GetProperty("DriveInfos") is { } dp && dp.GetValue(hw) is System.IO.DriveInfo[] dis) Console.WriteLine("  DriveInfos: " + string.Join(", ", dis.Select(d => d.Name)));
        foreach (var s in hw.Sensors.OrderBy(s => s.SensorType).ThenBy(s => s.Name))
            Console.WriteLine($"  {s.SensorType,-12} {s.Name,-28} {(s.Value is { } v ? v.ToString("0.##") : "null")}");
        var picked = CpuSensorSelector.Select(hw.Name, hw.Sensors.Select(s => new SensorReading(s.SensorType, s.Name, s.Value)));
        Console.WriteLine($"  -> wybrane: temp={picked.TemperatureC} clock={picked.ClockMhz} power={picked.PowerW} usage={picked.UsagePercent}");
    }
    computer.Close();
    return;
}

var log = new ActivityLog();
var opt = new JsonSerializerOptions(Json.Options) { WriteIndented = true };

using var vol = new CoreAudioVolumeService(log);
Console.WriteLine("VOLUME: " + JsonSerializer.Serialize(vol.Get(), opt));

using var devices = new AudioDeviceService(log);
var dv = devices.Get();
Console.WriteLine("OUTPUT: " + string.Join("; ", dv.Output.Select(d => $"{d.Name}{(d.IsDefault ? " [default]" : "")}")));
Console.WriteLine("INPUT: " + string.Join("; ", dv.Input.Select(d => $"{d.Name}{(d.IsDefault ? " [default]" : "")}")));
if (args.Contains("--set-default-same") && dv.Output.FirstOrDefault(d => d.IsDefault) is { } cur)
    Console.WriteLine("SetDefault(current output) = " + devices.SetDefault("output", cur.Id));

using var mixer = new AudioMixerService(log);
var mx = mixer.Get();
Console.WriteLine("MIXER: " + string.Join("; ", mx.Sessions.Select(s => $"{s.Name} [{s.Volume}%{(s.Muted ? " muted" : "")}{(s.Active ? " active" : "")} icon={(s.IconId is null ? "no" : mixer.GetIcon(s.IconId)?.Length + "B")}]")));

using var media = new SmtcMediaService(log);
await Task.Delay(1500);
Console.WriteLine("MEDIA: " + JsonSerializer.Serialize(media.Get(), opt));

using var sensors = new HardwareSensorService(log);
var tcs = new TaskCompletionSource<StatsSnapshot>();
sensors.Updated += s => tcs.TrySetResult(s);
sensors.Start(500);
var snap = await Task.WhenAny(tcs.Task, Task.Delay(8000)) == tcs.Task ? tcs.Task.Result : null;
Console.WriteLine("STATS: " + (snap is null ? "TIMEOUT" : JsonSerializer.Serialize(snap, opt)));
sensors.Stop();

foreach (var e in log.Snapshot()) Console.WriteLine("LOG: " + e);
