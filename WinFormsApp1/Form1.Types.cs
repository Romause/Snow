namespace WinFormsApp1;

public partial class Form1
{
    class Flake
    {
        public float BaseX, X, Y, Speed, Size, Drift;
        public float Phase, SwaySpeed, Amp;
    }

    // один пологий «холм» рельефа сугроба
    class Bump
    {
        public float U, WL, WR, H;
    }

    class Pile
    {
        public float[] H;                                   // текущая высота сугроба по колонкам
        public float[] Env = Array.Empty<float>();          // предельная форма сугроба (рельеф)
        public float EnvMax = -1f;                          // для какого maxPile посчитан рельеф

        public int Seed;
        public float Scale = 1f;
        public float BaseLevel = 0.55f;
        public float F1, P1;
        public readonly List<Bump> Bumps = new();

        // сход снега волной вдоль окна
        public bool Sweeping;
        public float SweepPos;
        public int SweepDir = 1;

        public WinInfo Owner = null!;
        public int LastSeen = -1000;

        public Pile(int n)
        {
            H = new float[n];
        }
    }

    class WindowMotion
    {
        public int LastLeft, LastTop;
        public int LastDx, LastDy;
        public float VelX, VelY;            // сглаженная скорость окна, px за сканирование
        public float ShakeScore;
        public int Cooldown;
        public int WarmupScans;
        public int MissingScans;
    }

    // комок снега, который падает с окна
    class Clump
    {
        public float X, Y, VX, VY, R;
        public int Age, Life;
        public bool CanLand;
        public IntPtr Owner;
    }

    class WinInfo
    {
        public IntPtr H;
        public bool IsTaskbar;
        public int L, T, R, B;
        public bool CanAccumulate;
        public List<(int a, int b)> Segs = new();
        public Pile Snow = null!;
        public string Cls = "";
    }
}