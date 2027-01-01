using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Sor4.Core.Characters;
using Sor4.Core.Levels;
using Sor4.Core.Textures;

namespace Sor4.App.Pages;

/// <summary>Personnages créés : mise à jour de leur dessin en un clic, et aperçu animé.</summary>
public sealed partial class CharactersPage
{
    // ---------- Mise à jour en un clic ----------

    private static List<NewCharacter> OutdatedCharacters(Sor4.Core.ModStudio studio) =>
        studio.State.Characters.Where(c => PhotoSave.Outdated(studio.CharacterDir(c.Id))).ToList();

    private UIElement RenewBanner()
    {
        var old = OutdatedCharacters(Services.Studio!);
        if (old.Count == 0) return new StackPanel();
        string who = string.Join(", ", old.Select(c => c.Name));
        return Ui.Stack(Ui.Text(old.Count == 1 ? $"✨ Le dessin de {who} peut être amélioré" : $"✨ Le dessin de {old.Count} personnages peut être amélioré : {who}", 15, FontWeights.SemiBold),
            Ui.Muted("Le logiciel dessine mieux les personnages qu'au moment de leur création. Leurs têtes, leurs couleurs et leurs réglages restent les mêmes ; la photo n'est pas nécessaire."),
            Ui.Row(Ui.Button(old.Count == 1 ? "🔄 Mettre à jour ce personnage" : "🔄 Mettre à jour mes personnages", async (_, _) => await RenewAllAsync(), big: true)));
    }

    /// <summary>Refait les personnages dessinés par une version plus ancienne. Rien n'est remplacé tant que tous ne sont pas prêts.</summary>
    private async Task RenewAllAsync()
    {
        var studio = Services.Studio; if (studio == null) return;
        var old = OutdatedCharacters(studio); if (old.Count == 0) return;
        if (_draft.Edited != null) EndColorEdit();   // ses images vont être remplacées
        var renewed = new Dictionary<string, NewCharacter>(); var doubts = new System.Collections.Concurrent.ConcurrentBag<Doubt>();
        bool ok = await MainWindow.Instance.RunBusy("Mise à jour des personnages…", p => Task.Run(() =>
        {
            try
            {
                for (int i = 0; i < old.Count; i++)
                {
                    int n = i; var from = old[i];
                    MainWindow.Instance.Dispatcher.Invoke(() => MainWindow.Instance.SetBusyText($"🔄 {from.Name} ({n + 1} sur {old.Count})… ses images sont repeintes une à une"));
                    var save = PhotoSave.Read(studio.CharacterDir(from.Id));
                    var c = from.Clone(); c.Id = "p" + Guid.NewGuid().ToString("N")[..10];
                    renewed[from.Id] = c;
                    PreparePhotoCharacter(studio, c, new PhotoDraft { Body = PhotoBody.ByOutfit(c.Outfit), Colors = save.Colors, Heads = new(save.Heads) }, new Part01(p, n, old.Count), doubts);
                }
                studio.ReplaceCharacters(renewed);
            }
            catch
            {
                // Les anciens restent en place : on n'efface que ce qui venait d'être préparé et ne sert à personne.
                foreach (var c in renewed.Values.Where(c => studio.State.Characters.Concat(studio.State.Settings.Characters).All(x => x.Id != c.Id)))
                    try { if (Directory.Exists(studio.CharacterDir(c.Id))) Directory.Delete(studio.CharacterDir(c.Id), true); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* dossier occupé : sans conséquence */ }
                throw;
            }
        }), "🔄");
        if (!ok) return;
        Services.Log($"Personnages mis à jour : {renewed.Count}, images à vérifier : {doubts.Count}.");
        string who = string.Join(", ", old.Select(c => c.Name));
        MainWindow.Instance.SetStatus($"{who} : dessin mis à jour ✨");
        string done = old.Count == 1 ? $"« {who} » est à jour ✨" : $"{old.Count} personnages sont à jour ✨\n\n{who}";
        if (MainWindow.ShotDir != null) ShotDoubts(doubts);
        else if (doubts.IsEmpty) MainWindow.ShowInfo(done);
        else ThemedDialog.Show(done + $"\n\n🔎 {doubts.Count} image(s) à vérifier. Ce qui paraît anormal est entouré ; ce contrôle peut se tromper.", DialogKind.Info, extra: DoubtGallery(doubts));
        Refresh();
    }

    /// <summary>Avancement d'un personnage parmi plusieurs.</summary>
    private sealed class Part01(IProgress<double> all, int index, int count) : IProgress<double> { public void Report(double v) => all.Report((index + v) / count); }

