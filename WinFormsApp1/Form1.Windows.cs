using System.Runtime.InteropServices;

namespace WinFormsApp1;

public partial class Form1
{
    bool Consider(IntPtr h)
    {
        if (h == Handle ||
            !IsWindowVisible(h) ||
            IsIconic(h))
            return true;

        if ((GetWindowLong(h, GWL_EXSTYLE) &
             WS_EX_TRANSPARENT) != 0)
            return true;

        if (DwmGetWindowAttribute(
                h, DWMWA_CLOAKED,
                out int cloaked, sizeof(int)) == 0 &&
            cloaked != 0)
            return true;

        clsBuf.Clear();
        GetClassName(h, clsBuf, clsBuf.Capacity);

        string cls = clsBuf.ToString();

        if (cls is
         "Progman" or
         "WorkerW" or
          "TopLevelWindowForOverflowXamlIsland" or
          "NotifyIconOverflowWindow" or
          "Windows.UI.Core.CoreWindow")       // «Пуск», поиск, быстрые настройки
            return true;

        RECT r;

        if (DwmGetWindowAttribute(
                h, DWMWA_EXTENDED_FRAME_BOUNDS,
                out r, Marshal.SizeOf<RECT>()) != 0)
        {
            if (!GetWindowRect(h, out r))
                return true;
        }

        int width = r.Right - r.Left;
        int height = r.Bottom - r.Top;

        if (width < 120 || height < 30)
            return true;

        if (r.Bottom <= 0 ||
            r.Top >= sh ||
            r.Right <= 0 ||
            r.Left >= sw)
            return true;

        // Неактивные окна на весь экран — это невидимые оверлеи
        // (NVIDIA, Steam, Discord и т. п.), игнорируем их.
        const int Tol = 8;

        bool coversScreen =
            r.Left <= Tol && r.Top <= Tol &&
            r.Right >= sw - Tol && r.Bottom >= sh - Tol;

        if (coversScreen && h != foreground)
        {
            // Невидимые оверлеи (NVIDIA, Steam, Discord) пропускаем. Обычное окно на весь
            // экран без рамки остаётся в списке: оно закрывает панель задач и всё под собой.
            const int OverlayStyles =
                WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_LAYERED | 0x8;   // 0x8 = TOPMOST

            int ex = GetWindowLong(h, GWL_EXSTYLE);
            int style = GetWindowLong(h, GWL_STYLE);

            if ((ex & OverlayStyles) != 0 || (style & WS_CAPTION) == WS_CAPTION)
                return true;
        }

        wins.Add(new WinInfo
        {
            H = h,
            Cls = cls,
            IsTaskbar = cls == "Shell_TrayWnd",
            L = r.Left,
            T = Math.Max(0, r.Top),
            R = r.Right,
            B = r.Bottom
        });

        return true;
    }

    void ScanWindows()
    {
        wins.Clear();

        foreground = GetForegroundWindow();

        EnumWindows(enumProc, IntPtr.Zero);
        EnsureTaskbar();
        wins.RemoveAll(w => w.IsTaskbar && IsTaskbarCovered(w));

        var alive = UpdatePiles();

        ComputeVisibleSegments();
        RemoveStaleWindows(alive);
    }

    // Проверяет, что в точке панели задач сверху лежит именно она, а не другое окно.
    bool IsTaskbarCovered(WinInfo w)
    {
        var pt = new POINT { X = (w.L + w.R) / 2, Y = w.T + 6 };

        IntPtr hit = WindowFromPoint(pt);

        if (hit == IntPtr.Zero)
            return false;

        IntPtr root = GetAncestor(hit, 2);      // 2 = GA_ROOT, корневое окно

        // наше собственное окно сквозное, его не считаем
        if (root == Handle)
            return false;

        return root != w.H;
    }

    // Создаёт и обновляет сугробы окон. Возвращает окна, которые есть сейчас.
    HashSet<IntPtr> UpdatePiles()
    {
        var alive = new HashSet<IntPtr>();

        foreach (var w in wins)
        {
            alive.Add(w.H);

            int cols = Math.Max(
                1,
                (w.R - w.L + Bucket - 1) / Bucket);

            if (!piles.TryGetValue(w.H, out var p))
            {
                p = MakePile(cols);

                piles[w.H] = p;
                RebuildEnvelope(p);
            }
            else if (p.H.Length != cols || p.EnvMax != maxPile)
            {
                if (p.H.Length != cols)
                    Array.Resize(ref p.H, cols);

                RebuildEnvelope(p);

                for (int c = 0; c < p.H.Length; c++)
                {
                    if (p.H[c] > p.Env[c])
                        p.H[c] = p.Env[c];
                }
            }

            w.Snow = p;
            p.Owner = w;
            p.LastSeen = tick;

            w.CanAccumulate = UpdateWindowMotion(w);

            if (!p.Sweeping)
                Relax(p);
        }

        return alive;
    }

    // Видимые части верхних краёв окон (не закрытые окнами выше).
    void ComputeVisibleSegments()
    {
        for (int i = 0; i < wins.Count; i++)
        {
            var w = wins[i];

            int left = Math.Max(w.L, 0);
            int right = Math.Min(w.R, sw);

            if (right <= left)
                continue;

            w.Segs.Add((left, right));

            for (int j = 0; j < i && w.Segs.Count > 0; j++)
            {
                var o = wins[j];

                bool coversTop =
                    o.T <= w.T &&
                    o.B > w.T;

                if (!coversTop)
                    continue;

                int overlapLeft = Math.Max(o.L, left);
                int overlapRight = Math.Min(o.R, right);

                if (overlapRight > overlapLeft)
                {
                    Subtract(
                        w.Segs,
                        overlapLeft,
                        overlapRight);
                }
            }
        }
    }

