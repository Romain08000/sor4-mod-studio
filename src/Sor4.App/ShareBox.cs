using System.IO;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Sor4.App.Pages;
using Sor4.Core;
using Sor4.Core.Characters;
using Sor4.Core.Levels;
using Sor4.Core.Story;
using Sor4.Core.Survival;
using Sor4.Core.Textures;

namespace Sor4.App;

/// <summary>Boutons « Partager » et « Ouvrir un partage », communs aux personnages, niveaux, arènes, survies et histoires.</summary>
public static class ShareBox
{
    private const string Filter = "Partage SOR4 Mod Studio (*" + ShareFile.Extension + ")|*" + ShareFile.Extension;
    private static string AppVersion => typeof(ShareBox).Assembly.GetName().Version?.ToString(3) ?? "?";

    /// <summary>JPEG de haute qualité, sans aucune information ajoutée (ni lieu, ni auteur).</summary>
    private static byte[] Jpeg(RgbaImage img)
    {
        var px = new byte[img.Pixels.Length]; for (int i = 0; i < px.Length; i += 4) (px[i], px[i + 1], px[i + 2], px[i + 3]) = (img.Pixels[i + 2], img.Pixels[i + 1], img.Pixels[i], 255);
        var e = new JpegBitmapEncoder { QualityLevel = 95 }; e.Frames.Add(BitmapFrame.Create(BitmapSource.Create(img.Width, img.Height, 96, 96, PixelFormats.Bgr32, null, px, img.Width * 4)));
        using var ms = new MemoryStream(); e.Save(ms); return ms.ToArray();
    }

    public static Button OpenButton()
    {
        var b = Ui.Button("📥 Ouvrir un partage", async (_, _) =>
        {
            var dlg = new OpenFileDialog { Title = "Ouvrir un partage", Filter = Filter };
            if (dlg.ShowDialog() == true) await OpenAsync(dlg.FileName);
        });
        b.ToolTip = "Ajoute le personnage, le niveau, l'histoire ou la survie d'un fichier " + ShareFile.Extension + ". Rien de ce que vous avez n'est remplacé.";
        AutomationProperties.SetName(b, "Ouvrir un partage"); return b;
    }

    private static Button ShareButton(string name, Func<Task> share)
    {
        var b = Ui.Button("📤 Partager", async (_, _) => await share()); AutomationProperties.SetName(b, "Partager " + name); return b;
    }

    public static Button For(NewCharacter c) => ShareButton(c.Name, () =>
    {
        var studio = Services.Studio!;
        if (!ThemedDialog.Ask($"Partager « {c.Name} » ?\n\nLe fichier contient ses têtes dessinées, ses couleurs et ses réglages. La photo n'y est pas, mais le visage dessiné reste reconnaissable : demandez l'accord de la personne.", "📤 Partager", "Annuler")) return Task.CompletedTask;
        return SaveAsync(c.Name, file => ShareFile.ExportCharacter(c, studio.CharacterDir(c.Id), file, AppVersion));
    });

    public static Button For(CustomLevel saved) => ShareButton(saved.Name, () => ShareLevelsAsync(saved.Name, new[] { saved }, file => ShareFile.ExportLevel(saved, Services.Studio!.LevelLibrary, file, AppVersion, Jpeg)));

    public static Button For(CustomStory st) => ShareButton(st.Name, () =>
    {
        var studio = Services.Studio!; var all = studio.State.Levels.ToList();
        return ShareLevelsAsync(st.Name, ShareFile.LevelsOf(st, all), file => ShareFile.ExportStory(st, all, studio.LevelLibrary, file, AppVersion, Jpeg));
    });

    public static Button For(CustomSurvival sv) => ShareButton(sv.Name, () =>
    {
        var studio = Services.Studio!; var all = studio.State.Levels.ToList();
        return ShareLevelsAsync(sv.Name, ShareFile.ArenasOf(sv, all), file => ShareFile.ExportSurvival(sv, all, studio.LevelLibrary, file, AppVersion, Jpeg));
    });

    private static Task ShareLevelsAsync(string name, IEnumerable<CustomLevel> levels, Action<string> write)
    {
        var unsure = ShareFile.Unsure(levels);
        if (unsure.Count > 0 && !ThemedDialog.Ask("Le logiciel ne sait pas d'où vient l'image de : " + string.Join(", ", unsure.Select(l => l.Name)) +
            ".\n\nUne carte faite avec « 🧱 Assembler des décors du jeu » ne doit pas être partagée. Ces images viennent-elles bien de vous ?", "Oui, partager", "Annuler")) return Task.CompletedTask;
        return SaveAsync(name, write);
    }

