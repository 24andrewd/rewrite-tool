using System;
using System.IO;
using System.Text.Json;

namespace RewriteTool;

/// <summary>User settings, saved to %AppData%\RewriteTool\config.json.</summary>
class Config
{
    public string ServerUrl { get; set; } = "http://localhost:1234";
    public string Model { get; set; } = "";
    public double Temperature { get; set; } = 0.7;
    public string Hotkey { get; set; } = "Ctrl+Alt+R";

    static string FilePath
    {
        get
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RewriteTool");
            return Path.Combine(dir, "config.json");
        }
    }

    public static Config Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<Config>(File.ReadAllText(FilePath)) ?? new Config();
        }
        catch { }
        return new Config();
    }

    public void Save()
    {
        try
        {
            var dir = Path.GetDirectoryName(FilePath);
            if (dir != null) Directory.CreateDirectory(dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }
}
