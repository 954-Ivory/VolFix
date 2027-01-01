using System.IO;
using System.Text.Json;
using Microsoft.Win32;
using VolFix.Core;

namespace VolFix.Storage;

internal static class LocalData
{
    private static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VolFix");
    private static readonly string Config = Path.Combine(Folder, "settings.json");
    public static readonly string LogFile = Path.Combine(Folder, "VolFix.log");
    private static readonly Lock LogLock = new();
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static string GetCoverFile()
    {
        string path = Path.Combine(Folder, "speaker-1.png");
        if (File.Exists(path)) return path;
        using var resource = typeof(LocalData).Assembly.GetManifestResourceStream("VolFix.Cover.png")
            ?? throw new FileNotFoundException("Media artwork is missing");
        using (var file = File.Create(path + ".tmp")) resource.CopyTo(file);
        File.Move(path + ".tmp", path, true);
        return path;
    }

    public static Preferences Load()
    {
        Directory.CreateDirectory(Folder);
        if (!File.Exists(Config)) return new();
        try
        {
            var config = JsonSerializer.Deserialize<Preferences>(File.ReadAllBytes(Config));
            if (config?.Devices is null || config.Devices.Any(string.IsNullOrWhiteSpace)
                || config.ResumeDelayMs is < 0 or > 10000) throw new JsonException();
            return config;
        }
        catch (JsonException)
        {
            var backup = Config + "." + DateTime.Now.ToString("yyyyMMddHHmmssfff") + ".bak";
            File.Move(Config, backup);
            Log("Invalid settings backed up. Select devices again.");
            return new();
        }
    }

    public static void Save(Preferences settings)
    {
        var temp = Config + ".tmp";
        File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(settings,
            new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temp, Config, true);
    }

    public static bool StartAtLogin
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue("VolFix") is string command && command == LoginCommand;
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) key.SetValue("VolFix", LoginCommand);
            else key.DeleteValue("VolFix", false);
        }
    }

    private static string LoginCommand => $"\"{Environment.ProcessPath}\" --background";

    public static void Log(string message)
    {
        lock (LogLock)
        {
            try
            {
                if (File.Exists(LogFile) && new FileInfo(LogFile).Length >= 1_000_000)
                    File.Move(LogFile, LogFile + ".1", true);
                File.AppendAllText(LogFile, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {message}{Environment.NewLine}");
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
