using Sor4.Core.Characters;
using Sor4.Core.Formats;
using Sor4.Core.Levels;
using Sor4.Core.Textures;
using Sor4.Core.Tweaks;
using Xunit;

namespace Sor4.Core.Tests;

public class NewCharacterTests
{
    private const string Axel = "characters/sor4_playables/chrsor4axel", AxelAnim = "animatedsprites/sor4/playables/sprsor4axel";
    private static NewCharacter Nova(string id = "nova", string source = Axel, string outfit = AxelAnim + "_c") =>
        new() { Id = id, Name = "Nova", Source = source, Outfit = outfit, Health = 160, Damage = 0.8 };
    private static ProtoMessage Meta(Bigfile bf) => ProtoMessage.Parse(bf.OfType("MetaGameConfigData").First().Payload);
    private static List<ProtoMessage> Slots(Bigfile bf) => Meta(bf).GetAll(1).Select(f => ProtoMessage.Parse(f.Bytes)).ToList();
    private static long Num(ProtoMessage m, int n) => m.Get(n) is { Wire: WireType.Varint } f ? (long)f.Varint : 0;

    [Theory]
    [InlineData("Nova", "NOVA")]
    [InlineData("  Éloïse-2 ", "ELOISE-2")]
    [InlineData("Jean le très grand", "JEAN LE TRES")]
    [InlineData("★", "")]
    public void Nom_affiche_par_le_jeu(string saisi, string attendu) => Assert.Equal(attendu, NewCharacter.GameName(saisi));

    [Fact]
    public void Valeurs_refusees()
    {
        Assert.Throws<ArgumentException>(() => new NewCharactersTweak(new[] { new NewCharacter { Name = "★" } }));
        Assert.Throws<ArgumentException>(() => new NewCharactersTweak(new[] { new NewCharacter { Name = "A", Health = 1000 } }));
        Assert.Throws<ArgumentException>(() => new NewCharactersTweak(Enumerable.Range(0, 5).Select(i => Nova("n" + i)).ToList()));
    }

    [SampleFact]
    public void Le_personnage_s_ajoute_sans_changer_ceux_du_jeu()
    {
        var before = Bigfile.ParseRaw(Samples.VanillaRaw());
        var bf = Bigfile.ParseRaw(Samples.VanillaRaw());
        TweakEngine.Apply(bf, new TweakSettings { Characters = { Nova() } });
        bf = Bigfile.ParseRaw(bf.ToRaw());

        Assert.Equal(before.Find("CharacterData", Axel)!.Payload, bf.Find("CharacterData", Axel)!.Payload);
        Assert.Equal(before.Find("AnimatedSpriteData", AxelAnim)!.Payload, bf.Find("AnimatedSpriteData", AxelAnim)!.Payload);
        var fiche = ProtoMessage.Parse(bf.Find("CharacterData", "characters/mes_personnages/nova")!.Payload);
        Assert.Equal("animatedsprites/mes_personnages/nova", fiche.GetPath("1.1")!.String);
        Assert.Equal(160, ScaledInt.ReadField(fiche, 9));
        // Ancienne liste intacte (rangs compris), nouvelle case en dernier, liens réciproques avec ses deux voisins.
        var old = Slots(before); var now = Slots(bf);
        Assert.Equal(old.Count + 1, now.Count);
        for (int i = 0; i < old.Count; i++) Assert.Equal(old[i].GetPath("1.1")!.String, now[i].GetPath("1.1")!.String);
        int me = now.Count - 1;
        Assert.Equal(me, Num(now[(int)Num(now[me], 4)], 5));
        Assert.Empty(now[me].GetAll(14));
        // Le nom existe dans toutes les langues.
        var langs = ProtoMessage.Parse(bf.OfType("LocalizationData").First().Payload).GetAll(1).Select(f => f.AsMessage()!).ToList();
        string key = fiche.Get(13)!.String;
        Assert.All(langs, l => Assert.Contains(l.GetAll(2), kv => kv.AsMessage()!.Get(1)?.String == key && kv.AsMessage()!.Get(2)?.String == "NOVA"));
    }

