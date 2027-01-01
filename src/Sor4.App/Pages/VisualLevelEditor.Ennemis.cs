using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Sor4.Core.Levels;

namespace Sor4.App.Pages;

// Éditeur visuel : ennemis de chaque zone, et copie d'un élément d'une zone à l'autre (1.7.0).
public sealed partial class VisualLevelEditor
{
    private IReadOnlyList<EnemyKind>? _kinds;
    private (DragKind Kind, int A, int B)? _copied;   // élément copié par Ctrl+C

    /// <summary>Change les ennemis d'une zone. Ajouter ou retirer le boss final déplace la fin de la carte : refusé si les zones se touchent alors.</summary>
    private void EditEnemies(Action change)
    {
        Snapshot(); change();
        if (_s.FinalBoss != null && NewMapBuilder.FinalBossOf(_s) == null) _s.FinalBoss = null;
        var xs = _s.Stops.Select(st => NewMapBuilder.StopX(_s, st)).Order().ToList();
        if (xs.Zip(xs.Skip(1)).Any(p => p.Second - p.First < NewMapBuilder.ArenaWidth + 2))
        {
            _s = _undo.Pop().Spec;
            MainWindow.ShowWarning("Sans boss à la fin, la carte a besoin de plus de place pour la sortie, et deux zones se toucheraient. Écartez-les ou retirez-en une, puis recommencez.");
        }
        SelectStop(_selected);
    }

