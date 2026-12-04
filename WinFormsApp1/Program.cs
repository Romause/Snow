namespace WinFormsApp1;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        // Если программа уже запущена, вторая копия сразу закрывается.
        using var mutex = new Mutex(true, "SnowOverlay.WinFormsApp1.SingleInstance", out bool isNew);

        if (!isNew)
            return;

        ApplicationConfiguration.Initialize();
        Application.Run(new Form1());
    }
}