using System.Runtime.InteropServices;

namespace WinFormsApp1;

// Окно настроек: ползунки и переключатели вместо подменю в трее.
class SettingsForm : Form
{
    static readonly Color Bg = Color.FromArgb(24, 28, 38);
    static readonly Color Card = Color.FromArgb(38, 45, 62);
    static readonly Color TextColor = Color.FromArgb(232, 237, 246);
    static readonly Color Muted = Color.FromArgb(142, 152, 172);
    static readonly Color Accent = Color.FromArgb(96, 165, 250);

    const int Pad = 24;
    const int ContentW = 352;

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    readonly Form1 host;

    readonly SnowSlider count;
    readonly SnowSlider speed;
    readonly SnowSlider size;
    readonly SnowSlider pile;
    readonly CheckBox pause;
    readonly CheckBox autostart;
    readonly SnowSlider wind;
    readonly CheckBox night;

    bool loading = true;

    public SettingsForm(Form1 host)
    {
        this.host = host;

        var cfg = host.GetSettings();

        SuspendLayout();

        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;

        Text = "Снег — настройки";
        Icon = host.AppIcon;
        BackColor = Bg;
        ForeColor = TextColor;
        Font = new Font("Segoe UI", 10f);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;

        int y = 20;

        AddTitle("Пресеты", ref y);

        var light = AddButton("Лёгкий снегопад", Pad, y, 150, false);
        light.Click += (s, e) =>
            ApplyPreset(100, 0.8f, 0.9f, 8f, 0.2f * Form1.MaxWind);

        var storm = AddButton("Метель", Pad + 161, y, 100, false);
        storm.Click += (s, e) =>
        {
            ApplyPreset(600, 1.7f, 1.1f, 24f, Form1.MaxWind);
            host.StartGust();
        };

        var quiet = AddButton("Тихо", Pad + 272, y, 80, false);
        quiet.Click += (s, e) =>
            ApplyPreset(35, 0.5f, 0.8f, 6f, 0f);

        y += 50;

        AddTitle("Снегопад", ref y);

        count = AddSlider("Количество снежинок", 20, 800, cfg.Count,
            v => $"{v} шт.", ref y);

        speed = AddSlider("Скорость", 10, 300, (int)Math.Round(cfg.Speed * 100f),
            v => $"{v / 100f:0.0#}×", ref y);

        size = AddSlider("Размер снежинок", 50, 250, (int)Math.Round(cfg.Size * 100f),
            v => $"{v / 100f:0.0#}×", ref y);

        y += 6;

        wind = AddSlider("Порывы ветра (сила)", 0, 100,
            (int)Math.Round(MathF.Abs(cfg.Wind) / Form1.MaxWind * 100f),
            v => v == 0 ? "выкл" : $"{v}%", ref y);

        AddTitle("Сугробы", ref y);

        pile = AddSlider("Высота сугробов", 0, 40, (int)Math.Round(cfg.Pile),
            v => v == 0 ? "выкл" : $"{v} px", ref y);

        var clear = AddButton("Очистить сугробы", Pad, y, ContentW, false);
        clear.Click += (s, e) => host.ClearSnow();

        y += 50;

        AddTitle("Поведение", ref y);

        pause = AddCheck("Пауза в полноэкранных играх", cfg.PauseInGames, ref y);
        pause.CheckedChanged += (s, e) =>
        {
            if (!loading)
                Apply();
        };

        autostart = AddCheck("Запускать вместе с Windows", host.Autostart, ref y);
        autostart.CheckedChanged += (s, e) =>
        {
            if (loading)
                return;

            host.Autostart = autostart.Checked;

            // показываем реальное состояние (запись в реестр могла не удаться)
            loading = true;
            autostart.Checked = host.Autostart;
            loading = false;
        };

        night = AddCheck("Ночной режим (снежинки светятся)", cfg.Night, ref y);
        night.CheckedChanged += (s, e) =>
        {
            if (!loading)
                Apply();
        };

        y += 12;

        var diag = AddButton("Диагностика окон", Pad, y, 168, false);
        diag.Click += (s, e) => host.RunDiagnostics();

        var exit = AddButton("Выход", Pad + 184, y, 168, false);
        exit.Click += (s, e) => host.ExitApp();

        y += 48;

        Controls.Add(new Label
        {
            Text = "Настройки сохраняются автоматически",
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = Muted,
            AutoSize = true,
            Location = new Point(Pad, y)
        });

        y += 30;

        ClientSize = new Size(Pad * 2 + ContentW, y);

        ResumeLayout(false);

        loading = false;
    }

