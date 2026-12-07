namespace WinFormsApp1;

// Блёстки на сугробах и ночной режим (свечение снежинок).
public partial class Form1
{
    // ---------- ночной режим ----------

    bool nightMode;

    // Два мягких ореола разной величины вокруг каждой снежинки.
    static readonly Brush nightHaloInner =
        new SolidBrush(Color.FromArgb(34, 185, 215, 255));

    static readonly Brush nightHaloOuter =
        new SolidBrush(Color.FromArgb(14, 185, 215, 255));

    // Рисует свечение вокруг снежинки с центром (cx, cy) и размером s.
    void DrawFlakeGlow(float cx, float cy, float s)
    {
        float g1 = s * 2.4f;
        float g2 = s * 4.2f;

        gfx.FillEllipse(nightHaloOuter, cx - g2 / 2f, cy - g2 / 2f, g2, g2);
        gfx.FillEllipse(nightHaloInner, cx - g1 / 2f, cy - g1 / 2f, g1, g1);
    }

    // ---------- блёстки на сугробах ----------

    class Sparkle
    {
        public float X, Y, Size;
        public int Age, Life;
    }

    const int MaxSparkles = 30;
    const float SparkleChance = 0.04f;      // шанс блёстки на один сугроб за кадр

    // Цвет лучей блёстки: голубоватый, чтобы был виден и на белом снегу.
    static readonly Color SparkleColor = Color.FromArgb(150, 205, 255);

    readonly List<Sparkle> sparkles = new();

    // Вызывается при рисовании сугроба: иногда зажигает блёстку на его поверхности.
    // poly[i + 1] — точка поверхности сугроба, hs[i] — высота в этой точке.
    void TrySpawnSparkle(PointF[] poly, float[] hs, int cnt, float maxH)
    {
        if (maxH < 3f ||
            sparkles.Count >= MaxSparkles ||
            rnd.NextDouble() > SparkleChance)
            return;

        int i = rnd.Next(cnt);

        if (hs[i] < 2f)
            return;

        sparkles.Add(new Sparkle
        {
            X = poly[i + 1].X,
            Y = poly[i + 1].Y + (float)rnd.NextDouble() * 2f,
            Size = 3f + (float)rnd.NextDouble() * 3.5f,
            Life = 14 + rnd.Next(14)
        });
    }

    // Старит блёстки: вызывается один раз за кадр, независимо от числа мониторов.
    void StepSparkles()
    {
        for (int i = sparkles.Count - 1; i >= 0; i--)
        {
            var s = sparkles[i];

            s.Age++;

            if (s.Age >= s.Life)
                sparkles.RemoveAt(i);
        }
    }

    // Рисует блёстки: вспыхивают и гаснут за долю секунды.
    void DrawSparkles()
    {
        foreach (var s in sparkles)
        {
            // блёстки вне текущего монитора не рисуем
            if (s.X < curMonitor.Left - 10 || s.X > curMonitor.Right + 10 ||
                s.Y < curMonitor.Top - 10 || s.Y > curMonitor.Bottom + 10)
                continue;

            float e = MathF.Sin(MathF.PI * s.Age / s.Life);
            float r = s.Size * (0.5f + 0.5f * e);
            int a = (int)(255 * e);

            using var pen = new Pen(
                Color.FromArgb(a, SparkleColor), 1.4f);

            using var thin = new Pen(
                Color.FromArgb(a / 2, SparkleColor), 1f);

            using var core = new SolidBrush(
                Color.FromArgb(a, 255, 255, 255));

            gfx.DrawLine(pen, s.X - r, s.Y, s.X + r, s.Y);
            gfx.DrawLine(pen, s.X, s.Y - r, s.X, s.Y + r);

            float d = r * 0.5f;

            gfx.DrawLine(thin, s.X - d, s.Y - d, s.X + d, s.Y + d);
            gfx.DrawLine(thin, s.X - d, s.Y + d, s.X + d, s.Y - d);

            float c = r * 0.35f;

            gfx.FillEllipse(core, s.X - c, s.Y - c, c * 2f, c * 2f);
        }
    }
}