using System.Collections.Concurrent;
using Sor4.Core.Formats;
using Sor4.Core.Textures;

namespace Sor4.Core.Characters;

/// <summary>Un mouvement montré dans l'aperçu : une ou plusieurs animations du jeu à la suite.</summary>
public sealed record PreviewMove(string Label, IReadOnlyList<string> Animations);

/// <summary>Un mouvement prêt à jouer, à 60 images par seconde : <see cref="Order"/> désigne l'image de chaque instant (une pose tenue n'est dessinée qu'une fois).</summary>
public sealed record PreviewClip(IReadOnlyList<RgbaImage> Images, IReadOnlyList<int> Order, double FootX, double FootY);

/// <summary>Aperçu animé d'un personnage : les animations du personnage de départ, avec les images du personnage créé.</summary>
public sealed class CharacterPreview
{
    private static readonly (string Label, string[][] Choices)[] Common =
    {
        ("🧍 Au repos", new[] { new[] { "Stand" } }),
        ("🚶 Marche", new[] { new[] { "Walk" } }),
        ("🦘 Saut", new[] { new[] { "JumpStart", "Jump", "Land" }, new[] { "Jump" } }),
        ("💫 Touché", new[] { new[] { "StandHitHigh", "StandHitMiddle" }, new[] { "StandHitHigh" } }),
        ("🤕 Chute et relevé", new[] { new[] { "AirHit", "HitGround", "StandUp" }, new[] { "HitGround", "StandUp" } }),
    };

    /// <summary>Coups : leur nom change d'un personnage à l'autre.</summary>
    private static readonly Dictionary<string, (string Label, string[] Animations)[]> Attacks = new(StringComparer.OrdinalIgnoreCase)
    {
        [PhotoCharacter.BodyOutfit] = Hits("Punch,Punch2,RightPunch,HighKick", "AirKick", "Special01", "GrandUpper", "StarMove", "WeaponPipe"),
        [PhotoCharacter.BlazeOutfit] = Hits("Punch,Punch2,BackFist,Kakato", "AirKick", "Special1", "Blitz", "StarMove", "WeaponAttack"),
        [PhotoCharacter.AdamOutfit] = Hits("Jab,Jab2,Uppercut,SpinKick", "JumpKickForward", "SpecialNeutral", "SpecialForward", "StarMove", "WeaponPipe"),
        [PhotoCharacter.CherryOutfit] = Hits("Punch,Punch2,Punch3,Uppercut", "AirKickForward", "SpecialNeutral", "FlyingKneeBlitz", "Starmove", "WeaponSwing"),
        [PhotoCharacter.FloydOutfit] = Hits("Jab,Hook,Circle,Punch", "AirKick", "SpecialNeutral", "Blitz", "StarMove", "WeaponPipe"),
        [PhotoCharacter.ShivaOutfit] = Hits("Claw,Claw2,Palm,Kick", "AirKickForward", "Special", "BlitzAlt", "Ultra", "WeaponThrow"),
    };

    private static (string, string[])[] Hits(string combo, string air, string special, string forward, string star, string weapon) => new[]
    {
        ("👊 Enchaînement", combo.Split(',')), ("🦵 Coup en l'air", new[] { air }), ("⚡ Attaque spéciale", new[] { special }),
        ("💨 Attaque en avant", new[] { forward }), ("⭐ Attaque étoile", new[] { star }), ("🗡️ Coup avec une arme", new[] { weapon }),
    };

    /// <summary>Opacité sous laquelle un dessin ne se voit plus vraiment.</summary>
    private const double MinAlpha = 0.2;

    private readonly Dictionary<string, IReadOnlyList<IReadOnlyList<SpritePart>>> _anims = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (ProtoMessage Sprite, List<string> Textures)> _sprites;
    private readonly Func<string, RgbaImage?> _texture;

    /// <param name="texture">Image du personnage pour une image du jeu ; appelée depuis plusieurs fils à la fois.</param>
    public CharacterPreview(Bigfile bf, string character, string outfit, Func<string, RgbaImage?> texture)
    {
        string anim = NewCharacterBuilder.AnimationOf(bf, character);
        foreach (var (name, frames) in AnimatedSprites.Read(bf, anim)) _anims.TryAdd(name, frames);
        _sprites = NewCharacterBuilder.Sprites(bf, anim, outfit);
        _texture = texture;
        var moves = new List<PreviewMove>();
        void Add(string label, string[] names) { if (names.All(n => _anims.TryGetValue(n, out var f) && f.Any(x => x.Count > 0))) moves.Add(new(label, names)); }
        foreach (var (label, choices) in Common.Take(2)) Add(label, choices.FirstOrDefault(Has) ?? choices[0]);
        foreach (var (label, names) in Attacks.GetValueOrDefault(anim) ?? Hits("Punch,Punch2", "AirKick", "Special", "Blitz", "StarMove", "WeaponPipe")) Add(label, names);
        foreach (var (label, choices) in Common.Skip(2)) Add(label, choices.FirstOrDefault(Has) ?? choices[0]);
        Moves = moves;
    }