    private void EnemyPanel(MapStop st)
    {
        if (_kinds is not { Count: > 0 } kinds) { _side.Children.Add(Ui.Muted(EnemyList(st).Length > 0 ? EnemyList(st) : "Aucun ennemi.")); return; }
        for (int j = 0; j < st.Enemies.Count; j++)
        {
            int at = j; var e = st.Enemies[j];
            var combo = LevelsPage.EnemyCombo(kinds, e.Character, $"Zone_Ennemi{j + 1}");
            AutomationProperties.SetName(combo, $"Ennemi {j + 1} de la zone");
            combo.SelectionChanged += (_, _) =>
            {
                if ((combo.SelectedItem as ComboBoxItem)?.Tag is string p && p != e.Character)
                    Dispatcher.BeginInvoke(() => EditEnemies(() => { st.Enemies[at].Character = p; if (LevelBuilder.IsBoss(p)) st.Enemies[at].Count = 1; }));
            };
            var del = Ui.IconButton("\uE711", $"Retirer l'ennemi {j + 1} de la zone", (_, _) => EditEnemies(() => st.Enemies.RemoveAt(at)));
            del.IsEnabled = st.Enemies.Count > 1;
            _side.Children.Add(Ui.Row(combo, del));
            int max = Math.Min(30, NewMapBuilder.MaxEnemiesPerStop - st.Total + e.Count);
            void Step(int d) { int v = Math.Clamp(e.Count + d, 1, Math.Max(1, max)); if (v != e.Count) EditEnemies(() => st.Enemies[at].Count = v); }
            _side.Children.Add(Ui.Row(new TextBlock { Text = "Nombre", Width = 90, VerticalAlignment = VerticalAlignment.Center, Foreground = Ui.Res("Texte") },
                Ui.IconButton("\uE738", $"Moins d'ennemis {j + 1}", (_, _) => Step(-1)),
                new TextBlock { Text = e.Count.ToString(), Width = 30, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.Bold, Foreground = Ui.Res("Texte") },
                Ui.IconButton("\uE710", $"Plus d'ennemis {j + 1}", (_, _) => Step(+1))));
        }
        var add = Ui.Button("➕ Ajouter un type d'ennemi", (_, _) => EditEnemies(() =>
        {
            var free = kinds.FirstOrDefault(k => k.Group == "SOR4" && st.Enemies.All(x => x.Character != k.Path)) ?? kinds[0];
            st.Enemies.Add(new StopEnemy { Character = free.Path, Count = Math.Min(2, NewMapBuilder.MaxEnemiesPerStop - st.Total) });
        }));
        add.IsEnabled = st.Total < NewMapBuilder.MaxEnemiesPerStop && st.Enemies.Count < 8;
        _side.Children.Add(add);

        ComboBox Choice<T>(string name, IEnumerable<(T Value, string Label)> list, T now, Action<T> set) where T : struct
        {
            var c = new ComboBox { Width = 230, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 4) }; AutomationProperties.SetName(c, name);
            foreach (var (v, l) in list) c.Items.Add(new ComboBoxItem { Content = l, Tag = v });
            c.SelectedItem = c.Items.Cast<ComboBoxItem>().First(i => now.Equals(i.Tag));
            c.SelectionChanged += (_, _) => { if ((c.SelectedItem as ComboBoxItem)?.Tag is T v && !v.Equals(now)) Dispatcher.BeginInvoke(() => { Snapshot(); set(v); SelectStop(_selected); }); };
            return c;
        }
        _side.Children.Add(Choice("Arrivée des ennemis", LevelsPage.Rhythms, st.Rhythm, v => st.Rhythm = v));
        if (st.Rhythm == SpawnRhythm.Groups) _side.Children.Add(Counter("Taille des groupes", st.GroupSize, 1, 10, v => st.GroupSize = v));
        if (st.Rhythm != SpawnRhythm.Together) _side.Children.Add(Counter("Pause (secondes)", st.DelaySeconds, 1, 15, v => st.DelaySeconds = v));
        _side.Children.Add(Choice("Côté d'arrivée", LevelsPage.Sides, st.Side, v => st.Side = v));
    }

    /// <summary>Liste « Copier dans » : une zone, ou toutes les autres d'un coup.</summary>
    private UIElement CopyChoice((DragKind Kind, int A, int B) t)
    {
        var c = new ComboBox { Width = 250, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 6, 0, 0) }; AutomationProperties.SetName(c, "Copier l'élément dans une zone");
        c.Items.Add(new ComboBoxItem { Content = "📋 Copier dans…", Tag = -2 });
        for (int i = 0; i < _s.Stops.Count; i++) c.Items.Add(new ComboBoxItem { Content = i == t.A ? $"Étape {i + 1} (celle-ci, à côté)" : $"Étape {i + 1}", Tag = i });
        c.Items.Add(new ComboBoxItem { Content = "Toutes les autres étapes", Tag = -1 });
        c.SelectedIndex = 0; c.ToolTip = "Au clavier : Ctrl+C, choisissez une zone, puis Ctrl+V.";
        c.SelectionChanged += (_, _) =>
        {
            if ((c.SelectedItem as ComboBoxItem)?.Tag is not int to || to == -2) return;
            Dispatcher.BeginInvoke(() => CopyItem(t, to >= 0 ? new[] { to } : Enumerable.Range(0, _s.Stops.Count).Where(i => i != t.A).ToArray()));
        };
        return c;
    }

    private void CopyItem((DragKind Kind, int A, int B) t, int[] zones)
    {
        if (t.A >= _s.Stops.Count) { _copied = null; return; }
        Snapshot(); var from = _s.Stops[t.A]; var no = new List<string>(); int done = 0;
        foreach (int z in zones.Where(z => z < _s.Stops.Count))
        {
            var to = _s.Stops[z];
            string? why = t.Kind switch
            {
                DragKind.Prop => MapItems.CopyProp(from, t.B, to), DragKind.Event => MapItems.CopyEvent(from, to),
                _ => MapItems.Copy(_s, from, ItemType(t.Kind), t.B, to),
            };
            if (why == null) done++; else no.Add($"Étape {z + 1} : {why}");
        }
        if (done == 0) _undo.Pop();
        else if (zones.Length == 1)
        {
            var to = _s.Stops[zones[0]];
            _item = (t.Kind, zones[0], t.Kind switch { DragKind.Crate => to.Crates, DragKind.Ground => to.GroundItems, DragKind.Trap => to.Traps, DragKind.Prop => to.Props.Count, _ => 1 } - 1);
            _selected = zones[0];
        }
        SelectStop(_selected);
        if (no.Count > 0) MainWindow.ShowWarning((done > 0 ? $"Copié dans {done} zone(s). Pas dans les autres :" : "L'élément n'a pas été copié.") + "\n\n" + string.Join("\n", no));
    }

    /// <summary>Essai des ennemis et de la copie, par les vraies listes et les vrais boutons du panneau. Rien n'est enregistré.</summary>
    internal static async Task ShotEnemiesAsync(NewMapSpec spec, Sor4.Core.Textures.RgbaImage image, Func<string, string> label, IReadOnlyList<EnemyKind>? kinds, string dir, string name)
    {
        var w = new VisualLevelEditor(spec, image, label) { _kinds = kinds };
        var root = (FrameworkElement)w.Content; w.Content = null;
        var host = new Border { Background = Ui.Res("Fond"), Child = root, Width = 1400, Height = 900 };
        System.Windows.Documents.TextElement.SetForeground(host, Ui.Res("Texte")); System.Windows.Documents.TextElement.SetFontFamily(host, w.FontFamily);
        async Task Settle() { for (int k = 0; k < 3; k++) { host.Measure(new Size(1400, 900)); host.Arrange(new Rect(0, 0, 1400, 900)); host.UpdateLayout(); await Task.Delay(120); } }
        async Task Snap(string file)
        {
            await w.RealSizeReadyAsync(); await Settle();
            var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(1400, 900, 96, 96, System.Windows.Media.PixelFormats.Pbgra32); rtb.Render(host);
            var enc = new System.Windows.Media.Imaging.PngBitmapEncoder(); enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
            using var fs = System.IO.File.Create(System.IO.Path.Combine(dir, file + ".png")); enc.Save(fs);
        }
        static IEnumerable<DependencyObject> Under(DependencyObject d) => LogicalTreeHelper.GetChildren(d).OfType<DependencyObject>().SelectMany(c => Under(c).Prepend(c));
        T Find<T>(string n) where T : DependencyObject => Under(w._side).OfType<T>().FirstOrDefault(c => AutomationProperties.GetName(c) == n) ?? throw new InvalidOperationException("Commande introuvable : " + n);
        async Task Pick(string list, Func<ComboBoxItem, bool> which) { var c = Find<ComboBox>(list); c.SelectedItem = c.Items.OfType<ComboBoxItem>().First(which); await Settle(); }
        async Task Click(Button b) { b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); await Settle(); }
        string Enemies(int z) => string.Join(", ", w._s.Stops[z].Enemies.Select(e => $"{label(e.Character)} x{e.Count}")) + $" ({w._s.Stops[z].Rhythm}, {w._s.Stops[z].Side})";
        var log = new List<string> { "Carte : " + name };
        void Is(bool ok, string what) => log.Add((ok ? "RÉUSSI : " : "ÉCHEC : ") + what);

        w.SelectStop(1); await Settle(); string start = Enemies(1), other = Enemies(0); log.Add("Zone 2 au départ : " + start);
        var first = w._s.Stops[1].Enemies[0].Character; int count = w._s.Stops[1].Enemies[0].Count;
        await Pick("Ennemi 1 de la zone", i => i.Tag is string t && t != first && !LevelBuilder.IsBoss(t));
        Is(w._s.Stops[1].Enemies[0].Character != first, "ennemi remplacé : " + Enemies(1));
        bool room = w._s.Stops[1].Total < NewMapBuilder.MaxEnemiesPerStop; int now = w._s.Stops[1].Enemies[0].Count;
        await Click(Under(w._side).OfType<Button>().First(b => AutomationProperties.GetName(b) == "Plus d'ennemis 1" || b.ToolTip as string == "Plus d'ennemis 1"));
        Is(w._s.Stops[1].Enemies[0].Count == (room ? now + 1 : now), $"nombre {now} ➜ {w._s.Stops[1].Enemies[0].Count}");
        await Pick("Côté d'arrivée", i => !Equals(i.Tag, w._s.Stops[1].Side)); await Pick("Arrivée des ennemis", i => !Equals(i.Tag, w._s.Stops[1].Rhythm));
        log.Add("Zone 2 réglée : " + Enemies(1)); w._scroll.ScrollToHorizontalOffset(Math.Max(0, w.ToCanvasX(NewMapBuilder.StopX(w._s, w._s.Stops[1])) - 60));
        await Snap("ennemis_1_zone");
        Is(Enemies(0) == other, "zone 1 inchangée");
        for (int k = 0; k < 10 && Enemies(1) != start && w._undo.Count > 0; k++) w.Undo();
        Is(Enemies(1) == start, "annulations jusqu'au départ");

        int from = w._s.Stops.FindIndex(x => x.Crates > 0);
        if (from < 0) log.Add("Aucun objet cassable sur cette carte : copie non essayée.");
        else
        {
            int to = from == 1 ? 2 : 1, n = w._s.Stops[to].Crates; var source = NewMapBuilder.CratePlaces(w._s, w._s.Stops[from])[0];
            w._item = (DragKind.Crate, from, 0); w.SelectStop(from); await Settle();
            await Pick("Copier l'élément dans une zone", i => Equals(i.Tag, to));
            var got = NewMapBuilder.CratePlaces(w._s, w._s.Stops[to]);
            Is(w._s.Stops[to].Crates == n + 1 && got[^1].Object == source.Object && got[^1].Pickup == source.Pickup, $"objet copié de la zone {from + 1} à la zone {to + 1} : {n} ➜ {w._s.Stops[to].Crates}, {got.LastOrDefault()}");
            w._scroll.ScrollToHorizontalOffset(Math.Max(0, w.ToCanvasX(NewMapBuilder.StopX(w._s, w._s.Stops[to])) - 60)); await Snap("ennemis_2_copie");
            w.Undo(); Is(w._s.Stops[to].Crates == n, "copie annulée");
            w._item = (DragKind.Crate, from, 0); w.SelectStop(from); await Settle(); int all = w._s.Stops.Sum(x => x.Crates);
            await Pick("Copier l'élément dans une zone", i => Equals(i.Tag, -1));
            log.Add($"Copie dans toutes les autres zones : {all} ➜ {w._s.Stops.Sum(x => x.Crates)} objets, {w._s.Stops.Count} zones");
        }
        foreach (var l in log) Services.Log("Essai ennemis : " + l);
        w._lookEnd = true; lock (w._files) w._textures?.Dispose();
    }
}