    [Theory]
    [InlineData(Axel)]
    [InlineData("characters/sor4_playables/chrsor4blaze")]
    public void Armes_activables_et_desactivables(string source)
    {
        foreach (bool allowed in new[] { true, false })
        {
            var bf = Bigfile.ParseRaw(Samples.VanillaRaw()); var c = Nova(source: source, outfit: source.Replace("characters/sor4_playables/chr", "animatedsprites/sor4/playables/spr")); c.CanPickupWeapons = allowed;
            TweakEngine.Apply(bf, new TweakSettings { Characters = { c } });
            Assert.Equal(allowed ? 1 : 0, Num(ProtoMessage.Parse(bf.Find("CharacterData", "characters/mes_personnages/nova")!.Payload), CharacterCatalog.FieldCanPickupWeapons));
        }
    }

    /// <summary>Changer les couleurs d'un personnage ne doit pas décaler les autres : la sauvegarde du jeu les désigne par leur rang.</summary>
    [Fact]
    public void Un_personnage_modifie_garde_sa_place()
    {
        NewCharacter P(string id) => new() { Id = id, Name = id };
        var l = new List<NewCharacter> { P("a"), P("b"), P("c") };
        ModStudio.PutCharacter(l, P("a"), "a"); Assert.Equal(new[] { "a", "b", "c" }, l.Select(x => x.Id));
        ModStudio.PutCharacter(l, P("n"), "b"); Assert.Equal(new[] { "a", "n", "c" }, l.Select(x => x.Id));
        ModStudio.PutCharacter(l, P("d"), null); Assert.Equal(new[] { "a", "n", "c", "d" }, l.Select(x => x.Id));
    }

    /// <summary>« Garder en main » ne touche que le personnage créé : le Shiva du jeu reste celui d'origine.</summary>
    [SampleFact]
    public void Shiva_cree_lance_ou_garde_l_arme_sans_changer_celui_du_jeu()
    {
        const string shiva = ShivaHoldsWeaponsTweak.Shiva, sprite = ShivaHoldsWeaponsTweak.ShivaSprite;
        var before = Bigfile.ParseRaw(Samples.VanillaRaw());
        foreach (bool holds in new[] { false, true })
        {
            var bf = Bigfile.ParseRaw(Samples.VanillaRaw()); var c = Nova(source: shiva, outfit: sprite); c.HoldsWeapons = holds;
            TweakEngine.Apply(bf, new TweakSettings { Characters = { c } });
            Assert.Equal(before.Find("CharacterData", shiva)!.Payload, bf.Find("CharacterData", shiva)!.Payload);
            Assert.Equal(before.Find("AnimatedSpriteData", sprite)!.Payload, bf.Find("AnimatedSpriteData", sprite)!.Payload);
            var fiche = ProtoMessage.Parse(bf.Find("CharacterData", "characters/mes_personnages/nova")!.Payload);
            Assert.Equal(holds, WeaponMoves.HasWeaponAttack(fiche));
            var anims = ProtoMessage.Parse(bf.Find("AnimatedSpriteData", "animatedsprites/mes_personnages/nova")!.Payload).GetAll(1).Select(f => f.AsMessage()!.Get(1)!.String).ToList();
            Assert.Equal(holds, anims.Contains(ShivaHoldsWeaponsTweak.StrikeAnimation));
            Assert.Equal(!holds, anims.Contains(ShivaHoldsWeaponsTweak.PickupAnimation));
        }
    }

    /// <summary>L'arme est dans le gant du personnage créé à partir de Roo ; les animations du Roo du jeu ne changent pas.</summary>
    [SampleFact]
    public void Roo_cree_tient_l_arme_dans_le_gant()
    {
        const string sprite = "animatedsprites/sor3/playables/sprsor3roo"; var before = Bigfile.ParseRaw(Samples.VanillaRaw()); var bf = Bigfile.ParseRaw(Samples.VanillaRaw());
        TweakEngine.Apply(bf, new TweakSettings { Characters = { Nova(source: WeaponGrips.RooCharacter, outfit: sprite) } });
        Assert.Equal(before.Find("AnimatedSpriteData", sprite)!.Payload, bf.Find("AnimatedSpriteData", sprite)!.Payload);
        var frames = ProtoMessage.Parse(bf.Find("AnimatedSpriteData", "animatedsprites/mes_personnages/nova")!.Payload).GetAll(1).Select(f => f.AsMessage()!)
            .Where(a => a.Get(1)!.String == "WeaponAttack").SelectMany(a => a.GetAll(3)).Select(f => f.AsMessage()!).ToList();
        Assert.NotEmpty(frames); Assert.All(frames, f => Assert.Equal(WeaponGrips.Anchor(WeaponGrips.Roo, f)!.Bytes.ToArray(), f.Get(5)!.Bytes.ToArray()));
    }

