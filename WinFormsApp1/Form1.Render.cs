using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace WinFormsApp1;

public partial class Form1
{
    static Brush[] BuildBrushes(int maxAlpha)
    {
        var arr = new Brush[16];

        for (int i = 0; i < 16; i++)
        {
            int a = Math.Max(1, maxAlpha * (i + 1) / 16);
            arr[i] = new SolidBrush(Color.FromArgb(a, 255, 255, 255));
        }

        return arr;
    }

    // ---------- поверхность с попиксельной прозрачностью ----------

    void CreateSurface()
    {
        var bi = new BITMAPINFOHEADER
        {
            biSize = Marshal.SizeOf<BITMAPINFOHEADER>(),
            biWidth = sw,
            biHeight = -sh,
            biPlanes = 1,
            biBitCount = 32
        };

        dib = CreateDIBSection(
            IntPtr.Zero, ref bi, 0,
            out IntPtr bits, IntPtr.Zero, 0);

        memDc = CreateCompatibleDC(IntPtr.Zero);
        oldBmp = SelectObject(memDc, dib);

        bmp = new Bitmap(
            sw, sh, sw * 4,
            PixelFormat.Format32bppPArgb, bits);

        gfx = Graphics.FromImage(bmp);
        gfx.SmoothingMode = SmoothingMode.AntiAlias;
    }

    void Push()
    {
        var dst = new POINT { X = Left, Y = Top };
        var size = new SIZE { cx = sw, cy = sh };
        var src = new POINT();

        var blend = new BLENDFUNCTION
        {
            BlendOp = 0,
            BlendFlags = 0,
            SourceConstantAlpha = 255,
            AlphaFormat = 1
        };

        UpdateLayeredWindow(
            Handle, IntPtr.Zero, ref dst, ref size,
            memDc, ref src, 0, ref blend, 2);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        base.OnFormClosed(e);

        timer.Stop();

        gfx.Dispose();
        bmp.Dispose();

        SelectObject(memDc, oldBmp);
        DeleteObject(dib);
        DeleteDC(memDc);

        foreach (var brush in flakeBrushes)
            brush.Dispose();

        foreach (var brush in fadeBrushes)
            brush.Dispose();

        pileBrush.Dispose();

        timeEndPeriod(1);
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

    // ---------- сглаживание ----------

    // Фильтр 1-4-6-4-1: убирает «ступеньки» и острые пики.
    // Возвращает максимум сглаженной высоты.
    static float Smooth(float[] src, float[] dst)
    {
        int n = src.Length;
        float max = 0f;

        for (int i = 0; i < n; i++)
        {
            float a = src[Math.Max(0, i - 2)];
            float b = src[Math.Max(0, i - 1)];
            float c = src[i];
            float d = src[Math.Min(n - 1, i + 1)];
            float e = src[Math.Min(n - 1, i + 2)];

            float v = (a + 4f * b + 6f * c + 4f * d + e) / 16f;

            dst[i] = v;

            if (v > max)
                max = v;
        }

        return max;
    }

    // Высота между колонками. f — позиция в колонках, центр колонки = i + 0.5.
    static float Sample(float[] h, int n, float f)
    {
        float p = f - 0.5f;
        int i = (int)MathF.Floor(p);
        float t = p - i;

        float a = h[Math.Clamp(i, 0, n - 1)];
        float b = h[Math.Clamp(i + 1, 0, n - 1)];

        return a + (b - a) * t;
    }

    // ---------- отрисовка ----------

    void Render()
    {
        gfx.Clear(Color.Transparent);

        if (maxPile > 0)
            DrawPiles();

        foreach (var f in flakes)
        {
            float s = f.Size * sizeMul;

            int bi = Math.Clamp(
                (int)((f.Size - 2f) / 4f * 3.99f),
                0,
                3);

            gfx.FillEllipse(
                flakeBrushes[bi],
                f.X, f.Y, s, s);
        }

        DrawClumps();

        Push();
    }

    void DrawPiles()
    {
        foreach (var w in wins)
        {
            var raw = w.Snow.H;
            int n = raw.Length;

            if (n == 0)
                continue;

            if (smoothBuf.Length < n)
                smoothBuf = new float[n + 64];

            float max = Smooth(raw, smoothBuf);

            if (max < 0.3f)
                continue;

            foreach (var (a, b) in w.Segs)
            {
                if (b - a < 2)
                    continue;

                int steps = Math.Max(2, (b - a) / PileStep);

                var pts = new PointF[steps + 3];

                pts[0] = new PointF(a, w.T);

                for (int i = 0; i <= steps; i++)
                {
                    float x = a + (b - a) * (i / (float)steps);

                    float hv = Sample(
                        smoothBuf, n,
                        (x - w.L) / Bucket);

                    // Края закруглены: возле границы участка (край окна
                    // или место, где его закрывает другое окно) сугроб
                    // плавно сходит на нет.
                    float t = Math.Clamp(
                        Math.Min(x - a, b - x) / EdgeRound,
                        0f, 1f);

                    hv *= t * t * (3f - 2f * t);

                    pts[i + 1] = new PointF(x, w.T - hv);
                }

                pts[steps + 2] = new PointF(b, w.T);

                gfx.FillPolygon(pileBrush, pts);
            }
        }
    }

    void DrawClumps()
    {
        foreach (var c in clumps)
        {
            float life = 1f - c.Age / (float)c.Life;

            // в последней трети жизни комок тает
            int idx = Math.Clamp(
                (int)(15f * Math.Clamp(life * 3f, 0f, 1f)),
                0,
                15);

            // при падении комок чуть вытягивается вниз (площадь та же)
            float stretch = 1f + Math.Min(0.6f, Math.Abs(c.VY) * 0.05f);
            float sq = MathF.Sqrt(stretch);

            float width = c.R * 2f / sq;
            float height = c.R * 2f * sq;

            gfx.FillEllipse(
                fadeBrushes[idx],
                c.X - width / 2f,
                c.Y - height / 2f,
                width, height);
        }
    }
}