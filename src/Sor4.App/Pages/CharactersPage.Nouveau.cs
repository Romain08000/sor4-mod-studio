using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Sor4.Core.Characters;
using Sor4.Core.Textures;

namespace Sor4.App.Pages;

/// <summary>Étape ④ : un personnage en plus dans la sélection, avec la tenue et les couleurs choisies au-dessus.</summary>
public sealed partial class CharactersPage
{
    private IReadOnlyDictionary<string, (string Character, double Health, bool Weapons)> _sources =
        new Dictionary<string, (string, double, bool)>();
    private TextBox? _newName;
    private Slider? _newHealth, _newDamage;
    private CheckBox? _newWeapons;
    private TextBlock? _newFrom, _newHealthText, _newDamageText, _newNameText;

    private UIElement NewCharacterCard()
    {
        _newName = new TextBox { Width = 260, MaxLength = 24, FontSize = 15 };
        AutomationProperties.SetName(_newName, "Nom du nouveau personnage");
        _newHealth = HSlider(NewCharacter.MinHealth, NewCharacter.MaxHealth, 100); _newHealth.IsSnapToTickEnabled = true; _newHealth.TickFrequency = 5;
        _newDamage = HSlider(NewCharacter.MinDamage * 100, NewCharacter.MaxDamage * 100, 100); _newDamage.IsSnapToTickEnabled = true; _newDamage.TickFrequency = 5;
        AutomationProperties.SetName(_newHealth, "Vie du nouveau personnage"); AutomationProperties.SetName(_newDamage, "Force du nouveau personnage");
        _newWeapons = new CheckBox { Content = "Peut ramasser les armes", FontSize = 14, Margin = new Thickness(0, 4, 0, 8), Foreground = Brushes.White };
        _newFrom = Ui.Text("", 14, FontWeights.SemiBold); _newHealthText = Ui.Text("", 14); _newDamageText = Ui.Text("", 14); _newNameText = Ui.Muted("");
        _newName.TextChanged += (_, _) => NewTexts(); _newHealth.ValueChanged += (_, _) => NewTexts(); _newDamage.ValueChanged += (_, _) => NewTexts();
        NewTexts();
        return Ui.Card(Ui.Stack(
            Ui.Sub("④ Ou un personnage en plus 🌟"),
            Ui.Muted("Il s'ajoute à droite de la rangée de Shiva, à la sélection du personnage. Celui dont il part ne change pas. " +
                     "Il reprend ses coups et ses animations, avec la tenue choisie en ①, les couleurs choisies en ②, et son propre nom. " +
                     $"{NewCharactersTweak.Max} personnages en plus dans le jeu au maximum."),
            _newFrom,
            Ui.Row(Label("Nom"), _newName), _newNameText,
            _newHealthText, _newHealth, _newDamageText, _newDamage, _newWeapons,
            Ui.Row(Ui.Button("🌟 Créer ce personnage", async (_, _) => await CreateCharacterAsync(), big: true)),
            CreatedCharacters()), Ui.Res("Violet"));
    }

    private void NewTexts()
    {
        string game = NewCharacter.GameName(_newName!.Text);
        _newNameText!.Text = game.Length == 0 ? $"{NewCharacter.MaxNameLength} caractères au plus, lettres et chiffres." : $"Dans le jeu : {game}";
        _newHealthText!.Text = $"Vie : {_newHealth!.Value:0} (la plupart des personnages du jeu ont 100)";
        _newDamageText!.Text = $"Force de ses coups : {_newDamage!.Value:0} % de ceux du personnage de départ";
    }

    private Outfit? BaseOutfit(Outfit? o) => o == null ? null : _outfits.FirstOrDefault(x => x.Character == o.Character && x.Variant == 0);

    /// <summary>Nouveau choix en ① : le personnage en plus part de lui.</summary>
    private void SyncNewCharacter()
    {
        if (_newFrom == null) return;
        var b = BaseOutfit(Target);
        if (b == null || !_sources.TryGetValue(b.Folder, out var s)) { _newFrom.Text = "Personnage de départ : celui-ci ne peut pas servir de départ."; return; }
        _newFrom.Text = $"Personnage de départ : {Target!.Label}";
        _newWeapons!.IsChecked = s.Weapons;
        _newHealth!.Value = Math.Clamp(s.Health, NewCharacter.MinHealth, NewCharacter.MaxHealth);
    }

