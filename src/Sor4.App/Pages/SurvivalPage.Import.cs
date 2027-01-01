using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Microsoft.Win32;
using Sor4.Core.Levels;
using Sor4.Core.Survival;

namespace Sor4.App.Pages;

// Page « Survie » : import d'arènes, une ou plusieurs à la fois (images, ou cartes avec leurs réglages).
public sealed partial class SurvivalPage : IShotStep
{
    private const string AutoPlace = "";

    private Button ImportButton()
    {
        var b = Ui.Button("📥 Importer des arènes", async (_, _) =>
        {
            var dlg = new OpenFileDialog
            {
                Title = "Images ou cartes à importer (plusieurs à la fois : Ctrl ou Maj + clic)",
                Filter = "Images et cartes|*.png;*.jpg;*.jpeg;*.bmp;*.webp;" + LevelLibrary.LevelFile + "|Images|*.png;*.jpg;*.jpeg;*.bmp;*.webp|Cartes (" + LevelLibrary.LevelFile + ")|" + LevelLibrary.LevelFile,
                Multiselect = true,
            };
            if (dlg.ShowDialog() == true) await ImportArenasAsync(dlg.FileNames);
        });
        b.ToolTip = "Chaque image devient une arène. Une carte se choisit par son fichier " + LevelLibrary.LevelFile + ". Vos fichiers ne sont pas modifiés.";
        AutomationProperties.SetName(b, "Importer des arènes");
        return b;
    }

    /// <summary>Demande le lieu, importe, puis propose une survie qui joue les arènes importées.</summary>
    internal async Task ImportArenasAsync(IEnumerable<string> chosen)
    {
        var files = ArenaImport.Sources(chosen);
        if (files.Count == 0) { MainWindow.ShowWarning("Aucune image ni carte à importer ici."); return; }
        var biomes = ArenaBiomes();
        if (biomes.Count == 0) { MainWindow.ShowWarning("Lieux de la Survie introuvables dans le jeu 😕 Vérifiez le dossier du jeu dans l'Accueil."); return; }
        var options = new List<(string, string)> { ("🎲 Automatique : d'après le nom du fichier, sinon répartir", AutoPlace) };
        options.AddRange(biomes.Select(b => (b.Label, b.Key)));
        string? place = ThemedDialog.Choose($"📥 {files.Count} fichier(s) à importer.\n\nDans quel lieu de la Survie ? Il donne la musique, les armes et les pièges. " +
                                            "En automatique, une arène déjà réglée garde son lieu.", options, AutoPlace);
        if (place == null) return;
        var (made, notes, errors) = await ImportCoreAsync(files, place == AutoPlace ? null : place);

        string report = made.Count == 0 ? "Aucune arène importée 😕" : $"📥 {made.Count} arène(s) importée(s) :\n" + Short(made.Select(a => $"• {a.Name}  ·  {BiomeLabel(a.Map!.Arena)}"));
        if (notes.Count > 0) report += "\n\nℹ️ Adaptations :\n" + Short(notes);
        if (errors.Count > 0) report += "\n\n😕 Non importés :\n" + Short(errors);
        if (made.Count == 0) { MainWindow.ShowWarning(report); return; }
        var sv = ArenaImport.Survival(NewName("📥 Arènes importées"), made, biomes, out int left);
        if (sv.ArenasOnly) report += "\n\nUn lieu serait trop rempli avec les arènes du jeu : dans les lieux concernés, cette survie ne jouera que les vôtres.";
        if (left > 0) report += $"\n{left} arène(s) dépassent {SurvivalConfig.MaxArenasPerBiome} par lieu : elles sont enregistrées, mais pas dans cette survie.";
        if (!ThemedDialog.Ask(report + $"\n\nCréer la survie « {sv.Name} » qui les joue, et l'utiliser maintenant ?", "Oui", "Plus tard")) return;
        Services.Studio!.State.Survivals.Add(sv.Clone());
        Services.Studio.SaveState();
        await UseAsync(sv);
        Build();
    }

    private static string Short(IEnumerable<string> lines)
    {
        var all = lines.ToList();
        return string.Join("\n", all.Take(12)) + (all.Count > 12 ? $"\n… et {all.Count - 12} autre(s)." : "");
    }

    private async Task<(List<CustomLevel> Made, List<string> Notes, List<string> Errors)> ImportCoreAsync(List<string> files, string? place)
    {
        var studio = Services.Studio!;
        var biomes = ArenaBiomes();
        var made = new List<CustomLevel>(); var notes = new List<string>(); var errors = new List<string>();
        await MainWindow.Instance.RunBusy($"📥 Import de {files.Count} arène(s)…", async p =>
        {
            var bf = await Task.Run(() => studio.LoadBase());
            for (int i = 0; i < files.Count; i++)
            {
                string f = files[i], shown = ArenaImport.IsMap(f) ? Path.GetFileName(Path.GetDirectoryName(f)) ?? f : Path.GetFileName(f);
                MainWindow.Instance.SetBusyText($"📥 Arène {i + 1} sur {files.Count} : {shown}…");
                p.Report(i / (double)files.Count);
                try
                {
                    string fallback = ArenaImport.EmptiestBiome(biomes, studio.State.Levels.Where(l => l.IsArena).Select(l => l.Map!.Arena).ToList());
                    var a = await Task.Run(() => ArenaImport.Read(f, LevelsPage.ReadImage, bf, place, fallback));
                    a.Level.Name = NewArenaName(a.Level.Name);
                    await Task.Run(() => studio.LevelLibrary.Save(a.Level, a.Image));
                    // Enregistrée au fur et à mesure : un fichier illisible ne fait pas perdre les précédents.
                    studio.State.Levels.Add(a.Level.Clone()); studio.SaveState();
                    made.Add(a.Level);
                    if (a.Note != null) notes.Add($"• {a.Level.Name} : {a.Note}");
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    Services.Log($"Import d'arène ({shown}) : {ex.Message}");
                    errors.Add($"• {shown} : {(ex is NotSupportedException or FileFormatException ? "image illisible" : ex.Message)}");
                }
            }
            p.Report(1);
        }, "📥");
        Services.Log($"Import d'arènes : {made.Count} sur {files.Count}.");
        Build();
        return (made, notes, errors);
    }

    /// <summary>Mode capture : « importe-DOSSIER » importe un dossier et met en place la survie qui joue ses arènes.</summary>
    public async Task ShotAsync(string action)
    {
        if (!action.StartsWith("importe-")) return;
        var (made, notes, errors) = await ImportCoreAsync(ArenaImport.Sources(new[] { action["importe-".Length..] }), null);
        foreach (var a in made) Services.Log($"Essai import : {a.Name} -> {a.Map!.Arena}, {a.Map.WidthPx} x {a.Map.HeightPx}, sol {a.Map.FloorBottomPx}-{a.Map.FloorTopPx}");
        foreach (var n in notes.Concat(errors)) Services.Log("Essai import : " + n);
        var sv = ArenaImport.Survival("Essai import", made, ArenaBiomes(), out _); sv.ArenasOnly = true;
        Services.Studio!.State.Survivals.Add(sv.Clone()); Services.Studio.SaveState();
        Services.Log("Essai import : mise en place " + await UseAsync(sv));
        Build();
    }
}