    private static async Task SaveAsync(string name, Action<string> write)
    {
        var dlg = new SaveFileDialog { Title = "Partager « " + name + " »", Filter = Filter, FileName = LevelLibrary.SafeName(name) + ShareFile.Extension };
        if (dlg.ShowDialog() != true) return;
        if (!await MainWindow.Instance.RunBusy($"📤 Préparation de « {name} »…", _ => Task.Run(() => write(dlg.FileName)), "📤")) return;
        MainWindow.Instance.SetStatus($"« {name} » est prêt à partager 📤");
        MainWindow.ShowInfo($"« {name} » est prêt à partager 📤\n\n{dlg.FileName}\n\nSur l'autre PC : « 📥 Ouvrir un partage », ou déposez le fichier sur la fenêtre du logiciel.");
    }

    public static async Task OpenAsync(string file)
    {
        var studio = Services.Studio;
        if (studio == null) { MainWindow.ShowWarning("Choisissez d'abord le dossier du jeu dans l'Accueil, puis ouvrez à nouveau le partage."); return; }
        SharePack pack;
        try { pack = await Task.Run(() => ShareFile.Read(file)); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { MainWindow.ShowWarning("Ce partage ne peut pas être ouvert 😕\n\n" + ex.Message); return; }
        if (pack.Character != null) { await CharactersPage.ReceiveAsync(studio, file); return; }

        ShareReport? report = null;
        if (!await MainWindow.Instance.RunBusy("📥 Ajout du partage…", _ => Task.Run(() => { report = studio.ImportShare(file); }), "📥") || report == null) return;
        bool arena = report.Story == null && (report.Survival != null || report.Levels.All(l => l.IsArena));
        Services.Log($"Partage ouvert : {report.Levels.Count} niveau(x), histoire : {(report.Story != null ? "oui" : "non")}, survie : {(report.Survival != null ? "oui" : "non")}.");
        MainWindow.Instance.Navigate(report.Story != null ? "histoires" : arena ? "survie" : "niveaux");
        string levels = string.Join(", ", report.Levels.Select(l => l.Name));
        if (MainWindow.ShotDir == null) MainWindow.ShowInfo(report.Survival != null
            ? $"La survie « {report.Survival.Name} » est ajoutée 🔥" + (levels.Length > 0 ? $"\n\nAvec ses arènes : {levels}." : "") + "\n\nPour la jouer : choisissez-la, puis « ✅ Utiliser cette survie »."
            : report.Story != null
            ? $"L'histoire « {report.Story.Name} » est ajoutée 📖" + (levels.Length > 0 ? $"\n\nAvec ses niveaux : {levels}." : "") + "\n\nPour la jouer : « ✅ Utiliser cette histoire »."
            : (arena ? "Arène ajoutée 🗺️ : " : "Niveau ajouté 🗺️ : ") + levels + ".");
    }

    /// <summary>Mode capture : partage puis rouvre un personnage, chaque niveau et chaque histoire, et note ce qui en sort.</summary>
    internal static async Task ShotAsync(Sor4.Core.ModStudio studio)
    {
        string file = Path.Combine(MainWindow.ShotDir!, "essai" + ShareFile.Extension); string Size() => $"{new FileInfo(file).Length / 1048576.0:0.0} Mo";
        if (studio.State.Characters.FirstOrDefault(c => ShareFile.CanShare(studio.CharacterDir(c.Id))) is { } c)
        {
            var before = studio.State.Characters.Select(x => x.Id).ToHashSet();
            await Task.Run(() => ShareFile.ExportCharacter(c, studio.CharacterDir(c.Id), file, AppVersion)); string size = Size(); await OpenAsync(file);
            var got = studio.State.Characters.FirstOrDefault(x => !before.Contains(x.Id));
            if (got == null) Services.Log("Essai partage : personnage non reçu.");
            else
            {
                string a = studio.CharacterDir(c.Id), b = studio.CharacterDir(got.Id); var files = Directory.GetFiles(a, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(a, f)).ToList();
                int same = files.Count(f => File.Exists(Path.Combine(b, f)) && File.ReadAllBytes(Path.Combine(a, f)).AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(b, f))));
                Services.Log($"Essai partage : personnage {size}, reçu sous « {NewCharacter.GameName(got.Name)} », {same} fichiers identiques sur {files.Count}, dans le jeu : {studio.State.Settings.Characters.Any(x => x.Id == got.Id)}.");
            }
        }
        foreach (var lv in studio.State.Levels.ToList())
            try { await Task.Run(() => ShareFile.ExportLevel(lv, studio.LevelLibrary, file, AppVersion, Jpeg)); int n = studio.State.Levels.Count; await OpenAsync(file); Services.Log($"Essai partage : niveau {Size()}, reçu : {studio.State.Levels.Count - n}, {Gap(lv, studio.State.Levels[^1])}."); }
            catch (InvalidDataException ex) { Services.Log("Essai partage : niveau refusé : " + ex.Message); }
        foreach (var st in studio.State.Stories.ToList())
            try { await Task.Run(() => ShareFile.ExportStory(st, studio.State.Levels.ToList(), studio.LevelLibrary, file, AppVersion, Jpeg)); int n = studio.State.Stories.Count, l = studio.State.Levels.Count; await OpenAsync(file); Services.Log($"Essai partage : histoire {Size()}, reçue : {studio.State.Stories.Count - n}, avec {studio.State.Levels.Count - l} niveau(x)."); }
            catch (InvalidDataException ex) { Services.Log("Essai partage : histoire refusée : " + ex.Message); }
        File.Delete(file);