    // ---------- Aperçu animé ----------

    private void PreviewCreated(NewCharacter c) { var studio = Services.Studio!; PreviewWindow.Open(c.Name, () => CreatedPreview(studio, c), null); }

    private static CharacterPreview CreatedPreview(Sor4.Core.ModStudio studio, NewCharacter c)
    {
        string dir = studio.CharacterDir(c.Id);
        return new CharacterPreview(studio.LoadBase(), c.Source, c.Outfit, t =>
        {
            string file = NewCharacterBuilder.ImageFile(dir, t);
            return File.Exists(file) ? TextureCodec.DecodePng(File.ReadAllBytes(file)) : null;
        });
    }

    /// <summary>Personnage pas encore enregistré : ses images sont peintes au fur et à mesure, avec les couleurs du moment.</summary>
    private void PreviewDraft()
    {
        var studio = Services.Studio; var d = _draft;
        if (studio == null || d.Heads.Count < PhotoHeads.Order.Count || !_sources.TryGetValue(d.Body.Outfit, out var source)) return;
        var painter = Painter(d); var game = new GameTextures(studio.Game.DataDir);
        PreviewWindow.Open(d.Name.Trim().Length == 0 ? "Votre personnage" : d.Name.Trim(), () => new CharacterPreview(studio.LoadBase(), source.Character, d.Body.Outfit, t =>
        {
            RgbaImage? img; lock (game) img = game.Texture(t);
            return img == null ? null : painter.Paint(t, TextureCodec.Unpremultiply(img));
        }), game);
    }

