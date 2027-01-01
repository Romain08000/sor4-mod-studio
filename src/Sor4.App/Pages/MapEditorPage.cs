using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Sor4.Core.Levels;
using Sor4.Core.Textures;

namespace Sor4.App.Pages;

/// <summary>Éditeur de carte : toutes les cartes créées (niveaux et arènes), ouvertes directement sur leur image (1.6.0).</summary>
public sealed class MapEditorPage : UserControl, IRefreshable
{
    private readonly StackPanel _root = new();
    private static readonly Dictionary<string, BitmapSource> Thumbs = new();
    private int _turn;

    public MapEditorPage() { Content = Ui.Scroll(_root); }

    public void Refresh()
    {
        int turn = ++_turn;
        _root.Children.Clear();
        _root.Children.Add(Ui.Title("🗺️ Éditeur de carte"));
        if (Services.Studio is not { } studio) { _root.Children.Add(Ui.Empty("🎮", "Indiquez d'abord le dossier du jeu dans l'Accueil.")); return; }
        _root.Children.Add(Ui.Muted("Choisissez une carte : elle s'ouvre en grand, et chaque objet, piège, élément du jeu ou événement se place, se règle et se retire à la souris."));
        var wait = new List<(Image Img, string File)>();
        var maps = studio.State.Levels.Where(l => l.Map != null).ToList();
        void Section(string title, List<CustomLevel> list, string emoji, string empty, string create, string page, Brush accent)
        {
            var wrap = new WrapPanel();
            foreach (var lv in list) wrap.Children.Add(MapCard(lv, wait));
            _root.Children.Add(Ui.Card(Ui.Stack(Ui.Sub($"{title} ({list.Count})"), list.Count == 0 ? Ui.Empty(emoji, empty) : wrap,
                Ui.Row(Ui.Button(create, (_, _) => MainWindow.Instance.Navigate(page)))), accent));
        }
        Section("🛠️ Mes niveaux", maps.Where(l => !l.IsArena).ToList(), "🛠️", "Pas encore de niveau. Créez-en un, puis revenez le peaufiner ici !", "➕ Créer un niveau", "niveaux", Ui.Res("Orange"));
        Section("🏟️ Mes arènes de Survie", maps.Where(l => l.IsArena).ToList(), "🏟️", "Pas encore d'arène. Créez-en une, puis revenez la peaufiner ici !", "➕ Créer une arène", "survie", Ui.Res("Violet"));
        _ = LoadThumbsAsync(wait, turn);
    }

    private UIElement MapCard(CustomLevel lv, List<(Image, string)> wait)
    {
        var img = new Image { Height = 130, Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center };
        wait.Add((img, Services.Studio!.LevelImagePath(lv.Id)));
        var frame = new Border { Width = 300, Height = 130, ClipToBounds = true, Child = img, Cursor = Cursors.Hand, Background = Ui.Res("Panneau"), ToolTip = "Ouvrir cette carte" };
        frame.MouseLeftButtonUp += async (_, _) => await EditAsync(lv.Id);
        var name = Ui.Text(lv.Name, 14, FontWeights.SemiBold); name.TextTrimming = TextTrimming.CharacterEllipsis; name.ToolTip = lv.Name;
        var m = lv.Map!;
        var edit = Ui.Button("✏️ Ouvrir", async (_, _) => await EditAsync(lv.Id));
        AutomationProperties.SetName(edit, "Ouvrir la carte " + lv.Name);
        var play = Ui.Button("▶️ Essayer", async (_, _) =>
        {
            if (lv.IsArena) await SurvivalPage.ArenaSavedAsync(lv, true); else await LevelsPage.PlayLevelAsync(lv.Id);
        });
        AutomationProperties.SetName(play, "Essayer la carte " + lv.Name);
        var box = Ui.Stack(frame, name, Ui.Muted(lv.IsArena ? $"🔪 {m.Stops.Sum(s => s.GroundItems)} objet(s) au sol" : $"⚔️ {m.Stops.Count} étape(s) · 👥 {m.Stops.Sum(s => s.Total)} ennemis"), Ui.Row(edit, play));
        box.Width = 300; box.Margin = new Thickness(0, 6, 18, 12);
        return box;
    }

