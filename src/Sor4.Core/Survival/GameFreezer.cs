using System.Runtime.InteropServices;

namespace Sor4.Core.Survival;

/// <summary>Fige puis relance le jeu, le temps d'une question (abstrait pour les tests).</summary>
public interface IGameFreezer
{
    /// <summary>Fige le jeu ; faux si Windows le refuse.</summary>
    bool Freeze();
    void Resume();
}

/// <summary>
/// Fige le processus du jeu sans rien y écrire. Sous Windows 11, l'objet « changement d'état » relance le jeu tout seul
/// si le logiciel s'arrête brusquement ; sinon, suspension classique, relancée par <see cref="Resume"/> ou <see cref="Dispose"/>.
/// </summary>
public sealed class WindowsGameFreezer : IGameFreezer, IDisposable
{
    private readonly object _gate = new();
    private readonly IntPtr _process;
    private IntPtr _state;
    private bool _frozen;

    public WindowsGameFreezer(int processId)
    {
        _process = OpenProcess(0x0A00, false, processId); // SUSPEND_RESUME | SET_INFORMATION
        if (_process == IntPtr.Zero) return;
        try { if (NtCreateProcessStateChange(out _state, 0x001F0001, IntPtr.Zero, _process, 0) != 0) _state = IntPtr.Zero; }
        catch (EntryPointNotFoundException) { _state = IntPtr.Zero; }
    }

    /// <summary>Vrai si Windows relance le jeu de lui-même quand le logiciel s'arrête.</summary>
    public bool ResumesByItself => _state != IntPtr.Zero;

    public bool Freeze()
    {
        lock (_gate)
        {
            if (_frozen) return true;
            if (_process == IntPtr.Zero) return false;
            int code = _state != IntPtr.Zero ? NtChangeProcessState(_state, _process, 0, IntPtr.Zero, 0, 0) : NtSuspendProcess(_process);
            return _frozen = code >= 0;
        }
    }

    public void Resume()
    {
        lock (_gate)
        {
            if (!_frozen) return;
            if (_state != IntPtr.Zero) NtChangeProcessState(_state, _process, 1, IntPtr.Zero, 0, 0); else NtResumeProcess(_process);
            _frozen = false;
        }
    }

    public void Dispose()
    {
        Resume();
        lock (_gate)
        {
            if (_state != IntPtr.Zero) { CloseHandle(_state); _state = IntPtr.Zero; }
        }
    }

    [DllImport("ntdll")] private static extern int NtCreateProcessStateChange(out IntPtr state, uint access, IntPtr attributes, IntPtr process, ulong reserved);
    [DllImport("ntdll")] private static extern int NtChangeProcessState(IntPtr state, IntPtr process, int action, IntPtr extra, nint extraLength, ulong reserved);
    [DllImport("ntdll")] private static extern int NtSuspendProcess(IntPtr process);
    [DllImport("ntdll")] private static extern int NtResumeProcess(IntPtr process);
    [DllImport("kernel32")] private static extern IntPtr OpenProcess(int access, bool inherit, int pid);
    [DllImport("kernel32")] private static extern bool CloseHandle(IntPtr h);
}
