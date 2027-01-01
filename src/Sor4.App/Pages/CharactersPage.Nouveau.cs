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

    /// <summary>Personnage de l'étape ④ dont on change les couleurs (null : création).</summary>
    private NewCharacter? _recolored;
    private Button? _newCreate, _newCancel;
    private TextBlock? _newEditing;

    private UIElement NewCharacterCard()
    {
        _recolored = null;
        _newEditing = Ui.Text("", 14, FontWeights.Bold); _newEditing.Visibility = Visibility.Collapsed;
        _newCreate = Ui.Button(CreateLabel, async (_, _) => await CreateCharacterAsync(), big: true);
        _newCancel = Ui.Button("↩️ Laisser comme avant", (_, _) => EndRecolor()); _newCancel.Visibility = Visibility.Collapsed;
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
            _newEditing, _newFrom,
            Ui.Row(Label("Nom"), _newName), _newNameText,
            _newHealthText, _newHealth, _newDamageText, _newDamage, _newWeapons,
            Ui.Row(_newCreate, _newCancel),
            CreatedCharacters()), Ui.Res("Violet"));
    }

    private const string CreateLabel = "🌟 Créer ce personnage";

    /// <summary>Reprend un personnage de l'étape ④ : sa tenue revient en ①, ses couleurs en ②, ses réglages en ④.</summary>
    private async Task RecolorCreatedAsync(NewCharacter c)
    {
        string dir = Services.Studio!.CharacterDir(c.Id); ColorSave? save = null;
        try { if (ColorSave.Exists(dir)) save = ColorSave.Read(dir); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { Services.Log("Couleurs du personnage : " + ex); }
        var outfit = _outfits.FirstOrDefault(o => o.Folder == save?.Outfit) ?? _outfits.FirstOrDefault(o => o.Folder == c.Outfit);
        if (outfit == null) { MainWindow.ShowWarning("La tenue de départ de ce personnage n'est plus dans le jeu."); return; }
        _character!.SelectedItem = outfit.Character;
        foreach (ComboBoxItem item in _target!.Items) if (item.Tag is Outfit o && o.Folder == outfit.Folder) { _target.SelectedItem = item; break; }
        await LoadPreviewAsync();
        if (Target?.Folder != outfit.Folder) return;      // une autre tenue a été choisie pendant la lecture
        int lost = 0;
        foreach (var choice in save?.Choices ?? new())
            if (choice.Zone(_zones) is { } zone) _parts.Add(new Part { Zone = zone, Color = choice.Chosen }); else lost++;
        _recolored = c;
        _newName!.Text = c.Name; _newHealth!.Value = c.Health; _newDamage!.Value = c.Damage * 100; _newWeapons!.IsChecked = c.CanPickupWeapons;
        _newEditing!.Text = $"🎨 Vous modifiez « {c.Name} ». Changez ses couleurs en ②, puis enregistrez ici."; _newEditing.Visibility = Visibility.Visible;
        _newCreate!.Content = $"💾 Enregistrer {c.Name}"; _newCancel!.Visibility = Visibility.Visible;
        if (_parts.Count > 0) Select(_parts[^1]); else UpdateAfter();
        _before!.BringIntoView();
        if (save == null) MainWindow.ShowInfo($"« {c.Name} » a été créé avant que le logiciel retienne les couleurs choisies.\n\nVous repartez donc des couleurs d'origine de la tenue. Les prochaines seront retenues.");
        else if (lost > 0) MainWindow.ShowInfo($"{lost} partie(s) recolorée(s) n'ont pas été retrouvées sur cette tenue : choisissez-les de nouveau.");
    }

    private void EndRecolor()
    {
        _recolored = null; _newEditing!.Visibility = _newCancel!.Visibility = Visibility.Collapsed; _newCreate!.Content = CreateLabel;
        _newName!.Text = ""; _parts.Clear(); _current = null; SyncNewCharacter(); UpdateAfter();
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
        var edited = _recolored == null ? null : studio.State.Characters.FirstOrDefault(c => c.Id == _recolored.Id);
        var namesake = studio.State.Characters.FirstOrDefault(c => c.Id != edited?.Id && NewCharacter.GameName(c.Name) == game);
        if (edited != null && namesake != null) { MainWindow.ShowInfo($"« {namesake.Name} » porte déjà ce nom. Choisissez-en un autre."); return; }
        var old = edited ?? namesake;
        if (old != null && edited == null && !MainWindow.Confirm($"« {old.Name} » existe déjà. Le remplacer par le nouveau ?")) return;
        bool inGame = edited == null || studio.State.Settings.Characters.Any(c => c.Id == edited.Id);      // couleurs changées : il reste où il était
        if (inGame && studio.State.Settings.Characters.Count(c => c.Id != old?.Id) >= NewCharactersTweak.Max)
        { MainWindow.ShowInfo($"Il y a déjà {NewCharactersTweak.Max} personnages en plus dans le jeu. Retirez-en un d'abord."); return; }
        var save = new ColorSave { Outfit = outfit.Folder, Choices = _parts.Where(p => ColorMath.ToHex(p.Color) != ColorMath.ToHex(p.Zone.Average ?? p.Color)).Select(p => ColorChoice.Of(p.Zone, p.Color)).ToList() };
        if (outfit.IsPalette) outfit = b;
        var rules = AllRules();
        var c = new NewCharacter
        {
            Id = "p" + Guid.NewGuid().ToString("N")[..10], Name = _newName.Text.Trim(), Source = source.Character, Outfit = outfit.Folder,
            Health = _newHealth!.Value, Damage = _newDamage!.Value / 100, CanPickupWeapons = _newWeapons!.IsChecked == true,
            HoldsWeapons = edited?.HoldsWeapons == true && edited.Source == source.Character,
        };
        // Tenue à palette : le nouveau personnage a ses propres images, déjà peintes aux couleurs de cette palette.
        var lut = _palette?.Recolor(rules);
        Func<RgbaImage, RgbaImage>? paint = lut == null ? null : i => CharacterPalette.Apply(i, lut);
        var pose = _basePose ?? _preview; var index = _index;
        var back = _parts.FirstOrDefault(p => ColorMath.ToHex(p.Color) != ColorMath.ToHex(p.Zone.Average ?? p.Color))?.Color;
        int images = 0; var twins = TwinsOf(outfit); var (owner, shape) = (_owner, _shape);
        bool ok = await MainWindow.Instance.RunBusy($"{(edited == null ? "Création" : "Nouvelles couleurs")} de {c.Name}… (ses images sont préparées une à une)", p => Task.Run(() =>
        {
            string dir = studio.CharacterDir(c.Id);
            try
            {
                images = NewCharacterBuilder.ExportImages(studio.Game.DataDir, NewCharacterBuilder.Textures(studio.LoadBase(), c.Source, c.Outfit), dir, rules, p, paint, twin: twins);
                pose ??= CharacterLook.ReadImage(studio.Game.DataDir, CharacterLook.PreviewName(index, outfit.Folder)) ?? throw new InvalidDataException("Pose du personnage illisible.");
                var painted = paint != null ? paint(pose) : rules.Count == 0 ? pose : shape != null ? CharacterLook.Recolor(pose, rules, owner, shape) : CharacterLook.Recolor(pose, rules);
                double hue = back?.H ?? CharacterLook.DominantHues(painted).Select(h => h.Hue).FirstOrDefault(210);
                NewCharacterBuilder.DrawGui(dir, painted, new Hsv(hue, 0.6, 0.75));
                save.Write(dir);
                if (inGame) studio.AddCharacter(c, old?.Id);
                else studio.ReplaceCharacters(new Dictionary<string, NewCharacter> { [edited!.Id] = c });
            }
            catch { try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { /* dossier occupé : sans conséquence */ } throw; }
        }), "🌟");
        if (!ok) return;
        if (edited != null)
        {
            MainWindow.Instance.SetStatus($"{c.Name} a ses nouvelles couleurs 🎨");
            MainWindow.ShowInfo($"« {c.Name} » a ses nouvelles couleurs 🎨\n\n{images} images préparées." + (inGame ? "" : "\n\nIl n'est pas dans le jeu : utilisez « Mettre dans le jeu » pour l'y ajouter."));
            Refresh(); return;
        }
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
            else look.Children.Add(Ui.Button("🎨 Modifier les couleurs", async (_, _) => await RecolorCreatedAsync(it)));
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
