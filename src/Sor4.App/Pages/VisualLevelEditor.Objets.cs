using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Sor4.Core.Levels;

namespace Sor4.App.Pages;

// Éditeur visuel : ajout, réglage et retrait de chaque élément, un par un (1.6.0).
public sealed partial class VisualLevelEditor
{
    private const string ItemTag = "objet:";
    private (DragKind Kind, int A, int B)? _item;   // élément choisi

    private string TagToAdd() => (_lightKind.SelectedItem as ComboBoxItem)?.Tag as string ?? "";
    private static MapItemType ItemType(DragKind k) => k switch { DragKind.Crate => MapItemType.Crate, DragKind.Ground => MapItemType.Ground, _ => MapItemType.Trap };
    private static string NameOf(IEnumerable<(string Path, string Label)> list, string? path) => list.FirstOrDefault(k => k.Path == path).Label ?? path ?? "";

    /// <summary>Liste « Ajouter », par familles. Ce que le jeu ne sait pas afficher dans une arène n'y figure pas.</summary>
    private void FillPalette()
    {
        void Group(string t) => _lightKind.Items.Add(new ComboBoxItem { Content = "— " + t + " —", IsEnabled = false, FontWeight = FontWeights.Bold });
        void Add(string label, string tag) => _lightKind.Items.Add(new ComboBoxItem { Content = "➕ " + label, Tag = tag });
        bool level = _s.Arena == null;
        if (level) { Group("À casser"); foreach (var k in NewMapBuilder.CrateKinds) Add(k.Label, ItemTag + "caisse:" + k.Path); }
        Group("À ramasser"); foreach (var k in NewMapBuilder.LootItems) Add(k.Label, ItemTag + "sol:" + k.Path);
        Group("Pièges"); foreach (var k in MapEffects.TrapKinds.Where(k => k.Value != TrapKind.None && (level || NewMapBuilder.TrapWorksInArena(k.Value)))) Add(k.Label, ItemTag + "piege:" + k.Value);
        if (level) { Group("Événements"); foreach (var k in MapEffects.Events.Where(k => k.Value != StopEvent.None)) Add(k.Label, ItemTag + "evt:" + k.Value); }
        Group("Éléments du jeu"); foreach (var k in MapProps.All.Where(k => level || k.Arena)) Add(k.Icon + " " + k.Label, PropTag + k.Key);
        Group("Flammes"); foreach (var k in MapEffects.LightKinds) Add(k.Label, k.Key);
        _lightKind.SelectedIndex = 0;
    }

    /// <summary>Dessin montré sous la souris pour un objet ou un piège (rien pour un événement).</summary>
    private string? ItemKeyToAdd()
    {
        var p = TagToAdd().Split(':', 3);
        return p.Length < 3 || p[0] + ":" != ItemTag ? null
            : p[1] == "piege" ? MapEffects.TrapKinds.First(k => k.Value == Enum.Parse<TrapKind>(p[2])).Hazard : p[1] == "evt" ? null : p[2];
    }

    /// <summary>Pose un objet, un piège ou un événement dans la zone visée ; renvoie la raison du refus, ou null.</summary>
    private string? TryAddItem(string tag, double x, double y)
    {
        int i = _s.Stops.FindIndex(st => { var (zx, zw) = NewMapBuilder.Zone(_s, st); return x >= zx && x <= zx + zw; });
        if (i < 0) return "Cliquez à l'intérieur d'une zone de combat ⚔️ : c'est là que le jeu pose ses objets, ses pièges et ses événements.";
        var st = _s.Stops[i]; var p = tag.Split(':', 3);
        Snapshot();
        string? why = p[1] switch
        {
            "caisse" => MapItems.AddCrate(_s, st, p[2], NewMapBuilder.DrawLoot(_s, i, st, st.Crates + 1).LastOrDefault(), x, y),
            "sol" => MapItems.AddGround(_s, st, p[2], x, y),
            "piege" => MapItems.AddTrap(_s, st, Enum.Parse<TrapKind>(p[2]), x, y),
            _ => MapItems.SetEvent(_s, st, Enum.Parse<StopEvent>(p[2]), x, y),
        };
        if (why != null) { _undo.Pop(); UpdateStatus(); return why; }
        _item = p[1] switch
        {
            "caisse" => (DragKind.Crate, i, st.Crates - 1), "sol" => (DragKind.Ground, i, st.GroundItems - 1),
            "piege" => (DragKind.Trap, i, st.Traps - 1), _ => (DragKind.Event, i, 0),
        };
        SelectStop(i);
        return null;
    }

