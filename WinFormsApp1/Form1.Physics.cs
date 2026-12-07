namespace WinFormsApp1;

public partial class Form1
{
    // ---------- снежинки ----------

    // На сколько px снежинке разрешено уйти за экран с наветренной стороны:
    // так при сильном ветре снег долетает и до дальнего края экрана.
    float Lead => MathF.Abs(curWind) * sh * 0.35f;

    Flake NewFlake(bool anywhere)
    {
        float t = (float)rnd.NextDouble();

        float lead = Lead;
        float x = rnd.Next(
            -(int)(curWind > 0 ? lead : 0),
            sw + (int)(curWind < 0 ? lead : 0));

        return new Flake
        {
            BaseX = x,
            X = x,
            Y = anywhere ? rnd.Next(sh) : -10,
            Size = 2 + t * 4,
            Speed = 0.8f + t * 2.7f,
            Drift = ((float)rnd.NextDouble() - 0.5f) * 0.6f,
            Phase = (float)(rnd.NextDouble() * Math.PI * 2),
            SwaySpeed = 1f + (float)rnd.NextDouble() * 1.5f,
            Amp = 4 + (float)rnd.NextDouble() * 10
        };
    }

    void Step(float dt)
    {
        float m = 60f * dt * speedMul;

        for (int i = 0; i < flakes.Count; i++)
        {
            var f = flakes[i];

            float s = f.Size * sizeMul;
            float prevBottom = f.Y + s;

            f.Y += f.Speed * m;

            // крупные (ближние) снежинки летят по ветру быстрее, мелкие медленнее
            float k = 0.6f + (f.Size - 2f) / 4f * 0.8f;

            f.BaseX += (f.Drift + curWind * k) * m;
            f.Phase += f.SwaySpeed * dt * speedMul;

            f.X = f.BaseX +
                  (float)Math.Sin(f.Phase) * f.Amp;

            if (f.Y > sh ||
                f.X < -20 - (curWind > 0 ? Lead : 0) ||
                f.X > sw + 20 + (curWind < 0 ? Lead : 0) ||
                (maxPile > 0 &&
                 f.Size <= LandMaxSize &&
                 TryLand(f.X + s / 2, prevBottom, f.Y + s, s)))
            {
                flakes[i] = NewFlake(false);
            }
        }
    }

    // Снежинка или комок долетели до верхнего края окна (или до его сугроба).
    bool TryLand(float cx, float prevBottom, float bottom, float s)
    {
        foreach (var w in wins)
        {
            // Окна у самого верха экрана (развёрнутые) только закрывают
            // нижние окна, снег на них не садится.
            if (!w.CanAccumulate || AtMonitorTop(w))
                continue;

            float surfaceY = w.T;

            if (prevBottom > surfaceY + 1)
                continue;

            bool visible = false;

            foreach (var (a, b) in w.Segs)
            {
                if (cx >= a && cx < b)
                {
                    visible = true;
                    break;
                }
            }

            if (!visible)
                continue;

            int col = (int)((cx - w.L) / Bucket);
            var h = w.Snow.H;
            var env = w.Snow.Env;

            if (col < 0 || col >= h.Length || col >= env.Length)
                continue;

            if (bottom < surfaceY - h[col])
                continue;

            // Широкий мягкий колокол: снег ложится не бугорком, а полого.
            int radius = Math.Clamp(
                (int)(s * 2.2f),
                6,
                12);

            float amount = s * 0.5f;

            for (int d = -radius; d <= radius; d++)
            {
                int c = col + d;

                if (c < 0 || c >= h.Length || c >= env.Length)
                    continue;

                float weight =
                    0.5f + 0.5f * MathF.Cos(MathF.PI * d / (radius + 1f));

                // Колонка растёт тем быстрее, чем выше её предел в рельефе.
                float rate = env[c] / maxPile;

                h[c] = Math.Min(
                    env[c],
                    h[c] + amount * weight * rate);
            }

            return true;
        }

        return false;
    }

    // ---------- снег падает с окна ----------

