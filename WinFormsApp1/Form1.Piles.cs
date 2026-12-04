namespace WinFormsApp1;

public partial class Form1
{
    static float Hash01(int seed, int i)
    {
        unchecked
        {
            uint x = (uint)seed * 73856093u ^ (uint)i * 19349663u;

            x ^= x >> 13;
            x *= 1274126177u;
            x ^= x >> 16;

            return (x & 0xFFFF) / 65535f;
        }
    }

    Pile MakePile(int cols)
    {
        var p = new Pile(cols);

        Randomize(p);

        return p;
    }

    // Новый случайный рельеф для сугроба: форма, высота и расположение холмов.
    void Randomize(Pile p)
    {
        p.Seed = rnd.Next();
        p.Scale = 0.8f + (float)rnd.NextDouble() * 0.2f;
        p.BaseLevel = 0.50f + (float)rnd.NextDouble() * 0.12f;
        p.F1 = 4f + (float)rnd.NextDouble() * 8f;
        p.P1 = (float)(rnd.NextDouble() * Math.PI * 2);

        p.Bumps.Clear();

        float widthPx = Math.Max(1, p.H.Length) * Bucket;

        int bumps = Math.Max(
            2,
            (int)(widthPx / (170f + (float)rnd.NextDouble() * 110f)));

        for (int i = 0; i < bumps; i++)
        {
            float half = 70f + (float)rnd.NextDouble() * 110f;
            float skew = 0.8f + (float)rnd.NextDouble() * 0.5f;

            p.Bumps.Add(new Bump
            {
                U = (float)rnd.NextDouble(),
                WL = half * skew / widthPx,
                WR = half / skew / widthPx,
                H = 0.75f + (float)rnd.NextDouble() * 0.25f
            });
        }

        p.EnvMax = -1f;     // рельеф пересчитается
    }

    // Следующий сугроб на этом окне будет другим.
    void Reroll(Pile p)
    {
        Randomize(p);
        RebuildEnvelope(p);

        for (int c = 0; c < p.H.Length; c++)
        {
            if (p.H[c] > p.Env[c])
                p.H[c] = p.Env[c];
        }
    }

    void RebuildEnvelope(Pile p)
    {
        int n = p.H.Length;

        if (p.Env.Length != n)
            p.Env = new float[n];

        p.EnvMax = maxPile;

        float edge = Math.Min(10f, n / 2f);

        for (int c = 0; c < n; c++)
        {
            float u = (c + 0.5f) / n;

            // высокое основание: по всему окну лежит сплошной слой снега
            float slow = 0.5f + 0.5f * MathF.Sin(p.F1 * u + p.P1);
            float floor = p.BaseLevel * (0.85f + 0.15f * slow);

            float v = floor;

            // пологие холмы поверх основания
            foreach (var b in p.Bumps)
            {
                float d = u - b.U;
                float wdt = d < 0f ? b.WL : b.WR;
                float ad = MathF.Abs(d);

                if (ad >= wdt)
                    continue;

                float bell = 0.5f + 0.5f * MathF.Cos(MathF.PI * ad / wdt);
                float val = floor + (b.H - floor) * bell;

                if (val > v)
                    v = val;
            }

            // совсем лёгкая неровность
            v *= 1f + 0.03f * (Hash01(p.Seed, c) * 2f - 1f);
            v = Math.Clamp(v, 0f, 1f);

            // у краёв окна сугроб плавно сходит на нет
            float te = Math.Clamp(
                Math.Min(c + 0.5f, n - c - 0.5f) / edge,
                0f, 1f);

            float taper = te * te * (3f - 2f * te);

            p.Env[c] = maxPile * p.Scale * v * taper;
        }
    }

    // Выравнивает заполнение: снег растекается вдоль края окна.
    void Relax(Pile p)
    {
        var h = p.H;
        var env = p.Env;
        int n = h.Length;

        if (n < 3 || env.Length != n)
            return;

        if (relaxBuf.Length < n)
            relaxBuf = new float[n + 64];

        float eps = 0.05f * maxPile + 0.01f;

        // выравниваем не высоту, а степень заполнения рельефа,
        // поэтому форма сугроба сохраняется
        for (int i = 0; i < n; i++)
            relaxBuf[i] = h[i] / (env[i] + eps);

        for (int i = 1; i < n - 1; i++)
        {
            float r = relaxBuf[i] +
                      0.2f * (relaxBuf[i - 1] + relaxBuf[i + 1] - 2f * relaxBuf[i]);

            h[i] = Math.Min(env[i], Math.Max(0f, r * (env[i] + eps)));
        }
    }

    static float TotalSnow(float[] h)
    {
        float total = 0f;

        foreach (var v in h)
            total += v;

        return total;
    }
}