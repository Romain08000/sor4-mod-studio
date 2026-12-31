using System.Collections.Concurrent;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Microsoft.Win32;
using Sor4.Core.Ai;
using Sor4.Core.Characters;
using Sor4.Core.Textures;
using Path = System.IO.Path;

namespace Sor4.App.Pages;

/// <summary>Étape ⑤ : un personnage en plus d'après une photo. Le corps et les coups sont ceux d'un personnage du jeu, au choix (<see cref="PhotoBody"/>).</summary>
public sealed partial class CharactersPage
{
    private const double PhotoViewHeight = 460;
    private const int PhotoMaxSide = 2000;

    /// <summary>Travail en cours, gardé quand on change de page : les têtes demandent plusieurs minutes.</summary>
    private sealed class PhotoDraft
    {
        public RgbaImage? Photo; public double X, Y, Side; public PhotoColors Colors = PhotoColors.Default;
        /// <summary>Personnage déjà créé dont on change les couleurs ; null pendant une création.</summary>
        public NewCharacter? Edited;
        public PhotoBody Body = PhotoBody.All[0]; public bool Glasses; public string Age = "30", Hair = "", Name = ""; public int Beard;
        public Dictionary<HeadView, RgbaImage> Heads = new(); public List<RgbaImage> Poses = new(); public double Health = 100, Damage = 100; public bool Weapons = true, Holds;
    }
    private static readonly (string Label, string Prompt)[] Beards =
        { ("Aucune", ""), ("Barbe courte", "barbe courte"), ("Barbe longue", "barbe longue et fournie"), ("Moustache", "moustache, joues et menton lisses"), ("Bouc", "bouc au menton, joues lisses") };

    private PhotoDraft _draft = new();
    /// <summary>Création en cours, mise de côté pendant qu'on change les couleurs d'un autre personnage.</summary>
    private PhotoDraft? _kept;
    private StackPanel? _photoRoot;
    private WrapPanel? _posesPanel;
    private int _pipette = -1, _posesTurn;

    private UIElement PhotoCard()
    {
        _photoRoot = new StackPanel(); BuildPhoto();
        return Ui.Card(_photoRoot, Ui.Res("Orange"));
    }

