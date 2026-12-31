using Sor4.Core.Formats;
using Sor4.Core.Textures;

namespace Sor4.Core.Levels;

/// <summary>Dessin d'un élément à sa taille dans le jeu : l'image, et la place de son point d'appui dans cette image (pixels).</summary>
public sealed record ObjectLook(RgbaImage Image, double AnchorX, double AnchorY);

/// <summary>Apparence au repos des éléments posés dans un niveau (objets cassables, ramassés, pièges, flammes), lue dans le jeu installé.</summary>
public sealed class ObjectLooks
{
    private static readonly string[] ObjectTypes = { "DestroyableObjectData", "PickupData", "BallData", "HazardData" };
    private readonly Bigfile _bf;
    private readonly Func<string, RgbaImage?> _sprite;
    private readonly Dictionary<string, ObjectLook?> _done = new(StringComparer.Ordinal);

    public ObjectLooks(Bigfile bf, Func<string, RgbaImage?> sprite) { _bf = bf; _sprite = sprite; }

    /// <summary>Élément du jeu (« objects/… »), ou null s'il n'a pas de dessin lisible : l'éditeur garde alors son icône.</summary>
    public ObjectLook? Object(string name)
    {
        if (_done.TryGetValue(name, out var l)) return l;
        foreach (var type in ObjectTypes)
        {
            if (_bf.Find(type, name) is not { } e || !ProtoMessage.TryParse(e.Payload, out var m) || m.GetPath("1.1") is not { Wire: WireType.LengthDelimited } s) continue;
            l = Draw(s.String, type == "PickupData" ? new[] { "OnGround" } : new[] { "Default", "Idle" }, 1, 1, type == "BallData" ? Fixed(m, 2) : 0);
            break;
        }
        return _done[name] = l;
    }

    /// <summary>Flamme posée sur la carte, à l'échelle que le logiciel écrit dans le décor.</summary>
    public ObjectLook? Flame(string kind)
    {
        string key = "flamme:" + kind;
        if (_done.TryGetValue(key, out var l)) return l;
        var k = MapEffects.LightKinds.FirstOrDefault(x => x.Key == kind) ?? MapEffects.LightKinds[0];
        var (sx, sy) = MapEffects.FlameScale(_bf, k);
        return _done[key] = Draw(k.Anim, new[] { "Idle" }, sx, sy);
    }

    /// <summary>Nombre à virgule fixe du jeu (16 bits après la virgule). Champ 2 d'une boule : hauteur du crochet de sa chaîne.</summary>
    private static double Fixed(ProtoMessage m, int field) => m.GetMessage(field)?.Get(1) is { Wire: WireType.Varint } f ? unchecked((long)f.Varint) / 65536.0 : 0;

    /// <param name="lift">Hauteur du dessin au-dessus du sol (unités) : une boule pend à sa chaîne.</param>
    private ObjectLook? Draw(string anim, string[] resting, double sx, double sy, double lift = 0)
    {
        var all = AnimatedSprites.Read(_bf, anim).Where(a => a.Frames.Any(f => f.Count > 0)).ToList();
        if (all.Count == 0) return null;
        var pick = resting.Select(n => all.FirstOrDefault(a => a.Name == n)).FirstOrDefault(a => a.Frames != null);
        var frame = (pick.Frames ?? all[0].Frames).First(f => f.Count > 0)
            .Select(p => p with { X = p.X * sx, Y = p.Y * sy + lift, ScaleX = p.ScaleX * sx, ScaleY = p.ScaleY * sy }).ToList();
        var b = AnimatedSprites.Bounds(frame, _sprite);
        if (b.IsEmpty || b.Width > 4000 || b.Height > 4000) return null;
        return new ObjectLook(AnimatedSprites.Render(frame, _sprite, b, 1), -b.Left, -b.Top);
    }
}