    private async Task CreateCharacterAsync()
    {
        var studio = Services.Studio; var outfit = Target; var b = BaseOutfit(outfit);
        if (studio == null || outfit == null || b == null || _index == null) return;
        if (!_sources.TryGetValue(b.Folder, out var source)) { MainWindow.ShowInfo("Ce personnage ne peut pas servir de départ. Choisissez-en un autre en ①."); return; }
        string game = NewCharacter.GameName(_newName!.Text);
        if (game.Length == 0) { MainWindow.ShowInfo("Donnez d'abord un nom à votre personnage (lettres ou chiffres)."); return; }
        var old = studio.State.Characters.FirstOrDefault(c => NewCharacter.GameName(c.Name) == game);
        if (old != null && !MainWindow.Confirm($"« {old.Name} » existe déjà. Le remplacer par le nouveau ?")) return;
        if (studio.State.Settings.Characters.Count(c => c.Id != old?.Id) >= NewCharactersTweak.Max)
        { MainWindow.ShowInfo($"Il y a déjà {NewCharactersTweak.Max} personnages en plus dans le jeu. Retirez-en un d'abord."); return; }
        if (outfit.IsPalette) outfit = b;
        var rules = AllRules();
        var c = new NewCharacter
        {
            Id = "p" + Guid.NewGuid().ToString("N")[..10], Name = _newName.Text.Trim(), Source = source.Character, Outfit = outfit.Folder,
            Health = _newHealth!.Value, Damage = _newDamage!.Value / 100, CanPickupWeapons = _newWeapons!.IsChecked == true,
        };
        // Tenue à palette : le nouveau personnage a ses propres images, déjà peintes aux couleurs de cette palette.
        var lut = _palette?.Recolor(rules);
        Func<RgbaImage, RgbaImage>? paint = lut == null ? null : i => CharacterPalette.Apply(i, lut);
        var pose = _basePose ?? _preview; var index = _index;
        var back = _parts.FirstOrDefault(p => ColorMath.ToHex(p.Color) != ColorMath.ToHex(p.Zone.Average ?? p.Color))?.Color;
        int images = 0;
        bool ok = await MainWindow.Instance.RunBusy($"Création de {c.Name}… (ses images sont préparées une à une)", p => Task.Run(() =>
        {
            string dir = studio.CharacterDir(c.Id);
            try
            {
                images = NewCharacterBuilder.ExportImages(studio.Game.DataDir, NewCharacterBuilder.Textures(studio.LoadBase(), c.Source, c.Outfit), dir, rules, p, paint);
                pose ??= CharacterLook.ReadImage(studio.Game.DataDir, CharacterLook.PreviewName(index, outfit.Folder)) ?? throw new InvalidDataException("Pose du personnage illisible.");
                var painted = paint != null ? paint(pose) : rules.Count == 0 ? pose : CharacterLook.Recolor(pose, rules);
                double hue = back?.H ?? CharacterLook.DominantHues(painted).Select(h => h.Hue).FirstOrDefault(210);
                NewCharacterBuilder.DrawGui(dir, painted, new Hsv(hue, 0.6, 0.75));
                studio.AddCharacter(c, old?.Id);
            }
            catch { try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { /* dossier occupé : sans conséquence */ } throw; }
        }), "🌟");
        if (!ok) return;
        MainWindow.Instance.SetStatus($"{c.Name} rejoint la bagarre 🎉");
        MainWindow.ShowInfo($"« {c.Name} » est dans le jeu 🎉\n\n{images} images préparées.\n\nÀ la sélection du personnage, il est à droite de Shiva.");
        Refresh();
    }

    private const string HoldText = "✊ Garde l'arme en main pour frapper (sinon il la lance, comme Shiva)";

