using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Sor4.Core.Characters;
using Sor4.Core.Levels;
using Sor4.Core.Textures;

namespace Sor4.App.Pages;

/// <summary>
/// Éditeur visuel, éléments à taille réelle : le dessin du jeu, à l'échelle de la carte, posé sur son point d'appui.
/// Les images sont lues en arrière-plan dans le jeu installé ; tant qu'une image manque, l'icône reste affichée.
/// </summary>
public sealed partial class VisualLevelEditor
{
    private sealed record RealLook(BitmapSource Picture, byte[] Alpha, double AnchorX, double AnchorY);

    /// <summary>Dessin d'un élément. Il s'attrape sur ses pixels visibles : une chaîne ou un nuage de vapeur ne cache pas les éléments derrière.</summary>
    private sealed class SpriteImage : Image
    {
        private const double Reach = 7;   // marge en pixels d'écran, pour les objets fins (couteau, barre de fer)
        public required RealLook Look { get; init; }
        public required double Zoom { get; init; }

        public void MoveTo(double cx, double cy) { Canvas.SetLeft(this, cx - Look.AnchorX * Zoom); Canvas.SetTop(this, cy - Look.AnchorY * Zoom); }

        protected override HitTestResult? HitTestCore(PointHitTestParameters p)
        {
            int w = Look.Picture.PixelWidth, h = Look.Picture.PixelHeight, r = (int)Math.Ceiling(Reach / Zoom);
            int x = (int)(p.HitPoint.X / Zoom), y = (int)(p.HitPoint.Y / Zoom), step = Math.Max(1, r / 6);
            for (int j = Math.Max(0, y - r); j <= Math.Min(h - 1, y + r); j += step)
                for (int i = Math.Max(0, x - r); i <= Math.Min(w - 1, x + r); i += step)
                    if (Look.Alpha[j * w + i] >= 100) return new PointHitTestResult(this, p.HitPoint);
            return null;
        }
    }