    [SampleFact]
    public void Quatre_personnages_restent_atteignables()
    {
        var bf = Bigfile.ParseRaw(Samples.VanillaRaw());
        TweakEngine.Apply(bf, new TweakSettings { Characters = { Nova("a"), Nova("b"), Nova("c"), Nova("d") } });
        var s = Slots(bf); int n = s.Count, at = n - 4;
        for (int i = at; i < n - 1; i++) { Assert.Equal(i + 1, Num(s[i], 5)); Assert.Equal(i, Num(s[i + 1], 4)); }
        Assert.InRange(Num(s[n - 1], 5), 0, at - 1);
    }

    /// <summary>Tous les personnages du jeu servent de départ : chaque image et chaque sprite cités existent.</summary>
    [SampleFact]
    public void Chaque_jouable_peut_servir_de_depart()
    {
        var game = Bigfile.ParseRaw(Samples.VanillaRaw());
        foreach (var src in Slots(game).Select(s => s.GetPath("1.1")!.String))
        {
            var bf = Bigfile.ParseRaw(Samples.VanillaRaw());
            string outfit = NewCharacterBuilder.AnimationOf(bf, src);
            var wanted = NewCharacterBuilder.Textures(bf, src, outfit).Select(t => NewCharacterBuilder.TexturePath("x", t)).ToHashSet();
            Assert.True(wanted.Count > 20, $"{src} : {wanted.Count} images");
            NewCharacterBuilder.Write(bf, Nova("x", src, outfit));
            var sprites = bf.OfType("SpriteData").Select(e => e.Name).ToHashSet();
            foreach (var e in bf.OfType("SpriteData").Where(e => e.Name.StartsWith("animatedsprites/mes_personnages/x/")))
                foreach (var q in ProtoMessage.Parse(e.Payload).GetAll(2).Select(f => f.AsMessage()!.GetPath("1.1")?.String).OfType<string>().Where(t => t.StartsWith("animatedsprites/")))
                    Assert.Contains(q, wanted);
            foreach (var (name, type) in NewMapBuilder.DepsOf(bf, "animatedsprites/mes_personnages/x", "AnimatedSpriteData"))
                if (type == "SpriteData" && name.Contains("mes_personnages")) Assert.Contains(name, sprites);
            Assert.NotEmpty(NewMapBuilder.DepsOf(bf, "characters/mes_personnages/x", "CharacterData"));
            // Une entrée sans dépendance dans le cache fait planter le jeu au démarrage.
            var cache = ProtoMessage.Parse(bf.Entries.First(e => e.TypeName.Contains("AssetDependencyCache")).Payload);
            Assert.DoesNotContain(cache.Fields.Where(f => f.Number is 1 or 2), f => !f.AsMessage()!.GetAll(2).Any());
        }
    }

    [Fact]
    public void Portrait_case_et_visage_aux_tailles_du_jeu()
    {
        using var tmp = new TempDir();
        var px = new byte[200 * 400 * 4];
        for (int y = 40; y < 380; y++) for (int x = 60; x < 140; x++) { int i = (y * 200 + x) * 4; px[i] = 200; px[i + 3] = 255; }
        NewCharacterBuilder.DrawGui(tmp.Path, new RgbaImage(200, 400, px, premultiplied: false), new Hsv(200, 0.7, 0.8));
        foreach (var (f, w, h) in new[] { ("portrait.png", 397, 892), ("icone.png", 102, 280), ("visage.png", 157, 119) })
        {
            var img = TextureCodec.DecodePng(File.ReadAllBytes(Path.Combine(tmp.Path, f)));
            Assert.Equal((w, h), (img.Width, img.Height));
        }
    }
}
