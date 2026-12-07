using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace WinFormsApp1;

// Каждому монитору своё прозрачное окно со своей поверхностью для рисования.
// Симуляция общая (координаты считаются от начала виртуального экрана),
// а при рисовании сцена сдвигается так, чтобы нужный монитор попал в своё окно.
public partial class Form1
{
    readonly List<Surface> surfaces = new();

    // Монитор, на который рисуем сейчас (в координатах симуляции).
    Rectangle curMonitor;

    // ---------- поверхность одного монитора ----------

    sealed class Surface : IDisposable
    {
        public readonly Form Window;
        public readonly Rectangle LocalRect;        // монитор в координатах симуляции
        public readonly Rectangle ScreenRect;       // монитор в координатах экрана
        public readonly Bitmap Bmp;
        public readonly Graphics Gfx;
        public bool Visible = true;

        readonly IntPtr memDc, dib, oldBmp;

        public Surface(Form window, Rectangle local, Rectangle screen)
        {
            Window = window;
            LocalRect = local;
            ScreenRect = screen;

            var bi = new BITMAPINFOHEADER
            {
                biSize = Marshal.SizeOf<BITMAPINFOHEADER>(),
                biWidth = screen.Width,
                biHeight = -screen.Height,
                biPlanes = 1,
                biBitCount = 32
            };

            dib = CreateDIBSection(
                IntPtr.Zero, ref bi, 0,
                out IntPtr bits, IntPtr.Zero, 0);

            memDc = CreateCompatibleDC(IntPtr.Zero);
            oldBmp = SelectObject(memDc, dib);

            Bmp = new Bitmap(
                screen.Width, screen.Height, screen.Width * 4,
                PixelFormat.Format32bppPArgb, bits);

            Gfx = Graphics.FromImage(Bmp);
            Gfx.SmoothingMode = SmoothingMode.AntiAlias;
        }

        // Показывает нарисованное в окне монитора.
        public void Push()
        {
            var dst = new POINT { X = ScreenRect.X, Y = ScreenRect.Y };
            var size = new SIZE { cx = ScreenRect.Width, cy = ScreenRect.Height };
            var src = new POINT();

            var blend = new BLENDFUNCTION
            {
                BlendOp = 0,
                BlendFlags = 0,
                SourceConstantAlpha = 255,
                AlphaFormat = 1
            };

            UpdateLayeredWindow(
                Window.Handle, IntPtr.Zero, ref dst, ref size,
                memDc, ref src, 0, ref blend, 2);
        }

        public void Dispose()
        {
            Gfx.Dispose();
            Bmp.Dispose();

            SelectObject(memDc, oldBmp);
            DeleteObject(dib);
            DeleteDC(memDc);
        }
    }

    // ---------- окно для второго и следующих мониторов ----------
    // Для основного монитора окном служит сама Form1.

    sealed class OverlayWindow : Form
    {
        public OverlayWindow(Rectangle bounds)
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = bounds;
            TopMost = true;
            ShowInTaskbar = false;
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;

                cp.ExStyle |= WS_EX_LAYERED |
                              WS_EX_TRANSPARENT |
                              WS_EX_TOOLWINDOW |
                              WS_EX_NOACTIVATE;

                return cp;
            }
        }
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);

        CreateSurfaces();
    }

    void CreateSurfaces()
    {
        var screens = Screen.AllScreens;

        for (int i = 0; i < screens.Length && i < monitors.Count; i++)
        {
            var scr = screens[i];

            Form window;

            if (scr.Primary)
            {
                window = this;
            }
            else
            {
                var w = new OverlayWindow(scr.Bounds);

                w.Show();
                window = w;
            }

            surfaces.Add(new Surface(window, monitors[i], scr.Bounds));
        }
    }

    // ---------- отрисовка кадра ----------

    void Render()
    {
        StepSparkles();

        foreach (var s in surfaces)
        {
            // монитор занят игрой или видео: его окно скрыто, не рисуем
            if (!s.Visible)
                continue;

            gfx = s.Gfx;
            curMonitor = s.LocalRect;

            gfx.ResetTransform();
            gfx.Clear(Color.Transparent);

            // сдвигаем сцену, чтобы левый верхний угол монитора оказался в (0, 0)
            gfx.TranslateTransform(-curMonitor.X, -curMonitor.Y);

            if (maxPile > 0)
                DrawPiles();

            DrawStreaks();
            DrawSparkles();
            DrawFlakes();
            DrawClumps();

            s.Push();
        }
    }

    void DrawFlakes()
    {
        var m = curMonitor;

        foreach (var f in flakes)
        {
            float s = f.Size * sizeMul;

            // снежинки за пределами текущего монитора не рисуем
            if (f.X + s < m.Left - 20 || f.X > m.Right + 20 ||
                f.Y + s < m.Top - 20 || f.Y > m.Bottom + 20)
                continue;

            int bi = Math.Clamp(
                (int)((f.Size - 2f) / 4f * 3.99f),
                0,
                3);

            if (nightMode)
            {
                DrawFlakeGlow(f.X + s / 2f, f.Y + s / 2f, s);
                bi = Math.Min(3, bi + 1);
            }

            gfx.FillEllipse(
                flakeBrushes[bi],
                f.X, f.Y, s, s);
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        base.OnFormClosed(e);

        timer.Stop();

        foreach (var s in surfaces)
        {
            if (s.Window != this)
                s.Window.Dispose();

            s.Dispose();
        }

        surfaces.Clear();

        foreach (var brush in flakeBrushes)
            brush.Dispose();

        foreach (var brush in fadeBrushes)
            brush.Dispose();

        pileBrush.Dispose();

        timeEndPeriod(1);
    }
}