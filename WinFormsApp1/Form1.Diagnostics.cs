using System.Text;

namespace WinFormsApp1;

public partial class Form1
{
    // Через 5 секунд делает «снимок» окон и показывает его.
    // За это время можно открыть меню «Пуск» и посмотреть, что видит программа.
    void StartDiagnostics()
    {
        var t = new System.Windows.Forms.Timer { Interval = 5000 };

        t.Tick += (s, e) =>
        {
            t.Stop();
            t.Dispose();

            string text = BuildDiagnostics();

            try { Clipboard.SetText(text); } catch { }

            MessageBox.Show(
                text + "\n(список скопирован в буфер обмена)",
                "Диагностика окон",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        };

        t.Start();
    }

    string BuildDiagnostics()
    {
        var sb = new StringBuilder();
        var title = new StringBuilder(80);

        sb.AppendLine($"Экран: {sw}x{sh}");
        sb.AppendLine($"Пауза: {(paused ? "ДА" : "нет")}, пауза в играх включена: {pauseInGames}");

        int state;
        int hr = SHQueryUserNotificationState(out state);

        sb.AppendLine($"Состояние системы: {state} (код {hr})");
        sb.AppendLine("Активное окно: " + Describe(GetForegroundWindow(), title));
        sb.AppendLine($"Окон в списке: {wins.Count}");
        IntPtr tb = FindWindow("Shell_TrayWnd", null);

        DwmGetWindowAttribute(tb, DWMWA_CLOAKED, out int cl, sizeof(int));

        sb.AppendLine(
            $"Панель задач: {Describe(tb, title)}, видима: {IsWindowVisible(tb)}, " +
            $"exstyle: 0x{GetWindowLong(tb, GWL_EXSTYLE):X}, cloaked: {cl}");

        for (int i = 0; i < wins.Count && i < 30; i++)
        {
            var w = wins[i];

            title.Clear();
            GetWindowText(w.H, title, title.Capacity);

            int visible = 0;

            foreach (var (a, b) in w.Segs)
                visible += b - a;

            sb.AppendLine(
                $"{i}: [{w.Cls}] \"{title}\" " +
                $"L{w.L} T{w.T} R{w.R} B{w.B} | " +
                $"снег: {(w.CanAccumulate ? "да" : "нет")} | " +
                $"виден край: {visible}px");
        }

        return sb.ToString();
    }

    string Describe(IntPtr h, StringBuilder title)
    {
        if (h == IntPtr.Zero)
            return "нет";

        clsBuf.Clear();
        GetClassName(h, clsBuf, clsBuf.Capacity);

        title.Clear();
        GetWindowText(h, title, title.Capacity);

        GetWindowRect(h, out RECT r);

        return $"[{clsBuf}] \"{title}\" L{r.Left} T{r.Top} R{r.Right} B{r.Bottom}";
    }
}