using System.Globalization;
using System.Text;
using Sor4.Core.Formats;
using Sor4.Core.Levels;
using Sor4.Core.Textures;
using Sor4.Core.Tweaks;

namespace Sor4.Core.Characters;

/// <summary>
/// Personnage ajouté à la sélection, en plus de ceux du jeu : il reprend les coups et les animations d'un personnage
/// existant, avec son nom, sa vie, sa force et ses propres images. Le personnage de départ ne change pas.
/// </summary>
public sealed class NewCharacter
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>Fiche du personnage de départ (« characters/sor4_playables/chrsor4axel »).</summary>
    public string Source { get; set; } = "";
    /// <summary>Tenue de départ (dossier d'images du jeu).</summary>
    public string Outfit { get; set; } = "";
    /// <summary>Vie, 100 = celle des personnages du jeu.</summary>
    public double Health { get; set; } = 100;
    /// <summary>Multiplicateur des dégâts de ses coups.</summary>
    public double Damage { get; set; } = 1;
    public bool CanPickupWeapons { get; set; } = true;
    /// <summary>Seulement au départ de Shiva : garde l'arme en main et frappe avec, au lieu de la lancer aussitôt.</summary>
    public bool HoldsWeapons { get; set; }
    public bool CanChooseHold => Source == ShivaHoldsWeaponsTweak.Shiva;

    public const double MinHealth = 50, MaxHealth = 300, MinDamage = 0.5, MaxDamage = 1.5;
    public const int MaxNameLength = 12;

    public NewCharacter Clone() => (NewCharacter)MemberwiseClone();

    /// <summary>Nom tel que le jeu l'affiche : majuscules sans accent, lettres, chiffres, espaces et tirets.</summary>
    public static string GameName(string name)
    {
        var sb = new StringBuilder();
        foreach (char c in name.Trim().Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            char u = char.ToUpperInvariant(c);
            if (u is >= 'A' and <= 'Z' or >= '0' and <= '9' or ' ' or '-') sb.Append(u);
        }
        string s = sb.ToString().Trim();
        return s.Length > MaxNameLength ? s[..MaxNameLength].Trim() : s;
    }
}

/// <summary>Écrit les nouveaux personnages dans les données du jeu.</summary>
public sealed class NewCharactersTweak : ITweak
{
    /// <summary>Au-delà, la rangée de l'écran de sélection n'a pas été essayée.</summary>
    public const int Max = 4;
    private readonly IReadOnlyList<NewCharacter> _list;

    public NewCharactersTweak(IReadOnlyList<NewCharacter> list)
    {
        if (list.Count > Max) throw new ArgumentException($"{Max} nouveaux personnages au plus.");
        foreach (var c in list)
        {
            if (NewCharacter.GameName(c.Name).Length == 0) throw new ArgumentException("Un nouveau personnage doit avoir un nom (lettres ou chiffres).");
            if (c.Health is < NewCharacter.MinHealth or > NewCharacter.MaxHealth) throw new ArgumentException($"« {c.Name} » : la vie doit être entre 50 et 300.");
            if (c.Damage is < NewCharacter.MinDamage or > NewCharacter.MaxDamage) throw new ArgumentException($"« {c.Name} » : la force doit être entre 50 % et 150 %.");
        }
        _list = list;
    }

    public string Id => "nouveaux-personnages";
    public string DisplayName => "Nouveaux personnages";

    public IReadOnlyList<string> Apply(Bigfile bf)
    {
        foreach (var c in _list) NewCharacterBuilder.Write(bf, c);
        return _list.Select(c => NewCharacterBuilder.CharacterPath(c.Id)).ToList();
    }
}

/// <summary>Fabrication d'un nouveau personnage : fiche, animations, sprites, case de sélection, textes et images.</summary>
public static class NewCharacterBuilder
{
    public const string Folder = "mes_personnages";
    public const int PortraitW = 397, PortraitH = 892, IconW = 102, IconH = 280, FaceW = 157, FaceH = 119;
    private const string SpriteRoot = "animatedsprites/", AnimType = "AnimatedSpriteData", SpriteType = "SpriteData", MetaType = "MetaGameConfigData";

