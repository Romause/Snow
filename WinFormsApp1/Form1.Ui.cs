using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.ComponentModel;

namespace WinFormsApp1;

public partial class Form1
{
    NotifyIcon tray = null!;
    SettingsForm? settingsForm;
    System.Windows.Forms.Timer? saveTimer;

    readonly Icon appIcon = CreateTrayIcon();

    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr h);

    // ---------- то, что использует окно настроек ----------

    internal Icon AppIcon => appIcon;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool Autostart
    {
        get => IsAutostart();
        set => SetAutostart(value);
    }

    internal SnowSettings GetSettings() => new SnowSettings
    {
        Count = count,
        Speed = speedMul,
        Size = sizeMul,
        Pile = maxPile,
        PauseInGames = pauseInGames,
        Wind = wind,
        Night = nightMode,
    };

    // Применяет настройки сразу и сохраняет их чуть позже.
    internal void ApplySettings(SnowSettings s)
    {
        SetCount(Math.Clamp(s.Count, 10, 1000));
        speedMul = Math.Clamp(s.Speed, 0.1f, 5f);
        sizeMul = Math.Clamp(s.Size, 0.3f, 3f);
        wind = Math.Clamp(s.Wind, -MaxWind, MaxWind);

        pauseInGames = s.PauseInGames;
        nightMode = s.Night;
        UpdatePause();

        float pileMax = Math.Clamp(s.Pile, 0f, 60f);

        if (pileMax != maxPile)
        {
            maxPile = pileMax;

            if (maxPile == 0)
            {
                piles.Clear();
                wins.Clear();
                windowMotions.Clear();
                clumps.Clear();
            }
        }

        ScheduleSave();
    }

    internal void ClearSnow()
    {
        piles.Clear();
        clumps.Clear();
    }

    internal void RunDiagnostics() => StartDiagnostics();

    internal void Persist() => SaveSettings();

    internal void ExitApp()
    {
        SaveSettings();

        tray.Visible = false;
        Application.Exit();
    }

    // Сохраняет настройки через 0,6 секунды после последнего изменения,
    // чтобы не писать файл на каждый сдвиг ползунка.
    void ScheduleSave()
    {
        if (saveTimer == null)
        {
            saveTimer = new System.Windows.Forms.Timer { Interval = 600 };

            saveTimer.Tick += (s, e) =>
            {
                saveTimer!.Stop();
                SaveSettings();
            };
        }

        saveTimer.Stop();
        saveTimer.Start();
    }

    // ---------- значок в трее ----------

    void CreateTray()
    {
        tray = new NotifyIcon
        {
            Icon = appIcon,
            Visible = true,
            Text = "Снег"
        };

        var menu = new ContextMenuStrip();

        var open = new ToolStripMenuItem("Настройки…")
        {
            Font = new Font(menu.Font, FontStyle.Bold)
        };

        open.Click += (s, e) => OpenSettings();

        menu.Items.Add(open);
        menu.Items.Add("Очистить сугробы", null, (s, e) => ClearSnow());
        menu.Items.Add("Порыв ветра", null, (s, e) => StartGust());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Выход", null, (s, e) => ExitApp());

        tray.ContextMenuStrip = menu;
        tray.DoubleClick += (s, e) => OpenSettings();
    }

    void OpenSettings()
    {
        settingsForm ??= new SettingsForm(this);

        settingsForm.Reload();

        if (!settingsForm.Visible)
            settingsForm.Show();

        settingsForm.WindowState = FormWindowState.Normal;
        settingsForm.BringToFront();
        settingsForm.Activate();
    }

    // Рисует значок-снежинку для трея и окна настроек.
    static Icon CreateTrayIcon()
    {
        using var bmp = new Bitmap(32, 32);

        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            using var pen = new Pen(Color.FromArgb(190, 225, 255), 2.4f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };

            g.TranslateTransform(16, 16);

            for (int i = 0; i < 6; i++)
            {
                g.DrawLine(pen, 0, 0, 0, -13);
                g.DrawLine(pen, 0, -8, -4, -12);
                g.DrawLine(pen, 0, -8, 4, -12);

                g.RotateTransform(60);
            }
        }

        IntPtr h = bmp.GetHicon();

        using var tmp = Icon.FromHandle(h);

        var icon = (Icon)tmp.Clone();

        DestroyIcon(h);

        return icon;
    }
}