    /// <summary>Place actuelle de l'élément choisi, en unités du jeu ; null s'il n'existe plus.</summary>
    private (double X, double Y)? ItemPlace()
    {
        if (_item is not { } t) return null;
        if (t.Kind == DragKind.Light)
            return t.A >= 0 && t.A < _s.Lights.Count ? (NewMapBuilder.Left + _s.Lights[t.A].XPx / NewMapBuilder.PxPerUnit, ToGameY((_s.HeightPx - _s.Lights[t.A].YPx) * _z)) : null;
        if (t.A < 0 || t.A >= _s.Stops.Count) return null;
        var st = _s.Stops[t.A];
        double ax = NewMapBuilder.StopX(_s, st), low = ToGameY(FloorCanvasY(_s.FloorBottomPx)), high = ToGameY(FloorCanvasY(_s.FloorTopPx));
        switch (t.Kind)
        {
            case DragKind.Crate when _s.Arena == null: { var l = NewMapBuilder.CratePlaces(_s, st); return t.B < l.Count ? (l[t.B].X, l[t.B].Y) : null; }
            case DragKind.Ground: { var l = MapEffects.GroundPlaces(_s, st); return t.B < l.Count ? (l[t.B].X, l[t.B].Y) : null; }
            case DragKind.Trap: { foreach (var q in MapEffects.TrapPlaces(_s, st)) if (q.Index == t.B) return (q.X, q.Y); return null; }
            case DragKind.Prop: { foreach (var q in MapProps.Places(_s, st)) if (q.Index == t.B) return (q.X, q.Y); return null; }
            case DragKind.Event:
                return st.Event switch
                {
                    StopEvent.Gate => (MapEffects.GateX(ax, st), high), StopEvent.DoorBreak => (MapEffects.DoorX(ax, st), high),
                    StopEvent.FlameThrowers => (ax + NewMapBuilder.NozzleInset, MapEffects.FlameY(st, low, high)), _ => null,
                };
        }
        return null;
    }

    /// <summary>Repère sous l'élément choisi.</summary>
    private void DrawItemMark()
    {
        if (ItemPlace() is not { } at) return;
        double w = Math.Max(26, 110 * _z), h = w * 0.4;
        var mark = new Ellipse { Width = w, Height = h, Stroke = B(255, 255, 230, 90), StrokeThickness = 3, Fill = B(60, 255, 230, 90), IsHitTestVisible = false };
        Panel.SetZIndex(mark, 100000);   // devant les grands éléments, sinon le repère se perd derrière
        _overlay.Children.Add(Positioned(mark, ToCanvasX(at.X) - w / 2, ToCanvasY(at.Y) - h / 2));
    }

    private void MoveItem(double x, double y)
    {
        if (_item is not { } t || ItemPlace() == null) return;
        Snapshot();
        switch (t.Kind)
        {
            case DragKind.Light:
                _s.Lights[t.A].XPx = (int)Math.Round(Math.Clamp((x - NewMapBuilder.Left) * NewMapBuilder.PxPerUnit, 0, _s.WidthPx));
                _s.Lights[t.A].YPx = (int)Math.Round(Math.Clamp(_s.HeightPx - ToCanvasY(y) / _z, 0, _s.HeightPx));
                break;
            case DragKind.Prop: _s.Stops[t.A].Props[t.B].Spot = MapSpot.FromGame(_s, _s.Stops[t.A], x, y); break;
            case DragKind.Event:
                var st = _s.Stops[t.A]; var at = MapSpot.FromGame(_s, st, x, y);
                st.EventSpot = st.Event == StopEvent.FlameThrowers ? new MapSpot { Depth = at.Depth } : new MapSpot { X = at.X };
                break;
            default: MapItems.Move(_s, _s.Stops[t.A], ItemType(t.Kind), t.B, x, y); break;
        }
        SelectStop(_selected);
    }

    private void ChangeItem(string? kind, string? item)
    {
        if (_item is not { } t || ItemPlace() == null) return;
        Snapshot(); MapItems.Change(_s, _s.Stops[t.A], ItemType(t.Kind), t.B, kind, item); SelectStop(_selected);
    }

    private void RemoveItem()
    {
        if (_item is not { } t || ItemPlace() == null) return;
        Snapshot();
        switch (t.Kind)
        {
            case DragKind.Light: _s.Lights.RemoveAt(t.A); break;
            case DragKind.Prop: _s.Stops[t.A].Props.RemoveAt(t.B); break;
            case DragKind.Event: _s.Stops[t.A].Event = StopEvent.None; _s.Stops[t.A].EventSpot = null; break;
            default: MapItems.Remove(_s, _s.Stops[t.A], ItemType(t.Kind), t.B); break;
        }
        _item = null; SelectStop(_selected);
    }