    private UIElement CreatedCharacters()
    {
        var studio = Services.Studio!;
        var panel = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        foreach (var c in studio.State.Characters)
        {
            var it = c; bool old = PhotoSave.Outdated(studio.CharacterDir(it.Id));
            bool inGame = studio.State.Settings.Characters.Any(x => x.Id == it.Id);
            var text = Ui.Stack(Ui.Text(it.Name, 17, FontWeights.Bold), Ui.Muted(inGame ? "✅ Dans le jeu" : "💤 Pas dans le jeu"),
                Ui.Muted($"Vie {it.Health:0}, force {it.Damage * 100:0} %" + (old ? "   ✨ mise à jour possible" : "")),
                Ui.Row(Ui.Button(inGame ? "Retirer du jeu" : "Mettre dans le jeu", async (_, _) =>
                {
                    if (!inGame && studio.State.Settings.Characters.Count >= NewCharactersTweak.Max)
                    { MainWindow.ShowInfo($"Il y a déjà {NewCharactersTweak.Max} personnages en plus dans le jeu. Retirez-en un d'abord."); return; }
                    if (await MainWindow.Instance.RunBusy(inGame ? $"{it.Name} quitte le jeu…" : $"{it.Name} rejoint le jeu…",
                        _ => Task.Run(() => { if (inGame) studio.RemoveCharacterFromGame(it.Id); else studio.AddCharacter(it); }), "🌟")) Refresh();
                }),
                Ui.Button("🗑️ Supprimer", async (_, _) =>
                {
                    if (!MainWindow.Confirm($"Supprimer « {it.Name} » et ses images ?")) return;
                    if (await MainWindow.Instance.RunBusy($"Suppression de {it.Name}…", _ => Task.Run(() => studio.DeleteCharacter(it.Id)), "🗑️")) Refresh();
                })));
            var look = Ui.Row(Ui.Button("🎬 Voir en mouvement", (_, _) => PreviewCreated(it)));
            if (PhotoSave.Exists(studio.CharacterDir(it.Id))) look.Children.Add(Ui.Button("🎨 Modifier les couleurs", async (_, _) => await EditColorsAsync(it)));
            if (Sor4.Core.ShareFile.CanShare(studio.CharacterDir(it.Id))) look.Children.Add(ShareBox.For(it));
            text.Children.Add(look);
            var weapons = new CheckBox { Content = "🗡️ Peut ramasser les armes", IsChecked = it.CanPickupWeapons, Margin = new Thickness(0, 4, 0, 0), Foreground = Brushes.White };
            var holds = new CheckBox { Content = HoldText, IsChecked = it.HoldsWeapons, IsEnabled = it.CanPickupWeapons, Margin = new Thickness(0, 4, 0, 0), Foreground = Brushes.White };
            // Checked/Unchecked et non Click : la case marche aussi avec un lecteur d'écran.
            async void Changed(object _, RoutedEventArgs __)
            {
                bool allowed = weapons.IsChecked == true, keep = holds.IsChecked == true;
                await MainWindow.Instance.RunBusy($"Armes de {it.Name}…", p => Task.Run(() => studio.SetCharacterWeapons(it.Id, allowed, keep)), "🗡️");
                Refresh();
            }
            weapons.Checked += Changed; weapons.Unchecked += Changed;
            text.Children.Add(weapons);
            if (it.CanChooseHold) { holds.Checked += Changed; holds.Unchecked += Changed; text.Children.Add(holds); }
            text.Margin = new Thickness(12, 0, 0, 0);
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 24, 6) };
            if (Picture(Path.Combine(studio.CharacterDir(it.Id), NewCharacterBuilder.IconFile)) is { } pic) row.Children.Add(new Image { Source = pic, Height = 130 });
            row.Children.Add(text);
            panel.Children.Add(row);
        }
        return Ui.Stack(RenewBanner(), panel, Ui.Row(ShareBox.OpenButton()));
    }

    private static BitmapSource? Picture(string file)
    {
        try { return File.Exists(file) ? ToBitmap(TextureCodec.DecodePng(File.ReadAllBytes(file))) : null; }
        catch (Exception ex) when (ex is IOException or InvalidDataException) { return null; }
    }
}
