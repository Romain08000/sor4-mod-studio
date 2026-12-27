using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;
using Sor4.Core.Catalog;

namespace Sor4.App;

/// <summary>
/// Liens nxm:// de Nexus Mods : association Windows (compte courant seulement, à la demande de l'utilisateur),
/// et transmission du lien à la fenêtre déjà ouverte.
/// </summary>
public static class NexusLinks
{
    private const string ClassKey = @"Software\Classes\nxm";
    private const string CommandKey = ClassKey + @"\shell\open\command";
    private const string PreviousValue = "SOR4ModStudioPrecedent";

    private static string Command => $"\"{Environment.ProcessPath}\" \"%1\"";

    // Un tuyau par dossier de données : la copie d'essai ne reçoit pas les liens de la vraie appli.
    private static string PipeName => "SOR4ModStudio-nxm-" +
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Services.Paths.Root.ToLowerInvariant())))[..16];

    public static bool IsRegistered
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(CommandKey);
            return string.Equals(k?.GetValue(null) as string, Command, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>Autre logiciel qui ouvre aujourd'hui les liens nxm (Vortex par exemple), sinon null.</summary>
    public static string? OtherHandler()
    {
        using var k = Registry.ClassesRoot.OpenSubKey(@"nxm\shell\open\command");
        return k?.GetValue(null) is string s && s.Length > 0 && !IsOurs(s) ? s : null;
    }

    private static bool IsOurs(string command) => command.Contains("SOR4ModStudio", StringComparison.OrdinalIgnoreCase);

    public static void Register()
    {
        string? before = OtherHandler();
        using var c = Registry.CurrentUser.CreateSubKey(ClassKey);
        c.SetValue(null, "URL:Nexus Mods");
        c.SetValue("URL Protocol", "");
        if (before != null) c.SetValue(PreviousValue, before);
        using var k = Registry.CurrentUser.CreateSubKey(CommandKey);
        k.SetValue(null, Command);
    }

    /// <summary>Rend les liens au logiciel précédent, ou retire l'association s'il n'y en avait pas.</summary>
    public static void Unregister()
    {
        if (!IsRegistered) return;
        string? before = Previous();
        if (before == null) { Registry.CurrentUser.DeleteSubKeyTree(ClassKey, throwOnMissingSubKey: false); return; }
        using (var k = Registry.CurrentUser.CreateSubKey(CommandKey)) k.SetValue(null, before);
        using var c = Registry.CurrentUser.CreateSubKey(ClassKey);
        c.DeleteValue(PreviousValue, throwOnMissingValue: false);
    }

    private static string? Previous()
    {
        using var c = Registry.CurrentUser.OpenSubKey(ClassKey);
        return c?.GetValue(PreviousValue) as string;
    }

    public static bool IsLink(string? s) => s != null && s.StartsWith("nxm:", StringComparison.OrdinalIgnoreCase);

    /// <summary>Lien d'un autre jeu : confié au logiciel qui s'en occupait avant. Vrai s'il a été lancé.</summary>
    public static bool ForwardOtherGame(string link)
    {
        if (!Uri.TryCreate(link, UriKind.Absolute, out var uri) || uri.Host.Equals(NexusMods.GameDomain, StringComparison.OrdinalIgnoreCase)) return false;
        if (Previous() is not { } cmd || IsOurs(cmd)) return false;
        string exe = cmd.StartsWith('"') ? cmd[1..].Split('"')[0] : cmd.Split(' ')[0];
        string args = cmd.StartsWith('"') ? cmd[(Math.Min(exe.Length + 2, cmd.Length))..] : cmd[exe.Length..];
        if (!File.Exists(exe)) return false;
        // AbsoluteUri échappe les guillemets et les espaces : le lien ne peut pas ajouter d'argument.
        try { Process.Start(new ProcessStartInfo(exe, args.Replace("%1", uri.AbsoluteUri).Trim()) { UseShellExecute = false }); return true; }
        catch (Exception ex) { Services.Log("Lien Nexus d'un autre jeu non transmis : " + ex.Message); return false; }
    }

    /// <summary>Envoie le lien à la fenêtre déjà ouverte ; faux s'il n'y en a pas.</summary>
    public static bool SendToRunning(string link)
    {
        try
        {
            using var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            pipe.Connect(700);
            using var w = new StreamWriter(pipe, new UTF8Encoding(false));
            w.Write(link);
            return true;
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException) { return false; }
    }

    /// <summary>Écoute les liens envoyés par un second lancement (même utilisateur Windows seulement).</summary>
    public static async Task ListenAsync(Action<string> onLink)
    {
        while (true)
        {
            try
            {
                using var pipe = new NamedPipeServerStream(PipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync();
                var buffer = new byte[4096];
                int n = 0, r;
                using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                while (n < buffer.Length && (r = await pipe.ReadAsync(buffer.AsMemory(n), limit.Token)) > 0) n += r;
                string link = Encoding.UTF8.GetString(buffer, 0, n);
                if (IsLink(link)) onLink(link);
            }
            catch (OperationCanceledException) { /* envoi incomplet : on reprend l'écoute */ }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Une autre fenêtre de l'appli écoute déjà : on reprendra sa place si elle se ferme.
                await Task.Delay(5000);
            }
        }
    }
}
