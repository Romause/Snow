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


    // Пауза нужна, когда самое верхнее «настоящее» окно закрывает весь экран
    // (игра или видео), даже если оно ещё не получило фокус.
    bool IsFullscreenAppActive()
    {
        bool result = false;
        long screenArea = (long)sw * sh;

        EnumWindows((h, l) =>
        {
            if (h == Handle || !IsWindowVisible(h) || IsIconic(h))
                return true;

            int ex = GetWindowLong(h, GWL_EXSTYLE);

            // оверлеи, всплывашки и окна, пропускающие мышь, не считаются
            if ((ex & (WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE)) != 0)
                return true;

            if (DwmGetWindowAttribute(
                    h, DWMWA_CLOAKED,
                    out int cloaked, sizeof(int)) == 0 &&
                cloaked != 0)
                return true;

            clsBuf.Clear();
            GetClassName(h, clsBuf, clsBuf.Capacity);

            string cls = clsBuf.ToString();

            if (cls is "Progman" or "WorkerW" or "Shell_TrayWnd" or
                "Shell_SecondaryTrayWnd" or "Windows.UI.Core.CoreWindow" or
                "TopLevelWindowForOverflowXamlIsland" or
                "NotifyIconOverflowWindow" or "MultitaskingViewFrame" or
                "XamlExplorerHostIslandWindow")
                return true;

            RECT r;

            if (DwmGetWindowAttribute(
                    h, DWMWA_EXTENDED_FRAME_BOUNDS,
                    out r, Marshal.SizeOf<RECT>()) != 0 &&
                !GetWindowRect(h, out r))
                return true;

            // окна на другом мониторе не учитываем
            if (r.Right <= 0 || r.Left >= sw || r.Bottom <= 0 || r.Top >= sh)
                return true;

            // мелкие окна (подсказки, уведомления) не мешают
            if ((long)(r.Right - r.Left) * (r.Bottom - r.Top) < screenArea / 4)
                return true;

            const int Tol = 8;

            bool coversScreen =
                r.Left <= Tol && r.Top <= Tol &&
                r.Right >= sw - Tol && r.Bottom >= sh - Tol;

            // Первое крупное окно сверху решает всё: если оно закрывает весь экран
            // и не развёрнуто обычной кнопкой «развернуть», это игра или видео.
            result = coversScreen && !IsZoomed(h);

            return false;   // дальше вниз по окнам не смотрим
        }, IntPtr.Zero);

        return result;
    }

}