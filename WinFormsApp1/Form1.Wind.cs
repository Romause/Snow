using System.Drawing.Drawing2D;

namespace WinFormsApp1;

// Полосочки ветра: тонкие полупрозрачные волнистые линии,
// которые пролетают по экрану, пока дует ветер.
public partial class Form1
{
    class WindStreak
    {
        public float X, Y;          // X — голова полосы
        public float Len;           // длина
        public float Speed;         // px за кадр, знак = направление
        public float Amp, Phase;    // волнистость
        public float Fade;          // максимальная яркость, 0..1
        public bool Thick;          // толстая полоса
        public int Age, Life;
    }

    const int MaxStreaks = 10;      // сколько полос одновременно при сильном ветре

    readonly List<WindStreak> streaks = new();
    readonly PointF[] streakPts = new PointF[8];

    // Перья двух толщин, по 16 штук разной прозрачности,
    // чтобы не создавать их каждый кадр
    static readonly Pen[][] streakPens = BuildStreakPens();

    static Pen[][] BuildStreakPens()
    {
        float[] widths = { 2.2f, 3.4f };
        var all = new Pen[widths.Length][];

        for (int w = 0; w < widths.Length; w++)
        {
            all[w] = new Pen[16];

            for (int i = 0; i < 16; i++)
            {
                int a = Math.Max(1, 150 * (i + 1) / 16);

                all[w][i] = new Pen(Color.FromArgb(a, 255, 255, 255), widths[w])
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round
                };
            }
        }

        return all;
    }

    void StepStreaks(float dt)
    {
        float m = 60f * dt * speedMul;

        float strength = Math.Min(1f, MathF.Abs(curWind) / MaxWind);
        int target = (int)(strength * MaxStreaks + 0.5f);

        // чем сильнее ветер, тем больше полос; при ветре 0 новые не появляются
        if (streaks.Count < target && rnd.NextDouble() < 0.2)
        {
            int dir = curWind > 0 ? 1 : -1;

            streaks.Add(new WindStreak
            {
                X = rnd.Next(sw),
                Y = rnd.Next(sh),
                Len = (150f + (float)rnd.NextDouble() * 200f) * (0.6f + 0.4f * strength),
                Speed = dir * (3f + (float)rnd.NextDouble() * 3f) * (0.5f + strength),
                Amp = 3f + (float)rnd.NextDouble() * 4f,
                Phase = (float)(rnd.NextDouble() * Math.PI * 2),
                Fade = 0.5f + (float)rnd.NextDouble() * 0.5f,
                Thick = rnd.NextDouble() < 0.35,
                Age = 0,
                Life = 140 + rnd.Next(80)
            });
        }

        for (int i = streaks.Count - 1; i >= 0; i--)
        {
            var s = streaks[i];

            s.X += s.Speed * m;
            s.Phase += 0.04f * m;
            s.Age++;

            if (s.Age >= s.Life ||
                s.X < -s.Len - 50 ||
                s.X > sw + s.Len + 50)
            {
                streaks.RemoveAt(i);
            }
        }
    }

    void DrawStreaks()
    {
        foreach (var s in streaks)
        {
            // плавно появляется и так же плавно исчезает
            float env = MathF.Sin(MathF.PI * s.Age / s.Life);

            int idx = Math.Clamp((int)(env * s.Fade * 15.99f), 0, 15);

            int dir = Math.Sign(s.Speed);

            for (int i = 0; i < streakPts.Length; i++)
            {
                float u = i / (float)(streakPts.Length - 1);    // 0 = хвост, 1 = голова

                streakPts[i] = new PointF(
                    s.X - dir * s.Len * (1f - u),
                    s.Y + MathF.Sin(s.Phase + u * 4f) * s.Amp);
            }

            gfx.DrawCurve(streakPens[s.Thick ? 1 : 0][idx], streakPts, 0.5f);
        }
    }

    // ---------- порывы ветра как случайное событие ----------
    //
    // Псевдослучайность (как в играх): раз в GustCheckEvery секунд проверяем,
    // начинать ли порыв. Шанс при первой проверке маленький (GustChance),
    // а с каждой неудачей растёт на столько же и после порыва сбрасывается.
    // Так порывы не бывают слишком редкими или слишком частыми подряд.
    // Ползунок «Ветер» задаёт максимальную силу порыва (0 = выкл).

    const float GustCheckEvery = 10f;       // как часто проверяем, сек
    const float GustChance = 0.02f;         // шанс при первой проверке (дальше 2x, 3x ...)
    const float GustRampUp = 3f;            // нарастание порыва, сек
    const float GustRampDown = 4f;          // затухание порыва, сек

    float curWind;                          // итоговый ветер, который видит физика
    float gust;                             // текущая сила порыва со знаком
    float gustPower;                        // пиковая сила текущего порыва со знаком
    float gustLen;                          // длительность текущего порыва, сек
    float gustAge = -1f;                    // сколько идёт порыв, -1 = порыва нет
    float gustTimer = GustCheckEvery;       // сколько ждать до следующей проверки
    int gustFails;                          // проверок подряд без порыва

    void StepGust(float dt)
    {
        float maxPower = MathF.Min(MaxWind, MathF.Abs(wind));

        // ветер выключен ползунком
        if (maxPower <= 0f)
        {
            gustAge = -1f;
            gustFails = 0;
            gust = 0f;
            curWind = 0f;
            return;
        }

        if (gustAge < 0f)
        {
            gust = 0f;
            gustTimer -= dt;

            if (gustTimer <= 0f)
            {
                gustTimer = GustCheckEvery;
                gustFails++;

                // чем сильнее ветер, тем чаще порывы (при 100% примерно вчетверо)
                float k = maxPower / MaxWind;
                float chance = GustChance * (1f + 3f * k * k);

                if (rnd.NextDouble() < gustFails * chance)
                    StartGust();
            }
        }
        else
        {
            gustAge += dt;

            float up = Math.Clamp(gustAge / GustRampUp, 0f, 1f);
            float down = Math.Clamp((gustLen - gustAge) / GustRampDown, 0f, 1f);

            float e = Math.Min(up, down);
            e = e * e * (3f - 2f * e);

            // лёгкое «дыхание» ветра внутри порыва
            float flutter = 1f + 0.15f * MathF.Sin(gustAge * 0.9f);

            gust = gustPower * e * flutter;

            if (gustAge >= gustLen)
            {
                gustAge = -1f;
                gust = 0f;
            }
        }

        curWind = Math.Clamp(gust, -MaxWind, MaxWind);
    }

    // Запускает порыв: случайное направление, сила и длительность.
    // Вызывается и самим событием, и пунктом «Порыв ветра» в меню трея.
    internal void StartGust()
    {
        float maxPower = MathF.Min(MaxWind, MathF.Abs(wind));

        if (gustAge >= 0f || maxPower <= 0f)
            return;

        gustFails = 0;
        gustAge = 0f;
        gustLen = 14f + (float)rnd.NextDouble() * 12f;
        gustPower = (rnd.Next(2) == 0 ? -1f : 1f) *
                    maxPower * (0.6f + 0.4f * (float)rnd.NextDouble());
    }
}