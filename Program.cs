using System.Diagnostics;

namespace DayCounterWidget;

static class Program
{
    [STAThread]
    static void Main()
    {
        using var instanceMutex = new Mutex(true, @"Local\DayCounterWidget", out bool isFirstInstance);
        if (!isFirstInstance)
        {
            return;
        }

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => Debug.WriteLine(e.Exception);

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.Run(new TaskAppContext());
    }
}
