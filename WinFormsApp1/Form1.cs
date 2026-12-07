using System.Diagnostics;
using System.Text;

namespace WinFormsApp1;

public partial class Form1 : Form
{
    // ---------- настройки ----------

    const int Fps = 60;
    const int Bucket = 4;                   // ширина колонки сугроба, px
    const int ScanEvery = 2;                // как часто опрашивать окна (в кадрах)
    const int WindowWarmupScans = 10;       // задержка перед накоплением снега на новом окне

    // Скорость окна (px за сканирование, сглаженная), с которой весь снег
    // срывается и улетает. Медленнее — снег остаётся на окне.
    const float FlingSpeed = 14f;
    const int ShakeMinStep = 6;
    // Снежинки крупнее этого размера («ближние») пролетают перед окнами
    // и на них не садятся. Садятся только мелкие («дальние»).
    const float LandMaxSize = 4.4f;

    const float SweepSpeed = 260f;          // скорость волны схода, колонок в секунду
    const float Gravity = 0.16f;            // гравитация комков
    const float AirDrag = 0.012f;           // сопротивление воздуха для комков

    const int PileStep = 2;                 // шаг отрисовки сугроба, px
    const float EdgeRound = 12f;            // плавный сход сугроба на нет у краёв участка, px

    int count = 150;
    float speedMul = 1f;
    float sizeMul = 1f;
    float maxPile = 12f;
    internal const float MaxWind = 1.5f;    // сила ветра при ползунке на 100%
    float wind = 0f;                        // px за кадр, минус = влево

    // ---------- состояние ----------

    readonly List<Flake> flakes = new();
    readonly List<Clump> clumps = new();
    readonly List<WinInfo> wins = new();

    readonly Dictionary<IntPtr, Pile> piles = new();
    readonly Dictionary<IntPtr, WindowMotion> windowMotions = new();

    readonly Random rnd = new();
    readonly System.Windows.Forms.Timer timer = new();
    readonly EnumProc enumProc;
    readonly StringBuilder clsBuf = new(128);

    readonly int sw, sh;

    IntPtr foreground;
    float[] smoothBuf = new float[512];
    float[] relaxBuf = new float[512];

    long last = Stopwatch.GetTimestamp();
    int tick;

    Graphics gfx = null!;

    readonly Brush[] flakeBrushes =
    {
        new SolidBrush(Color.FromArgb(150, 255, 255, 255)),
        new SolidBrush(Color.FromArgb(185, 255, 255, 255)),
        new SolidBrush(Color.FromArgb(220, 255, 255, 255)),
        new SolidBrush(Color.FromArgb(255, 255, 255, 255)),
    };

    // 16 кистей разной прозрачности, чтобы не создавать их каждый кадр
    readonly Brush[] fadeBrushes = BuildBrushes(235);

    readonly Brush pileBrush =
        new SolidBrush(Color.FromArgb(240, 255, 255, 255));

    // ---------- запуск ----------

    public Form1()
    {
        InitializeComponent();

        LoadSettings();

        timeBeginPeriod(1);

        Process.GetCurrentProcess().PriorityClass =
            ProcessPriorityClass.BelowNormal;

        var b = SystemInformation.VirtualScreen;

        sw = b.Width;
        sh = b.Height;

        InitMonitors(b);

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Bounds = Screen.PrimaryScreen!.Bounds;     // это окно занимает только основной монитор
        TopMost = true;
        ShowInTaskbar = false;

        enumProc = (h, l) => Consider(h);

        for (int i = 0; i < FlakeTarget(count); i++)
            flakes.Add(NewFlake(true));

        timer.Interval = 1000 / Fps;

        timer.Tick += (s, e) =>
        {
            if (!IsHandleCreated || surfaces.Count == 0)
                return;

            long now = Stopwatch.GetTimestamp();

            float dt =
                (now - last) / (float)Stopwatch.Frequency;

            last = now;

            if (dt > 0.1f)
                dt = 0.1f;

            tick++;

            // раз в полсекунды проверяем, не включилась ли полноэкранная игра
            if (tick % 10 == 0)      // было 30
                UpdatePause();

            if (paused)
                return;

            if (maxPile > 0 && tick % ScanEvery == 0)
                ScanWindows();

            Step(dt);
            StepGust(dt);
            StepSweeps(dt);
            StepClumps(dt);
            StepStreaks(dt);

            Render();
        };

        timer.Start();

        CreateTray();
    }

    void SetCount(int n)
    {
        count = n;

        int target = FlakeTarget(n);

        while (flakes.Count < target)
            flakes.Add(NewFlake(true));

        if (flakes.Count > target)
            flakes.RemoveRange(target, flakes.Count - target);
    }
}