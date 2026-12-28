using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Sor4.Core.Levels;
using Sor4.Core.Story;
using Sor4.Core.Textures;

namespace Sor4.App.Pages;

/// <summary>
/// Retouche de l'image par une demande écrite (0.3.4) : on encadre un endroit, on écrit ce qui ne va pas ou ce qu'il faut
/// ajouter, l'IA repeint cette zone, et rien ne change tant que l'utilisateur n'a pas accepté le résultat.
/// </summary>
public sealed partial class VisualLevelEditor
{
    private readonly RgbaImage _original;
    private readonly Border _busyVeil = new() { Visibility = Visibility.Collapsed };
    private readonly TextBlock _busyText = new() { FontSize = 17, FontWeight = FontWeights.SemiBold, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap };
    private CancellationTokenSource? _work;
    private bool _retouch;
    private PxZone? _zone;
    private Point? _zoneFrom;
    private Button? _toggle;
    private readonly TextBox _request = new() { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 90, Margin = new Thickness(0, 4, 0, 8) };
    private readonly ComboBox _kind = new() { Margin = new Thickness(0, 4, 0, 8) };

    static readonly (string Label, RetouchKind? Kind)[] Kinds =
    {
        ("🪄 Selon ma phrase", null), ("🧽 Effacer ce qui gêne", RetouchKind.Remove), ("🧵 Refaire un raccord", RetouchKind.Seam),
        ("➕ Ajouter un décor", RetouchKind.Add), ("🔁 Changer un détail", RetouchKind.Change),
    };

    // La carte peut être affichée à une autre taille que celle de l'image.
    double PxX => _canvas.Width / _image.Width;
    double PxY => _canvas.Height / _image.Height;
    IReadOnlyList<int> ImageJoins() => _s.Source == NewMapSpec.SourceAi ? MapRetouch.Joins(_image.Width, _s.SectionPx) : Array.Empty<int>();

    UIElement RetouchToggle()
    {
        _toggle = Ui.Button("🪄 Retoucher l'image", (_, _) => SetRetouch(!_retouch));
        _toggle.Margin = new Thickness(8, 0, 0, 0);
        AutomationProperties.SetName(_toggle, "Retoucher l'image");
        _toggle.ToolTip = "Corriger un défaut de l'image ou y ajouter un décor, en l'écrivant.";
        foreach (var (label, kind) in Kinds) _kind.Items.Add(new ComboBoxItem { Content = label, Tag = kind });
        _kind.SelectedIndex = 0;
        AutomationProperties.SetName(_kind, "Type de retouche");
        AutomationProperties.SetName(_request, "Demande de retouche");
        return _toggle;
    }