    // Забывает окна, которых давно нет (сугроб свёрнутого окна живёт ~10 секунд).
    void RemoveStaleWindows(HashSet<IntPtr> alive)
    {
        var dead = new List<IntPtr>();

        foreach (var kv in windowMotions)
        {
            if (alive.Contains(kv.Key))
                continue;

            kv.Value.MissingScans++;

            // Окно закрыли или свернули: снег осыпается с него комьями.
            // Ждём несколько сканирований, чтобы случайное мигание окна не считалось закрытием.
            if (kv.Value.MissingScans == 3 &&
                piles.TryGetValue(kv.Key, out var p) &&
                !p.Sweeping)
            {
                DropAll(p.Owner, 0f, 0f);
            }

            if (kv.Value.MissingScans > 300)
                dead.Add(kv.Key);
        }

        foreach (var key in dead)
        {
            windowMotions.Remove(key);
            piles.Remove(key);
        }
    }

    // Возвращает true, если окно сейчас может накапливать снег.
    bool UpdateWindowMotion(WinInfo w)
    {
        if (!windowMotions.TryGetValue(w.H, out var motion))
        {
            motion = new WindowMotion
            {
                LastLeft = w.L,
                LastTop = w.T,
                WarmupScans = WindowWarmupScans
            };

            windowMotions[w.H] = motion;

            return false;
        }

        // Окно вернулось после пропажи.
        if (motion.MissingScans > 0)
        {
            motion.MissingScans = 0;
            motion.WarmupScans = WindowWarmupScans;
            motion.LastLeft = w.L;
            motion.LastTop = w.T;
            motion.LastDx = 0;
            motion.LastDy = 0;
            motion.VelX = 0f;
            motion.VelY = 0f;
            motion.ShakeScore = 0;

            return false;
        }

        // Задержка появления снега на новом окне.
        if (motion.WarmupScans > 0)
        {
            motion.WarmupScans--;

            motion.LastLeft = w.L;
            motion.LastTop = w.T;
            motion.LastDx = 0;
            motion.LastDy = 0;
            motion.VelX = 0f;
            motion.VelY = 0f;

            return motion.WarmupScans == 0;
        }

        int dx = w.L - motion.LastLeft;
        int dy = w.T - motion.LastTop;

        // Сглаженная скорость окна (px за сканирование): одиночный дёрг
        // не считается рывком.
        motion.VelX = motion.VelX * 0.5f + dx * 0.5f;
        motion.VelY = motion.VelY * 0.5f + dy * 0.5f;

        float speed = MathF.Sqrt(
            motion.VelX * motion.VelX +
            motion.VelY * motion.VelY);

        motion.ShakeScore = Math.Max(
            0,
            motion.ShakeScore - 0.035f);

        if (motion.Cooldown > 0)
            motion.Cooldown--;

        if (dx != 0 || dy != 0)
        {
            // Встряхивание: резкая смена направления крупными шагами.
            bool reverseX =
                Math.Abs(dx) >= ShakeMinStep &&
                Math.Abs(motion.LastDx) >= ShakeMinStep &&
                Math.Sign(dx) != Math.Sign(motion.LastDx);

            bool reverseY =
                Math.Abs(dy) >= ShakeMinStep &&
                Math.Abs(motion.LastDy) >= ShakeMinStep &&
                Math.Sign(dy) != Math.Sign(motion.LastDy);

            if (reverseX || reverseY)
                motion.ShakeScore += 1f;

            if (motion.ShakeScore >= 2.4f &&
                motion.Cooldown == 0)
            {
                TriggerAvalanche(w);

                motion.ShakeScore = 0;
                motion.Cooldown = 45;
            }

            // Быстрое движение: срываем снег,
            // только если лавина сейчас не идёт.
            if (!w.IsTaskbar &&
                speed >= FlingSpeed &&
                !w.Snow.Sweeping)
            {
                DropAll(w, motion.VelX, motion.VelY);
            }
        }

        motion.LastLeft = w.L;
        motion.LastTop = w.T;

        motion.LastDx = dx;
        motion.LastDy = dy;

        return true;
    }

    static void Subtract(
        List<(int a, int b)> segs,
        int l,
        int r)
    {
        for (int i = segs.Count - 1; i >= 0; i--)
        {
            var (a, b) = segs[i];

            if (r <= a || l >= b)
                continue;

            segs.RemoveAt(i);

            if (l > a)
                segs.Add((a, l));

            if (r < b)
                segs.Add((r, b));
        }
    }

    // Панель задач добавляем напрямую: через общий перебор окон она иногда
    // теряется (например, пока открыто меню «Пуск» или поиск).
    void EnsureTaskbar()
    {
        foreach (var w in wins)
        {
            if (w.IsTaskbar)
                return;
        }

        IntPtr tb = FindWindow("Shell_TrayWnd", null);

        if (tb == IntPtr.Zero || !GetWindowRect(tb, out RECT r))
            return;

        // панель задач скрыта (автоскрытие) или вне экрана — снег на ней не нужен
        if (r.Right - r.Left < 120 || r.Bottom - r.Top < 20 || r.Top > sh - 20)
            return;

        // Ставим в конец списка: окно, которое реально лежит поверх неё
        // (например, полноэкранное), её закроет. Обычные развёрнутые окна
        // заканчиваются у её верхнего края и ей не мешают.
        wins.Add(new WinInfo
        {
            H = tb,
            Cls = "Shell_TrayWnd",
            IsTaskbar = true,
            L = r.Left,
            T = Math.Max(0, r.Top),
            R = r.Right,
            B = r.Bottom
        });
    }
}