    private void BuildPhoto()
    {
        var d = _draft; var root = _photoRoot!; root.Children.Clear(); _posesPanel = null;
        if (d.Edited != null) { BuildColorEdit(d, root); return; }
        root.Children.Add(Ui.Sub("⑤ Ou un personnage en plus, d'après une photo 📷"));
        root.Children.Add(Ui.Muted("De la photo viennent le visage, les cheveux, la barbe et les couleurs, redessinés dans le style du jeu. " +
            "La carrure, la forme des vêtements, les coups et les animations sont ceux du personnage du jeu choisi ici : prenez le plus proche de la personne. Une robe ou un manteau long n'est pas reproduit. Le personnage du jeu, lui, ne change pas."));
        var body = new ComboBox { Width = 260, ItemsSource = PhotoBody.All.Select(b => b.Label).ToList(), SelectedIndex = PhotoBody.All.ToList().IndexOf(d.Body) };
        AutomationProperties.SetName(body, "Corps du personnage photo");
        body.SelectionChanged += async (_, _) => { if (body.SelectedIndex < 0) return; d.Body = PhotoBody.All[body.SelectedIndex]; d.Colors = d.Photo is { } ph ? PhotoColors.Guess(ph, d.X, d.Y, d.Side, d.Body) with { Skin = d.Colors.Skin, Hair = d.Colors.Hair } : d.Body.Adapt(d.Colors); d.Poses.Clear(); BuildPhoto(); await RefreshPosesAsync(); };
        root.Children.Add(Ui.Row(Label("Personne"), body));
        if (d.Body.Note is { } note) root.Children.Add(Ui.Muted(note));
        if (!_sources.ContainsKey(_draft.Body.Outfit)) { root.Children.Add(Ui.Muted($"⚠️ {d.Body.Name} (SOR4) est introuvable dans les fichiers du jeu : cette étape a besoin de lui.")); return; }
        root.Children.Add(Ui.Row(Ui.Button(d.Photo == null ? "📷 Choisir une photo…" : "📷 Changer de photo…", (_, _) => ChoosePhoto(), big: d.Photo == null)));
        root.Children.Add(Ui.Muted("Une photo nette, le visage de face ou de trois quarts, bien éclairé. Demandez son accord à la personne."));
        if (d.Photo == null) return;

        // 1. cadre et couleurs
        root.Children.Add(Ui.Text("1. Encadrez la tête : cliquez au milieu du visage et tirez. Gardez les cheveux et le menton dans le cadre.", 14));
        var swatches = new StackPanel();
        var view = PhotoView(d.Photo, swatches);
        FillSwatches(swatches);
        root.Children.Add(view);
        root.Children.Add(Ui.Text("2. Vérifiez les couleurs : cliquez sur l'une d'elles, puis à l'endroit voulu de la photo ou dans la palette.", 14));
        root.Children.Add(swatches);

        // 2. description
        root.Children.Add(Ui.Text("3. Décrivez la personne : l'IA suit mieux la photo avec ces mots.", 14));
        var age = Field(d.Age, 60, 3, "Âge de la personne", v => d.Age = v);
        var hair = Field(d.Hair, 360, 80, "Cheveux de la personne", v => d.Hair = v);
        var beard = new ComboBox { Width = 160, ItemsSource = Beards.Select(b => b.Label).ToList(), SelectedIndex = d.Beard }; beard.SelectionChanged += (_, _) => d.Beard = Math.Max(0, beard.SelectedIndex);
        var glasses = new CheckBox { Content = "Porte des lunettes", IsChecked = d.Glasses, FontSize = 14, Foreground = Brushes.White, Margin = new Thickness(0, 4, 0, 8) };
        glasses.Click += (_, _) => d.Glasses = glasses.IsChecked == true;
        AutomationProperties.SetName(beard, "Barbe de la personne");
        root.Children.Add(Ui.Row(Label("Âge"), age));
        root.Children.Add(Ui.Row(Label("Cheveux"), hair));
        root.Children.Add(Ui.Muted("Par exemple « cheveux bruns courts », « crâne rasé », « cheveux roux bouclés au carré ». Des cheveux plus longs que le menton cachent le cou : décrivez-les au carré."));
        root.Children.Add(Ui.Row(Label("Barbe"), beard));
        root.Children.Add(glasses);

        // 3. têtes
        root.Children.Add(Ui.Row(Ui.Button(d.Heads.Count == 0 ? "✨ Dessiner les têtes" : "🔄 Tout redessiner", async (_, _) => await DrawHeadsAsync(null), big: d.Heads.Count == 0)));
        root.Children.Add(Ui.Muted($"Cinq vues de la tête, dessinées par {AiStatus.Who(true, AiJob.Short).Name}. Avec une IA locale, comptez quelques minutes."));
        if (d.Heads.Count < PhotoHeads.Order.Count) return;
        var heads = new WrapPanel();
        foreach (var v in PhotoHeads.Order)
        {
            var it = v;
            heads.Children.Add(Ui.Stack(new Image { Source = ToBitmap(d.Heads[v]), Height = 150, Margin = new Thickness(0, 0, 12, 0) }, Ui.Muted(PhotoHeads.ViewName(v)),
                Ui.Row(Ui.Button("🔄 " + PhotoHeads.ViewName(v), async (_, _) => await DrawHeadsAsync(it)))));
        }
        root.Children.Add(Ui.Text("4. Une tête ne va pas ? Redessinez-la seule. « Trois quarts » sert de modèle aux autres : la refaire les refait toutes.", 14));
        root.Children.Add(heads);
        root.Children.Add(PosesPanel());
        root.Children.Add(Ui.Row(Ui.Button("🎬 Voir en mouvement", (_, _) => PreviewDraft())));

        // 4. création
        var name = Field(d.Name, 260, 24, "Nom du personnage photo", v => d.Name = v); name.FontSize = 15;
        var ht = Ui.Text("", 14); var dt = Ui.Text("", 14);
        var health = HSlider(NewCharacter.MinHealth, NewCharacter.MaxHealth, d.Health); health.IsSnapToTickEnabled = true; health.TickFrequency = 5;
        var damage = HSlider(NewCharacter.MinDamage * 100, NewCharacter.MaxDamage * 100, d.Damage); damage.IsSnapToTickEnabled = true; damage.TickFrequency = 5;
        void Texts() { d.Health = health.Value; d.Damage = damage.Value; ht.Text = $"Vie : {d.Health:0} (la plupart des personnages du jeu ont 100)"; dt.Text = $"Force de ses coups : {d.Damage:0} % de ceux {d.Body.Of}"; }
        health.ValueChanged += (_, _) => Texts(); damage.ValueChanged += (_, _) => Texts(); Texts();
        root.Children.Add(Ui.Row(Label("Nom"), name));
        root.Children.Add(ht); root.Children.Add(health); root.Children.Add(dt); root.Children.Add(damage);
        var weapons = new CheckBox { Content = "🗡️ Peut ramasser les armes", FontSize = 14, IsChecked = d.Weapons, Margin = new Thickness(0, 4, 0, 8), Foreground = Brushes.White };
        weapons.Checked += (_, _) => d.Weapons = true; weapons.Unchecked += (_, _) => d.Weapons = false;
        root.Children.Add(weapons);
        if (d.Body.Outfit == PhotoCharacter.ShivaOutfit)
        {
            var holds = new CheckBox { Content = HoldText, FontSize = 14, IsChecked = d.Holds, IsEnabled = d.Weapons, Margin = new Thickness(0, 0, 0, 8), Foreground = Brushes.White };
            holds.Checked += (_, _) => d.Holds = true; holds.Unchecked += (_, _) => d.Holds = false;
            weapons.Checked += (_, _) => holds.IsEnabled = true; weapons.Unchecked += (_, _) => holds.IsEnabled = false;
            root.Children.Add(holds);
        }
        root.Children.Add(Ui.Row(Ui.Button("🌟 Créer ce personnage d'après la photo", async (_, _) => await CreateFromPhotoAsync(), big: true)));
    }