    /// <summary>Le personnage joue ses mouvements en boucle, à la vitesse du jeu ou au ralenti.</summary>
    private sealed class PreviewWindow : Window
    {
        private const double Area = 460, Speed = AnimatedSprites.FramesPerSecond;
        private readonly Func<CharacterPreview> _open;
        private readonly Image _image = new() { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        private readonly TextBlock _state = Ui.Muted("Lecture des images… ⏳");
        private readonly WrapPanel _moves = new() { Width = 250 };
        private readonly CheckBox _slow = new() { Content = "🐢 Au ralenti", FontSize = 14, Foreground = Brushes.White, Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
        private readonly Button _pause;
        private readonly Stopwatch _clock = new();
        private readonly CancellationTokenSource _end = new();
        private Task _work = Task.CompletedTask;
        private CharacterPreview? _preview;
        private IReadOnlyList<BitmapSource> _images = Array.Empty<BitmapSource>();
        private IReadOnlyList<int> _order = Array.Empty<int>();
        private double _at; private int _turn; private bool _paused;

        private PreviewWindow(string name, Func<CharacterPreview> open)
        {
            _open = open;
            Title = $"SOR4 Mod Studio — {name} en mouvement"; Background = Ui.Res("Fond"); Foreground = Ui.Res("Texte");
            SizeToContent = SizeToContent.WidthAndHeight; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; WindowStartupLocation = WindowStartupLocation.CenterOwner;
            RenderOptions.SetBitmapScalingMode(_image, BitmapScalingMode.HighQuality); AutomationProperties.SetName(_image, "Personnage en mouvement");
            AutomationProperties.SetName(_slow, "Au ralenti");
            _pause = Ui.Button("⏸️ Pause", (_, _) => SetPaused(!_paused));
            var back = Ui.Button("◀️", (_, _) => Step(-1)); back.ToolTip = "Image précédente"; AutomationProperties.SetName(back, "Image précédente");
            var next = Ui.Button("▶️", (_, _) => Step(1)); next.ToolTip = "Image suivante"; AutomationProperties.SetName(next, "Image suivante");
            var stage = new Border { Width = 700, Height = Area + 20, CornerRadius = new CornerRadius(12), Background = new SolidColorBrush(Color.FromRgb(86, 88, 108)), Child = _image, Padding = new Thickness(10) };
            var show = Ui.Stack(stage, new Border { Height = 10 }, Ui.Row(_pause, back, next, _slow), _state); show.Width = 700;
            var pick = Ui.Stack(Ui.Text("Mouvements", 16, FontWeights.Bold), _moves); pick.Margin = new Thickness(18, 0, 0, 0);
            var root = Ui.Stack(Ui.Text($"🎬 {name}", 20, FontWeights.Bold), new Border { Height = 10 }, new StackPanel { Orientation = Orientation.Horizontal, Children = { show, pick } });
            root.Margin = new Thickness(18); Content = root;
            CompositionTarget.Rendering += Tick;
            Closed += (_, _) => { CompositionTarget.Rendering -= Tick; _turn++; _end.Cancel(); };
        }

        public static void Open(string name, Func<CharacterPreview> open, IDisposable? files)
        {
            var w = new PreviewWindow(name, open) { Owner = MainWindow.Instance };
            w.Loaded += async (_, _) => await w.StartAsync();
            w.ShowDialog();
            w._work.Wait();   // arrêt demandé à la fermeture : les fichiers du jeu sont rendus avant de continuer
            files?.Dispose();
        }

        private async Task StartAsync()
        {
            try { var opening = Task.Run(_open); _work = opening.ContinueWith(_ => { }, TaskScheduler.Default); _preview = await opening; }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { Fail(ex); return; }
            foreach (var m in _preview.Moves)
            {
                var it = m; var b = Ui.Button(m.Label, async (_, _) => await PlayAsync(it)); b.Width = 240; b.HorizontalContentAlignment = HorizontalAlignment.Left;
                AutomationProperties.SetName(b, m.Label[(m.Label.IndexOf(' ') + 1)..]); _moves.Children.Add(b);
            }
            if (_preview.Moves.Count > 0) await PlayAsync(_preview.Moves[Math.Min(1, _preview.Moves.Count - 1)]); else _state.Text = "Aucun mouvement lisible pour ce personnage.";
        }

        private async Task PlayAsync(PreviewMove move)
        {
            int turn = ++_turn; var before = _work;
            _state.Text = $"{move.Label} : préparation… ⏳";
            var p = new Progress<double>(v => { if (turn == _turn) _state.Text = $"{move.Label} : préparation… {v * 100:0} %"; });
            var work = Task.Run(async () =>
            {
                await before;
                if (turn != _turn) return default((IReadOnlyList<BitmapSource> Images, PreviewClip Clip)?);
                var clip = _preview!.Draw(move, 0.8, _end.Token, p);
                return (clip.Images.Select(ToBitmap).ToList(), clip);
            });
            _work = work.ContinueWith(_ => { }, TaskScheduler.Default);
            try
            {
                if (await work is not { } made || turn != _turn) return;
                _images = made.Images; _order = made.Clip.Order; _at = 0; SetPaused(false);
                _turn++;   // les derniers avancements arrivés en retard n'écrasent pas ce texte
                _state.Text = $"{move.Label} : {_order.Count / Speed:0.0} s, en boucle. Le personnage reste sur place ; dans le jeu, il avance.";
            }
            catch (OperationCanceledException) { /* fenêtre fermée */ }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or AggregateException) { if (turn == _turn) Fail(ex); }
        }

        private void Fail(Exception ex) { Services.Log("Aperçu animé : " + ex); _state.Text = "Ce mouvement ne peut pas être affiché 😕 Ses images sont peut-être absentes : recréez le personnage."; }

        private void SetPaused(bool on) { _paused = on; _pause.Content = on ? "⏯️ Reprendre" : "⏸️ Pause"; _clock.Restart(); ShowFrame(); }

        /// <summary>Image suivante ou précédente vraiment différente.</summary>
        private void Step(int way)
        {
            if (_order.Count == 0) return;
            SetPaused(true); int now = _order[(int)_at];
            for (int i = 0; i < _order.Count; i++) { _at = ((int)_at + way + _order.Count) % _order.Count; if (_order[(int)_at] != now) break; }
            ShowFrame();
        }

        private void Tick(object? sender, EventArgs e)
        {
            if (_order.Count == 0 || _paused) return;
            double s = _clock.Elapsed.TotalSeconds; _clock.Restart();
            _at = (_at + s * Speed * (_slow.IsChecked == true ? 0.25 : 1)) % _order.Count; ShowFrame();
        }

        private void ShowFrame()
        {
            if (_order.Count == 0) return;
            var img = _images[_order[Math.Min((int)_at, _order.Count - 1)]];
            if (!ReferenceEquals(_image.Source, img)) _image.Source = img;
        }

        /// <summary>Mode capture : la fenêtre au milieu de chaque mouvement, sans l'afficher.</summary>
        public static async Task SaveAsync(string name, Func<CharacterPreview> open, string dir)
        {
            var w = new PreviewWindow(name, open); CompositionTarget.Rendering -= w.Tick;
            var root = (FrameworkElement)w.Content; w.Content = null;
            var host = new Border { Background = Ui.Res("Fond"), Child = root }; System.Windows.Documents.TextElement.SetForeground(host, Ui.Res("Texte"));
            var watch = Stopwatch.StartNew(); await w.StartAsync(); int n = 0;
            foreach (var m in w._preview?.Moves ?? Array.Empty<PreviewMove>())
            {
                watch.Restart(); await w.PlayAsync(m); Services.Log($"Aperçu animé, {m.Label} : {w._order.Count} instants, {w._images.Count} images, {watch.ElapsedMilliseconds} ms.");
                w._at = w._order.Count / 2; w.ShowFrame();
                host.Measure(new Size(1200, 900)); host.Arrange(new Rect(host.DesiredSize)); host.UpdateLayout();
                var rtb = new RenderTargetBitmap((int)host.ActualWidth, (int)host.ActualHeight, 96, 96, PixelFormats.Pbgra32); rtb.Render(host);
                var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb)); using var fs = File.Create(Path.Combine(dir, $"apercu_{n++:00}.png")); enc.Save(fs);
            }
            w.Close();
        }
    }

    public async Task ShotAsync(string action)
    {
        while (_newFrom == null) await Task.Delay(200);
        var studio = Services.Studio!;
        if (action == "controle") { ShotDamaged(); return; }
        if (action == "partage") { await ShareBox.ShotAsync(studio); return; }
        if (action == "partage-survie") { await ShareBox.ShotSurvivalAsync(studio); return; }
        if (action.StartsWith("couleurs-")) { await ShotColorsAsync(studio, action["couleurs-".Length..]); return; }
        if (action == "maj")
        {
            var before = studio.State.Characters.Select(c => (c.Id, c.Name)).ToList(); var game = studio.State.Settings.Characters.Select(c => c.Name).ToList();
            await RenewAllAsync();
            Services.Log($"Essai mise à jour : avant {string.Join(", ", before)} ; après {string.Join(", ", studio.State.Characters.Select(c => (c.Id, c.Name)))} ; dans le jeu avant [{string.Join(", ", game)}], après [{string.Join(", ", studio.State.Settings.Characters.Select(c => c.Name))}] ; " +
                $"restent à refaire : {OutdatedCharacters(studio).Count} ; anciens dossiers effacés : {before.Count(b => !Directory.Exists(studio.CharacterDir(b.Id)))}.");
        }
        else if (action.StartsWith("apercu-") && int.TryParse(action["apercu-".Length..], out int i) && i < studio.State.Characters.Count)
        { var c = studio.State.Characters[i]; await PreviewWindow.SaveAsync(c.Name, () => CreatedPreview(studio, c), MainWindow.ShotDir!); }
    }

    /// <summary>Essai du bouton « Modifier les couleurs » : créer, rouvrir, changer, rouvrir, supprimer. <paramref name="folder"/> : fin du dossier de la tenue.</summary>
    private async Task ShotColorsAsync(Sor4.Core.ModStudio studio, string folder)
    {
        const string name = "Essai couleurs";
        NewCharacter? Made() => studio.State.Characters.FirstOrDefault(c => c.Name == name);
        string Parts() => string.Join(", ", _parts.Select(p => $"{p.Zone.Model?.Parts[p.Zone.Part].Key ?? "zone"} {ColorMath.ToHex(p.Color)}"));
        if (Made() != null) { Services.Log("Essai couleurs : un personnage de ce nom existe déjà, rien n'est fait."); return; }
        try
        {
            var outfit = _outfits.First(o => o.Folder.EndsWith("/" + folder));
            _character!.SelectedItem = outfit.Character;
            foreach (ComboBoxItem item in _target!.Items) if (item.Tag is Outfit o && o.Folder == outfit.Folder) { _target.SelectedItem = item; break; }
            await LoadPreviewAsync();
            foreach (var (zone, hue) in _zones.Where(z => z.Pixels > 0).Take(2).Zip(new[] { 120.0, 280.0 })) _parts.Add(new Part { Zone = zone.Rule, Color = new Hsv(hue, .7, .7) });
            UpdateAfter(); _newName!.Text = name; string chosen = Parts();
            await CreateCharacterAsync(); await _building;
            await RecolorCreatedAsync(Made()!); string first = Parts();
            _parts[0].Color = new Hsv(30, .8, .8); UpdateAfter(); string changed = Parts();
            await CreateCharacterAsync(); await _building;
            await RecolorCreatedAsync(Made()!); string second = Parts();
            Services.Log($"Essai couleurs {folder} : choisies [{chosen}] ; rouvertes [{first}] ; changées [{changed}] ; rouvertes [{second}] ; " +
                         (chosen.Length > 0 && chosen == first && changed == second && changed != chosen ? "RÉUSSI" : "ÉCHEC"));
        }
        finally { if (Made() is { } c) await Task.Run(() => studio.DeleteCharacter(c.Id)); }
    }
}