    /// <summary>Réglages de l'élément choisi, en haut du panneau de droite.</summary>
    private void ItemPanel()
    {
        if (ItemPlace() is not { } at) { _item = null; return; }
        var t = _item!.Value; var st = t.Kind == DragKind.Light ? null : _s.Stops[t.A];
        var box = Ui.Stack();
        void Choice(string label, IEnumerable<(string Key, string Label)> list, string now, Action<string> set)
        {
            var c = new ComboBox { Width = 250, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 6) };
            AutomationProperties.SetName(c, label + " de l'élément");
            foreach (var (k, l) in list) c.Items.Add(new ComboBoxItem { Content = l, Tag = k });
            c.SelectedItem = c.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == now);
            c.SelectionChanged += (_, _) => { if ((c.SelectedItem as ComboBoxItem)?.Tag is string k && k != now) Dispatcher.BeginInvoke(() => set(k)); };
            box.Children.Add(Ui.Text(label, 12.5)); box.Children.Add(c);
        }
        string title;
        switch (t.Kind)
        {
            case DragKind.Crate:
                var cr = NewMapBuilder.CratePlaces(_s, st!)[t.B]; title = NameOf(NewMapBuilder.CrateKinds, cr.Object);
                Choice("Objet", NewMapBuilder.CrateKinds.Select(k => (k.Path, k.Label)), cr.Object, k => ChangeItem(k, null));
                Choice("Contenu", NewMapBuilder.LootItems.Select(k => (k.Path, k.Label)).Prepend(("", "— Vide")), cr.Pickup ?? "", k => ChangeItem(null, k));
                break;
            case DragKind.Ground:
                var gr = MapEffects.GroundPlaces(_s, st!)[t.B]; title = NameOf(NewMapBuilder.LootItems.Select(k => (k.Path, k.Label)), gr.Item);
                Choice("Objet à ramasser", NewMapBuilder.LootItems.Select(k => (k.Path, k.Label)), gr.Item, k => ChangeItem(null, k));
                break;
            case DragKind.Trap:
                title = MapEffects.TrapKinds.First(k => k.Value == st!.Trap).Label;
                Choice("Piège (toute la zone)", MapEffects.TrapKinds.Where(k => k.Value != TrapKind.None && (_s.Arena == null || NewMapBuilder.TrapWorksInArena(k.Value))).Select(k => (k.Value.ToString(), k.Label)),
                    st!.Trap.ToString(), k => { Snapshot(); st.Trap = Enum.Parse<TrapKind>(k); SelectStop(_selected); });
                break;
            case DragKind.Event:
                title = MapEffects.Events.First(k => k.Value == st!.Event).Label;
                Choice("Événement", MapEffects.Events.Where(k => k.Value != StopEvent.None).Select(k => (k.Value.ToString(), k.Label)),
                    st!.Event.ToString(), k => { Snapshot(); st.Event = Enum.Parse<StopEvent>(k); st.EventSpot = null; SelectStop(_selected); });
                break;
            case DragKind.Prop: title = MapProps.Places(_s, st!).First(q => q.Index == t.B).Kind is { } pk ? pk.Icon + " " + pk.Label : ""; break;
            default: title = MapEffects.LightKinds.FirstOrDefault(k => k.Key == _s.Lights[t.A].Kind)?.Label ?? "🔥 Flamme"; break;
        }
        var head = Ui.Text(title, 15, FontWeights.Bold); head.TextWrapping = TextWrapping.Wrap; box.Children.Insert(0, head);

        // Position exacte, en pixels de l'image comme dans la barre du bas.
        double px = Math.Round((at.X - NewMapBuilder.Left) * NewMapBuilder.PxPerUnit), py = Math.Round(_s.HeightPx - ToCanvasY(at.Y) / _z);
        UIElement Field(string label, double now, Action<double> set)
        {
            var f = new TextBox { Text = now.ToString(CultureInfo.InvariantCulture), Width = 70 };
            AutomationProperties.SetName(f, label + " en pixels");
            void Apply()
            {
                if (!double.TryParse(f.Text.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out double v)) { f.Text = now.ToString(CultureInfo.InvariantCulture); return; }
                if (v != now && _item == t) { _item = t; set(v); }
            }
            f.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Apply(); e.Handled = true; } };
            return Ui.Row(new TextBlock { Text = label, Width = 120, VerticalAlignment = VerticalAlignment.Center, Foreground = Ui.Res("Texte") }, f, Ui.Button("OK", (_, _) => Apply()));
        }
        bool flames = st?.Event == StopEvent.FlameThrowers;
        if (t.Kind != DragKind.Event || !flames) box.Children.Add(Field("↔️ Position", px, v => MoveItem(NewMapBuilder.Left + v / NewMapBuilder.PxPerUnit, at.Y)));
        if (t.Kind != DragKind.Event || flames) box.Children.Add(Field("↕️ Hauteur", py, v => MoveItem(at.X, ToGameY((_s.HeightPx - v) * _z))));
        var del = Ui.Button("🗑️ Retirer", (_, _) => RemoveItem());
        AutomationProperties.SetName(del, "Retirer l'élément");
        box.Children.Add(del);
        if (t.Kind != DragKind.Light && _s.Arena == null && _s.Stops.Count > 1) box.Children.Add(CopyChoice(t));
        _side.Children.Add(Ui.Card(box, Ui.Res("Orange")));
    }
}