    public static string CharacterPath(string id) => $"characters/{Folder}/{id}";
    public static string AnimPath(string id) => $"{SpriteRoot}{Folder}/{id}";
    public static string GuiPath(string id, string what) => $"gui/{Folder}/{id}_{what}";
    private static string NameKey(string id) => "PERSO_" + id.ToUpperInvariant();
    /// <summary>Image du jeu → image propre au personnage.</summary>
    public static string TexturePath(string id, string texture) => AnimPath(id) + "/" + texture[SpriteRoot.Length..].ToLowerInvariant();

    /// <summary>Dossier d'images de la tenue d'origine d'un personnage.</summary>
    public static string AnimationOf(Bigfile bf, string character) =>
        Character(bf, character).GetPath("1.1")?.String ?? throw new InvalidDataException($"Animations de « {character} » introuvables.");

    private static bool CanPickup(ProtoMessage fiche) => fiche.Get(CharacterCatalog.FieldCanPickupWeapons) is { Wire: WireType.Varint } f && f.Varint != 0;

    /// <summary>Personnages de la sélection : dossier de la tenue d'origine → fiche, vie et armes.</summary>
    public static IReadOnlyDictionary<string, (string Character, double Health, bool Weapons)> Sources(Bigfile bf)
    {
        var result = new Dictionary<string, (string, double, bool)>(StringComparer.OrdinalIgnoreCase);
        var meta = ProtoMessage.Parse((bf.OfType(MetaType).FirstOrDefault() ?? throw new InvalidDataException("MetaGameConfigData introuvable.")).Payload);
        foreach (var name in meta.GetAll(1).Select(f => f.AsMessage()?.GetPath("1.1")?.String).OfType<string>())
        {
            var fiche = Character(bf, name);
            if (fiche.GetPath("1.1")?.String is { } anim) result.TryAdd(anim, (name, ScaledInt.ReadField(fiche, CharacterCatalog.FieldMaxHealth) ?? 100, CanPickup(fiche)));
        }
        return result;
    }

    private static ProtoMessage Character(Bigfile bf, string name) =>
        ProtoMessage.Parse((bf.Find(CharacterCatalog.CharacterType, name) ?? throw new InvalidDataException($"Personnage de départ introuvable : {name}.")).Payload);

