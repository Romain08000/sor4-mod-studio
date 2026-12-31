using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Sor4.Core.Survival;

namespace Sor4.App;

/// <summary>
/// Question « Reprendre ? » posée par-dessus le jeu figé. Le jeu garde le premier plan : les touches sont lues par un crochet
/// clavier (et retenues, pour qu'il ne les reçoive pas à la relance), la manette par XInput, la souris par la fenêtre.
/// Fenêtre sur son propre fil : une page occupée du logiciel ne la bloque pas.
/// </summary>
public static class ResumePrompt
{
    /// <summary>Temps pendant lequel les appuis sont ignorés : le joueur martelait peut-être un bouton en tombant.</summary>
    private const int GuardMs = 700;

    /// <summary>Attend la réponse. null si la question ne peut pas être affichée ou si le jeu s'est fermé.</summary>
    public static bool? Ask(ResumeQuestion q, int gamePid, Func<bool> gameAlive)
    {
        bool? answer = null;
        Exception? error = null;
        var t = new Thread(() =>
        {
            try { answer = new Box(q, gamePid, gameAlive).Run(); }
            catch (Exception ex) { error = ex; }
        }) { IsBackground = true, Name = "Question Reprendre" };
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (error != null) throw new InvalidOperationException(error.Message, error);
        return answer;
    }

    private sealed class Box
    {
        private readonly int _pid;
        private readonly Func<bool> _alive;
        private readonly Window _w;
        private readonly Border _yes, _no;
        private readonly Stopwatch _clock = new();
        private readonly HookProc _hook;   // gardé ici : sinon ramassé pendant que Windows l'appelle
        private readonly HashSet<uint> _heldBack = new();
        private readonly ushort[] _pads = new ushort[4];
        private IntPtr _hookHandle;
        private bool _choice = true, _done;
        private bool? _answer;

