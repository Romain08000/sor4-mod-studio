using System.Windows;
using Sor4.Core.Survival;

namespace Sor4.App;

/// <summary>Surveille le jeu en arrière-plan et applique la reprise en Survie si elle est activée.</summary>
public static class SurvivalMonitor
{
    private static readonly object Gate = new();
    private static Thread? _thread;
    private static WindowsGameFreezer? _freezer;

    public static void Start()
    {
        lock (Gate)
        {
            if (_thread != null) return;
            // Le jeu ne doit jamais rester figé si le logiciel se ferme pendant la question.
            AppDomain.CurrentDomain.ProcessExit += (_, _) => _freezer?.Resume();
            AppDomain.CurrentDomain.UnhandledException += (_, _) => _freezer?.Resume();
            if (Application.Current != null) Application.Current.Exit += (_, _) => _freezer?.Resume();
            _thread = new Thread(Loop) { IsBackground = true, Name = "Reprise Survie" };
            _thread.Start();
        }
    }

    private static SurvivalResumeSettings Current() => Services.Studio?.State.SurvivalResume.Clone() ?? new SurvivalResumeSettings();

    private static void Loop()
    {
        WindowsGameMemory? mem = null;
        SurvivalResumeEngine? engine = null;
        while (true)
        {
            try
            {
                if (!Current().Enabled) { _freezer?.Dispose(); _freezer = null; mem?.Dispose(); mem = null; engine = null; Thread.Sleep(1000); continue; }
                if (mem == null || !mem.IsAlive)
                {
                    mem?.Dispose();
                    mem = WindowsGameMemory.TryOpen();
                    engine = mem == null ? null : new SurvivalResumeEngine(mem, Current) { Diag = m => Services.Log("Reprise en Survie : " + m) };
                    _freezer?.Dispose(); _freezer = null;
                    if (mem == null) { Thread.Sleep(2000); continue; }
                    var game = mem;
                    _freezer = new WindowsGameFreezer(game.ProcessId);
                    engine!.Freezer = _freezer;
                    engine.AskPlayer = q => ResumePrompt.Ask(q, game.ProcessId, () => game.IsAlive);
                    Services.Log($"Reprise en Survie : jeu détecté (processus {mem.ProcessId}).");
                }
                foreach (var msg in engine!.Tick())
                {
                    Services.Log(msg);
                    Application.Current?.Dispatcher.BeginInvoke(() => MainWindow.Instance?.SetStatus("🔁 " + msg));
                }
            }
            catch (Exception ex)
            {
                Services.Log("Reprise en Survie : " + ex.Message);
                _freezer?.Dispose(); _freezer = null; mem?.Dispose(); mem = null; engine = null;
                Thread.Sleep(3000);
            }
            Thread.Sleep(100);
        }
    }
}
