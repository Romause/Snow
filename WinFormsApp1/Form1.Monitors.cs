using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace WinFormsApp1;

// Поддержка нескольких мониторов.
// Окно со снегом растянуто на весь виртуальный экран (все мониторы сразу),
// а все координаты внутри программы считаются от его левого верхнего угла (vx, vy).
public partial class Form1
{
    int vx, vy;                                     // начало виртуального экрана
    float areaScale = 1f;                           // во сколько раз он больше основного монитора
    readonly List<Rectangle> monitors = new();      // мониторы в координатах окна со снегом
    bool[] monitorBusy = Array.Empty<bool>();       // на каком мониторе игра или видео на весь экран

    void InitMonitors(Rectangle virt)
    {
        vx = virt.X;
        vy = virt.Y;

        monitors.Clear();

        foreach (var s in Screen.AllScreens)
        {
            var m = s.Bounds;

            monitors.Add(new Rectangle(m.X - vx, m.Y - vy, m.Width, m.Height));
        }

        monitorBusy = new bool[monitors.Count];

        var p = Screen.PrimaryScreen!.Bounds;

        // чтобы снега на каждый пиксель было столько же, сколько на одном мониторе
        areaScale = Math.Max(
            1f,
            (float)virt.Width * virt.Height / (p.Width * p.Height));
    }

    // Сколько снежинок нужно при значении ползунка n.
    int FlakeTarget(int n) => (int)(n * areaScale);

    // ---------- геометрия мониторов ----------

    static bool CoversMonitor(RECT r, Rectangle m)
    {
        const int Tol = 8;

        return r.Left <= m.Left + Tol &&
               r.Top <= m.Top + Tol &&
               r.Right >= m.Right - Tol &&
               r.Bottom >= m.Bottom - Tol;
    }

    // Окно закрывает целиком хотя бы один монитор.
    bool CoversAnyMonitor(RECT r)
    {
        foreach (var m in monitors)
        {
            if (CoversMonitor(r, m))
                return true;
        }

        return false;
    }

    // Окно упирается в верхний край монитора (развёрнутое окно): снег на нём не копится.
    bool AtMonitorTop(WinInfo w)
    {
        int cx = (w.L + w.R) / 2;

        foreach (var m in monitors)
        {
            if (cx >= m.Left && cx < m.Right && Math.Abs(w.T - m.Top) <= 1)
                return true;
        }

        return false;
    }

    // Хотя бы часть панели задач находится на каком-то мониторе (не спрятана за край).
    bool VisibleOnMonitor(RECT r)
    {
        foreach (var m in monitors)
        {
            int w = Math.Min(r.Right, m.Right) - Math.Max(r.Left, m.Left);
            int h = Math.Min(r.Bottom, m.Bottom) - Math.Max(r.Top, m.Top);

            if (w >= 120 && h >= 20)
                return true;
        }

        return false;
    }

    // ---------- пауза в играх: отдельно для каждого монитора ----------

    // На мониторе с игрой или видео на весь экран окно со снегом прячется совсем,
    // на остальных снег идёт как обычно. Если заняты все мониторы, симуляция стоит.
    void UpdatePause()
    {
        if (pauseInGames)
            UpdateBusyMonitors();
        else
            Array.Clear(monitorBusy);

        paused = monitorBusy.Length > 0 && monitorBusy.All(b => b);

        for (int i = 0; i < surfaces.Count && i < monitorBusy.Length; i++)
        {
            var s = surfaces[i];
            bool show = !monitorBusy[i];

            if (s.Visible == show)
                continue;

            s.Visible = show;

            if (show)
                s.Window.Show();
            else
                s.Window.Hide();
        }
    }

    // Для каждого монитора смотрим, какое крупное окно лежит сверху в его центре.
    // Если оно закрывает монитор целиком и не просто развёрнуто кнопкой, это игра или видео.
    void UpdateBusyMonitors()
    {
        int n = monitors.Count;
        var decided = new bool[n];
        var busy = new bool[n];
        int left = n;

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

            r.Left -= vx;
            r.Right -= vx;
            r.Top -= vy;
            r.Bottom -= vy;

            for (int i = 0; i < n; i++)
            {
                if (decided[i])
                    continue;

                var m = monitors[i];

                int cx = m.Left + m.Width / 2;
                int cy = m.Top + m.Height / 2;

                if (cx < r.Left || cx >= r.Right || cy < r.Top || cy >= r.Bottom)
                    continue;

                // мелкие окна по центру (диалоги, подсказки) не считаются
                if ((long)(r.Right - r.Left) * (r.Bottom - r.Top) <
                    (long)m.Width * m.Height / 4)
                    continue;

                decided[i] = true;
                left--;

                busy[i] = CoversMonitor(r, m) && !IsZoomed(h);
            }

            return left > 0;        // когда все мониторы разобраны, дальше не смотрим
        }, IntPtr.Zero);

        monitorBusy = busy;
    }
}