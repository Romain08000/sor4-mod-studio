using System.Text.Json;
using Sor4.Core.Formats;

namespace Sor4.Core.Tweaks;

/// <summary>
/// Prise en main des armes de Shiva (SOR4) et Roo (SOR3), image par image.
///
/// Le champ 5 d'une image d'animation est le point où le jeu dessine l'arme tenue {1 = position, 2 = angle}, à 100 pixels par unité,
/// origine aux pieds. Ce point est la prise : le dessin « InHand » de chaque arme est déjà décalé pour que son manche y tombe.
/// Un point posé dans la main cale donc toutes les armes à la fois ; aucun réglage par arme n'est nécessaire.
///
/// weapon-grips.json donne la main sur chaque image du corps, par rapport au centre du calque. Relevé à l'œil (Shiva) ou d'après le gant (Roo).
/// </summary>
public static class WeaponGrips
{
    public const int AnchorField = 5, FrameField = 3, LayerField = 1;
    public const string Shiva = "shiva", Roo = "roo", RooCharacter = "characters/sor3_playables/chrsor3roo";

    private static readonly Lazy<Dictionary<string, Dictionary<string, double[]>>> Table = new(() =>
    {
        using var s = typeof(WeaponGrips).Assembly.GetManifestResourceStream("Sor4.Core.Tweaks.weapon-grips.json") ?? throw new InvalidDataException("weapon-grips.json introuvable.");
        return JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, double[]>>>(s)!;
    });

    public static IReadOnlyDictionary<string, double[]> Of(string body) => Table.Value[body];

    /// <summary>Point d'arme (champ 5) dans la main, arme horizontale pointe vers l'avant ; null si l'image n'est pas relevée.</summary>
    public static ProtoField? Anchor(string body, ProtoMessage frame)
    {
        var grips = Table.Value[body];
        foreach (var layer in frame.GetAll(LayerField).Select(f => f.AsMessage()))
        {
            if (layer?.GetPath("1.1") is not { Wire: WireType.LengthDelimited } img || layer.Get(7) is { Wire: WireType.Varint, Varint: not 0 }) continue;
            // Seul le dernier morceau du nom compte : un personnage créé garde le nom des images de son corps.
            string name = img.String; name = name[(name.LastIndexOf('/') + 1)..].ToLowerInvariant();
            if (!grips.TryGetValue(name, out var g)) continue;
            double F(string path, double missing) => layer.GetPath(path) is { Wire: WireType.Fixed32 } f ? f.Float : missing;
            double dx = g[0] * F("5.1", 1), dy = g[1] * F("5.2", 1), a = F("4", 0), cos = Math.Cos(a), sin = Math.Sin(a);
            return At(F("2.1", 0) + dx * cos - dy * sin, F("2.2", 0) + dx * sin + dy * cos);
        }
        return null;
    }

    private static ProtoField At(double x, double y)
    {
        ProtoMessage Q(double v) { var c = new ProtoMessage(); c.SetVarint(1, (ulong)(uint)(int)Math.Round(v * 65536)); return c; }
        var pos = new ProtoMessage(); pos.Insert(ProtoField.CreateMessage(1, Q(x))); pos.Insert(ProtoField.CreateMessage(2, Q(y)));
        var anchor = new ProtoMessage(); anchor.Insert(ProtoField.CreateMessage(1, pos)); anchor.Insert(ProtoField.CreateMessage(2, Q(0))); anchor.SetVarint(3, 0);
        return ProtoField.CreateMessage(AnchorField, anchor);
    }

    public static void Set(ProtoMessage frame, ProtoField anchor)
    {
        if (frame.Get(AnchorField) is { } old) frame.Remove(old);
        frame.Insert(ProtoField.CreateBytes(AnchorField, anchor.Bytes.ToArray()));
    }

    /// <summary>
    /// Donne un point d'arme aux images qui n'en ont pas : la main si elle est relevée, sinon le point de l'image précédente,
    /// à défaut celui de « Stand ». Les points posés par les auteurs du jeu restent, sauf dans <paramref name="redo"/>.
    /// Renvoie le nombre d'images changées.
    /// </summary>
    public static int Fill(ProtoMessage sprite, string body, Func<string, bool>? redo = null)
    {
        var anims = sprite.GetAll(1).Select(f => f.AsMessage()).OfType<ProtoMessage>().ToList();
        string Name(ProtoMessage a) => a.Get(1) is { Wire: WireType.LengthDelimited } n ? n.String : "";
        var stand = anims.FirstOrDefault(a => Name(a) == "Stand")?.GetAll(FrameField).Select(f => f.AsMessage()?.Get(AnchorField)).FirstOrDefault(a => a != null);
        if (stand == null) return 0;
        int n = 0;
        foreach (var anim in anims)
        {
            var last = stand; bool all = redo?.Invoke(Name(anim)) == true;
            foreach (var frame in anim.GetAll(FrameField).Select(f => f.AsMessage()).OfType<ProtoMessage>())
            {
                if (frame.Get(AnchorField) is { } own && !all) { last = own; continue; }
                last = Anchor(body, frame) ?? last;
                if (frame.Get(AnchorField) is { } same && same.Bytes.AsSpan().SequenceEqual(last.Bytes)) continue;
                Set(frame, last); n++;
            }
        }
        return n;
    }

    /// <summary>
    /// Roo : ses animations d'arme existent dans le jeu, mais avec les points d'arme des poses d'Axel ; l'arme flottait loin du gant.
    /// </summary>
    public static bool ApplyRoo(Bigfile bf, string animations)
    {
        if (bf.Find("AnimatedSpriteData", animations) is not { } e) return false;
        var m = ProtoMessage.Parse(e.Payload);
        if (Fill(m, Roo, name => name.StartsWith("Weapon", StringComparison.Ordinal)) == 0) return false;
        e.Payload = m.ToBytes(); return true;
    }
}