    private async Task LoadThumbsAsync(List<(Image Img, string File)> wait, int turn)
    {
        foreach (var (img, file) in wait)
        {
            if (turn != _turn) return;
            try
            {
                if (!File.Exists(file)) continue;
                string key = file + File.GetLastWriteTimeUtc(file).Ticks;
                if (!Thumbs.TryGetValue(key, out var bmp))
                    Thumbs[key] = bmp = await Task.Run(() =>
                    {
                        var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelHeight = 260;
                        b.CreateOptions = BitmapCreateOptions.IgnoreImageCache; b.UriSource = new Uri(file); b.EndInit(); b.Freeze();
                        return (BitmapSource)b;
                    });
                img.Source = bmp;
            }
            catch (Exception ex) when (ex is IOException or NotSupportedException or UnauthorizedAccessException) { Services.Log("Vignette de carte : " + ex.Message); }
        }
    }

    private async Task EditAsync(string id)
    {
        var studio = Services.Studio!;
        var lv = studio.State.Levels.FirstOrDefault(l => l.Id == id)?.Clone();
        if (lv?.Map is not { } spec) return;
        if (!MainWindow.Instance.ReleaseMap(lv.Id))
        { MainWindow.ShowWarning($"« {lv.Name} » est déjà ouverte dans la page {(lv.IsArena ? "Survie" : "Niveaux")} : enregistrez-la ou fermez-la d'abord là-bas."); return; }
        RgbaImage? image = null; var kinds = new List<EnemyKind>();
        string file = studio.LevelImagePath(lv.Id);
        bool ok = await MainWindow.Instance.RunBusy("Ouverture de la carte…", _ => Task.Run(() =>
        {
            if (spec.Source == NewMapSpec.SourceDrawn) image = MapImage.Generate(spec.WidthPx, spec.HeightPx, spec.FloorBottomPx, spec.FloorTopPx);
            else if (File.Exists(file)) image = LevelsPage.ReadImage(file);
            if (!lv.IsArena) kinds = studio.ReadLevelCatalog().Enemies;
        }), "🗺️");
        if (!ok) return;
        if (image == null) { MainWindow.ShowWarning($"L'image de « {lv.Name} » est introuvable :\n{file}"); return; }
        string Label(string p) => LevelBuilder.Bosses.Where(b => b.Path == p).Select(b => "👑 " + b.Label).FirstOrDefault()
            ?? kinds.FirstOrDefault(k => k.Path == p)?.Label ?? p[(p.LastIndexOf('/') + 1)..];
        var known = kinds.Select(k => k.Path).Concat(LevelBuilder.Bosses.Select(b => b.Path)).ToHashSet();
        while (true)
        {
            var edited = image;
            if (!VisualLevelEditor.Open(spec, ref edited, Label, "Éditeur de carte : " + lv.Name, kinds)) return;
            if (!ReferenceEquals(edited, image) && spec.Source == NewMapSpec.SourceDrawn) { spec.Source = NewMapSpec.SourceImage; spec.GameArt = false; }
            image = edited;
            if (spec.Source == NewMapSpec.SourceDrawn) image = MapImage.Generate(spec.WidthPx, spec.HeightPx, spec.FloorBottomPx, spec.FloorTopPx);   // le sol a pu bouger
            try
            {
                if (lv.IsArena) NewMapBuilder.ValidateArena(spec); else { NewMapBuilder.Arrange(spec); NewMapBuilder.Validate(spec, known.Contains); }
                break;
            }
            catch (InvalidDataException ex) { MainWindow.ShowWarning(ex.Message + "\n\nLa carte se rouvre avec vos changements."); }
        }
        var final = image;
        if (!await MainWindow.Instance.RunBusy("Enregistrement de la carte…", _ => Task.Run(() => studio.LevelLibrary.Save(lv, final)), "💾")) return;
        int i = studio.State.Levels.FindIndex(l => l.Id == lv.Id);
        if (i >= 0) studio.State.Levels[i] = lv.Clone(); else studio.State.Levels.Add(lv.Clone());
        studio.SaveState();
        MainWindow.Instance.SetStatus($"« {lv.Name} » enregistrée 💾");
        if (lv.IsArena) await SurvivalPage.ArenaSavedAsync(lv, false); else await LevelsPage.UpdatePlayedAsync(lv);
        Refresh();
    }
}
