using System.Drawing.Drawing2D;

namespace WinFormsApp1;

// Объём у сугробов: плавный вертикальный градиент от белой верхушки
// к чуть голубоватому основанию и лёгкая тень на край окна.
public partial class Form1
{
    // Какая верхняя часть сугроба остаётся чисто белой, 0..1
    // (дальше начинается плавный переход к цвету основания).
    const float PileWhiteHold = 0.3f;

    // Цвет у самого основания сугроба (чем ближе к белому, тем мягче эффект).
    static readonly Color PileShadeColor = Color.FromArgb(240, 208, 222, 244);

    static readonly Color PileTopColor = Color.FromArgb(240, 255, 255, 255);

    // Максимальная толщина тени под краем сугроба, px.
    const float PileShadowMax = 2.5f;

    static readonly Brush pileShadowBrush =
        new SolidBrush(Color.FromArgb(35, 0, 0, 0));

    // Рисует один видимый участок сугроба над верхним краем окна.
    void DrawPileSegment(WinInfo w, int a, int b, int n)
    {
        // участок не на текущем мониторе: рисовать нечего
        if (b <= curMonitor.Left || a >= curMonitor.Right ||
            w.T > curMonitor.Bottom + 4 || w.T < curMonitor.Top - 80)
            return;

        int steps = Math.Max(2, (b - a) / PileStep);
        int cnt = steps + 1;

        var poly = new PointF[cnt + 2];
        var shadow = new PointF[cnt * 2];
        var hs = new float[cnt];

        float maxH = 0f;

        poly[0] = new PointF(a, w.T);

        for (int i = 0; i < cnt; i++)
        {
            float x = a + (b - a) * (i / (float)steps);

            float hv = Sample(
                smoothBuf, n,
                (x - w.L) / Bucket);

            // Края закруглены: возле границы участка сугроб плавно сходит на нет.
            float t = Math.Clamp(
                Math.Min(x - a, b - x) / EdgeRound,
                0f, 1f);

            hv *= t * t * (3f - 2f * t);

            hs[i] = hv;

            if (hv > maxH)
                maxH = hv;

            poly[i + 1] = new PointF(x, w.T - hv);
        }

        poly[cnt + 1] = new PointF(b, w.T);

        // совсем низкий сугроб — просто заливаем верхним цветом
        if (maxH < 1f)
        {
            using var flat = new SolidBrush(PileTopColor);

            gfx.FillPolygon(flat, poly);

            return;
        }

        TrySpawnSparkle(poly, hs, cnt, maxH);

        // лёгкая тень на самом крае окна под сугробом
        for (int i = 0; i < cnt; i++)
        {
            int j = cnt - 1 - i;

            shadow[i] = new PointF(poly[i + 1].X, w.T);
            shadow[cnt + i] = new PointF(
                poly[j + 1].X,
                w.T + Math.Min(PileShadowMax, hs[j] * 0.6f));
        }

        gfx.FillPolygon(pileShadowBrush, shadow);

        // Градиент от самой высокой точки сугроба до края окна:
        // верхняя часть белая, ниже плавно переходит в цвет основания.
        using var brush = new LinearGradientBrush(
            new PointF(0f, w.T - maxH),
            new PointF(0f, w.T),
            PileTopColor,
            PileShadeColor);

        brush.InterpolationColors = new ColorBlend
        {
            Positions = new[] { 0f, PileWhiteHold, 1f },
            Colors = new[] { PileTopColor, PileTopColor, PileShadeColor }
        };

        gfx.FillPolygon(brush, poly);
    }
}