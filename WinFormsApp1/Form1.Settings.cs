using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace WinFormsApp1;

// Настройки, которые сохраняются между запусками.
class SnowSettings
{
    public int Count { get; set; } = 150;
    public float Speed { get; set; } = 1f;
    public float Size { get; set; } = 1f;
    public float Pile { get; set; } = 12f;
    public float Wind { get; set; } = 0f;
    public bool PauseInGames { get; set; } = true; 
    public bool Night { get; set; } = false;
}

public partial class Form1
{
    static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Snow", "settings.json");

    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string RunName = "SnowOverlay";

    bool pauseInGames = true;
    bool paused;

    // ---------- сохранение настроек ----------

    void LoadSettings()
    {
        try
        {
            if (!File.Exists(SettingsPath))
                return;

            var s = JsonSerializer.Deserialize<SnowSettings>(
                File.ReadAllText(SettingsPath));

            if (s == null)
                return;

            count = Math.Clamp(s.Count, 10, 1000);
            speedMul = Math.Clamp(s.Speed, 0.1f, 5f);
            sizeMul = Math.Clamp(s.Size, 0.3f, 3f);
            maxPile = Math.Clamp(s.Pile, 0f, 60f);
            wind = Math.Clamp(s.Wind, -MaxWind, MaxWind);
            pauseInGames = s.PauseInGames;
            nightMode = s.Night;
        }
        catch
        {
            // битый файл настроек — работаем с настройками по умолчанию
        }
    }

    void SaveSettings()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);

            var s = new SnowSettings
            {
                Count = count,
                Speed = speedMul,
                Size = sizeMul,
                Pile = maxPile,
                PauseInGames = pauseInGames,
                Wind = wind,
                Night = nightMode,
            };

            File.WriteAllText(
                SettingsPath,
                JsonSerializer.Serialize(
                    s, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
        }
    }

    // ---------- автозапуск с Windows ----------

    static bool IsAutostart()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);

            return key?.GetValue(RunName) != null;
        }
        catch
        {
            return false;
        }
    }

    static void SetAutostart(bool on)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, true);

            if (key == null)
                return;

            if (on)
                key.SetValue(RunName, $"\"{Application.ExecutablePath}\"");
            else
                key.DeleteValue(RunName, false);
        }
        catch
        {
        }
    }
}