        public Box(ResumeQuestion q, int pid, Func<bool> alive)
        {
            _pid = pid; _alive = alive; _hook = OnKey;
            _yes = Choice("OUI", () => Answer(true), () => Select(true));
            _no = Choice("NON", () => Answer(false), () => Select(false));
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 26, 0, 22) };
            buttons.Children.Add(_yes); buttons.Children.Add(_no);
            var card = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            if (q.Players > 1) card.Children.Add(Line($"JOUEUR {q.Player}", 34, PlayerColor(q.Player), FontWeights.Black));
            var title = Line("REPRENDRE ?", 92, new LinearGradientBrush(Color.FromRgb(255, 226, 92), Color.FromRgb(255, 122, 26), 90), FontWeights.Black);
            title.FontStyle = FontStyles.Italic;
            title.Effect = new DropShadowEffect { Color = Color.FromRgb(255, 61, 61), BlurRadius = 26, ShadowDepth = 0, Opacity = 0.9 };
            card.Children.Add(title);
            card.Children.Add(Line(string.Concat(Enumerable.Repeat("♥ ", Math.Min(q.Remaining, 9))).Trim(), 40, Solid(255, 77, 109), FontWeights.Bold));
            card.Children.Add(Line(q.Remaining > 1 ? $"Encore {q.Remaining} reprises" : "Dernière reprise !", 24, Brushes.White, FontWeights.SemiBold));
            card.Children.Add(buttons);
            card.Children.Add(Line("← → choisir      Entrée ou Ⓐ valider      Échap ou Ⓑ arrêter", 18, Solid(203, 190, 228), FontWeights.Normal));
            _w = new Window
            {
                Title = "Reprendre ?", WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, AllowsTransparency = true, Style = null,
                Background = new SolidColorBrush(Color.FromArgb(185, 20, 13, 34)), Topmost = true, ShowActivated = false, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual, Left = 0, Top = 0, Width = 800, Height = 450,
                Content = new Viewbox { Child = new Grid { Width = 1280, Height = 720, Children = { card } } }
            };
            Select(true);
        }

        public bool? Run()
        {
            var game = GameWindow(_pid);
            var h = new WindowInteropHelper(_w).EnsureHandle();
            SetWindowLong(h, -20, GetWindowLong(h, -20) | 0x08000000 | 0x80);   // ne prend jamais le premier plan, absente d'Alt+Tab
            Place(h, game);
            _w.Show();
            Place(h, game);
            _hookHandle = SetWindowsHookEx(13, _hook, GetModuleHandle(null), 0);
            for (uint i = 0; i < 4; i++) _pads[i] = Pad(i);
            _clock.Start();
            var timer = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(30) };
            timer.Tick += (_, _) => OnTimer();
            timer.Start();
            try { Dispatcher.Run(); }
            finally
            {
                timer.Stop();
                if (_hookHandle != IntPtr.Zero) UnhookWindowsHookEx(_hookHandle);
                _w.Close();
            }
            return _answer;
        }

        private static void Place(IntPtr h, IntPtr game)
        {
            if (game == IntPtr.Zero || !GetWindowRect(game, out var r) || r.R - r.L < 200) r = new Rect4 { R = GetSystemMetrics(0), B = GetSystemMetrics(1) };
            SetWindowPos(h, new IntPtr(-1), r.L, r.T, r.R - r.L, r.B - r.T, 0x0010); // au-dessus, sans activer
        }

        private bool Ready => _clock.ElapsedMilliseconds > GuardMs;

        private void Select(bool yes)
        {
            _choice = yes;
            Paint(_yes, yes, Color.FromRgb(61, 220, 107)); Paint(_no, !yes, Color.FromRgb(255, 77, 77));
        }

        private void Answer(bool yes)
        {
            if (_done || !Ready) return;
            Select(yes); _answer = yes; _done = true; _clock.Restart();
        }

        private void OnTimer()
        {
            if (!_alive()) { _answer = null; Dispatcher.CurrentDispatcher.BeginInvokeShutdown(DispatcherPriority.Normal); return; }
            bool held = false;
            for (uint i = 0; i < 4; i++)
            {
                ushort now = Pad(i), hit = (ushort)(now & ~_pads[i]); _pads[i] = now; held |= (now & 0x3000) != 0;
                if (_done || !Ready || !GameIsInFront()) continue;
                if ((hit & 0x0005) != 0) Select(true); else if ((hit & 0x000A) != 0) Select(false);   // haut, gauche ; bas, droite
                if ((hit & 0x1000) != 0) Answer(_choice); else if ((hit & 0x2000) != 0) Answer(false);
            }
            // Boutons relâchés avant la relance, sinon le personnage frapperait en revenant.
            if (_done && _clock.ElapsedMilliseconds > 150 && (!held || _clock.ElapsedMilliseconds > 1500))
                Dispatcher.CurrentDispatcher.BeginInvokeShutdown(DispatcherPriority.Normal);
        }

        private bool GameIsInFront()
        {
            var f = GetForegroundWindow();
            GetWindowThreadProcessId(f, out int pid);
            if (pid == _pid || pid == Environment.ProcessId) return true;
            var name = new StringBuilder(32); GetClassName(f, name, 32);
            return name.ToString() == "Ghost";   // fenêtre provisoire de Windows pour un programme qui ne répond pas
        }

        private IntPtr OnKey(int code, IntPtr w, IntPtr l)
        {
            if (code < 0) return CallNextHookEx(IntPtr.Zero, code, w, l);
            uint vk = (uint)Marshal.ReadInt32(l), flags = (uint)Marshal.ReadInt32(l, 8);
            bool up = (flags & 0x80) != 0, alt = (flags & 0x20) != 0;
            // Relâchement : transmis au jeu, sauf si l'appui a été retenu ici. Il verrait sinon une touche bloquée.
            if (up) return _heldBack.Remove(vk) ? new IntPtr(1) : CallNextHookEx(IntPtr.Zero, code, w, l);
            // Alt+Tab, touches Windows, Ctrl, Maj, volume : au système.
            if (alt || !GameIsInFront() || vk is 0x5B or 0x5C or 0xA0 or 0xA1 or 0xA2 or 0xA3 or 0xA4 or 0xA5 or (>= 0xAD and <= 0xB7)) return CallNextHookEx(IntPtr.Zero, code, w, l);
            bool first = _heldBack.Add(vk);
            if (first && Ready && !_done)
                switch (vk)
                {
                    case 0x25 or 0x26: Select(true); break;
                    case 0x27 or 0x28: Select(false); break;
                    case 0x0D or 0x20: Answer(_choice); break;
                    case 0x4F: Answer(true); break;     // O
                    case 0x1B or 0x4E: Answer(false); break; // Échap, N
                }
            return new IntPtr(1);
        }

        private static Border Choice(string text, Action click, Action hover)
        {
            var b = new Border { Style = null, Width = 210, Height = 84, CornerRadius = new CornerRadius(20), Margin = new Thickness(16, 0, 16, 0), BorderThickness = new Thickness(4), Cursor = Cursors.Hand,
                RenderTransformOrigin = new Point(0.5, 0.5), Child = Line(text, 38, Brushes.White, FontWeights.Black) };
            b.MouseEnter += (_, _) => hover();
            b.MouseLeftButtonUp += (_, _) => click();
            return b;
        }

        private static void Paint(Border b, bool on, Color c)
        {
            b.Background = new SolidColorBrush(on ? c : Color.FromRgb(44, 29, 74));
            b.BorderBrush = on ? Brushes.White : new SolidColorBrush(c);
            b.RenderTransform = new ScaleTransform(on ? 1.1 : 0.95, on ? 1.1 : 0.95);
            ((TextBlock)b.Child).Foreground = on ? Solid(20, 13, 34) : Brushes.White;
        }

        private static TextBlock Line(string text, double size, Brush color, FontWeight weight) => new()
        {
            Style = null, Text = text, FontSize = size, Foreground = color, FontWeight = weight, FontFamily = new FontFamily("Segoe UI, Segoe UI Symbol"),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Center
        };

        private static Brush Solid(byte r, byte g, byte b) => new SolidColorBrush(Color.FromRgb(r, g, b));
        private static Brush PlayerColor(int player) => player switch { 1 => Solid(61, 139, 255), 2 => Solid(255, 69, 69), 3 => Solid(61, 220, 107), _ => Solid(255, 210, 61) };
    }

    private static IntPtr GameWindow(int pid)
    {
        try { return Process.GetProcessById(pid).MainWindowHandle; }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { return IntPtr.Zero; }
    }

    /// <summary>Boutons de la manette, le stick gauche compté comme la croix. 0 si elle est absente.</summary>
    private static ushort Pad(uint index)
    {
        try
        {
            if (XInputGetState(index, out var s) != 0) return 0;
            int b = s.Buttons;
            if (s.LX < -16000) b |= 0x0004; else if (s.LX > 16000) b |= 0x0008;
            return (ushort)b;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException) { return 0; }
    }

    private delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential)] private struct Rect4 { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] private struct PadState { public uint Packet; public ushort Buttons; public byte LT, RT; public short LX, LY, RX, RY; }
    [DllImport("xinput1_4")] private static extern int XInputGetState(uint index, out PadState state);
    [DllImport("user32")] private static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr module, uint thread);
    [DllImport("user32")] private static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32")] private static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string? name);
    [DllImport("user32")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] private static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("user32", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr h, StringBuilder name, int max);
    [DllImport("user32")] private static extern bool GetWindowRect(IntPtr h, out Rect4 r);
    [DllImport("user32")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);
    [DllImport("user32")] private static extern int GetSystemMetrics(int i);
    [DllImport("user32")] private static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32")] private static extern int SetWindowLong(IntPtr h, int i, int v);
}