        string Gap(CustomLevel a, CustomLevel b)
        {
            RgbaImage Read(CustomLevel l) => TextureCodec.DecodePng(File.ReadAllBytes(Path.Combine(studio.LevelLibrary.FolderOf(l), LevelLibrary.ImageFile)));
            var x = Read(a).Pixels; var y = Read(b).Pixels; if (x.Length != y.Length) return "tailles différentes";
            long sum = 0; int far = 0; for (int i = 0; i < x.Length; i++) { int d = Math.Abs(x[i] - y[i]); sum += d; if (d > 24) far++; }
            return $"écart moyen {sum / (x.Length * .75):0.00} sur 255, valeurs éloignées {100.0 * far / x.Length:0.000} %";
        }
    }

    /// <summary>Essai : la survie en cours part dans un fichier avec ses arènes, revient, est comparée, puis retirée.</summary>
    internal static async Task ShotSurvivalAsync(Sor4.Core.ModStudio studio)
    {
        if (studio.State.Settings.Survival?.Clone() is not { } sv) { Services.Log("Essai survie : aucune survie en cours."); return; }
        string file = Path.Combine(MainWindow.ShotDir!, "essai-survie" + ShareFile.Extension);
        string Rules(CustomSurvival s) { var c = s.Clone(); c.Name = ""; c.Arenas.Clear(); return System.Text.Json.JsonSerializer.Serialize(c); }
        string Picture(CustomLevel l) => Path.Combine(studio.LevelLibrary.FolderOf(l), LevelLibrary.ImageFile);
        var levels = studio.State.Levels.ToList(); var survivals = studio.State.Survivals.ToList(); var sent = ShareFile.ArenasOf(sv, levels);
        try
        {
            await Task.Run(() => ShareFile.ExportSurvival(sv, levels, studio.LevelLibrary, file, AppVersion, Jpeg));
            await OpenAsync(file);
            var got = studio.State.Survivals.FirstOrDefault(s => !survivals.Contains(s)); var arenas = studio.State.Levels.Where(l => !levels.Contains(l)).ToList();
            bool ok = got != null && Rules(got) == Rules(sv) && arenas.Count == sent.Count && got.Arenas.ToHashSet().SetEquals(arenas.Select(a => a.Id))
                      && arenas.All(a => File.Exists(Picture(a)) && sent.Any(x => x.Map?.Arena == a.Map?.Arena));
            Services.Log($"Essai survie : {new FileInfo(file).Length / 1048576.0:0.0} Mo, {sent.Count} arène(s) envoyée(s), {arenas.Count} reçue(s) ({string.Join(", ", arenas.Select(a => a.Name))}), reçue sous « {got?.Name} » : {(ok ? "RÉUSSI" : "ÉCHEC")}");
        }
        finally
        {
            foreach (var a in studio.State.Levels.Where(l => !levels.Contains(l)).ToList()) { string d = studio.LevelLibrary.FolderOf(a); studio.State.Levels.Remove(a); if (Directory.Exists(d)) Directory.Delete(d, true); }
            studio.State.Survivals.RemoveAll(s => !survivals.Contains(s)); studio.SaveState();
        }
    }
}