    private const string FlameKey = "flamme:";
    private readonly CheckBox _real = new() { Content = "📏 Taille réelle", IsChecked = true, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 8, 0) };
    private readonly Dictionary<string, RealLook?> _looks = new(StringComparer.Ordinal);
    private readonly HashSet<string> _asked = new(StringComparer.Ordinal);
    private Task _lookWork = Task.CompletedTask, _pictureWork = Task.CompletedTask;
    private ObjectLooks? _source;
    private GameTextures? _textures;
    private SpriteImage? _ghost;
    private string? _pictureKey;
    private readonly object _files = new();
    private volatile bool _lookEnd;

    private bool RealSize => _real.IsChecked == true;

    private void InitRealSize()
    {
        System.Windows.Automation.AutomationProperties.SetName(_real, "Éléments à taille réelle");
        _real.ToolTip = "Montre les éléments avec leur dessin et leur taille dans le jeu. Décochez pour retrouver les icônes.";
        void Changed(object _, RoutedEventArgs __) { HideGhost(); Redraw(); }
        _real.Checked += Changed; _real.Unchecked += Changed;
        _canvas.MouseLeave += (_, _) => HideGhost();
        _lightKind.SelectionChanged += (_, _) => { HideGhost(); if (KeyToAdd() is { } k) Look(k); };
        // Fichiers du jeu fermés avant de rendre la main : sinon « Enregistrer et jouer » les trouverait occupés.
        Closed += (_, _) => { _lookEnd = true; lock (_files) _textures?.Dispose(); };
    }

    /// <summary>Dessin d'un élément du jeu, ou null s'il n'est pas (encore) disponible.</summary>
    private RealLook? Look(string key)
    {
        if (!RealSize) return null;
        if (_looks.TryGetValue(key, out var l)) return l;
        if (_asked.Add(key) && Services.Studio is { } studio) _lookWork = LoadLookAsync(_lookWork, key, studio);
        return null;
    }

    private async Task LoadLookAsync(Task before, string key, Sor4.Core.ModStudio studio)
    {
        await before;
        if (_lookEnd) return;
        RealLook? look = null;
        try
        {
            look = await Task.Run(() =>
            {
                var bf = _source == null ? studio.LoadBase() : null; ObjectLook? o;
                lock (_files)
                {
                    if (_lookEnd) return null;
                    if (_source == null)
                    {
                        var tx = _textures = new GameTextures(studio.Game.DataDir);
                        _source = new ObjectLooks(bf!, n => tx.Sprite(bf!, n));
                    }
                    o = key.StartsWith(FlameKey, StringComparison.Ordinal) ? _source.Flame(key[FlameKey.Length..]) : _source.Object(key);
                }
                if (o == null) return null;
                var alpha = new byte[o.Image.Width * o.Image.Height];
                for (int i = 0; i < alpha.Length; i++) alpha[i] = o.Image.Pixels[i * 4 + 3];
                return new RealLook(CharactersPage.ToBitmap(o.Image), alpha, o.AnchorX, o.AnchorY);
            });
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        { Services.Log($"Éditeur visuel, dessin de {key} : {ex.Message}"); }   // l'icône reste
        _looks[key] = look;
        // Pendant un glisser-déposer, on ne refait pas l'affichage : l'élément tenu disparaîtrait. Il est refait au lâcher.
        if (look != null && !_lookEnd && !_retouch && _drag == DragKind.None) Redraw();
    }

    private SpriteImage Sprite(RealLook l)
    {
        var img = new SpriteImage { Look = l, Zoom = _z, Source = l.Picture, Width = l.Picture.PixelWidth * _z, Height = l.Picture.PixelHeight * _z, Stretch = Stretch.Fill };
        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
        return img;
    }

    /// <summary>Pose un élément à sa taille réelle, ou son icône à défaut. Ce qui est plus bas sur la carte passe devant, comme dans le jeu.</summary>
    private FrameworkElement PutObject(string key, FrameworkElement icon, double cx, double cy, double halfW = 10, double h = 22)
    {
        if (Look(key) is not { } l) { Put(icon, cx, cy, halfW, h); Panel.SetZIndex(icon, 1_000_000); return icon; }
        var el = Sprite(l);
        el.ToolTip = icon.ToolTip; el.Tag = icon.Tag; el.Cursor = icon.Cursor;
        el.MoveTo(cx, cy); Panel.SetZIndex(el, 1000 + (int)Math.Max(0, cy)); _overlay.Children.Add(el);
        return el;
    }

    /// <summary>Déplace l'élément tenu à la souris, dessin ou icône.</summary>
    private static void MoveElement(FrameworkElement? el, double cx, double cy)
    {
        if (el is SpriteImage s) s.MoveTo(cx, cy);
        else if (el != null) { Canvas.SetLeft(el, cx - 10); Canvas.SetTop(el, cy - 22); }
    }

    private static string PropObject(MapProps.PropKind k) => k.Key == "rocher" ? MapProps.Liana : k.Object;

    private string? KeyToAdd() => PropToAdd() is { } p && MapProps.Find(p) is { } kind ? PropObject(kind) : LightToAdd() is { } l ? FlameKey + l.Kind : ItemKeyToAdd();

    /// <summary>Élément à ajouter, montré sous la souris à l'endroit exact où il sera posé.</summary>
    private void ShowGhost(Point p)
    {
        if (_retouch || KeyToAdd() is not { } key || Look(key) is not { } l) { HideGhost(); return; }
        double cx = p.X, cy = p.Y;
        if (LightToAdd() == null)
        {
            double gx = ToGameX(p.X);
            var st = _s.Stops.FirstOrDefault(s => { var (zx, zw) = NewMapBuilder.Zone(_s, s); return gx >= zx && gx <= zx + zw; });
            if (st == null) { HideGhost(); return; }   // hors d'une zone de combat, l'ajout est refusé
            var (x, y) = MapSpot.FromGame(_s, st, gx, ToGameY(p.Y)).ToGame(_s, st);
            cx = ToCanvasX(x); cy = ToCanvasY(y);
        }
        if (_ghost == null || _ghost.Look != l || _ghost.Zoom != _z)
        {
            HideGhost();
            _ghost = Sprite(l); _ghost.Opacity = 0.6; _ghost.IsHitTestVisible = false;
            _canvas.Children.Add(_ghost);
        }
        _ghost.MoveTo(cx, cy);
    }

    private void HideGhost() { if (_ghost != null) _canvas.Children.Remove(_ghost); _ghost = null; }

    /// <summary>
    /// Carte affichée avec ce que le logiciel y peindra (appliques, tonneaux, cellule de la grille, entrée, lance-flammes).
    /// Refaite en arrière-plan, peu après le dernier changement ; la retouche travaille toujours sur l'image nue.
    /// </summary>
    private void RefreshPicture()
    {
        string key = $"{System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(_image)}|{_z}|" + (_retouch || !RealSize ? "nue" :
            $"{_s.FloorBottomPx}|{_s.FloorTopPx}|" + string.Join(";", MapSupports.Effective(_s).Where(l => l.Support).Select(l => $"{l.Kind},{l.XPx},{l.YPx}")) +
            "|" + string.Join(";", _s.Stops.Where(s => s.Event != StopEvent.None).Select(s => $"{s.Event},{s.Position},{s.EventSpot?.X},{s.EventSpot?.Depth}")));
        if (key == _pictureKey) return;
        _pictureKey = key; _pictureWork = PaintPictureAsync(key, _retouch || !RealSize);
    }

    private async Task PaintPictureAsync(string key, bool bare)
    {
        if (!bare) await Task.Delay(200);
        if (key != _pictureKey) return;
        var image = _image; var spec = _s.Clone(); int width = PictureWidth();
        try
        {
            var bmp = await Task.Run(() => LevelsPage.ToBitmap(bare ? image : MapSupports.Paint(image, spec), width));
            if (key == _pictureKey) _picture.Source = bmp;
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or IndexOutOfRangeException) { Services.Log("Éditeur visuel, aperçu de la carte : " + ex); }
    }

    /// <summary>Attend les dessins demandés (mode capture).</summary>
    private async Task RealSizeReadyAsync()
    {
        for (Task a = _lookWork, b = _pictureWork; ; a = _lookWork, b = _pictureWork) { await a; await b; if (a == _lookWork && b == _pictureWork) return; }
    }
}
