using System.Text.Json;
using Microsoft.Win32;
using System.Diagnostics;

namespace WinFormsApp1;

// Настройки, которые сохраняются между запусками.
class SnowSettings
{
    public int Count { get; set; } = 150;
    public float Speed { get; set; } = 1f;
    public float Size { get; set; } = 1f;
    public float Pile { get; set; } = 12f;
    public bool PauseInGames { get; set; } = true;
    public float Wind { get; set; } = 0f;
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

    // ---------- пауза в полноэкранных играх ----------

    // Включает или выключает паузу, когда поверх всего полноэкранная игра или видео.
    void UpdatePause()
    {
        bool want = pauseInGames && IsFullscreenAppActive();

        if (want == paused)
            return;

        paused = want;

        if (paused)
            Hide();
        else
            Show();
    }


    bool IsFullscreenAppActive()
    {
        IntPtr h = GetForegroundWindow();

        if (h == IntPtr.Zero || h == Handle)
            return false;

        // Получаем имя процесса активного окна.
        GetWindowThreadProcessId(h, out uint processId);

        try
        {
            string processName =
                Process.GetProcessById((int)processId).ProcessName;

            // Компоненты Windows никогда не должны вызывать паузу.
            if (processName.Equals("explorer", StringComparison.OrdinalIgnoreCase) ||
                processName.Equals("StartMenuExperienceHost", StringComparison.OrdinalIgnoreCase) ||
                processName.Equals("ShellExperienceHost", StringComparison.OrdinalIgnoreCase) ||
                processName.Equals("SearchHost", StringComparison.OrdinalIgnoreCase) ||
                processName.Equals("SearchApp", StringComparison.OrdinalIgnoreCase) ||
                processName.Equals("TextInputHost", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }
        catch
        {
            return false;
        }

        clsBuf.Clear();
        GetClassName(h, clsBuf, clsBuf.Capacity);

        string cls = clsBuf.ToString();

        if (cls is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Windows.UI.Core.CoreWindow")
            return false;

        if (!IsWindowVisible(h) || IsIconic(h))
            return false;

        if (!GetWindowRect(h, out RECT r))
            return false;

        const int Tol = 8;

        bool coversScreen =
            r.Left <= Tol &&
            r.Top <= Tol &&
            r.Right >= sw - Tol &&
            r.Bottom >= sh - Tol;

        if (!coversScreen)
            return false;

        // Полноэкранное окно без заголовка.
        return (GetWindowLong(h, GWL_STYLE) & WS_CAPTION) != WS_CAPTION;
    }

}