    private static TextBox Field(string text, double width, int max, string name, Action<string> changed)
    {
        var t = new TextBox { Text = text, Width = width, MaxLength = max, FontSize = 14 };
        AutomationProperties.SetName(t, name); t.TextChanged += (_, _) => changed(t.Text); return t;
    }

    private void ChoosePhoto()
    {
        var dlg = new OpenFileDialog { Title = "Choisir la photo", Filter = "Photos|*.jpg;*.jpeg;*.png;*.bmp;*.webp" };
        if (dlg.ShowDialog() != true) return;
        try { _draft.Photo = ReadPhoto(dlg.FileName); }
        catch (Exception ex) when (ex is IOException or NotSupportedException or FileFormatException or ArgumentException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
        { MainWindow.ShowWarning("Cette photo ne peut pas être lue 😕\n\nEnregistrez-la en JPG ou en PNG, puis réessayez.\n\n" + ex.Message); return; }
        var p = _draft.Photo; _draft.Side = Math.Min(p.Width, p.Height) * .4; _draft.X = (p.Width - _draft.Side) / 2; _draft.Y = p.Height * .08;
        _draft.Heads = new(); _draft.Poses.Clear(); _pipette = -1;
        _draft.Colors = PhotoColors.Guess(p, _draft.X, _draft.Y, _draft.Side, _draft.Body);
        BuildPhoto();
    }

    /// <summary>Photo à l'endroit (les téléphones notent la rotation à part), 2 000 pixels de côté au plus.</summary>
    private static RgbaImage ReadPhoto(string file)
    {
        BitmapSource src; int turn = 1;
        using (var fs = File.OpenRead(file))
        {
            var frame = BitmapDecoder.Create(fs, BitmapCreateOptions.PreservePixelFormat | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad).Frames[0]; src = frame;
            try { if (frame.Metadata is BitmapMetadata m && m.GetQuery("System.Photo.Orientation") is ushort o) turn = o; }
            catch (Exception ex) when (ex is NotSupportedException or ArgumentException or InvalidOperationException) { /* format sans cette information */ }
        }
        double k = Math.Min(1, PhotoMaxSide / (double)Math.Max(src.PixelWidth, src.PixelHeight));
        var t = new TransformGroup(); t.Children.Add(new ScaleTransform(turn is 2 or 4 or 5 or 7 ? -k : k, k));
        double angle = turn switch { 3 or 4 => 180, 6 or 7 => 90, 5 or 8 => 270, _ => 0 };
        if (angle != 0) t.Children.Add(new RotateTransform(angle));
        var bmp = new FormatConvertedBitmap(new TransformedBitmap(src, t), PixelFormats.Bgra32, null, 0);
        int w = bmp.PixelWidth, h = bmp.PixelHeight; var px = new byte[w * h * 4]; bmp.CopyPixels(px, w * 4, 0);
        for (int i = 0; i < px.Length; i += 4) { (px[i], px[i + 2]) = (px[i + 2], px[i]); px[i + 3] = 255; }
        return new RgbaImage(w, h, px, premultiplied: false);
    }

    private UIElement PhotoView(RgbaImage photo, StackPanel swatches)
    {
        double k = Math.Min(PhotoViewHeight / photo.Height, 820.0 / photo.Width); var d = _draft;
        var canvas = new Canvas { Width = photo.Width * k, Height = photo.Height * k, ClipToBounds = true, HorizontalAlignment = HorizontalAlignment.Left, Cursor = Cursors.Cross, Margin = new Thickness(0, 4, 0, 10) };
        var img = new Image { Source = ToBitmap(photo), Width = canvas.Width, Height = canvas.Height }; RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
        AutomationProperties.SetName(img, "Photo : encadrez la tête");
        var frame = new Rectangle { Stroke = Brushes.Gold, StrokeThickness = 3, RadiusX = 6, RadiusY = 6, IsHitTestVisible = false };
        canvas.Children.Add(img); canvas.Children.Add(frame);
        void Place() { frame.Width = frame.Height = d.Side * k; Canvas.SetLeft(frame, d.X * k); Canvas.SetTop(frame, d.Y * k); }
        Place();
        Point? from = null;
        canvas.MouseLeftButtonDown += (_, e) =>
        {
            var p = e.GetPosition(canvas);
            if (_pipette >= 0)
            {
                if (PhotoColors.Pick(photo, p.X / k, p.Y / k, photo.Height / 250.0) is { } c) d.Colors = With(d.Colors, _pipette, c);
                _pipette = -1; FillSwatches(swatches); _ = RefreshPosesAsync(); return;
            }
            from = p; canvas.CaptureMouse();
        };
        canvas.MouseMove += (_, e) =>
        {
            if (from is not { } c) return;
            var p = e.GetPosition(canvas); double half = Math.Max(Math.Abs(p.X - c.X), Math.Abs(p.Y - c.Y)) / k;
            if (half < 12) return;
            half = Math.Min(half, Math.Min(photo.Width, photo.Height) / 2.0);
            d.Side = half * 2; d.X = c.X / k - half; d.Y = c.Y / k - half; Place();
        };
        canvas.MouseLeftButtonUp += (_, _) =>
        {
            if (from == null) return;
            from = null; canvas.ReleaseMouseCapture();
            // Têtes déjà dessinées : les couleurs corrigées à la main restent.
            if (d.Heads.Count == 0) { d.Colors = PhotoColors.Guess(photo, d.X, d.Y, d.Side, d.Body); FillSwatches(swatches); }
        };
        return canvas;
    }

    private static Rgb Get(PhotoColors c, int i) => i switch { 0 => c.Skin, 1 => c.Hair, 2 => c.Jacket, 3 => c.Shirt, _ => c.Trousers };
    private static PhotoColors With(PhotoColors c, int i, Rgb v) => i switch { 0 => c with { Skin = v }, 1 => c with { Hair = v }, 2 => c with { Jacket = v }, 3 => c with { Shirt = v }, _ => c with { Trousers = v } };

    private void FillSwatches(StackPanel root)
    {
        root.Children.Clear(); var panel = new WrapPanel(); root.Children.Add(panel); var names = _draft.Body.Parts;
        for (int i = 0; i < names.Count; i++)
        {
            int n = i; var c = Get(_draft.Colors, i); var label = new StackPanel { Orientation = Orientation.Horizontal };
            label.Children.Add(new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Background = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B)), BorderBrush = Brushes.White, BorderThickness = new Thickness(2), Margin = new Thickness(0, 0, 8, 0) });
            label.Children.Add(new TextBlock { Text = _pipette == i ? (_draft.Photo != null ? "💧 " : "🎨 ") + names[i] : names[i], FontSize = 14, VerticalAlignment = VerticalAlignment.Center });
            var b = new Button { Content = label, Margin = new Thickness(0, 4, 8, 8), Padding = new Thickness(12, 6, 12, 6), Cursor = Cursors.Hand, ToolTip = "Changer cette couleur" };
            AutomationProperties.SetName(b, "Couleur photo " + names[i]);
            b.Click += (_, _) => { _pipette = _pipette == n ? -1 : n; FillSwatches(root); };
            panel.Children.Add(b);
        }
        if (_pipette < 0) return;
        int part = _pipette; var now = Get(_draft.Colors, part); var dot = (Border)((StackPanel)((Button)panel.Children[part]).Content).Children[0];
        root.Children.Add(Ui.Muted((_draft.Photo != null ? "💧 Cliquez sur la photo pour y prendre la couleur, ou choisissez-la ici." : "🎨 Choisissez la couleur.") + (part < 2 ? " Le visage change avec le corps." : "")));
        var picker = new ColorPicker { Color = ColorMath.FromRgb(now.R, now.G, now.B), Margin = new Thickness(0, 6, 0, 10) };
        picker.ColorChanged += c =>
        {
            var (r, g, b) = ColorMath.ToRgb(c); _draft.Colors = With(_draft.Colors, part, new Rgb(r, g, b));
            dot.Background = new SolidColorBrush(Color.FromRgb(r, g, b)); _ = RefreshPosesAsync();
        };
        root.Children.Add(picker);
    }

    private PhotoPerson? Person()
    {
        var d = _draft;
        if (!int.TryParse(d.Age.Trim(), out int age) || age is < 18 or > 110) { MainWindow.ShowInfo("Indiquez l'âge de la personne, entre 18 et 110 ans."); return null; }
        if (d.Hair.Trim().Length == 0) { MainWindow.ShowInfo("Décrivez d'abord les cheveux, par exemple « cheveux bruns courts » ou « crâne rasé »."); return null; }
        return new PhotoPerson($"{(d.Body.Woman ? "une femme" : "un homme")} de {age} ans", d.Hair, Beards[d.Beard].Prompt, d.Glasses);
    }

    /// <summary>Dessine toutes les têtes, ou une seule. « Trois quarts » sert de modèle aux autres : la refaire refait tout.</summary>
    private async Task DrawHeadsAsync(HeadView? only)
    {
        var d = _draft; if (d.Photo == null || Person() is not { } person) return;
        var client = AiKeyStore.Client(AiJob.Short);
        if (!client.CanFollowReference) { MainWindow.ShowInfo("Il faut une IA qui dessine d'après une photo : l'IA locale ou Cloudflare.\n\nRéglez-la dans Réglages ➜ 🤖 Intelligence artificielle."); return; }
        if (await AiStatus.CheckLocalAsync(true, false, AiJob.Short) is { } problem) { MainWindow.ShowWarning(problem); return; }
        if (client.EditsByReference && !MainWindow.Confirm("Le visage encadré sera envoyé à Cloudflare, sur Internet, pour être dessiné.\n\nContinuer ?")) return;
        bool all = only is null or HeadView.ThreeQuarter; var views = all ? PhotoHeads.Order : new[] { only!.Value };
        var heads = all ? new Dictionary<HeadView, RgbaImage>() : new Dictionary<HeadView, RgbaImage>(d.Heads);
        var crop = PhotoHeads.Crop(d.Photo, d.X, d.Y, d.Side); long seed = d.Heads.Count == 0 ? 7 : Random.Shared.Next(1, 1_000_000); var watch = System.Diagnostics.Stopwatch.StartNew();
        bool ok = await MainWindow.Instance.RunBusy("Préparation de l'IA…", async p =>
        {
            // FLUX.3 ne suit pas une photo : on prend le modèle qui sait retoucher.
            if (await client.SeamModelAsync() is { } model) await client.EnsureLoadedAsync(model, MainWindow.Instance.SetBusyText);
            else if (client.ChosenPreset != null) throw new InvalidOperationException("Le modèle choisi ne sait pas suivre une photo. Téléchargez ✨ FLUX.2 klein 9B ou ⚡ 4B dans Réglages ➜ 🤖.");
            int n = 0;
            foreach (var v in views)
            {
                MainWindow.Instance.SetBusyText($"✨ Tête {n + 1} sur {views.Count} : {PhotoHeads.ViewName(v).ToLowerInvariant()}…"); p.Report(n++ / (double)views.Count);
                var reference = v == HeadView.ThreeQuarter ? crop : PhotoHeads.AsReference(heads[HeadView.ThreeQuarter]);
                heads[v] = await PhotoHeads.DrawAsync(person, v, reference, seed, (t, r, s) => client.DrawLikeAsync(t, r, s, PhotoCharacter.HeadSize));
            }
        }, "📷");
        if (!ok) return;
        Services.Log($"Personnage d'après photo : {views.Count} tête(s) dessinée(s) en {watch.Elapsed.TotalSeconds:0} s.");
        d.Heads = heads; if (all) d.Colors = PhotoHeads.MatchColors(d.Colors, heads); _pipette = -1; d.Poses.Clear(); BuildPhoto(); await RefreshPosesAsync();
    }

    private static PhotoCharacter Painter(PhotoDraft d) => new(d.Colors, PhotoHeads.Tint(d.Heads, d.Colors), PhotoHeads.FindMarks(d.Heads));

    /// <summary>Quelques poses du personnage, pour juger avant de créer.</summary>
    private async Task RefreshPosesAsync()
    {
        var d = _draft; var studio = Services.Studio;
        if (studio == null || d.Heads.Count < PhotoHeads.Order.Count) return;
        // La souris glisse dans la palette : seule la dernière couleur compte.
        int turn = ++_posesTurn; await Task.Delay(200); if (turn != _posesTurn || d != _draft) return;
        try
        {
            var poses = await Task.Run(() => { var painter = Painter(d); return d.Body.Previews.AsParallel().AsOrdered().Select(n =>
            {
                string t = d.Body.Texture(n); var img = CharacterLook.ReadImage(studio.Game.DataDir, t);
                return img == null ? null : painter.Paint(t, TextureCodec.Unpremultiply(img));
            }).OfType<RgbaImage>().ToList(); });
            if (turn != _posesTurn || d != _draft) return;
            d.Poses = poses;
        }
        catch (Exception ex) when (ex is InvalidDataException or AggregateException) { Services.Log("Aperçu du personnage d'après photo : " + ex); MainWindow.ShowWarning("L'aperçu n'a pas pu être préparé. Redessinez les têtes."); }
        if (_posesPanel != null) FillPoses(); else BuildPhoto();
    }

    private WrapPanel PosesPanel() { _posesPanel = new WrapPanel { MinHeight = 260 }; FillPoses(); return _posesPanel; }

    private void FillPoses()
    {
        _posesPanel!.Children.Clear();
        foreach (var p in _draft.Poses) _posesPanel.Children.Add(new Image { Source = ToBitmap(p), Height = 260, Margin = new Thickness(0, 0, 18, 0) });
    }

    /// <summary>Changer les couleurs d'un personnage déjà créé, sans la photo ni l'IA.</summary>
    private void BuildColorEdit(PhotoDraft d, StackPanel root)
    {
        root.Children.Add(Ui.Sub($"🎨 Les couleurs de {d.Name}"));
        root.Children.Add(Ui.Muted("Cliquez sur une couleur pour la changer : peau, cheveux ou vêtements. Rien ne change dans le jeu avant l'enregistrement."));
        var swatches = new StackPanel(); FillSwatches(swatches); root.Children.Add(swatches);
        root.Children.Add(PosesPanel());
        root.Children.Add(Ui.Row(Ui.Button("💾 Enregistrer ces couleurs", async (_, _) => await CreateFromPhotoAsync(), big: true), Ui.Button("🎬 Voir en mouvement", (_, _) => PreviewDraft()), Ui.Button("Annuler", (_, _) => EndColorEdit())));
    }

    private void EndColorEdit() { _draft = _kept ?? new(); _kept = null; _pipette = -1; BuildPhoto(); }

    private async Task EditColorsAsync(NewCharacter c)
    {
        PhotoSave save;
        try { save = PhotoSave.Read(Services.Studio!.CharacterDir(c.Id)); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { Services.Log("Couleurs du personnage : " + ex); MainWindow.ShowWarning($"Les têtes de « {c.Name} » ne peuvent pas être relues. Recréez-le d'après sa photo."); return; }
        if (_draft.Edited == null) _kept = _draft;
        _draft = new PhotoDraft { Edited = c, Name = c.Name, Body = PhotoBody.ByOutfit(c.Outfit), Colors = save.Colors, Heads = new(save.Heads), Health = c.Health, Damage = c.Damage * 100 };
        _pipette = -1; BuildPhoto(); _photoRoot!.BringIntoView(); await RefreshPosesAsync();
    }

    /// <summary>Peint toutes les images d'un personnage d'après photo, son portrait, et garde de quoi le refaire.</summary>
    private static int PreparePhotoCharacter(Sor4.Core.ModStudio studio, NewCharacter c, PhotoDraft d, IProgress<double>? p, ConcurrentBag<Doubt> doubts)
    {
        string dir = studio.CharacterDir(c.Id); var painter = Painter(d); var colors = d.Body.Adapt(d.Colors); bool stains = c.Outfit == PhotoCharacter.BodyOutfit;
        int images = NewCharacterBuilder.ExportImages(studio.Game.DataDir, NewCharacterBuilder.Textures(studio.LoadBase(), c.Source, c.Outfit), dir, Array.Empty<RecolorRule>(), p, paintNamed: Paint);
        var pose = TextureCodec.DecodePng(File.ReadAllBytes(NewCharacterBuilder.ImageFile(dir, d.Body.FirstPose)));
        double hue = (ColorMath.FromRgb(d.Colors.Jacket.R, d.Colors.Jacket.G, d.Colors.Jacket.B).H + 180) % 360;
        NewCharacterBuilder.DrawGui(dir, pose, new Hsv(hue, 0.6, 0.75));
        new PhotoSave(d.Colors, d.Heads).Write(dir);
        return images;

        RgbaImage Paint(string name, RgbaImage game)
        {
            var done = painter.Paint(name, game); if (ReferenceEquals(done, game) || CharacterCheck.IsReviewed(name)) return done;
            var flaws = CharacterCheck.Check(game, done, colors, stains, PhotoCharacter.ChinOf(name)); if (flaws.Count > 0) doubts.Add(new Doubt(name, done, flaws));
            return done;
        }
    }

    private async Task CreateFromPhotoAsync()
    {
        var studio = Services.Studio; var d = _draft;
        if (studio == null || !_sources.TryGetValue(_draft.Body.Outfit, out var source)) return;
        string game = NewCharacter.GameName(d.Name);
        if (game.Length == 0) { MainWindow.ShowInfo("Donnez d'abord un nom à votre personnage (lettres ou chiffres)."); return; }
        var old = d.Edited ?? studio.State.Characters.FirstOrDefault(c => NewCharacter.GameName(c.Name) == game);
        if (old != null && d.Edited == null && !MainWindow.Confirm($"« {old.Name} » existe déjà. Le remplacer par le nouveau ?")) return;
        if (studio.State.Settings.Characters.Count(c => c.Id != old?.Id) >= NewCharactersTweak.Max)
        { MainWindow.ShowInfo($"Il y a déjà {NewCharactersTweak.Max} personnages en plus dans le jeu. Retirez-en un d'abord."); return; }
        var c = new NewCharacter
        {
            Id = "p" + Guid.NewGuid().ToString("N")[..10], Name = d.Name.Trim(), Source = source.Character, Outfit = _draft.Body.Outfit,
            Health = d.Health, Damage = d.Damage / 100, CanPickupWeapons = d.Edited?.CanPickupWeapons ?? d.Weapons, HoldsWeapons = d.Edited?.HoldsWeapons ?? d.Holds,
        };
        int images = 0; var doubts = new ConcurrentBag<Doubt>();
        bool ok = await MainWindow.Instance.RunBusy($"{(d.Edited != null ? "Nouvelles couleurs" : "Création")} de {c.Name}… (ses images sont préparées une à une)", p => Task.Run(() =>
        {
            string dir = studio.CharacterDir(c.Id);
            try
            {
                images = PreparePhotoCharacter(studio, c, d, p, doubts);
                if (doubts.IsEmpty) studio.AddCharacter(c, old?.Id);
            }
            catch { try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { /* dossier occupé : sans conséquence */ } throw; }
        }), "🌟");
        if (!ok) return;
        if (!doubts.IsEmpty)
        {
            string dir = studio.CharacterDir(c.Id);
            bool keep = AcceptDoubts(c.Name, doubts);
            if (keep) keep = await MainWindow.Instance.RunBusy($"{c.Name} : enregistrement dans le jeu…", _ => Task.Run(() => studio.AddCharacter(c, old?.Id)), "🌟");
            if (!keep) { try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* dossier occupé : sans conséquence */ } return; }
        }
        if (d.Edited != null)
        {
            EndColorEdit(); MainWindow.Instance.SetStatus($"{c.Name} a ses nouvelles couleurs 🎨");
            MainWindow.ShowInfo($"« {c.Name} » a ses nouvelles couleurs 🎨\n\n{images} images préparées."); Refresh(); return;
        }
        MainWindow.Instance.SetStatus($"{c.Name} rejoint la bagarre 🎉");
        MainWindow.ShowInfo($"« {c.Name} » est dans le jeu 🎉\n\n{images} images préparées.\n\nÀ la sélection du personnage, il est à droite de Shiva.");
        Refresh();
    }
}