    // Рывок: весь снег срывается разом и летит с скоростью окна.
    // velX/velY — сглаженная скорость окна (px за сканирование).
    void DropAll(WinInfo w, float velX, float velY)
    {
        var h = w.Snow.H;
        int n = h.Length;

        // почти нет снега — нечему лететь
        if (TotalSnow(h) < 0.5f * n)
            return;

        // скорость окна в px за кадр
        float wvx = velX / ScanEvery;
        float wvy = velY / ScanEvery;

        // Снег подбрасывает рывком:
        //  — вверх: подлетает сильнее всего;
        //  — в стороны: летит по инерции;
        //  — вниз: почти остаётся на месте и падает.
        float vx = Math.Clamp(wvx * 0.6f, -8f, 8f);
        float vy = wvy < 0f ? wvy * 0.55f : wvy * 0.2f;
        vy = Math.Clamp(vy, -10f, 3f);

        // чем сильнее рывок, тем больше разброс
        float speed = MathF.Sqrt(wvx * wvx + wvy * wvy);
        float spread = 0.8f + speed * 0.2f;

        // Соседние колонки собираем в комки (не больше ~80 на окно).
        int stride = Math.Max(2, n / 80);

        for (int c0 = 0; c0 < n; c0 += stride)
        {
            int c1 = Math.Min(n, c0 + stride);

            float sum = 0f;

            for (int c = c0; c < c1; c++)
            {
                sum += h[c];
                h[c] = 0f;
            }

            float area = sum * Bucket;

            if (area < 4f || clumps.Count >= 400)
                continue;

            float avg = sum / (c1 - c0);
            float x = w.L + (c0 + c1) * Bucket / 2f;

            float r = Math.Clamp(
                MathF.Sqrt(area / MathF.PI) * 1.25f,
                1.6f,
                12f);

            clumps.Add(new Clump
            {
                X = x,
                Y = w.T - avg * 0.5f,

                VX = vx + ((float)rnd.NextDouble() - 0.5f) * spread * 2f,
                VY = vy - 0.3f + ((float)rnd.NextDouble() - 0.5f) * spread,

                R = r,

                Age = 0,
                Life = 200 + rnd.Next(80),

                CanLand = true,
                Owner = w.H,

            });
        }

        Reroll(w.Snow);     // сугроб сошёл целиком — следующий будет другим
    }

    // ---------- лавина: снег сходит волной и падает комьями ----------

    void TriggerAvalanche(WinInfo w)
    {
        var p = w.Snow;

        if (p.Sweeping)
            return;

        if (TotalSnow(p.H) < 0.8f * p.H.Length)
            return;

        p.Sweeping = true;
        p.SweepDir = rnd.Next(2) == 0 ? 1 : -1;
        p.SweepPos = p.SweepDir > 0 ? 0 : p.H.Length - 1;

        // Запрещаем приземление уже летящим комкам
        // с этого же окна.
        foreach (var c in clumps)
        {
            if (c.Owner == w.H)
                c.CanLand = false;
        }
    }

    // Волна схода бежит вдоль края окна и срывает колонки одну за другой.
    void StepSweeps(float dt)
    {
        foreach (var p in piles.Values)
        {
            if (!p.Sweeping)
                continue;

            // окно пропало из списка — останавливаем
            if (tick - p.LastSeen > ScanEvery * 3)
            {
                p.Sweeping = false;
                continue;
            }

            var w = p.Owner;
            int n = p.H.Length;

            float from = p.SweepPos;
            float to = from + p.SweepDir * SweepSpeed * dt * speedMul;

            int c0 = (int)MathF.Floor(Math.Min(from, to));
            int c1 = (int)MathF.Floor(Math.Max(from, to));

            for (int c = Math.Max(0, c0); c <= Math.Min(n - 1, c1); c++)
                Release(p, w, c);

            p.SweepPos = to;

            if (to < -1f || to > n + 1f)
            {
                p.Sweeping = false;
                Reroll(p);              // лавина закончилась — следующий сугроб будет другим
            }
        }
    }

    // Колонка сугроба превращается в комок снега.
    void Release(Pile p, WinInfo w, int c)
    {
        float hh = p.H[c];

        if (hh <= 0.05f)
        {
            p.H[c] = 0f;
            return;
        }

        p.H[c] = 0f;

        float x = w.L + c * Bucket + Bucket / 2f +
                  ((float)rnd.NextDouble() - 0.5f) * Bucket;

        if (clumps.Count < 260 &&
            rnd.NextDouble() < Math.Min(0.8f, 0.12f + hh * 0.05f))
        {
            clumps.Add(new Clump
            {
                X = x,
                Y = w.T - hh * 0.5f,

                VX = p.SweepDir * (0.5f + (float)rnd.NextDouble() * 1.6f) +
                     ((float)rnd.NextDouble() - 0.5f) * 0.6f,
                VY = -0.3f + (float)rnd.NextDouble() * 0.8f,

                R = 1.6f + hh * (0.3f + (float)rnd.NextDouble() * 0.35f),

                Age = 0,
                Life = 200 + rnd.Next(80),

                CanLand = false,
                Owner = w.H,
            });
        }
    }

    void StepClumps(float dt)
    {
        float m = 60f * dt * speedMul;

        for (int i = clumps.Count - 1; i >= 0; i--)
        {
            var c = clumps[i];

            c.VY += Gravity * m;
            c.VX -= c.VX * AirDrag * m;
            c.VX += curWind * 0.01f * m;       // ветер сдувает и падающие комья

            float prevBottom = c.Y + c.R;

            c.X += c.VX * m;
            c.Y += c.VY * m;

            c.Age++;

            bool done =
                c.Age >= c.Life ||
                c.Y - c.R > sh ||
                c.X < -50 ||
                c.X > sw + 50;

            // Комок может упасть на окно ниже (после короткой паузы,
            // чтобы не упасть обратно на своё же окно).
            if (!done &&
                c.CanLand &&
                c.Age > 14 &&
                maxPile > 0 &&
                TryLand(c.X, prevBottom, c.Y + c.R, c.R * 1.1f))
            {
                done = true;
            }

            if (done)
                clumps.RemoveAt(i);
        }
    }
}