    /// <summary>Sprites du personnage (nom d'origine → sprite de la tenue choisie, avec ses images).</summary>
    internal static Dictionary<string, (ProtoMessage Sprite, List<string> Textures)> Sprites(Bigfile bf, string anim, string outfit)
    {
        var all = new Dictionary<string, BigfileEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in bf.OfType(SpriteType)) all.TryAdd(e.Name, e);
        var look = new Dictionary<string, string>(StringComparer.Ordinal);
        if (outfit != anim && bf.Find(AnimType, outfit) is { } variant)
            foreach (var m in ProtoMessage.Parse(variant.Payload).GetAll(5).Select(f => f.AsMessage()).OfType<ProtoMessage>())
                if (m.Get(1)?.String is { } from && m.GetPath("2.1")?.String is { } to) look.TryAdd(from.ToLowerInvariant(), to);
        var result = new Dictionary<string, (ProtoMessage, List<string>)>(StringComparer.Ordinal);
        foreach (var name in all.Keys.Where(n => n.StartsWith(anim + "/", StringComparison.Ordinal)))
        {
            var src = look.TryGetValue(name, out var t) && all.TryGetValue(t, out var v) ? v : all[name];
            var sprite = ProtoMessage.Parse(src.Payload);
            var tex = sprite.GetAll(2).Select(q => q.AsMessage()?.GetPath("1.1")?.String).OfType<string>()
                .Where(x => x.StartsWith(SpriteRoot, StringComparison.Ordinal)).ToList();
            result[name] = (sprite, tex);
        }
        return result;
    }

    /// <summary>Toutes les images dont le personnage a besoin, pour la tenue choisie.</summary>
    public static IReadOnlyList<string> Textures(Bigfile bf, string character, string outfit) =>
        Sprites(bf, AnimationOf(bf, character), outfit).Values.SelectMany(s => s.Textures).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();

    public static void Write(Bigfile bf, NewCharacter c)
    {
        string chr = CharacterPath(c.Id), anim = AnimPath(c.Id), face = GuiPath(c.Id, "visage"), portrait = GuiPath(c.Id, "portrait"), icon = GuiPath(c.Id, "icone");
        if (bf.Find(CharacterCatalog.CharacterType, chr) != null) throw new InvalidDataException($"« {c.Name} » est déjà dans les données du jeu.");
        var fiche = Character(bf, c.Source);
        string srcAnim = AnimationOf(bf, c.Source);
        string srcFace = fiche.GetPath("14.1")?.String ?? "";
        var deps = new List<(string, string, IEnumerable<(string, string)>)>();

        // Sprites : une copie par image, qui pointe vers les images du personnage.
        var renamed = new Dictionary<string, string>(StringComparer.Ordinal);
        var added = new List<BigfileEntry>();
        foreach (var (name, (sprite, textures)) in Sprites(bf, srcAnim, c.Outfit))
        {
            string to = anim + name[srcAnim.Length..];
            renamed[name] = to;
            for (int i = 0; i < sprite.Fields.Count; i++)
            {
                if (sprite.Fields[i].Number != 2 || sprite.Fields[i].AsMessage() is not { } quad) continue;
                if (quad.GetPath("1.1")?.String is not { } tex || !tex.StartsWith(SpriteRoot, StringComparison.Ordinal)) continue;
                Set(quad, Ref(1, TexturePath(c.Id, tex)));
                sprite.Fields[i] = ProtoField.CreateMessage(2, quad);
            }
            added.Add(new BigfileEntry(SpriteType, to, ProtoMessage.Parse(sprite.ToBytes()).ToBytes()));
            deps.Add((to, SpriteType, textures.Select(t => (TexturePath(c.Id, t), "TextureProxy")).ToList()));
        }
        foreach (var (name, w, h, tw, th) in new[] { (face, FaceW, FaceH, FaceW, FaceH), (portrait, PortraitW, 1080, PortraitW, PortraitH), (icon, IconW, IconH, IconW, IconH) })
        {
            added.Add(new BigfileEntry(SpriteType, name, GuiSprite(name, w, h, tw, th)));
            deps.Add((name, SpriteType, new[] { (name, "TextureProxy") }));
        }
        InsertAfter(bf, SpriteType, added);

        // Animations : celles du personnage de départ, avec les nouveaux sprites.
        var animSrc = bf.Find(AnimType, srcAnim) ?? throw new InvalidDataException($"Animations introuvables : {srcAnim}.");
        var needle = Encoding.UTF8.GetBytes(srcAnim + "/");
        InsertAfter(bf, AnimType, new[] { new BigfileEntry(AnimType, anim, Rename(ProtoMessage.Parse(animSrc.Payload), needle, renamed, 0).ToBytes()) });
        deps.Add((anim, AnimType, NewMapBuilder.DepsOf(bf, srcAnim, AnimType).Select(d => (renamed.GetValueOrDefault(d.Name, d.Name), d.Type)).ToList()));

        // Fiche.
        Set(fiche, Ref(1, anim)); Set(fiche, Text(13, NameKey(c.Id))); Set(fiche, Ref(14, face));
        ScaledInt.Write(fiche.GetOrAddMessage(CharacterCatalog.FieldMaxHealth), Math.Round(c.Health));
        // Même choix que le personnage de départ : ses armes marchent comme d'origine (Shiva les lance).
        if (c.CanPickupWeapons != CanPickup(fiche))
        {
            fiche.SetVarint(CharacterCatalog.FieldCanPickupWeapons, c.CanPickupWeapons ? 1UL : 0UL);
            if (c.CanPickupWeapons) WeaponMoves.AddMissing(bf, fiche);
        }
        if (Math.Abs(c.Damage - 1) > 1e-9)
            foreach (var move in fiche.GetAll(EnemyTweak.FieldMove).Select(f => f.Wire == WireType.LengthDelimited ? f.AsMessage() : null).OfType<ProtoMessage>())
                foreach (var atk in move.GetAll(EnemyTweak.FieldAttack))
                {
                    if (atk.Wire != WireType.LengthDelimited || atk.AsMessage()?.GetMessage(EnemyTweak.FieldDamage) is not { } dmg) continue;
                    double v = ScaledInt.Read(dmg);
                    if (v > 0) ScaledInt.Write(dmg, Math.Max(1, Math.Round(v * c.Damage)));
                }
        InsertAfter(bf, CharacterCatalog.CharacterType, new[] { new BigfileEntry(CharacterCatalog.CharacterType, chr, fiche.ToBytes()) });
        deps.Add((chr, CharacterCatalog.CharacterType, NewMapBuilder.DepsOf(bf, c.Source, CharacterCatalog.CharacterType)
            .Select(d => d.Name == srcAnim ? (anim, d.Type) : d.Name == srcFace ? (face, d.Type) : d).ToList()));

        if (c.HoldsWeapons && c.CanPickupWeapons && c.CanChooseHold) ShivaHoldsWeaponsTweak.Apply(bf, chr, anim);
        if (c.CanPickupWeapons && c.Source == WeaponGrips.RooCharacter) WeaponGrips.ApplyRoo(bf, anim);

        // Case de l'écran de sélection.
        var me = bf.OfType(MetaType).FirstOrDefault() ?? throw new InvalidDataException("MetaGameConfigData introuvable.");
        var metaDeps = NewMapBuilder.DepsOf(bf, me.Name, MetaType);
        me.Payload = AddSlot(ProtoMessage.Parse(me.Payload), c, chr, portrait, icon);
        deps.Add((me.Name, MetaType, metaDeps.Concat(new[] { (chr, CharacterCatalog.CharacterType), (portrait, SpriteType), (icon, SpriteType) }).ToList()));

        AddText(bf, NameKey(c.Id), NewCharacter.GameName(c.Name));
        NewMapBuilder.RegisterDependencies(bf, deps);
    }

    /// <summary>
    /// Ajoute la case à la fin de la liste (le rang des personnages du jeu ne bouge pas : la sauvegarde s'y réfère)
    /// et l'insère à droite de la rangée centrale. Champs : 4 = voisin de gauche, 5 = de droite, 7 = du dessus, 8 = du dessous,
    /// 9 = groupe (0 = rangée centrale), 11 = grande case.
    /// </summary>
    private static byte[] AddSlot(ProtoMessage meta, NewCharacter c, string chr, string portrait, string icon)
    {
        var at = meta.Fields.Select((f, i) => (f, i)).Where(x => x.f.Number == 1).Select(x => x.i).ToList();
        var slots = at.Select(i => ProtoMessage.Parse(meta.Fields[i].Bytes)).ToList();
        static long Get(ProtoMessage m, int n) => m.Get(n) is { Wire: WireType.Varint } f ? (long)f.Varint : 0;
        int src = slots.FindIndex(s => s.GetPath("1.1")?.String == c.Source);
        if (src < 0) throw new InvalidDataException($"« {c.Source} » n'est pas dans l'écran de sélection.");
        // Bout droit de la rangée centrale : la case dont le voisin de droite est dans un autre groupe.
        int last = slots.FindIndex(s => Get(s, 9) == 0 && Get(s, 5) is var r && r > 0 && r < slots.Count && Get(slots[(int)r], 9) != 0);
        if (last < 0) throw new InvalidDataException("La rangée de l'écran de sélection a une forme inattendue (un autre mod l'a changée ?).");
        int added = slots.Count;
        long right = Get(slots[last], 5);
        var slot = ProtoMessage.Parse(meta.Fields[at[src]].Bytes);
        foreach (var f in slot.GetAll(14).ToList()) slot.Remove(f);              // tenues du personnage de départ
        Set(slot, Ref(1, chr)); Set(slot, Ref(2, icon)); Set(slot, Ref(10, portrait)); Set(slot, Text(6, "Perso_" + c.Id));
        foreach (var (n, v) in new[] { (4, (long)last), (5, right), (7, -1L), (8, -1L), (9, 0L), (11, 1L) }) Set(slot, Number(n, v));
        for (int i = 0; i < slots.Count; i++)
        {
            int field = i == last ? 5 : Get(slots[i], 9) != 0 && Get(slots[i], 4) == last ? 4 : 0;
            if (field == 0) continue;
            Set(slots[i], Number(field, added));
            meta.Fields[at[i]] = ProtoField.CreateMessage(1, slots[i]);
        }
        meta.Fields.Insert(at[^1] + 1, ProtoField.CreateMessage(1, slot));
        return ProtoMessage.Parse(meta.ToBytes()).ToBytes();
    }

    private static void AddText(Bigfile bf, string key, string value)
    {
        var e = bf.OfType("LocalizationData").FirstOrDefault() ?? throw new InvalidDataException("Textes du jeu introuvables.");
        var loc = ProtoMessage.Parse(e.Payload);
        for (int i = 0; i < loc.Fields.Count; i++)
        {
            if (loc.Fields[i].Number != 1) continue;
            var lang = ProtoMessage.Parse(loc.Fields[i].Bytes);
            var kv = new ProtoMessage(); kv.Fields.Add(Text(1, key)); kv.Fields.Add(Text(2, value));
            lang.Fields.Add(ProtoField.CreateMessage(2, kv));
            loc.Fields[i] = ProtoField.CreateMessage(1, lang);
        }
        e.Payload = loc.ToBytes();
    }

    private static ProtoMessage Rename(ProtoMessage m, byte[] needle, IReadOnlyDictionary<string, string> names, int depth)
    {
        for (int i = 0; i < m.Fields.Count; i++)
        {
            var f = m.Fields[i];
            if (f.Wire != WireType.LengthDelimited || f.Bytes.AsSpan().IndexOf(needle) < 0) continue;
            if (f.Bytes.AsSpan().StartsWith(needle))
            { if (names.TryGetValue(Encoding.UTF8.GetString(f.Bytes), out var to)) m.Fields[i] = Text(f.Number, to); }
            else if (depth < 14 && f.AsMessage() is { } sub) m.Fields[i] = ProtoField.CreateMessage(f.Number, Rename(sub, needle, names, depth + 1));
        }
        return m;
    }

    private static byte[] GuiSprite(string texture, int w, int h, int tw, int th)
    {
        static ProtoMessage Nums(params int[] v) { var m = new ProtoMessage(); for (int i = 0; i < v.Length; i++) m.Fields.Add(ProtoField.CreateVarint(i + 1, (ulong)v[i])); return m; }
        var quad = new ProtoMessage();
        quad.Fields.Add(Ref(1, texture));
        quad.Fields.Add(ProtoField.CreateMessage(2, Nums(0, 0, w, h)));
        quad.Fields.Add(ProtoField.CreateMessage(3, Nums(0, 0, tw, th)));
        var s = new ProtoMessage();
        s.Fields.Add(ProtoField.CreateMessage(1, Nums(w, h)));
        s.Fields.Add(ProtoField.CreateMessage(2, quad));
        s.Fields.Add(ProtoField.CreateVarint(4, 0));
        return s.ToBytes();
    }

    private static void InsertAfter(Bigfile bf, string type, IReadOnlyCollection<BigfileEntry> entries) =>
        bf.Entries.InsertRange(bf.Entries.FindLastIndex(e => e.TypeName == type) + 1, entries);

    private static void Set(ProtoMessage m, ProtoField f)
    {
        int i = m.Fields.FindIndex(x => x.Number == f.Number);
        if (i >= 0) m.Fields[i] = f; else m.Insert(f);
    }
    private static ProtoField Text(int n, string s) => ProtoField.CreateBytes(n, Encoding.UTF8.GetBytes(s));
    private static ProtoField Number(int n, long v) => ProtoField.CreateVarint(n, unchecked((ulong)v));
    private static ProtoField Ref(int n, string path) { var r = new ProtoMessage(); r.Fields.Add(Text(1, path)); return ProtoField.CreateMessage(n, r); }

    // ---------- Images ----------

    public const string PortraitFile = "portrait.png", IconFile = "icone.png", FaceFile = "visage.png", ImagesDir = "images";

    /// <summary>Exporte les images du jeu dont le personnage a besoin, recoloriées, dans son dossier.</summary>
    public static int ExportImages(string dataDir, IReadOnlyCollection<string> textures, string dir, IReadOnlyList<RecolorRule> rules, IProgress<double>? progress = null, Func<RgbaImage, RgbaImage>? paint = null, Func<string, RgbaImage, RgbaImage>? paintNamed = null, Func<string, RgbaImage?>? twin = null)
    {
        var wanted = textures.ToDictionary(t => TextureMatcher.Normalize(t, stripExtension: false), t => t, StringComparer.Ordinal);
        var found = new Dictionary<string, (string File, TextureEntry Entry)>(StringComparer.Ordinal);
        foreach (var path in Directory.EnumerateFiles(dataDir).OrderBy(p => p, StringComparer.Ordinal))
        {
            string file = Path.GetFileName(path);
            if (!TextureIndex.TableFileName.IsMatch(file)) continue;
            foreach (var e in TextureTable.Load(path).Entries)
                if (wanted.TryGetValue(TextureMatcher.Normalize(e.Name, stripExtension: false), out var t))
                    found[t] = (Path.Combine(dataDir, TextureIndex.TexturesFileFor(file.ToLowerInvariant())), e);
        }
        var missing = textures.Where(t => !found.ContainsKey(t)).ToList();
        if (missing.Count > 0) throw new InvalidDataException($"{missing.Count} image(s) du personnage absente(s) du jeu, par exemple {missing[0]}.");
        int done = 0;
        Parallel.ForEach(found, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) }, kv =>
        {
            var buf = new byte[kv.Value.Entry.Size];
            using (var fs = new FileStream(kv.Value.File, FileMode.Open, FileAccess.Read, FileShare.Read)) { fs.Position = kv.Value.Entry.Offset; fs.ReadExactly(buf); }
            var img = TextureCodec.Unpremultiply(TextureCodec.GameTextureToImage(buf));
            string dest = ImageFile(dir, kv.Key);
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            File.WriteAllBytes(dest, TextureCodec.EncodePng(paintNamed != null ? paintNamed(kv.Key, img) : paint != null ? paint(img) : rules.Count == 0 ? img : CharacterLook.RecolorTwin(img, rules, twin?.Invoke(kv.Key))));
            progress?.Report(Interlocked.Increment(ref done) / (double)found.Count);
        });
        return found.Count;
    }

    public static string ImageFile(string dir, string texture) =>
        Path.Combine(new[] { dir, ImagesDir }.Concat(texture.Split('/')).ToArray()) + ".png";

    /// <summary>Portrait, case et visage dessinés à partir d'une pose du personnage, sur un fond de la couleur choisie.</summary>
    public static void DrawGui(string dir, RgbaImage pose, Hsv color)
    {
        var src = pose.Premultiplied ? TextureCodec.Unpremultiply(pose) : pose;
        int x0 = src.Width, y0 = src.Height, x1 = -1, y1 = -1;
        for (int y = 0; y < src.Height; y++)
            for (int x = 0; x < src.Width; x++)
                if (src.Pixels[(y * src.Width + x) * 4 + 3] >= 64) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
        if (x1 < 0) throw new InvalidDataException("La pose du personnage est vide.");
        double h = y1 - y0 + 1, w = x1 - x0 + 1;
        // Milieu de la tête : moyenne des pixels du huitième supérieur.
        double sx = 0, n = 0;
        for (int y = y0; y < y0 + h / 8; y++) for (int x = x0; x <= x1; x++) if (src.Pixels[(y * src.Width + x) * 4 + 3] >= 64) { sx += x; n++; }
        double head = n > 0 ? sx / n : (x0 + x1) / 2.0;
        double whole = Math.Min(PortraitW * 0.94 / w, PortraitH * 0.9 / h);
        File.WriteAllBytes(Path.Combine(dir, PortraitFile), TextureCodec.EncodePng(Draw(src, PortraitW, PortraitH, whole, (x0 + x1) / 2.0, y1 + 1 - PortraitH * 0.97 / whole, color)));
        double bust = IconH / (h * 0.62);
        File.WriteAllBytes(Path.Combine(dir, IconFile), TextureCodec.EncodePng(Draw(src, IconW, IconH, bust, head, y0 - h * 0.06, color)));
        double tete = FaceH / (h * 0.26);
        File.WriteAllBytes(Path.Combine(dir, FaceFile), TextureCodec.EncodePng(Draw(src, FaceW, FaceH, tete, head, y0 - h * 0.02, null)));
    }

    /// <summary>Cadre w×h : la colonne <paramref name="cx"/> de la pose au milieu, la ligne <paramref name="top"/> en haut.</summary>
    private static RgbaImage Draw(RgbaImage src, int w, int h, double scale, double cx, double top, Hsv? background)
    {
        var px = new byte[w * h * 4];
        bool pixelArt = scale > 2.5;                                    // personnages rétro : gros pixels nets
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                double u = cx + (x + 0.5 - w / 2.0) / scale - 0.5, v = top + (y + 0.5) / scale - 0.5;
                double r = 0, g = 0, b = 0, a = 0;
                void Add(int ix, int iy, double k)
                {
                    if (k <= 0 || ix < 0 || iy < 0 || ix >= src.Width || iy >= src.Height) return;
                    int i = (iy * src.Width + ix) * 4; double al = src.Pixels[i + 3] / 255.0 * k;
                    r += src.Pixels[i] * al; g += src.Pixels[i + 1] * al; b += src.Pixels[i + 2] * al; a += al;
                }
                if (pixelArt) Add((int)Math.Round(u), (int)Math.Round(v), 1);
                else if (scale >= 1)
                {
                    int ix = (int)Math.Floor(u), iy = (int)Math.Floor(v); double fx = u - ix, fy = v - iy;
                    Add(ix, iy, (1 - fx) * (1 - fy)); Add(ix + 1, iy, fx * (1 - fy)); Add(ix, iy + 1, (1 - fx) * fy); Add(ix + 1, iy + 1, fx * fy);
                }
                else
                {
                    const int s = 3;                                    // réduction : moyenne de 9 points
                    for (int q = 0; q < s * s; q++)
                        Add((int)Math.Round(u + ((q % s + 0.5) / s - 0.5) / scale), (int)Math.Round(v + ((q / s + 0.5) / s - 0.5) / scale), 1.0 / (s * s));
                }
                int o = (y * w + x) * 4;
                if (background is { } bg)
                {
                    // Dégradé de la couleur choisie, avec de larges rayures obliques comme les portraits du jeu.
                    double k = 0.95 - 0.45 * y / h + ((x + y / 2) / Math.Max(12, w / 6) % 2 == 0 ? 0.05 : 0);
                    var (br, bgr, bb) = ColorMath.ToRgb(new Hsv(bg.H, bg.S, Math.Clamp(bg.V * k, 0, 1)));
                    r += br * (1 - a); g += bgr * (1 - a); b += bb * (1 - a); a = 1;
                }
                else if (a > 0) { r /= a; g /= a; b /= a; }
                px[o] = (byte)Math.Clamp(r, 0, 255); px[o + 1] = (byte)Math.Clamp(g, 0, 255); px[o + 2] = (byte)Math.Clamp(b, 0, 255); px[o + 3] = (byte)Math.Clamp(a * 255, 0, 255);
            }
        return new RgbaImage(w, h, px, premultiplied: false);
    }

    /// <summary>Images du personnage à ajouter aux textures du jeu. Une image manquante ferait planter le jeu : erreur avant d'écrire.</summary>
    public static List<(string Name, byte[] Data)> BuildTextures(string id, string dir)
    {
        string root = Path.Combine(dir, ImagesDir);
        var files = Directory.GetFiles(root, "*.png", SearchOption.AllDirectories)
            .Select(f => (TexturePath(id, Path.ChangeExtension(Path.GetRelativePath(root, f), null).Replace('\\', '/')), f))
            .Append((GuiPath(id, "portrait"), Path.Combine(dir, PortraitFile))).Append((GuiPath(id, "icone"), Path.Combine(dir, IconFile)))
            .Append((GuiPath(id, "visage"), Path.Combine(dir, FaceFile))).ToArray();
        var data = new (string, byte[])[files.Length];
        Parallel.For(0, files.Length, i => data[i] = (files[i].Item1, TextureCodec.PngToGameTexture(File.ReadAllBytes(files[i].Item2), out _, out _)));
        return data.ToList();
    }

    /// <summary>Images manquantes dans le dossier du personnage (vide = complet).</summary>
    public static IReadOnlyList<string> Missing(Bigfile bf, NewCharacter c, string dir) =>
        Textures(bf, c.Source, c.Outfit).Select(t => ImageFile(dir, t))
            .Concat(new[] { PortraitFile, IconFile, FaceFile }.Select(f => Path.Combine(dir, f))).Where(f => !File.Exists(f)).ToList();
}