    void BuildBusyVeil()
    {
        var stop = Ui.Button("✖️ Arrêter", (_, _) => _work?.Cancel());
        stop.HorizontalAlignment = HorizontalAlignment.Center;
        _busyText.Foreground = Ui.Res("Texte");
        var box = Ui.Stack(_busyText, new ProgressBar { IsIndeterminate = true, Height = 8, Width = 380, Margin = new Thickness(0, 14, 0, 14) }, stop);
        _busyVeil.Background = B(170, 0, 0, 0);
        _busyVeil.Child = new Border { Background = Ui.Res("Panneau"), CornerRadius = new CornerRadius(12), Padding = new Thickness(28), Child = box, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    }

    void SetRetouch(bool on)
    {
        _retouch = on; _zone = null; _zoneFrom = null;
        _toggle!.Content = on ? "↩️ Revenir au placement" : "🪄 Retoucher l'image";
        _canvas.Cursor = on ? System.Windows.Input.Cursors.Cross : System.Windows.Input.Cursors.Arrow;
        _side.Children.Clear();
        if (on) BuildRetouchSide();
        SelectStop(_selected);
    }

    void BuildRetouchSide()
    {
        UIElement Note(string t) { var m = Ui.Muted(t); m.TextWrapping = TextWrapping.Wrap; return m; }
        _side.Children.Add(Ui.Text("🪄 Retoucher l'image", 16, FontWeights.Bold));
        _side.Children.Add(Note("1. Encadrez l'endroit sur la carte avec la souris" + (ImageJoins().Count > 0 ? ", ou cliquez sur un raccord 🧵." : ".")));
        _side.Children.Add(Note("2. Écrivez votre demande :"));
        _side.Children.Add(_request);
        _side.Children.Add(Note("Exemples :\n• un personnage est présent\n• le raccord entre l'image 2 et l'image 3 est trop voyant\n• ajoute un distributeur de boissons contre le mur\n• remplace la porte rouge par une porte bleue"));
        _side.Children.Add(_kind);
        var go = Ui.Button("✨ Proposer la retouche", async (_, _) => await ProposeAsync(AskAsync), big: true);
        AutomationProperties.SetName(go, "Proposer la retouche");
        _side.Children.Add(go);
        _side.Children.Add(Note("Vous verrez l'avant et l'après : l'image ne change que si vous acceptez."));
        BuildAllSeams(Note);
        _side.Children.Add(Note("Un décor ajouté est peint : on ne peut ni le casser ni le ramasser. Pour cela, quittez la retouche et utilisez les compteurs 📦 et 🔪 de l'étape."));
    }

    /// <summary>IA qui peuvent refaire tous les raccords : Cloudflare et l'IA du PC, si elles sont réglées. Le choix habituel vient en premier.</summary>
    static List<(string Label, Sor4.Core.Ai.AiSettings Ai)> SeamAis()
    {
        var list = new List<(string, Sor4.Core.Ai.AiSettings)>(); var state = Services.Studio!.State.Ai;
        foreach (var (label, provider) in new[] { ("🆓 Cloudflare", Sor4.Core.Ai.AiSettings.Cloudflare), ("🖥️ IA de votre PC", Sor4.Core.Ai.AiSettings.Local) })
        {
            var s = state.Clone(); s.ImageProvider = provider;
            if (new Sor4.Core.Ai.AiClient(Services.Http, s, AiKeyStore.Load()).CanFollowReference) list.Add((label, s));
        }
        string usual = state.For(Sor4.Core.Ai.AiJob.Long).ImageProvider;
        return list.OrderBy(x => x.Item2.ImageProvider == usual ? 0 : 1).ToList();
    }

    /// <summary>« Refaire tous les raccords » : une seule demande pour toute la carte, avec l'IA choisie ici.</summary>
    void BuildAllSeams(Func<string, UIElement> note)
    {
        int joins = ImageJoins().Count;
        if (joins == 0) return;
        _side.Children.Add(new Border { Height = 14 });
        _side.Children.Add(Ui.Text("🧵 Tous les raccords", 16, FontWeights.Bold));
        var ais = SeamAis();
        if (ais.Count == 0) { _side.Children.Add(note("Demande Cloudflare ou l'IA de votre PC (Réglages ➜ 🤖 Intelligence artificielle).")); return; }
        _side.Children.Add(note($"Repeint les {joins + 1} images d'après la carte actuelle : un pilier couvre chaque rencontre et le sol se prolonge d'un côté à l'autre. Le décor reste le même, avec de petites différences de détail."));
        var pick = new ComboBox { Margin = new Thickness(0, 4, 0, 4) };
        foreach (var (label, ai) in ais) pick.Items.Add(new ComboBoxItem { Content = label, Tag = ai });
        AutomationProperties.SetName(pick, "IA pour tous les raccords");
        var cost = (TextBlock)note("");
        void Upd() => cost.Text = ((Sor4.Core.Ai.AiSettings)((ComboBoxItem)pick.SelectedItem).Tag).ImageProvider == Sor4.Core.Ai.AiSettings.Cloudflare
            ? $"Environ {Sor4.Core.Ai.AiClient.CloudflareRefitNeurons(joins + 1, _s.SectionPx, _image.Height):N0} neurones, sur 10 000 gratuits par jour. La carte part sur Internet."
            : "Sur votre carte graphique : rien ne part sur Internet.";
        pick.SelectionChanged += (_, _) => Upd(); pick.SelectedIndex = 0;
        _side.Children.Add(pick); _side.Children.Add(cost);
        var go = Ui.Button("🧵 Refaire tous les raccords", async (_, _) => await RefitAllAsync((Sor4.Core.Ai.AiSettings)((ComboBoxItem)pick.SelectedItem).Tag, p => Task.FromResult(WholeCompare.Ask(this, _image, p.Map))));
        AutomationProperties.SetName(go, "Refaire tous les raccords");
        _side.Children.Add(go);
    }

    /// <summary>Repeint la carte entière, la montre à côté de l'ancienne, et ne la remplace que si la réponse est « accepter ».</summary>
    async Task RefitAllAsync(Sor4.Core.Ai.AiSettings ai, Func<RetouchProposal, Task<Answer>> ask)
    {
        while (_work == null)
        {
            RetouchProposal? made = null;
            _work = new CancellationTokenSource();
            _busyText.Text = "✨ Préparation des raccords…"; _busyVeil.Visibility = Visibility.Visible;
            try
            {
                var painter = new MapPainter(new Sor4.Core.Ai.AiClient(Services.Http, ai, AiKeyStore.Load()), t => Dispatcher.Invoke(() => _busyText.Text = t), Services.Log);
                Services.Log($"Tous les raccords : {ImageJoins().Count}, avec {ai.ImageProvider}.");
                string scene = _s.Prompt ?? _s.Place ?? "", style = Services.Studio!.State.Ai.CustomImageStyle ?? "";
                var map = await painter.RefitAsync(_image, _s.SectionPx, scene, style, _image.Height - _s.FloorTopPx, ct: _work.Token);
                made = new(map, new PxZone(0, 0, map.Width, map.Height));
            }
            catch (OperationCanceledException) when (_work.IsCancellationRequested) { return; }
            catch (Exception ex)
            {
                Services.Log("Tous les raccords — échec : " + ex);
                MainWindow.ShowWarning("Les raccords n'ont pas été refaits 😕 L'image n'a pas changé.\n\n" + ex.Message);
                return;
            }
            finally { _busyVeil.Visibility = Visibility.Collapsed; _work.Dispose(); _work = null; }

            var answer = await ask(made);
            Services.Log($"Tous les raccords : {answer switch { Answer.Accept => "acceptés", Answer.Retry => "relancés", _ => "refusés" }}.");
            if (answer == Answer.Retry) continue;
            if (answer == Answer.Accept)
            {
                _undo.Push((_s.Clone(), made.Window, MapRetouch.Crop(_image, made.Window)));
                _image = made.Map; _zone = null;
                BuildPicture(); Redraw();
            }
            return;
        }
    }

    void DrawRetouch()
    {
        double H = _canvas.Height;
        var joins = ImageJoins();
        for (int i = 0; i <= joins.Count && joins.Count > 0; i++)
        {
            double from = i == 0 ? 0 : joins[i - 1];
            _overlay.Children.Add(Positioned(Label($"🖼️ Image {i + 1}", B(200, 60, 120, 255)), from * PxX + 26, 8));
            if (i == joins.Count) break;
            int join = joins[i], n = i + 1;
            _overlay.Children.Add(Positioned(new Rectangle { Width = 2, Height = H, Fill = B(150, 255, 200, 40), IsHitTestVisible = false }, join * PxX - 1, 0));
            var pick = Ui.Button($"🧵 {n}", (_, _) => PickSeam(n));
            pick.ToolTip = $"Raccord {n}, entre l'image {n} et l'image {n + 1} (place approximative). Cliquez pour le choisir.";
            pick.Margin = new Thickness(0);
            // Le bouton doit recevoir le clic avant la carte, qui commencerait un cadre.
            pick.PreviewMouseLeftButtonDown += (_, e) => { e.Handled = true; PickSeam(n); };
            AutomationProperties.SetName(pick, $"Choisir le raccord {n}");
            _overlay.Children.Add(Positioned(pick, join * PxX - 22, 34));
        }
        if (_zone is { } z)
            _overlay.Children.Add(Positioned(new Rectangle
            {
                Width = Math.Max(1, z.W * PxX), Height = Math.Max(1, z.H * PxY), Stroke = B(255, 255, 230, 90), StrokeThickness = 3,
                StrokeDashArray = new DoubleCollection { 4, 2 }, Fill = B(45, 255, 230, 90), IsHitTestVisible = false,
            }, z.X * PxX, z.Y * PxY));
    }

    void PickSeam(int n)
    {
        var joins = ImageJoins();
        if (n < 1 || n > joins.Count) return;
        _zone = MapRetouch.SeamZone(joins[n - 1], _image.Width, _image.Height);
        if (_request.Text.Trim().Length == 0) _request.Text = $"Le raccord entre l'image {n} et l'image {n + 1} est trop voyant";
        Redraw();
    }

    void ZoneStart(Point p) { _zoneFrom = p; _zone = null; Redraw(); }

    void ZoneTo(Point p)
    {
        if (_zoneFrom is not { } a) return;
        double x0 = Math.Clamp(Math.Min(a.X, p.X), 0, _canvas.Width), x1 = Math.Clamp(Math.Max(a.X, p.X), 0, _canvas.Width);
        double y0 = Math.Clamp(Math.Min(a.Y, p.Y), 0, _canvas.Height), y1 = Math.Clamp(Math.Max(a.Y, p.Y), 0, _canvas.Height);
        _zone = new PxZone((int)(x0 / PxX), (int)(y0 / PxY), (int)((x1 - x0) / PxX), (int)((y1 - y0) / PxY));
        Redraw();
    }

    void ZoneEnd(Point p)
    {
        if (_zoneFrom == null) return;
        ZoneTo(p); _zoneFrom = null;
        // Simple clic : pas de cadre. Cadre trop grand ou trop petit : ramené à une taille que l'IA sait repeindre, et montré tel quel.
        _zone = _zone is { W: > 12, H: > 12 } z ? MapRetouch.Clamp(z, _image.Width, _image.Height) : null;
        Redraw();
    }

    private enum Answer { Accept, Retry, Refuse }

    Task<Answer> AskAsync(RetouchProposal p) => Task.FromResult(RetouchCompare.Ask(this, _image, p, _request));

    /// <summary>Fait peindre la retouche, la montre, et ne l'applique que si la réponse est « accepter ».</summary>
    async Task ProposeAsync(Func<RetouchProposal, Task<Answer>> ask)
    {
        if (_work != null) return;
        for (int attempt = 0; ; attempt++)
        {
            string text = _request.Text.Trim();
            if (text.Length == 0) { MainWindow.ShowWarning("Écrivez d'abord ce qu'il faut corriger ou ajouter."); return; }
            var kind = (_kind.SelectedItem as ComboBoxItem)?.Tag as RetouchKind? ?? MapRetouch.Guess(text);
            if (_zone == null && kind == RetouchKind.Seam && MapRetouch.SeamNumber(text) is { } n) PickSeam(n);
            if (_zone is not { } zone) { MainWindow.ShowWarning("Encadrez d'abord l'endroit à retoucher sur la carte, avec la souris."); return; }

            RetouchProposal? made = null;
            _work = new CancellationTokenSource();
            _busyText.Text = "✨ Préparation de la retouche…"; _busyVeil.Visibility = Visibility.Visible;
            try
            {
                var painter = new MapPainter(AiKeyStore.Client(Sor4.Core.Ai.AiJob.Short), t => Dispatcher.Invoke(() => _busyText.Text = t), Services.Log);
                made = await painter.RetouchAsync(_image, zone, kind, text, _s.FloorTopPx, attempt, _work.Token);
            }
            catch (OperationCanceledException) when (_work.IsCancellationRequested) { return; }
            catch (Exception ex)
            {
                Services.Log("Retouche — échec : " + ex);
                MainWindow.ShowWarning("La retouche n'a pas marché 😕 L'image n'a pas changé.\n\n" + ex.Message);
                return;
            }
            finally { _busyVeil.Visibility = Visibility.Collapsed; _work.Dispose(); _work = null; }

            var answer = await ask(made);
            Services.Log($"Retouche : {answer switch { Answer.Accept => "acceptée", Answer.Retry => "relancée", _ => "refusée" }}.");
            if (answer == Answer.Retry) continue;
            if (answer == Answer.Accept)
            {
                // Seul le morceau d'avant est gardé pour l'annulation : une carte entière pèse plus de 100 Mo.
                _undo.Push((_s.Clone(), made.Window, MapRetouch.Crop(_image, made.Window)));
                _image = made.Map; _zone = null; _request.Text = "";
                BuildPicture(); Redraw();
            }
            return;
        }
    }

    void UndoRetouch(PxZone win, RgbaImage before)
    {
        // Plus aucune retouche : on reprend l'image d'origine elle-même, le niveau n'est alors pas marqué comme modifié.
        if (_undo.All(u => u.Before == null)) _image = _original;
        else MapRetouch.Restore(_image, win, before);
        BuildPicture();
    }

    /// <summary>Essai scripté : une vraie retouche refusée, puis une acceptée, puis annulée.</summary>
    async Task ShotRetouchAsync(Func<string, Task> snap, List<string> log, string dir)
    {
        SetRetouch(true);
        _scroll.ScrollToHorizontalOffset(0);
        ZoneStart(new Point(700 * PxX, 450 * PxY)); ZoneEnd(new Point(1120 * PxX, 1010 * PxY));
        _request.Text = "ajoute un distributeur de boissons rouge posé au sol contre le mur";
        await snap("retouche_1_zone");
        if (!AiKeyStore.Client(Sor4.Core.Ai.AiJob.Short).PaintsSections) { log.Add("Retouche : aucune IA prête, non essayée."); return; }
        var start = _image; int undo = _undo.Count;
        await ProposeAsync(_ => Task.FromResult(Answer.Refuse));
        log.Add("Refusée, image inchangée : " + (ReferenceEquals(start, _image) && _undo.Count == undo ? "oui" : "⚠️ NON"));
        int asked = 0;
        await ProposeAsync(p =>
        {
            RetouchCompare.Save(_image, p, _request, System.IO.Path.Combine(dir, $"retouche_2_comparaison{++asked}.png"));
            return Task.FromResult(asked == 1 ? Answer.Retry : Answer.Accept);
        });
        log.Add($"Propositions montrées : {asked} ; acceptée, image changée : " + (!ReferenceEquals(start, _image) ? "oui" : "⚠️ NON"));
        await snap("retouche_3_acceptee");
        Undo();
        log.Add("Annulée, image d'origine reprise : " + (ReferenceEquals(start, _image) ? "oui" : "⚠️ NON"));
        _request.Text = "le raccord entre l'image 1 et l'image 2 est trop voyant";
        if (ImageJoins().Count > 0)
        {
            await ProposeAsync(p => { RetouchCompare.Save(_image, p, _request, System.IO.Path.Combine(dir, "retouche_4_raccord.png")); return Task.FromResult(Answer.Refuse); });
            log.Add("Raccord 1 trouvé d'après la phrase : " + (_zone != null ? "oui" : "⚠️ NON"));
            var ais = SeamAis();
            log.Add("IA proposées pour tous les raccords : " + string.Join(", ", ais.Select(a => a.Label)));
            if (ais.FirstOrDefault(a => a.Ai.ImageProvider == Sor4.Core.Ai.AiSettings.Local).Ai is { } pc)
            {
                var old = _image; int steps = _undo.Count;
                RetouchProposal? shown = null;
                await RefitAllAsync(pc, p => { shown = p; return Task.FromResult(Answer.Accept); });
                log.Add("Tous les raccords acceptés, carte changée, même taille : " + (shown != null && !ReferenceEquals(old, _image) && old.Width == _image.Width && old.Height == _image.Height ? "oui" : "⚠️ NON"));
                if (shown != null) WholeCompare.Save(old, shown.Map, System.IO.Path.Combine(dir, "raccords_comparaison.png"));
                await snap("raccords_acceptes");
                Undo();
                log.Add("Raccords annulés, image d'avant reprise : " + (_undo.Count == steps && _image.Pixels.AsSpan().SequenceEqual(old.Pixels) ? "oui" : "⚠️ NON"));
            }
        }
        SetRetouch(false);
    }

    /// <summary>« Avant / après » de la carte entière : les deux cartes l'une sous l'autre, dans le même défilement.</summary>
    private sealed class WholeCompare : Window
    {
        private Answer _answer = Answer.Refuse;

        private WholeCompare(RgbaImage before, RgbaImage after)
        {
            Title = "SOR4 Mod Studio — Accepter ces raccords ?";
            Background = Ui.Res("Fond"); Foreground = Ui.Res("Texte"); ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Width = SystemParameters.WorkArea.Width * 0.92; Height = Math.Min(980, SystemParameters.WorkArea.Height * 0.94);
            double each = Math.Max(160, (Height - 250) / 2);
            UIElement Line(string title, RgbaImage map)
            {
                var img = new Image { Source = LevelsPage.ToBitmap(map, 9200), Height = each, Width = each * map.Width / map.Height, Stretch = Stretch.Fill, HorizontalAlignment = HorizontalAlignment.Left };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                AutomationProperties.SetName(img, title);
                return Ui.Stack(Ui.Text(title, 15, FontWeights.Bold), img, new Border { Height = 8 });
            }
            var yes = Ui.Button("✅ Accepter", (_, _) => { _answer = Answer.Accept; Close(); }, big: true);
            var again = Ui.Button("🔄 Relancer", (_, _) => { _answer = Answer.Retry; Close(); });
            var no = Ui.Button("✖️ Refuser", (_, _) => { });
            no.IsCancel = true;
            AutomationProperties.SetName(yes, "Accepter les raccords"); AutomationProperties.SetName(again, "Relancer les raccords"); AutomationProperties.SetName(no, "Refuser les raccords");
            var maps = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Visible, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = Ui.Stack(Line("Avant", before), Line("Après", after)) };
            maps.PreviewMouseWheel += (_, e) => { maps.ScrollToHorizontalOffset(maps.HorizontalOffset - e.Delta * 2); e.Handled = true; };
            var top = Ui.Stack(Ui.Text("Ces raccords vous conviennent-ils ?", 18, FontWeights.Bold), Ui.Muted("Faites défiler avec la molette. L'image ne change que si vous acceptez."));
            var foot = Ui.Row(yes, again, no);
            var root = new DockPanel { Margin = new Thickness(18) };
            DockPanel.SetDock(top, Dock.Top); DockPanel.SetDock(foot, Dock.Bottom);
            root.Children.Add(top); root.Children.Add(foot); root.Children.Add(maps);
            Content = root;
        }

        /// <summary>Capture de contrôle, sans afficher la fenêtre.</summary>
        public static void Save(RgbaImage before, RgbaImage after, string file)
        {
            var w = new WholeCompare(before, after); var root = (FrameworkElement)w.Content; w.Content = null;
            var host = new Border { Background = Ui.Res("Fond"), Child = root, Width = w.Width, Height = w.Height };
            System.Windows.Documents.TextElement.SetForeground(host, Ui.Res("Texte"));
            host.Measure(new Size(w.Width, w.Height)); host.Arrange(new Rect(0, 0, w.Width, w.Height)); host.UpdateLayout();
            var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap((int)w.Width, (int)w.Height, 96, 96, PixelFormats.Pbgra32); bmp.Render(host);
            var enc = new System.Windows.Media.Imaging.PngBitmapEncoder(); enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
            using var f = System.IO.File.Create(file); enc.Save(f);
        }

        public static Answer Ask(Window owner, RgbaImage before, RgbaImage after)
        {
            var w = new WholeCompare(before, after) { Owner = owner };
            w.ShowDialog();
            return w._answer;
        }
    }

