using System.Collections.Concurrent;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Sor4.Core.Characters;
using Sor4.Core.Textures;

namespace Sor4.App.Pages;

/// <summary>Contrôle des images d'un personnage avant son enregistrement.</summary>
public sealed partial class CharactersPage
{
    /// <summary>Image à vérifier : ce qui paraît anormal y est entouré.</summary>
    private sealed record Doubt(string Name, RgbaImage Image, IReadOnlyList<Flaw> Flaws);

    private const int DoubtsShown = 12;

    private static string FlawText(FlawKind k) => k switch { FlawKind.Hole => "Trou dans un vêtement", FlawKind.Detached => "Morceau détaché", _ => "Tache sur un vêtement" };

    /// <summary>Montre les images douteuses et demande quoi faire. Vrai : enregistrer quand même.</summary>
    private static bool AcceptDoubts(string name, IReadOnlyCollection<Doubt> doubts)
    {
        Services.Log($"Contrôle de {name} : {doubts.Count} image(s) à vérifier : {string.Join(", ", doubts.OrderBy(d => d.Name).Select(d => d.Name[(d.Name.LastIndexOf('/') + 1)..] + " " + string.Join("+", d.Flaws.Select(f => f.Kind).Distinct())))}.");
        if (MainWindow.ShotDir != null) { ShotDoubts(doubts); return true; }
        string text = doubts.Count == 1 ? $"🔎 Une image de « {name} » est à vérifier." : $"🔎 {doubts.Count} images de « {name} » sont à vérifier.";
        return ThemedDialog.Ask(text + " Ce qui paraît anormal est entouré. Ce contrôle peut se tromper : à vous de juger.\n\nEnregistrer ce personnage ?", "Enregistrer quand même", "Ne pas enregistrer", DoubtGallery(doubts));
    }

    private static void ShotDoubts(IReadOnlyCollection<Doubt> doubts)
    {
        // Mode capture : la galerie est enregistrée en image, personne n'est là pour répondre.
        var view = new Border { Background = Ui.Res("Panneau"), Padding = new Thickness(16), Width = 480, Child = DoubtGallery(doubts) };
        view.Measure(new Size(480, double.PositiveInfinity)); view.Arrange(new Rect(view.DesiredSize)); view.UpdateLayout();
        var shot = new RenderTargetBitmap((int)view.ActualWidth, (int)Math.Ceiling(view.ActualHeight), 96, 96, PixelFormats.Pbgra32); shot.Render(view);
        var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(shot));
        using var file = System.IO.File.Create(System.IO.Path.Combine(MainWindow.ShotDir!, "a_verifier.png")); png.Save(file);
    }

    /// <summary>Mode capture : images d'un personnage créé, abîmées exprès, pour voir ce que le contrôle en dit.</summary>
    private static void ShotDamaged()
    {
        var studio = Services.Studio!; var c = studio.State.Characters.First(x => x.Outfit == PhotoCharacter.BodyOutfit); var save = PhotoSave.Read(studio.CharacterDir(c.Id));
        var painter = Painter(new PhotoDraft { Colors = save.Colors, Heads = new(save.Heads) }); var bf = studio.LoadBase(); var doubts = new List<Doubt>(); int n = 0;
        using var files = new Sor4.Core.Levels.GameTextures(studio.Game.DataDir);
        foreach (var name in NewCharacterBuilder.Textures(bf, c.Source, c.Outfit))
        {
            if (doubts.Count >= 14) break;
            var game = files.Texture(name); if (game == null || PhotoCharacter.ChinOf(name) is not { } chin) continue;
            if (game.Premultiplied) game = TextureCodec.Unpremultiply(game);
            var done = painter.Paint(name, game); if (ReferenceEquals(done, game)) continue;
            var px = done.Pixels; bool cut = n++ % 2 == 0; int y0 = (int)chin.Y + (cut ? 8 : 60), y1 = y0 + (cut ? 26 : 22);
            for (int y = Math.Max(0, y0); y < Math.Min(done.Height, y1); y++)
                for (int x = 0; x < done.Width; x++) if (cut || Math.Abs(x - chin.X) < 12) px[(y * done.Width + x) * 4 + 3] = 0;
            var flaws = CharacterCheck.Check(game, done, save.Colors, true, chin); if (flaws.Count > 0) doubts.Add(new Doubt(name, done, flaws));
        }
        Services.Log($"Essai du contrôle : {n} images abîmées, {doubts.Count} signalées.");
        AcceptDoubts(c.Name, doubts);
    }

    private static UIElement DoubtGallery(IReadOnlyCollection<Doubt> doubts)
    {
        var all = new WrapPanel();
        foreach (var d in doubts.OrderByDescending(d => d.Flaws.Max(f => f.Size)).Take(DoubtsShown))
        {
            var f = d.Flaws.OrderByDescending(x => x.Size).First(); const double side = 128;
            int half = Math.Max(f.Right - f.Left, f.Bottom - f.Top) / 2 + 50, cx = (f.Left + f.Right) / 2, cy = (f.Top + f.Bottom) / 2; double k = side / (2.0 * half);
            var canvas = new Canvas { Width = side, Height = side, ClipToBounds = true, Background = new SolidColorBrush(Color.FromRgb(86, 88, 108)) };
            var img = new Image { Source = ToBitmap(d.Image), Width = d.Image.Width * k, Height = d.Image.Height * k }; RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            Canvas.SetLeft(img, (half - cx) * k); Canvas.SetTop(img, (half - cy) * k); canvas.Children.Add(img);
            var ring = new System.Windows.Shapes.Ellipse { Width = (f.Right - f.Left + 24) * k, Height = (f.Bottom - f.Top + 24) * k, Stroke = Ui.Res("Orange"), StrokeThickness = 2.5 };
            Canvas.SetLeft(ring, (f.Left - 12 - cx + half) * k); Canvas.SetTop(ring, (f.Top - 12 - cy + half) * k); canvas.Children.Add(ring);
            AutomationProperties.SetName(img, FlawText(f.Kind));
            var label = Ui.Muted(FlawText(f.Kind)); label.Width = side; label.TextWrapping = TextWrapping.Wrap;
            var one = Ui.Stack(canvas, label); one.Margin = new Thickness(0, 0, 8, 8); all.Children.Add(one);
        }
        return doubts.Count <= DoubtsShown ? all : Ui.Stack(all, Ui.Muted($"… et {doubts.Count - DoubtsShown} autres images."));
    }
}