    private bool Has(string[] names) => names.All(_anims.ContainsKey);

    /// <summary>Mouvements que ce personnage possède.</summary>
    public IReadOnlyList<PreviewMove> Moves { get; }

    /// <summary>Dessine un mouvement. <paramref name="scale"/> = 1 : taille du jeu.</summary>
    public PreviewClip Draw(PreviewMove move, double scale, CancellationToken ct = default, IProgress<double>? progress = null)
    {
        var frames = move.Animations.SelectMany(n => _anims[n]).ToList();
        var order = new List<int>(); var poses = new List<IReadOnlyList<SpritePart>>(); var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var f in frames)
        {
            string key = string.Join(";", f);
            if (!seen.TryGetValue(key, out int at)) { seen[key] = at = poses.Count; poses.Add(f); }
            order.Add(at);
        }
        var cache = new ConcurrentDictionary<string, Lazy<RgbaImage?>>(StringComparer.Ordinal);
        RgbaImage? Sprite(string name) => cache.GetOrAdd(name, n => new Lazy<RgbaImage?>(() => Compose(n))).Value;
        var run = new ParallelOptions { CancellationToken = ct, MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) };
        var bounds = new SpriteBounds[poses.Count]; int done = 0;
        Parallel.For(0, poses.Count, run, i => { bounds[i] = AnimatedSprites.Bounds(poses[i], Sprite); progress?.Report(Interlocked.Increment(ref done) / (2.0 * poses.Count)); });
        // Fin d'un mouvement : l'effet qui s'efface ou un repère vide, sans le personnage. En boucle, l'aperçu semblait vide.
        bool Seen(int pose) => poses[pose].Any(p => p.Alpha >= MinAlpha && !AnimatedSprites.Bounds(new[] { p }, Sprite).IsEmpty);
        int last = order.FindLastIndex(Seen); if (last >= 0) order.RemoveRange(last + 1, order.Count - last - 1);
        var area = bounds.Aggregate(default(SpriteBounds), (a, b) => a.Union(b));
        if (area.IsEmpty) throw new InvalidDataException($"Aucune image pour « {move.Label} ».");
        var images = new RgbaImage[poses.Count];
        Parallel.For(0, poses.Count, run, i => { images[i] = AnimatedSprites.Render(poses[i], Sprite, area, scale); progress?.Report(Interlocked.Increment(ref done) / (2.0 * poses.Count)); });
        return new PreviewClip(images, order, -area.Left * scale, -area.Top * scale);
    }

    /// <summary>Image complète d'un sprite : ses morceaux, peints aux couleurs du personnage, remis dans leur cadre.</summary>
    private RgbaImage? Compose(string name)
    {
        if (!_sprites.TryGetValue(name, out var s)) return null;
        int w = (int)(s.Sprite.GetPath("1.1")?.Varint ?? 0), h = (int)(s.Sprite.GetPath("1.2")?.Varint ?? 0);
        if (w <= 0 || h <= 0 || (long)w * h > 40_000_000) return null;
        var px = new byte[w * h * 4]; bool any = false;
        foreach (var tile in s.Sprite.GetAll(2).Select(f => f.AsMessage()).OfType<ProtoMessage>())
        {
            if (tile.GetPath("1.1")?.String is not { } tex || tile.GetMessage(3) is not { } r || _texture(tex) is not { } t) continue;
            if (t.Premultiplied) t = TextureCodec.Unpremultiply(t);
            int ox = (int)(r.Get(1)?.Varint ?? 0), oy = (int)(r.Get(2)?.Varint ?? 0), n = Math.Min(t.Width, w - ox);
            for (int y = 0; n > 0 && y < t.Height && oy + y < h; y++) Buffer.BlockCopy(t.Pixels, y * t.Width * 4, px, ((oy + y) * w + ox) * 4, n * 4);
            any = true;
        }
        return any ? new RgbaImage(w, h, px, premultiplied: false) : null;
    }
}
