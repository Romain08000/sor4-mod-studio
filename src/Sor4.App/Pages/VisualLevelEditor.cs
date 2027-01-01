using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Sor4.Core.Levels;
using Sor4.Core.Story;
using Sor4.Core.Textures;

namespace Sor4.App.Pages;

/// <summary>
/// Éditeur visuel d'un niveau (0.3.3) : la carte en grand, et tout ce que le jeu y placera, à sa vraie place.
/// On fait glisser les zones de combat, la bande du sol, les objets cassables, les objets au sol, les pièges et les flammes ;
/// un double-clic ajoute une étape. Le travail se fait sur une copie : « Valider » la reporte dans le niveau, « Annuler » l'oublie.
/// </summary>
public sealed partial class VisualLevelEditor : Window
{
    private readonly NewMapSpec _target;
    private NewMapSpec _s;
    private RgbaImage _image;
    private readonly Func<string, string> _label;
    private readonly Stack<(NewMapSpec Spec, PxZone Window, RgbaImage? Before)> _undo = new();
    private readonly Canvas _canvas = new() { ClipToBounds = true };
    private readonly Canvas _overlay = new();
    private readonly Image _picture = new() { Stretch = Stretch.Fill };
    private readonly ScrollViewer _scroll;
    private readonly StackPanel _side = new() { Width = 300, Margin = new Thickness(12, 0, 0, 0) };
    private readonly TextBlock _status;
    private readonly ComboBox _lightKind = new() { Width = 220 };
    private readonly CheckBox _support = new() { Content = "🖌️ Dessiner le support", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 8, 0) };
    private double _z;
    private int _selected = -1;
    private bool _validated;
    private readonly Button _ok;

    // Glisser-déposer en cours.
    private enum DragKind { None, Stop, FloorTop, FloorBottom, Crate, Ground, Trap, Light, Event, Prop }
    private DragKind _drag;
    private int _dragStop, _dragIndex;
    private MapLight? _dragLight;
    private FrameworkElement? _dragEl;
    private Point _dragStart;
    private double _grab;
    private bool _dragMoved;

    public static bool Open(NewMapSpec spec, ref RgbaImage image, Func<string, string> label, string? title = null, IReadOnlyList<EnemyKind>? kinds = null)
    {
        var w = new VisualLevelEditor(spec, image, label) { _kinds = kinds }; w.SelectStop(w._selected);
        if (title != null) { w.Title = "SOR4 Mod Studio — " + title; w._ok.Content = "💾 Enregistrer"; }
        w.ShowDialog();
        if (w._validated) image = w._image;
        return w._validated;
    }

    /// <summary>
    /// Mode capture : la fenêtre n'est pas affichée ; son contenu est mis en page à 1 400 x 900 et photographié avant et après
    /// des actions qui passent par les mêmes méthodes que la souris. Le niveau reçu est une copie : rien n'est enregistré.
    /// </summary>
    internal static async Task ShotAsync(NewMapSpec spec, RgbaImage image, Func<string, string> label, string dir)
    {
        var w = new VisualLevelEditor(spec, image, label);
        var root = (FrameworkElement)w.Content; w.Content = null;
        var host = new Border { Background = Ui.Res("Fond"), Child = root, Width = 1400, Height = 900 };
        System.Windows.Documents.TextElement.SetForeground(host, Ui.Res("Texte"));
        System.Windows.Documents.TextElement.SetFontFamily(host, w.FontFamily);
        async Task Snap(string name)
        {
            await w.RealSizeReadyAsync();
            for (int k = 0; k < 4; k++) { host.Measure(new Size(1400, 900)); host.Arrange(new Rect(0, 0, 1400, 900)); host.UpdateLayout(); await Task.Delay(150); }
            var rtb = new RenderTargetBitmap(1400, 900, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(host);
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb));
            using var fs = System.IO.File.Create(System.IO.Path.Combine(dir, name + ".png"));
            enc.Save(fs);
        }
        var log = new List<string> { $"Étapes au départ : {w._s.Stops.Count} ; positions {string.Join(", ", w._s.Stops.Select(s => s.Position.ToString("0.###")))}" };
        await Snap("visuel_1_ouverture");
        void Drag(DragKind kind, int a, int b, Point from, Point to)
        {
            var el = w._overlay.Children.OfType<FrameworkElement>().FirstOrDefault(x => TagOf(x) is { } t && t == (kind, a, b));
            if (el == null) { log.Add($"⚠️ poignée introuvable : {kind} {a} {b}"); return; }
            w.Grab((kind, a, b), el, from); w.DragTo(new Point((from.X + to.X) / 2, (from.Y + to.Y) / 2)); w.DragTo(to); w.Drop(to);
        }
        double Left(int i) => NewMapBuilder.StopX(w._s, w._s.Stops[i]);
        // Étape 1 tirée très loin à droite : elle doit s'arrêter avant l'étape 2.
        double l0 = Left(0);
        var (lo, hi) = w.StopLimits(0);
        Drag(DragKind.Stop, 0, 0, new Point(w.ToCanvasX(l0) + 20, 40), new Point(w.ToCanvasX(l0) + 5000, 40));
        log.Add($"Étape 1 : {l0:0.00} ➜ {Left(0):0.00} (permis {lo:0.00} à {hi:0.00})");
        var st = w._s.Stops[0];
        // Premier objet cassable tiré en haut à droite, hors de la zone : ramené dedans, les autres ne bougent pas.
        var c0 = NewMapBuilder.CratePlaces(w._s, st).ToList();
        if (c0.Count > 0)
        {
            Drag(DragKind.Crate, 0, 0, new Point(w.ToCanvasX(c0[0].X), w.ToCanvasY(c0[0].Y)), new Point(w.ToCanvasX(c0[0].X + 100), 0));
            var c1 = NewMapBuilder.CratePlaces(w._s, st).ToList();
            log.Add($"Objet cassable 1 : ({c0[0].X:0.00} ; {c0[0].Y:0.00}) ➜ ({c1[0].X:0.00} ; {c1[0].Y:0.00}), zone {Left(0):0.00} à {Left(0) + NewMapBuilder.ArenaWidth:0.00}");
            log.Add("Autres objets inchangés : " + (c0.Skip(1).Zip(c1.Skip(1)).All(q => Math.Abs(q.First.X - q.Second.X) < 0.01 && Math.Abs(q.First.Y - q.Second.Y) < 0.01) ? "oui" : "⚠️ NON"));
        }
        // Haut du sol monté de 100 px, puis annulé.
        int f0 = w._s.FloorTopPx; double fy = w.FloorCanvasY(f0);
        Drag(DragKind.FloorTop, 0, 0, new Point(50, fy), new Point(50, fy - 100 * w._z));
        int f1 = w._s.FloorTopPx; w.Undo();
        log.Add($"Haut du sol : {f0} ➜ {f1} px, après annulation {w._s.FloorTopPx} px");
        st = w._s.Stops[0];
        // Suppression de l'étape 3 pour faire de la place, puis ajout au même endroit et second ajout refusé.
        if (w._s.Stops.Count > 3)
        {
            double at = Left(2); w.Snapshot(); w._s.Stops.RemoveAt(2);
            log.Add("Ajout à la place libérée : " + (w.TryAddStop(at, null) ?? "ajoutée"));
            log.Add("Second ajout au même endroit : " + (w.TryAddStop(at, null) ?? "⚠️ ajoutée"));
        }
        w._s.Lights.Add(new MapLight { Kind = MapEffects.LightKinds[0].Key, XPx = (int)((Left(0) - NewMapBuilder.Left) * NewMapBuilder.PxPerUnit) + 300, YPx = w._s.HeightPx - 600 });
        w.SelectStop(0);
        var l = w._s.Lights[^1]; int li = w._s.Lights.Count - 1; int lx = l.XPx;
        Drag(DragKind.Light, li, 0, new Point(l.XPx * w._z, 100), new Point((l.XPx + 200) * w._z, 100));
        log.Add($"Flamme : x {lx} ➜ {w._s.Lights[li].XPx} px");
        double sx = w.ToCanvasX(NewMapBuilder.StopX(w._s, st)) - 200;
        await Snap("visuel_2_apres");
        w._scroll.ScrollToHorizontalOffset(Math.Max(0, sx));
        await Snap("visuel_3_etape1");
        log.Add($"Étapes à la fin : {w._s.Stops.Count} ; positions {string.Join(", ", w._s.Stops.Select(s => s.Position.ToString("0.###")))}");
        var bad = w._s.Stops.Select(s => NewMapBuilder.StopX(w._s, s)).OrderBy(x => x).Zip(w._s.Stops.Select(s => NewMapBuilder.StopX(w._s, s)).OrderBy(x => x).Skip(1), (a, b) => b - a).Where(d => d < NewMapBuilder.ArenaWidth + 2).ToList();
        log.Add(bad.Count == 0 ? "Aucune zone ne chevauche sa voisine." : $"⚠️ {bad.Count} zone(s) trop proches");
        // Élément à ajouter, sous la souris dans la zone de combat, puis les mêmes éléments en icônes.
        w._lightKind.SelectedItem = w._lightKind.Items.Cast<ComboBoxItem>().Last(i => i.Tag is string t && t.StartsWith(PropTag));
        var under = new Point(w.ToCanvasX(Left(0) + 5), w.ToCanvasY(NewMapBuilder.CratePlaces(w._s, w._s.Stops[0]).Select(c => c.Y).DefaultIfEmpty(NewMapBuilder.Bottom + 2).First()));
        w.ShowGhost(under); await w.RealSizeReadyAsync(); w.ShowGhost(under);
        log.Add("Élément montré sous la souris : " + (w._ghost != null ? "oui" : "⚠️ NON"));
        await Snap("visuel_4_ajout");
        w._lightKind.SelectedIndex = 0; w._real.IsChecked = false;
        await Snap("visuel_5_icones");
        w._real.IsChecked = true;
        // Tous les éléments à la fois, dans la zone de l'étape 2, puis retirés.
        w.Snapshot(); int kn = 0;
        foreach (var k in MapProps.All.Where(k => w._s.Arena == null || k.Arena))
            if (w.TryAddProp(k.Key, Left(1) + 1.5 + kn++ * 2.4, w.ToGameY(w.FloorCanvasY((w._s.FloorBottomPx + w._s.FloorTopPx) / 2))) is { } no) log.Add($"{k.Key} : {no}");
        kn = 0;
        foreach (var k in MapEffects.LightKinds) w._s.Lights.Add(new MapLight { Kind = k.Key, Support = true, XPx = (int)((Left(1) - NewMapBuilder.Left + 1.5 + kn++ * 2.4) * NewMapBuilder.PxPerUnit), YPx = w._s.FloorTopPx + 350 });
        w.Redraw(); w._scroll.ScrollToHorizontalOffset(Math.Max(0, w.ToCanvasX(Left(1)) - 60));
        await Snap("visuel_6_tous");
        int ev = w._s.Stops.FindIndex(x => x.Event != StopEvent.None);
        if (ev >= 0) { w._scroll.ScrollToHorizontalOffset(Math.Max(0, w.ToCanvasX(Left(ev)) - 60)); await Snap("visuel_7_evenement"); }
        w.Undo();
        // Objets ajoutés un par un, réglés puis retirés (1.6.0).
        if (w._s.Arena == null)
        {
            double iy = w.ToGameY(w.FloorCanvasY((w._s.FloorBottomPx + w._s.FloorTopPx) / 2));
            var before = NewMapBuilder.CratePlaces(w._s, w._s.Stops[1]);
            foreach (var (tag, dx) in new[] { (ItemTag + "caisse:objects/object_vase", 5.0), (ItemTag + "sol:objects/pickup_katana", 8.0) })
                log.Add($"{tag} : {w.TryAddItem(tag, Left(1) + dx, iy) ?? "ajouté"}");
            w._scroll.ScrollToHorizontalOffset(Math.Max(0, w.ToCanvasX(Left(1)) - 60));
            await Snap("visuel_8_objet");
            w._item = (DragKind.Crate, 1, before.Count); w.ChangeItem(null, "objects/pickup_golden_chicken"); w.MoveItem(Left(1) + 6, iy);
            var after = NewMapBuilder.CratePlaces(w._s, w._s.Stops[1]);
            log.Add("Objet réglé : " + after[^1] + " ; autres inchangés : " + (before.Zip(after).All(q => Math.Abs(q.First.X - q.Second.X) < 0.01 && q.First.Object == q.Second.Object && q.First.Pickup == q.Second.Pickup) ? "oui" : "⚠️ NON"));
            await Snap("visuel_9_reglage");
            w.RemoveItem();
            log.Add("Après retrait : " + NewMapBuilder.CratePlaces(w._s, w._s.Stops[1]).Count + " objet(s), au départ " + before.Count);
        }
        await w.ShotRetouchAsync(Snap, log, dir);
        w.Commit();
        log.Add($"Validé : {spec.Stops.Count} étapes, {spec.Lights.Count} flamme(s), {spec.Stops[0].CrateSpots?.Count ?? 0} place(s) d'objets gardée(s) pour l'étape 1");
        System.IO.File.WriteAllLines(System.IO.Path.Combine(dir, "visuel.txt"), log);
        w._lookEnd = true; lock (w._files) w._textures?.Dispose();
    }

    private VisualLevelEditor(NewMapSpec spec, RgbaImage image, Func<string, string> enemyLabel)
    {
        _target = spec; _s = spec.Clone(); _image = _original = image; _label = enemyLabel;
        Title = "SOR4 Mod Studio — Éditeur visuel du niveau";
        Background = Ui.Res("Fond"); Foreground = Ui.Res("Texte");
        Width = Math.Min(1500, SystemParameters.WorkArea.Width - 40);
        Height = Math.Min(980, SystemParameters.WorkArea.Height - 40);
        if (MainWindow.Instance is { IsLoaded: true } owner) { Owner = owner; WindowStartupLocation = WindowStartupLocation.CenterOwner; }
        else WindowStartupLocation = WindowStartupLocation.CenterScreen;
        _z = Height >= 900 ? 0.5 : 1 / 3.0;

        _lightKind.Items.Add(new ComboBoxItem { Content = "✋ Déplacer (pas d'ajout)", Tag = "" });
        FillPalette();
        AutomationProperties.SetName(_lightKind, "Élément à ajouter");
        _lightKind.SelectionChanged += (_, _) =>
        {
            _canvas.Cursor = TagToAdd().Length > 0 ? Cursors.Cross : Cursors.Arrow;
            _support.IsEnabled = LightToAdd() != null;   // un élément du jeu porte son propre dessin
        };
        _support.ToolTip = "Le logiciel dessine l'applique, le chandelier ou le tonneau sous la flamme (pour une image qui n'en a pas à cet endroit).";

        var zoom = new ComboBox { Width = 110 };
        foreach (var (label, z) in new[] { ("25 %", 0.25), ("33 %", 1 / 3.0), ("50 %", 0.5) }) zoom.Items.Add(new ComboBoxItem { Content = "🔍 " + label, Tag = z });
        zoom.SelectedItem = zoom.Items.Cast<ComboBoxItem>().First(i => Math.Abs((double)i.Tag - _z) < 0.01);
        AutomationProperties.SetName(zoom, "Zoom");
        zoom.SelectionChanged += (_, _) =>
        {
            if ((zoom.SelectedItem as ComboBoxItem)?.Tag is not double z) return;
            double centre = (_scroll!.HorizontalOffset + _scroll.ViewportWidth / 2) / _z;
            _z = z; BuildPicture(); Redraw();
            _scroll.UpdateLayout();
            _scroll.ScrollToHorizontalOffset(Math.Max(0, centre * _z - _scroll.ViewportWidth / 2));
        };
        var undo = Ui.Button("↩️ Annuler la dernière action", (_, _) => Undo());
        AutomationProperties.SetName(undo, "Annuler la dernière action");

        _canvas.Children.Add(_picture);
        _canvas.Children.Add(_overlay);
        _canvas.Background = Brushes.Black;
        AutomationProperties.SetName(_canvas, "Carte du niveau");
        _canvas.MouseLeftButtonDown += CanvasDown;
        _canvas.MouseMove += CanvasMove;
        _canvas.MouseLeftButtonUp += CanvasUp;
        _canvas.MouseRightButtonUp += CanvasRight;
        _scroll = new ScrollViewer { Content = _canvas, HorizontalScrollBarVisibility = ScrollBarVisibility.Visible, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Background = Ui.Res("Panneau") };
        // Molette : défilement horizontal (la carte est très large) ; Ctrl + molette garde le défilement vertical.
        _scroll.PreviewMouseWheel += (_, e) =>
        {
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) return;
            _scroll.ScrollToHorizontalOffset(_scroll.HorizontalOffset - e.Delta * 1.5);
            e.Handled = true;
        };

        _status = Ui.Text("", 12.5, FontWeights.SemiBold, Ui.Res("Texte2"));
        var ok = _ok = Ui.Button("✅ Valider", (_, _) => { Commit(); _validated = true; Close(); }, big: true);
        AutomationProperties.SetName(ok, "Valider l'éditeur visuel");
        var cancel = Ui.Button("✖️ Annuler", (_, _) => { });
        cancel.IsCancel = true;   // ferme la fenêtre (un Close() en plus poserait la question deux fois)

        var help = Ui.Muted("Faites glisser : ⚔️ une zone de combat (le haut de la zone), les lignes vertes du sol, 📦 les objets cassables, 🔪 les objets au sol, 💨 les pièges, 🔥 les flammes. " +
                            "Double-clic sur la carte : nouvelle étape à cet endroit. « Ajouter » : choisissez un objet, un piège, un élément du jeu, une flamme ou un événement, puis cliquez sur la carte. Clic sur un élément : ses réglages s'affichent à droite. Clic droit : retirer. Molette : défiler. Ctrl+Z : annuler. " +
                            "Les objets restent dans leur zone et sur le sol, comme dans le jeu.");
        help.TextWrapping = TextWrapping.Wrap;
        var top = Ui.Stack(
            Ui.Row(new Border { Child = Ui.Text("🖱️ Éditeur visuel", 18, FontWeights.Bold), Margin = new Thickness(0, 4, 16, 0) }, zoom, undo,
                   new TextBlock { Text = "   Ajouter :", VerticalAlignment = VerticalAlignment.Center, Foreground = Ui.Res("Texte") }, _lightKind, _support, _real, RetouchToggle()),
            help);
        var bottom = new DockPanel { Margin = new Thickness(0, 8, 0, 0), LastChildFill = true };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        buttons.Children.Add(ok); buttons.Children.Add(cancel);
        DockPanel.SetDock(buttons, Dock.Right);
        bottom.Children.Add(buttons);
        bottom.Children.Add(_status);

        var sideScroll = new ScrollViewer { Content = _side, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var body = new DockPanel();
        DockPanel.SetDock(sideScroll, Dock.Right);
        body.Children.Add(sideScroll);
        body.Children.Add(_scroll);
        var root = new DockPanel { Margin = new Thickness(14) };
        DockPanel.SetDock(top, Dock.Top); DockPanel.SetDock(bottom, Dock.Bottom);
        root.Children.Add(top); root.Children.Add(bottom); root.Children.Add(body);
        Content = new Grid { Children = { root, _busyVeil } };
        BuildBusyVeil();

        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Z && Keyboard.Modifiers.HasFlag(ModifierKeys.Control) && Keyboard.FocusedElement is not TextBox) { Undo(); e.Handled = true; }
            if (Keyboard.Modifiers == ModifierKeys.Control && !_retouch && Keyboard.FocusedElement is not TextBox)
            {
                if (e.Key == Key.C && ItemPlace() != null && _item!.Value.Kind != DragKind.Light) { _copied = _item; e.Handled = true; }
                if (e.Key == Key.V && _copied != null && _selected >= 0) { CopyItem(_copied.Value, new[] { _selected }); e.Handled = true; }
            }
            if (e.Key == Key.Delete && !_retouch && _item != null && Keyboard.FocusedElement is not TextBox) { RemoveItem(); e.Handled = true; }
        };
        Closing += (_, e) =>
        {
            if (_work != null) { _work.Cancel(); e.Cancel = true; return; }   // retouche en cours : on l'arrête d'abord
            if (_validated || _undo.Count == 0) return;
            if (!MainWindow.Confirm("Fermer l'éditeur visuel sans garder vos changements ?")) e.Cancel = true;
        };
        InitRealSize();
        BuildPicture();
        Redraw();
        SelectStop(_s.Stops.Count > 0 ? 0 : -1);
    }

    // ---------- Coordonnées ----------

    double ToCanvasX(double gameX) => (gameX - NewMapBuilder.Left) * NewMapBuilder.PxPerUnit * _z;
    double ToCanvasY(double gameY) => (NewMapBuilder.Top(_s) - gameY) * NewMapBuilder.PxPerUnit * _z;
    double ToGameX(double cx) => cx / (_z * NewMapBuilder.PxPerUnit) + NewMapBuilder.Left;
    double ToGameY(double cy) => NewMapBuilder.Top(_s) - cy / (_z * NewMapBuilder.PxPerUnit);
    double FloorCanvasY(int px) => (_s.HeightPx - px) * _z;

    /// <summary>Bornes de la position d'une étape (bord gauche de sa zone) : la position 0 et la position 1.</summary>
    (double Min, double Max) StopRange()
    {
        var probe = new MapStop();
        probe.Position = 0; double min = NewMapBuilder.StopX(_s, probe);
        probe.Position = 1; double max = NewMapBuilder.StopX(_s, probe);
        return (min, max);
    }

    /// <summary>Bord gauche permis pour l'étape <paramref name="i"/> : entre ses voisines (une zone et 2 unités d'écart), dans la carte.</summary>
    (double Lo, double Hi) StopLimits(int i)
    {
        var (min, max) = StopRange();
        double gap = NewMapBuilder.ArenaWidth + 2.05;
        double x = NewMapBuilder.StopX(_s, _s.Stops[i]), lo = min, hi = max;
        foreach (var (st, j) in _s.Stops.Select((st, j) => (st, j)))
        {
            if (j == i) continue;
            double o = NewMapBuilder.StopX(_s, st);
            if (o <= x) lo = Math.Max(lo, o + gap); else hi = Math.Min(hi, o - gap);
        }
        return (lo, Math.Max(lo, hi));
    }

    double PositionFor(double stopX)
    {
        var (min, max) = StopRange();
        return max - min < 0.01 ? 0 : Math.Round(Math.Clamp((stopX - min) / (max - min), 0, 1), 4);
    }

    // ---------- Affichage ----------

    int PictureWidth() => (int)Math.Ceiling(_image.Width / (_z >= 0.5 ? 2.0 : _z >= 0.33 ? 3.0 : 4.0));

    void BuildPicture()
    {
        _picture.Source = LevelsPage.ToBitmap(_image, PictureWidth());
        _pictureKey = null;
        _canvas.Width = _s.WidthPx * _z; _canvas.Height = _s.HeightPx * _z;
        _picture.Width = _canvas.Width; _picture.Height = _canvas.Height;
        _overlay.Width = _canvas.Width; _overlay.Height = _canvas.Height;
    }

    static Brush B(byte a, byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromArgb(a, r, g, b)); x.Freeze(); return x; }

    FrameworkElement Badge(string text, string tip, double size = 18)
    {
        var t = new TextBlock { Text = text, FontSize = size, ToolTip = tip, Cursor = Cursors.SizeAll };
        t.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 4, ShadowDepth = 0, Opacity = 0.9, Color = Colors.Black };
        return t;
    }

    void Put(FrameworkElement el, double cx, double cy, double halfW = 10, double h = 22)
    {
        Canvas.SetLeft(el, cx - halfW); Canvas.SetTop(el, cy - h);
        _overlay.Children.Add(el);
    }

    void Redraw()
    {
        _overlay.Children.Clear();
        RefreshPicture();
        if (_retouch) { DrawRetouch(); UpdateStatus(); return; }
        DrawItemMark();
        double W = _canvas.Width, H = _canvas.Height;
        // Sol : bande verte et ses deux lignes à faire glisser.
        double yTop = FloorCanvasY(_s.FloorTopPx), yBot = FloorCanvasY(_s.FloorBottomPx);
        _overlay.Children.Add(Positioned(new Rectangle { Width = W, Height = Math.Max(1, yBot - yTop), Fill = B(45, 60, 220, 120), IsHitTestVisible = false }, 0, yTop));
        _overlay.Children.Add(FloorLine(yTop, DragKind.FloorTop, $"Haut du sol : {_s.FloorTopPx} px depuis le bas (faire glisser)"));
        _overlay.Children.Add(FloorLine(yBot, DragKind.FloorBottom, $"Bas du sol : {_s.FloorBottomPx} px depuis le bas (faire glisser)"));

        // Départ et sortie.
        var start = Label("🏁 DÉPART", B(200, 60, 120, 255));
        _overlay.Children.Add(Positioned(start, 8, 6));
        if (NewMapBuilder.FinalBossOf(_s) == null && _s.Arena == null)
        {
            var exit = Label("🌀 SORTIE", B(200, 30, 160, 90));
            _overlay.Children.Add(Positioned(exit, Math.Min(W - 80, ToCanvasX(NewMapBuilder.ExitTriggerX(_s)) - 10), 6));
        }

        // Zones de combat, puis ce qu'elles contiennent.
        for (int i = 0; i < _s.Stops.Count; i++)
        {
            var st = _s.Stops[i];
            var (zoneX, zoneW) = NewMapBuilder.Zone(_s, st);
            double left = ToCanvasX(zoneX), w = zoneW * NewMapBuilder.PxPerUnit * _z;
            bool sel = i == _selected;
            var zone = new Border
            {
                Width = w, Height = H, BorderThickness = new Thickness(sel ? 3 : 2, 0, sel ? 3 : 2, 0),
                BorderBrush = sel ? B(255, 255, 230, 90) : B(220, 255, 170, 40), Background = sel ? B(40, 255, 220, 80) : B(22, 255, 200, 60), IsHitTestVisible = false,
            };
            _overlay.Children.Add(Positioned(zone, left, 0));
            string ev = st.Event switch { StopEvent.Gate => "  ⛓️ grille", StopEvent.DoorBreak => "  🚪 porte défoncée", StopEvent.FlameThrowers => "  🔥 lance-flammes", _ => "" };
            string boss = i == _s.Stops.Count - 1 && NewMapBuilder.FinalBossOf(_s) != null ? "  👑" : "";
            var head = new Border
            {
                Background = sel ? B(235, 255, 200, 40) : B(215, 120, 70, 200), CornerRadius = new CornerRadius(0, 0, 6, 6), Padding = new Thickness(8, 3, 8, 3),
                Cursor = _s.Arena == null ? Cursors.SizeWE : Cursors.Hand, Tag = (DragKind.Stop, i),
                Child = new TextBlock { Text = _s.Arena != null ? "🏟️ Arène de Survie" : $"⚔️ Étape {i + 1} · 👥 {st.Total}{ev}{boss}", Foreground = sel ? Brushes.Black : Brushes.White, FontWeight = FontWeights.Bold, FontSize = 13 },
                ToolTip = (_s.Arena == null ? "Faire glisser pour déplacer la zone de combat ; clic pour la choisir.\n" : "Arène : tout le sol est utilisable. Les vagues d'ennemis sont celles de la Survie.") + (_s.Arena == null ? EnemyList(st) : ""),
            };
            _overlay.Children.Add(Positioned(head, left + 4, 34));

            // Côtés d'arrivée des ennemis.
            double midY = (yTop + yBot) / 2;
            if (_s.Arena == null) DrawEvent(st, i, yTop, yBot);
            if (_s.Arena == null && st.Side != SpawnSide.Right) _overlay.Children.Add(Positioned(Arrival("👊 →", EnemyList(st)), left + 4, midY - 12));
            if (_s.Arena == null && st.Side != SpawnSide.Left) _overlay.Children.Add(Positioned(Arrival("← 👊", EnemyList(st)), left + w - 52, midY - 12));

            int c = 0;
            // Une arène n'écrit pas d'objets cassables : la Survie apporte les siens.
            foreach (var cr in _s.Arena != null ? new() : NewMapBuilder.CratePlaces(_s, st))
            {
                var el = Badge(CrateIcon(cr.Object) , $"Objet cassable {c + 1} : {cr.Object.Replace("objects/object_", "")}" + (cr.Pickup is { Length: > 0 } p ? $" ➜ {p.Replace("objects/pickup_", "")}" : " (vide)") + "\nFaire glisser pour le déplacer.");
                el.Tag = (DragKind.Crate, i, c++);
                PutObject(cr.Object, el, ToCanvasX(cr.X), ToCanvasY(cr.Y));
            }
            int g = 0;
            foreach (var gr in MapEffects.GroundPlaces(_s, st))
            {
                var el = Badge(LootIcon(gr.Item), "Posé au sol : " + gr.Item.Replace("objects/pickup_", "") + "\nFaire glisser pour le déplacer.", 16);
                el.Tag = (DragKind.Ground, i, g++);
                PutObject(gr.Item, el, ToCanvasX(gr.X), ToCanvasY(gr.Y), 9, 20);
            }
            var trapKind = MapEffects.TrapKinds.First(t => t.Value == st.Trap);
            foreach (var tp in MapEffects.TrapPlaces(_s, st))
            {
                var el = Badge(st.Trap == TrapKind.Steam ? "💨" : "🌋", trapKind.Label + "\nFaire glisser pour le déplacer.");
                el.Tag = (DragKind.Trap, i, tp.Index);
                PutObject(trapKind.Hazard, el, ToCanvasX(tp.X), ToCanvasY(tp.Y));
            }
            foreach (var pr in MapProps.Places(_s, st))
            {
                var el = Badge(pr.Kind.Icon, pr.Kind.Label + "\nFaire glisser pour le déplacer, clic droit pour le retirer.", 18);
                el.Tag = (DragKind.Prop, i, pr.Index);
                PutObject(PropObject(pr.Kind), el, ToCanvasX(pr.X), ToCanvasY(pr.Y));
            }
        }

        // Flammes (celles posées automatiquement sont visibles mais pas déplaçables).
        // Effective renvoie des copies : les flammes posées à la main viennent de la liste du niveau, sinon on ne pourrait pas les attraper.
        foreach (var l in _s.Lights.Concat(MapSupports.Effective(_s).Where(x => x.Auto)))
        {
            var kind = MapEffects.LightKinds.FirstOrDefault(x => x.Key == l.Kind) ?? MapEffects.LightKinds[0];
            var el = Badge(kind.Label[..kind.Label.IndexOf(' ')], kind.Label + (l.Auto ? " (posée automatiquement : réglez-la dans l'éditeur)" : (l.Support ? " (support dessiné)" : "") + "\nFaire glisser pour la déplacer, clic droit pour la retirer."));
            if (!l.Auto) el.Tag = (DragKind.Light, _s.Lights.IndexOf(l), 0);
            var shown = PutObject(FlameKey + kind.Key, el, l.XPx * _z, (_s.HeightPx - l.YPx) * _z);
            if (l.Auto) { shown.Opacity = shown == el ? 0.6 : 0.8; shown.IsHitTestVisible = false; }
        }
        UpdateStatus();
    }

    /// <summary>Événement de l'étape : l'emprise du mur peint (grille, porte), ou les deux buses des lance-flammes.</summary>
    void DrawEvent(MapStop st, int i, double yTop, double yBot)
    {
        double ax = NewMapBuilder.StopX(_s, st), u = NewMapBuilder.PxPerUnit * _z;
        // Emprise en pixels de l'image, autour du point d'ancrage (dessins de MapSupports).
        void Wall(double gameX, double before, double after, double height, double back, string text, string tip, string obj)
        {
            // Taille réelle : la grille ou la porte du jeu, devant le mur peint dans la carte ; le cadre ne sert plus qu'à l'attraper.
            bool real = Look(obj) != null;
            if (real)
            {
                var wall = PutObject(obj, Badge("", tip), ToCanvasX(gameX), yTop + back * u);
                wall.IsHitTestVisible = false;
            }
            double foot = yTop + back * u;
            var el = new Border
            {
                Width = (before + after) * _z, Height = height * _z, BorderBrush = B(255, 255, 120, 60), BorderThickness = new Thickness(2),
                Background = real ? B(1, 0, 0, 0) : B(90, 40, 20, 10), Cursor = Cursors.SizeWE, Tag = (DragKind.Event, i, 0), ToolTip = tip,
                Child = new TextBlock { Text = text, Foreground = Brushes.White, FontWeight = FontWeights.Bold, FontSize = 13, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, VerticalAlignment = real ? VerticalAlignment.Top : VerticalAlignment.Center },
            };
            _overlay.Children.Add(Positioned(el, ToCanvasX(gameX) - before * _z, foot - height * _z));
        }
        switch (st.Event)
        {
            case StopEvent.Gate:
                Wall(MapEffects.GateX(ax, st), 375, 356, 785, MapEffects.GateBackOffset, "⛓️ Grille", "Des ennemis sortent de cette grille. Le mur est peint avec elle.\nFaire glisser à gauche ou à droite.", MapEffects.GateHazard);
                break;
            case StopEvent.DoorBreak:
                Wall(MapEffects.DoorX(ax, st), 232, 388, 797, MapEffects.DoorBackOffset, "🚪 Porte défoncée", "Un Donovan défonce cette porte. Le mur est peint avec elle.\nFaire glisser à gauche ou à droite.", MapEffects.Door);
                break;
            case StopEvent.FlameThrowers:
                double y = ToCanvasY(MapEffects.FlameY(st, ToGameY(yBot), ToGameY(yTop)));
                foreach (var (gx, text) in new[] { (ax + NewMapBuilder.NozzleInset, "🔥→"), (ax + NewMapBuilder.ArenaWidth - NewMapBuilder.NozzleInset, "←🔥") })
                {
                    var el = Badge(text, "Lance-flammes : toujours aux bords de la zone.\nFaire glisser vers le haut ou le bas pour changer la profondeur des deux jets.");
                    el.Cursor = Cursors.SizeNS; el.Tag = (DragKind.Event, i, 0);
                    Put(el, ToCanvasX(gx), y, 18);
                }
                break;
        }
    }

    FrameworkElement FloorLine(double y, DragKind kind, string tip)
    {
        var grip = new Border { Width = _canvas.Width, Height = 9, Background = B(1, 0, 0, 0), Cursor = Cursors.SizeNS, ToolTip = tip, Tag = (kind, 0) };
        grip.Child = new Rectangle { Height = 2.5, Fill = B(255, 60, 230, 120), VerticalAlignment = VerticalAlignment.Center };
        return Positioned(grip, 0, y - 4.5);
    }

    static FrameworkElement Label(string text, Brush bg) => new Border
    {
        Background = bg, CornerRadius = new CornerRadius(4), Padding = new Thickness(5, 1, 5, 1), IsHitTestVisible = false,
        Child = new TextBlock { Text = text, Foreground = Brushes.White, FontWeight = FontWeights.Bold, FontSize = 12 },
    };

    static FrameworkElement Arrival(string text, string tip) => new Border
    {
        Background = B(170, 200, 40, 60), CornerRadius = new CornerRadius(4), Padding = new Thickness(4, 1, 4, 1), ToolTip = "Arrivée des ennemis\n" + tip,
        Child = new TextBlock { Text = text, Foreground = Brushes.White, FontWeight = FontWeights.Bold, FontSize = 12 },
    };

    static T Positioned<T>(T el, double x, double y) where T : UIElement { Canvas.SetLeft(el, x); Canvas.SetTop(el, y); return el; }

    string EnemyList(MapStop st) => string.Join("\n", st.Enemies.Where(e => e.Count > 0).Select(e => $"• {e.Count} × {_label(e.Character)}"));

    static string CrateIcon(string obj) => obj.Contains("barrel") ? "🛢️" : obj.Contains("garbage") ? "🗑️" : obj.Contains("chair") ? "🪑" : obj.Contains("vase") ? "🏺" : obj.Contains("water") ? "🚰" : obj.Contains("armor") ? "🛡️" : obj.Contains("table") ? "🍸" : "📦";

    static string LootIcon(string? pickup) => pickup switch
    {
        null or "" => "📦",
        var p when p.Contains("apple") => "🍎",
        var p when p.Contains("chicken") => "🍗",
        var p when p.Contains("star") => "⭐",
        var p when p.Contains("money") || p.Contains("cash") || p.Contains("gold") => "💰",
        _ => "🔪",
    };

    void UpdateStatus() =>
        _status.Text = $"📐 {_s.WidthPx:N0} × {_s.HeightPx:N0} px  ·  ⚔️ {_s.Stops.Count} étape(s), 👥 {_s.Stops.Sum(s => s.Total)} ennemis  ·  🔥 {_s.Lights.Count} flamme(s) posée(s)" +
                       (_undo.Count > 0 ? $"  ·  ✏️ {_undo.Count} changement(s) non validé(s)" : "");

    // ---------- Panneau de l'étape choisie ----------

    void SelectStop(int i, bool redraw = true)
    {
        _selected = i;
        if (redraw) Redraw();
        if (_retouch) return;   // le panneau de retouche garde le texte en cours
        _side.Children.Clear();
        ItemPanel();
        if (i < 0 || i >= _s.Stops.Count) { _side.Children.Add(Ui.Muted("Cliquez sur l'en-tête d'une zone ⚔️ pour la choisir.")); return; }
        var st = _s.Stops[i];
        if (_s.Arena != null)
        {
            _side.Children.Add(Ui.Text("🏟️ Arène de Survie", 16, FontWeights.Bold));
            _side.Children.Add(Ui.Muted("Les vagues d'ennemis et les objets cassables sont ceux de la Survie du jeu."));
        }
        else
        {
            _side.Children.Add(Ui.Text($"⚔️ Étape {i + 1}", 16, FontWeights.Bold));
            _side.Children.Add(Ui.Text($"👥 {st.Total} ennemi(s)", 13, FontWeights.SemiBold));
            EnemyPanel(st);
            _side.Children.Add(Counter("📦 Objets cassables", st.Crates, 0, NewMapBuilder.MaxCrates, v => st.Crates = v));
        }
        _side.Children.Add(Counter("🔪 Objets au sol", st.GroundItems, 0, MapEffects.MaxGroundItems, v => st.GroundItems = v));
        if (st.Trap != TrapKind.None) _side.Children.Add(Counter("💨 Pièges", Math.Clamp(st.Traps, 1, MapEffects.MaxTraps), 1, MapEffects.MaxTraps, v => st.Traps = v));
        bool moved = st.CrateSpots is { Count: > 0 } || st.GroundSpots is { Count: > 0 } || st.TrapSpots is { Count: > 0 } || st.EventSpot != null;
        var reset = Ui.Button("🎯 Tout à sa place automatique", (_, _) =>
        {
            Snapshot(); st.CrateSpots = null; st.GroundSpots = null; st.TrapSpots = null; st.EventSpot = null; Redraw(); SelectStop(i);
        });
        reset.IsEnabled = moved;
        _side.Children.Add(reset);
        var dup = Ui.Button("➕ Copier cette étape à droite", (_, _) => AddStopNear(NewMapBuilder.StopX(_s, st) + NewMapBuilder.ArenaWidth + 2.1, st));
        dup.IsEnabled = _s.Arena == null && _s.Stops.Count < NewMapBuilder.MaxStops;
        _side.Children.Add(dup);
        var del = Ui.Button("🗑️ Supprimer cette étape", (_, _) =>
        {
            if (!MainWindow.Confirm($"Supprimer l'étape {i + 1} et ses {st.Total} ennemis ?")) return;
            Snapshot(); _item = null; _s.Stops.RemoveAt(i); _s.StopsPlaced = true; Redraw(); SelectStop(Math.Min(i, _s.Stops.Count - 1));
        });
        del.IsEnabled = _s.Stops.Count > 1 && _s.Arena == null;
        _side.Children.Add(del);
    }

    UIElement Counter(string label, int value, int min, int max, Action<int> set)
    {
        var txt = new TextBlock { Text = value.ToString(), Width = 30, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.Bold, Foreground = Ui.Res("Texte") };
        void Change(int d)
        {
            int v = Math.Clamp(int.Parse(txt.Text) + d, min, max);
            if (v == int.Parse(txt.Text)) return;
            Snapshot(); txt.Text = v.ToString(); set(v); Redraw();
        }
        var minus = Ui.Button("−", (_, _) => Change(-1)); var plus = Ui.Button("+", (_, _) => Change(1));
        AutomationProperties.SetName(minus, label + " moins"); AutomationProperties.SetName(plus, label + " plus");
        var name = new TextBlock { Text = label, Width = 150, VerticalAlignment = VerticalAlignment.Center, Foreground = Ui.Res("Texte") };
        return Ui.Row(name, minus, txt, plus);
    }

    void AddStopNear(double stopX, MapStop? model)
    {
        if (TryAddStop(stopX, model) is { } why) MainWindow.ShowWarning(why);
    }

    /// <summary>Ajoute une étape ; renvoie la raison du refus, ou null si elle est ajoutée.</summary>
    string? TryAddStop(double stopX, MapStop? model)
    {
        if (_s.Arena != null) return "Une arène n'a qu'une seule zone de combat.";
        if (_s.Stops.Count >= NewMapBuilder.MaxStops) return $"Au plus {NewMapBuilder.MaxStops} étapes par carte.";
        var (min, max) = StopRange();
        double x = Math.Clamp(stopX, min, max), gap = NewMapBuilder.ArenaWidth + 2.05;
        if (_s.Stops.Any(st => Math.Abs(NewMapBuilder.StopX(_s, st) - x) < gap))
            return "Pas assez de place ici : deux zones de combat ne peuvent pas se toucher. Écartez d'abord les zones voisines, ou agrandissez la carte.";
        Snapshot();
        var nearest = model ?? _s.Stops.OrderBy(st => Math.Abs(NewMapBuilder.StopX(_s, st) - x)).FirstOrDefault();
        if (nearest == null) return "Cette carte n'a aucune étape à copier.";
        var stop = nearest.Clone();
        stop.Position = PositionFor(x); stop.Relay = false; stop.Event = StopEvent.None;
        stop.EventSpot = null;
        if (model == null) { stop.CrateSpots = null; stop.GroundSpots = null; stop.TrapSpots = null; }   // « Copier cette étape » garde ses objets
        _s.StopsPlaced = true; _item = null;
        // Rangée dans l'ordre de la carte : l'éditeur et le jeu numérotent les étapes de gauche à droite.
        int at = _s.Stops.Count(st => NewMapBuilder.StopX(_s, st) < x);
        _s.Stops.Insert(at, stop);
        SelectStop(at);
        return null;
    }

    // ---------- Souris ----------

    const string PropTag = "decor:";
    string? PropToAdd() => (_lightKind.SelectedItem as ComboBoxItem)?.Tag is string k && k.StartsWith(PropTag) ? k[PropTag.Length..] : null;

    /// <summary>Pose un élément du jeu dans la zone de combat visée ; renvoie la raison du refus, ou null s'il est posé.</summary>
    string? TryAddProp(string kind, double x, double y)
    {
        int i = _s.Stops.FindIndex(st => { var (zx, zw) = NewMapBuilder.Zone(_s, st); return x >= zx && x <= zx + zw; });
        if (i < 0) return "Cliquez à l'intérieur d'une zone de combat ⚔️ : ces éléments n'agissent que pendant les combats.";
        if (_s.Stops[i].Props.Count >= MapProps.MaxPerStop) return $"Au plus {MapProps.MaxPerStop} éléments du jeu par zone de combat.";
        Snapshot();
        _s.Stops[i].Props.Add(new MapProp { Kind = kind, Spot = MapSpot.FromGame(_s, _s.Stops[i], x, y) });
        _item = (DragKind.Prop, i, _s.Stops[i].Props.Count - 1);
        SelectStop(i);
        return null;
    }

    MapLight? LightToAdd() => (_lightKind.SelectedItem as ComboBoxItem)?.Tag is string { Length: > 0 } k && !k.Contains(':') ? new MapLight { Kind = k, Support = _support.IsChecked == true } : null;

    static (DragKind Kind, int A, int B)? TagOf(object? src)
    {
        for (var d = src as DependencyObject; d != null; d = VisualTreeHelper.GetParent(d))
        {
            if (d is FrameworkElement { Tag: (DragKind k, int a, int b) }) return (k, a, b);
            if (d is FrameworkElement { Tag: (DragKind k2, int a2) }) return (k2, a2, 0);
            if (d is Canvas) break;
        }
        return null;
    }

    static FrameworkElement? ElementOf(object? src)
    {
        for (var d = src as DependencyObject; d != null; d = VisualTreeHelper.GetParent(d))
            if (d is FrameworkElement { Tag: not null } f) return f;
        return null;
    }

    void CanvasDown(object sender, MouseButtonEventArgs e)
    {
        var p = e.GetPosition(_canvas);
        if (_retouch) { ZoneStart(p); _canvas.CaptureMouse(); e.Handled = true; return; }
        if (e.ClickCount == 2 && TagOf(e.OriginalSource) == null) { AddStopNear(ToGameX(p.X) - NewMapBuilder.ArenaWidth / 2, null); e.Handled = true; return; }
        if (TagOf(e.OriginalSource) is { } t) { Grab(t, ElementOf(e.OriginalSource), p); _canvas.CaptureMouse(); e.Handled = true; }
        else
        {
            if (TagToAdd().StartsWith(ItemTag)) { if (TryAddItem(TagToAdd(), ToGameX(p.X), ToGameY(p.Y)) is { } no) MainWindow.ShowWarning(no); }
            else if (PropToAdd() is { } prop) { if (TryAddProp(prop, ToGameX(p.X), ToGameY(p.Y)) is { } why) MainWindow.ShowWarning(why); }
            else if (LightToAdd() is { } add)
            {
                if (_s.Lights.Count >= 40) { MainWindow.ShowWarning("Au plus 40 flammes par carte."); return; }
                Snapshot();
                add.XPx = (int)Math.Round(p.X / _z); add.YPx = (int)Math.Round(_s.HeightPx - p.Y / _z);
                _s.Lights.Add(add); _item = (DragKind.Light, _s.Lights.Count - 1, 0); SelectStop(_selected);
            }
        }
    }

    /// <summary>Début d'un glisser-déposer (séparé de l'évènement souris pour être rejoué en mode capture).</summary>
    void Grab((DragKind Kind, int A, int B) t, FrameworkElement? el, Point p)
    {
        _drag = t.Kind; _dragStop = t.A; _dragIndex = t.B; _dragEl = el; _dragStart = p; _dragMoved = false;
        _item = t.Kind is DragKind.Stop or DragKind.FloorTop or DragKind.FloorBottom ? null : t;
        _dragLight = t.Kind == DragKind.Light && t.A >= 0 && t.A < _s.Lights.Count ? _s.Lights[t.A] : null;
        if (t.Kind == DragKind.Stop) { SelectStop(t.A, false); _grab = ToGameX(p.X) - NewMapBuilder.StopX(_s, _s.Stops[t.A]); }
        if (t.Kind is DragKind.Crate or DragKind.Ground or DragKind.Trap or DragKind.Event or DragKind.Prop && t.A != _selected) SelectStop(t.A, false);
        Snapshot();
    }

    void CanvasMove(object sender, MouseEventArgs e)
    {
        var p = e.GetPosition(_canvas);
        if (_retouch) { ZoneTo(p); return; }
        if (_drag == DragKind.None)
        {
            ShowGhost(p);
            double gx = ToGameX(p.X);
            int over = _s.Stops.FindIndex(st => gx >= NewMapBuilder.StopX(_s, st) && gx <= NewMapBuilder.StopX(_s, st) + NewMapBuilder.ArenaWidth);
            _status.ToolTip = null;
            UpdateStatus();
            _status.Text += $"  ·  🖱️ x {(int)(p.X / _z):N0} px, y {(int)(_s.HeightPx - p.Y / _z)} px" + (over >= 0 ? $" (zone de l'étape {over + 1})" : "");
            return;
        }
        DragTo(p);
    }

    void DragTo(Point p)
    {
        if (!_dragMoved && (p - _dragStart).Length < 3) return;
        _dragMoved = true;
        switch (_drag)
        {
            case DragKind.Stop when _s.Arena == null:
            {
                var st = _s.Stops[_dragStop];
                var (lo, hi) = StopLimits(_dragStop);
                st.Position = PositionFor(Math.Clamp(ToGameX(p.X) - _grab, lo, hi)); _s.StopsPlaced = true;
                Redraw();
                break;
            }
            case DragKind.FloorTop:
                _s.FloorTopPx = Math.Clamp((int)Math.Round((_s.HeightPx - p.Y / _z) / 10) * 10, Math.Max(200, _s.FloorBottomPx + 150), Math.Min(900, _s.HeightPx));
                Redraw();
                break;
            case DragKind.FloorBottom:
                _s.FloorBottomPx = Math.Clamp((int)Math.Round((_s.HeightPx - p.Y / _z) / 10) * 10, 0, Math.Min(400, _s.FloorTopPx - 150));
                Redraw();
                break;
            case DragKind.Crate or DragKind.Ground or DragKind.Trap or DragKind.Prop:
            {
                var st = _s.Stops[_dragStop];
                var spot = MapSpot.FromGame(_s, st, ToGameX(p.X), ToGameY(p.Y));
                var (gx, gy) = spot.ToGame(_s, st);
                MoveElement(_dragEl, ToCanvasX(gx), ToCanvasY(gy));
                break;
            }
            case DragKind.Event:
            {
                // Seul l'axe utile bouge : le mur du fond pour la grille et la porte, la profondeur pour les lance-flammes.
                var st = _s.Stops[_dragStop];
                var at = MapSpot.FromGame(_s, st, ToGameX(p.X), ToGameY(p.Y));
                st.EventSpot = st.Event == StopEvent.FlameThrowers ? new MapSpot { Depth = at.Depth } : new MapSpot { X = at.X };
                Redraw();
                break;
            }
            case DragKind.Light when _dragLight != null:
                _dragLight.XPx = (int)Math.Round(Math.Clamp(p.X / _z, 0, _s.WidthPx)); _dragLight.YPx = (int)Math.Round(Math.Clamp(_s.HeightPx - p.Y / _z, 0, _s.HeightPx));
                MoveElement(_dragEl, _dragLight.XPx * _z, (_s.HeightPx - _dragLight.YPx) * _z);
                break;
        }
    }

    void CanvasUp(object sender, MouseButtonEventArgs e)
    {
        if (_retouch) { _canvas.ReleaseMouseCapture(); ZoneEnd(e.GetPosition(_canvas)); return; }
        if (_drag == DragKind.None) return;
        _canvas.ReleaseMouseCapture();
        Drop(e.GetPosition(_canvas));
    }

    void Drop(Point p)
    {
        if (!_dragMoved) _undo.Pop();   // simple clic : rien n'a changé
        else if (_drag is DragKind.Crate or DragKind.Ground or DragKind.Trap)
        {
            MapItems.Move(_s, _s.Stops[_dragStop], ItemType(_drag), _dragIndex, ToGameX(p.X), ToGameY(p.Y));
        }
        else if (_drag == DragKind.Prop) _s.Stops[_dragStop].Props[_dragIndex].Spot = MapSpot.FromGame(_s, _s.Stops[_dragStop], ToGameX(p.X), ToGameY(p.Y));
        _drag = DragKind.None; _dragEl = null; _dragLight = null;
        SelectStop(_selected);
    }

    void CanvasRight(object sender, MouseButtonEventArgs e)
    {
        if (_retouch || _drag != DragKind.None || TagOf(e.OriginalSource) is not { } t || t.Kind is DragKind.Stop or DragKind.FloorTop or DragKind.FloorBottom) return;
        _item = t; RemoveItem(); e.Handled = true;
    }

    // ---------- Annuler / valider ----------

    void Snapshot() { _undo.Push((_s.Clone(), default, null)); UpdateStatus(); }

    void Undo()
    {
        if (_undo.Count == 0 || _drag != DragKind.None || _work != null) return;
        var last = _undo.Pop();
        _s = last.Spec;
        if (last.Before != null) UndoRetouch(last.Window, last.Before);
        Redraw(); SelectStop(Math.Min(_selected, _s.Stops.Count - 1));
    }

    /// <summary>Reporte dans le niveau ce que l'éditeur visuel modifie (étapes, sol, flammes) : le reste n'est pas touché.</summary>
    void Commit()
    {
        _target.Stops = _s.Stops.Select(st => st.Clone()).ToList();
        _target.Lights = _s.Lights.Select(l => l.Clone()).ToList();
        _target.StopsPlaced = _s.StopsPlaced; _target.FinalBoss = _s.FinalBoss;
        _target.FloorBottomPx = _s.FloorBottomPx; _target.FloorTopPx = _s.FloorTopPx;
    }
}