    // Подтягивает значения из программы (на случай, если они менялись не здесь).
    public void Reload()
    {
        var cfg = host.GetSettings();

        loading = true;

        count.Value = cfg.Count;
        speed.Value = (int)Math.Round(cfg.Speed * 100f);
        size.Value = (int)Math.Round(cfg.Size * 100f);
        pile.Value = (int)Math.Round(cfg.Pile);
        wind.Value = (int)Math.Round(MathF.Abs(cfg.Wind) / Form1.MaxWind * 100f);
        pause.Checked = cfg.PauseInGames;
        night.Checked = cfg.Night;
        autostart.Checked = host.Autostart;

        loading = false;
    }

    void Apply()
    {
        host.ApplySettings(new SnowSettings
        {
            Count = count.Value,
            Speed = speed.Value / 100f,
            Size = size.Value / 100f,
            Wind = wind.Value / 100f * Form1.MaxWind,
            Pile = pile.Value,
            PauseInGames = pause.Checked,
            Night = night.Checked,
        });
    }

    void ApplyPreset(int cnt, float spd, float sz, float pl, float wnd)
    {
        var s = host.GetSettings();

        s.Count = cnt;
        s.Speed = spd;
        s.Size = sz;
        s.Pile = pl;
        s.Wind = wnd;

        host.ApplySettings(s);
        Reload();
    }

    // ---------- сборка интерфейса ----------

    void AddTitle(string text, ref int y)
    {
        Controls.Add(new Label
        {
            Text = text,
            Font = new Font("Segoe UI Semibold", 12f),
            ForeColor = Accent,
            AutoSize = true,
            Location = new Point(Pad, y)
        });

        y += 36;
    }

    SnowSlider AddSlider(
        string caption, int min, int max, int value,
        Func<int, string> format, ref int y)
    {
        var cap = new Label
        {
            Text = caption,
            ForeColor = Muted,
            AutoSize = true,
            Location = new Point(Pad, y)
        };

        var val = new Label
        {
            ForeColor = TextColor,
            AutoSize = false,
            TextAlign = ContentAlignment.TopRight,
            Size = new Size(120, 24),
            Location = new Point(Pad + ContentW - 120, y)
        };

        var slider = new SnowSlider
        {
            Minimum = min,
            Maximum = max,
            Value = value,
            Accent = Accent,
            BackColor = Bg,
            Location = new Point(Pad, y + 26),
            Width = ContentW
        };

        val.Text = format(slider.Value);

        slider.ValueChanged += (s, e) =>
        {
            val.Text = format(slider.Value);

            if (!loading)
                Apply();
        };

        Controls.Add(cap);
        Controls.Add(val);
        Controls.Add(slider);

        y += 68;

        return slider;
    }

    CheckBox AddCheck(string text, bool value, ref int y)
    {
        var c = new CheckBox
        {
            Text = text,
            Checked = value,
            AutoSize = true,
            ForeColor = TextColor,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Location = new Point(Pad, y)
        };

        Controls.Add(c);

        y += 34;

        return c;
    }

    Button AddButton(string text, int x, int y, int width, bool primary)
    {
        var b = new Button
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(width, 36),
            FlatStyle = FlatStyle.Flat,
            BackColor = primary ? Accent : Card,
            ForeColor = primary ? Color.FromArgb(10, 20, 40) : TextColor,
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false
        };

        b.FlatAppearance.BorderSize = 0;

        Controls.Add(b);

        return b;
    }

    // ---------- поведение окна ----------

    // Тёмная рамка окна (Windows 10 2004+ и Windows 11).
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);

        int dark = 1;

        DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int));
    }

    // Крестик не закрывает окно, а прячет его (чтобы открыть быстрее в следующий раз).
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;

            Hide();
            host.Persist();

            return;
        }

        base.OnFormClosing(e);
    }
}