    /// <summary>Fenêtre « avant / après » : accepter, relancer (demande modifiable) ou refuser. La fermer revient à refuser.</summary>
    private sealed class RetouchCompare : Window
    {
        private Answer _answer = Answer.Refuse;

        private RetouchCompare(RgbaImage before, RetouchProposal p, TextBox request)
        {
            Title = "SOR4 Mod Studio — Accepter la retouche ?";
            Background = Ui.Res("Fond"); Foreground = Ui.Res("Texte");
            SizeToContent = SizeToContent.WidthAndHeight; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            double maxW = Math.Min(720, (SystemParameters.WorkArea.Width - 140) / 2), maxH = Math.Min(640, SystemParameters.WorkArea.Height - 330);
            double k = Math.Min(1, Math.Min(maxW / p.Window.W, maxH / p.Window.H));
            UIElement Side(string title, RgbaImage map)
            {
                var img = new Image { Source = LevelsPage.ToBitmap(MapRetouch.Crop(map, p.Window), p.Window.W), Width = p.Window.W * k, Height = p.Window.H * k, Stretch = Stretch.Fill };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                AutomationProperties.SetName(img, title);
                var s = Ui.Stack(Ui.Text(title, 15, FontWeights.Bold), img);
                s.Margin = new Thickness(0, 0, 14, 0);
                return s;
            }
            var text = new TextBox { Text = request.Text, TextWrapping = TextWrapping.Wrap, Height = 52, Margin = new Thickness(0, 4, 0, 12) };
            AutomationProperties.SetName(text, "Demande de retouche");
            var yes = Ui.Button("✅ Accepter", (_, _) => { _answer = Answer.Accept; Close(); }, big: true);
            var again = Ui.Button("🔄 Relancer", (_, _) =>
            {
                if (text.Text.Trim().Length == 0) return;
                request.Text = text.Text; _answer = Answer.Retry; Close();
            });
            var no = Ui.Button("✖️ Refuser", (_, _) => { });
            no.IsCancel = true;
            AutomationProperties.SetName(yes, "Accepter la retouche"); AutomationProperties.SetName(again, "Relancer la retouche"); AutomationProperties.SetName(no, "Refuser la retouche");
            var root = Ui.Stack(Ui.Text("Cette retouche vous convient-elle ?", 18, FontWeights.Bold), new Border { Height = 10 },
                Ui.Row(Side("Avant", before), Side("Après", p.Map)), new Border { Height = 10 },
                Ui.Muted("Demande (modifiable avant de relancer) :"), text, Ui.Row(yes, again, no));
            root.Margin = new Thickness(18);
            Content = root;
        }

        public static Answer Ask(Window owner, RgbaImage before, RetouchProposal p, TextBox request)
        {
            var w = new RetouchCompare(before, p, request) { Owner = owner };
            w.ShowDialog();
            return w._answer;
        }

        /// <summary>Mode capture : le contenu de la fenêtre dans un fichier, sans l'afficher.</summary>
        public static void Save(RgbaImage before, RetouchProposal p, TextBox request, string file)
        {
            var w = new RetouchCompare(before, p, request);
            var root = (FrameworkElement)w.Content; w.Content = null;
            var host = new Border { Background = Ui.Res("Fond"), Child = root };
            System.Windows.Documents.TextElement.SetForeground(host, Ui.Res("Texte"));
            host.Measure(new Size(1700, 1100)); host.Arrange(new Rect(host.DesiredSize)); host.UpdateLayout();
            var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap((int)host.ActualWidth, (int)host.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(host);
            var enc = new System.Windows.Media.Imaging.PngBitmapEncoder(); enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
            using var fs = System.IO.File.Create(file);
            enc.Save(fs);
        }
    }
}
