using System.Diagnostics.Eventing.Reader;
using Microsoft.Win32;

// turn raw millisecond values from the event log into something readable ("1m 6s")
static string FormatMs(long ms)
{
    if (ms < 1000) return $"{ms} ms";
    var ts = TimeSpan.FromMilliseconds(ms);
    if (ts.TotalHours >= 1) return $"{(int)ts.TotalHours}h {ts.Minutes}m {ts.Seconds}s";
    if (ts.TotalMinutes >= 1) return $"{(int)ts.TotalMinutes}m {ts.Seconds}s";
    return $"{ts.TotalSeconds:F1} s";
}

// event 100 stores timings as numbered properties - this pulls one by index
static long? GetBootMs(EventRecord record, int index) =>
    record.Properties.Count > index ? Convert.ToInt64(record.Properties[index].Value) : null;

// windows event log boot history
// each event id 100 = one full boot; read oldest to newest from the log
Console.WriteLine("[] Boot Time History []");
var query = new EventLogQuery(
    "Microsoft-Windows-Diagnostics-Performance/Operational",
    PathType.LogName,
    "*[System[EventID=100]]"
);

using var reader = new EventLogReader(query);
EventRecord? record;
while ((record = reader.ReadEvent()) != null)
{
    using (record)
    {
        // when the boot finished (local time)
        var time = record.TimeCreated?.ToString("yyyy-MM-dd HH:mm") ?? "unknown";
        // event 100: [5] = total boot time in ms
        var total = GetBootMs(record, 5);

        if (total is null)
            Console.WriteLine($"{time} - (no timing data)");
        else
            Console.WriteLine($"{time} - {FormatMs(total.Value)}");
    }
}

// startup apps from registry hklm
// programs that run for every user on this machine
var keys = new[]
    {
        @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run",
        // 32-bit apps on 64-bit windows register here
        @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run"
    };

foreach (var keyPath in keys)
{
    using var key = Registry.LocalMachine.OpenSubKey(keyPath);
    if (key == null) continue;
    foreach (var name in key.GetValueNames())
    {
        var value = key.GetValue(name)?.ToString() ?? "";
        Console.WriteLine($"{name,-40} {value}");
    }
}

// startup apps from registry hkcu
// same run key, but only for the logged-in user
using var hkcu = Registry.CurrentUser.OpenSubKey(
    @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run");
if (hkcu != null)
{
    foreach (var name in hkcu.GetValueNames())
    {
        var value = hkcu.GetValue(name)?.ToString() ?? "";
        Console.WriteLine($"{name,-40} {value}");
    }
}

// startup folders
// shortcuts here run at logon
var startupFolders = new[]
{
    Environment.GetFolderPath(Environment.SpecialFolder.Startup),
    @"C:\ProgramData\Microsoft\Windows\Start Menu\Programs\StartUp"
};

foreach (var folder in startupFolders)
{
    if (!Directory.Exists(folder)) continue;
    foreach (var file in Directory.GetFiles(folder))
    {
        Console.WriteLine($"{Path.GetFileName(file),-40} {file}");
    }
}
