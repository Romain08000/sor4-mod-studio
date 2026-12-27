using Sor4.Core.Formats;

namespace Sor4.Core.Levels;

/// <summary>Un élément de décor du jeu posé à la main : son type (clé de <see cref="MapProps.All"/>) et sa place dans la zone.</summary>
public sealed class MapProp
{
    public string Kind { get; set; } = "";
    public MapSpot Spot { get; set; } = new();
    public MapProp Clone() => new() { Kind = Kind, Spot = Spot.Clone() };
}

/// <summary>
/// Éléments de décor du jeu qui agissent sur les combattants (0.3.5) : boules que l'on frappe, rochers
/// sur liane. Seuls figurent ici ceux qui portent leur propre dessin et ne dépendent d'aucun objet de leur carte d'origine
/// (l'arc électrique du 1-2 est écarté : sans câble dessiné derrière lui, il sort de nulle part).
/// </summary>
public static class MapProps
{
    /// <param name="Object">Objet du jeu.</param>
    /// <param name="Type">Type de l'objet dans les données (BallData ou HazardData).</param>
    /// <param name="Level">Niveau du jeu où prendre le modèle de nœud.</param>
    /// <param name="Arena">Utilisable en Survie : l'objet vient d'une arène du jeu.</param>
    public sealed record PropKind(string Key, string Icon, string Label, string Object, string Type, string Level, bool Arena);

    public static readonly PropKind[] All =
    {
        new("boule_demolition", "⚫", "Boule de démolition (chantier)", "objects/ball_stg10_boubooule", "BallData", "levels/main_campaign/lvl_stage10_1c", false),
        new("boule_etoiles", "🎪", "Boule à étoiles (arène des gladiateurs)", "objects/survival/ball_gladiator", "BallData", "levels/survival/lvl_biome_3_a", true),
        new("boule_pierre", "🪨", "Boule de pierre (temple)", "objects/survival/ball_jungle", "BallData", "levels/survival/lvl_biome_5_a", true),
        new("rocher", "🌿", "Liane à frapper (un rocher tombe et balaie la zone)", "objects/survival/hazard_jungle_lianne_rock", "HazardData", "levels/survival/lvl_biome_5_a", true),
    };

    public const int MaxPerStop = 6;

    /// <summary>Liane qui libère le rocher, écart entre les deux (4,6 à 7,5 dans le jeu) et premier numéro des rochers.</summary>
    public const string Liana = "objects/survival/object_jungle_lianne";
    public const double RockGap = 5;
    public const ulong FirstRock = 900;

    public static PropKind? Find(string key) => All.FirstOrDefault(k => k.Key == key);

    /// <summary>Éléments réellement posés dans l'étape : connus, permis à cet endroit, au plus <see cref="MaxPerStop"/>.</summary>
    public static List<(double X, double Y, PropKind Kind, int Index)> Places(NewMapSpec s, MapStop stop)
    {
        var list = new List<(double, double, PropKind, int)>();
        for (int i = 0; i < stop.Props.Count && list.Count < MaxPerStop; i++)
        {
            if (Find(stop.Props[i].Kind) is not { } kind || s.Arena != null && !kind.Arena) continue;
            var (x, y) = stop.Props[i].Spot.ToGame(s, stop);
            list.Add((x, y, kind, i));
        }
        return list;
    }

    private static ProtoField Text(int number, string value) => ProtoField.CreateBytes(number, System.Text.Encoding.UTF8.GetBytes(value));

    public static IEnumerable<ProtoMessage> Nodes(Bigfile bf, NewMapSpec s, MapStop stop)
    {
        var places = Places(s, stop);
        for (int i = 0; i < places.Count; i++)
        {
            var (x, y, kind, _) = places[i];
            int field = kind.Type == "BallData" ? 17 : 16;
            var n = MapEffects.NodeFrom(bf, kind.Level, field, kind.Object, x, y);
            var o = n.GetMessage(field)!;
            if (field == 17) MapEffects.Set(o, 2, new ProtoMessage { Fields = { ProtoField.CreateVarint(1, 0) } });   // immobile au départ
            else
            {
                foreach (var f in o.GetAll(7).ToList()) o.Remove(f);
                // Comme « Traps 1 » de l'arène de la jungle : le rocher est caché, et c'est la liane, un objet à part, qui le
                // libère quand on la frappe (action 58 : numéro du rocher). Posé seul, il reste invisible (vu en jeu).
                bool right = stop.Props[places[i].Index].Spot.X > 0.5;
                ulong id = FirstRock + (ulong)i;
                o.SetVarint(2, 0);
                o.SetVarint(3, unchecked((ulong)-1L));
                o.SetVarint(4, 0);
                o.SetVarint(6, right ? 1ul : 0ul);   // il balaie vers le centre
                n = MapEffects.NodeFrom(bf, kind.Level, field, kind.Object, x + (right ? -RockGap : RockGap), y);
                n.SetVarint(1, id);

                var liana = MapEffects.NodeFrom(bf, kind.Level, 11, Liana, x, y);
                var l = liana.GetMessage(11)!;
                l.SetVarint(4, right ? 1ul : 0ul);
                var link = new ProtoMessage { Fields = { ProtoField.CreateMessage(1, new ProtoMessage { Fields = { Text(1, id.ToString()) } }), Text(2, "Hit") } };
                MapEffects.Set(l, 8, new ProtoMessage { Fields = { ProtoField.CreateMessage(58, link) } });
                MapEffects.Set(liana, 11, l);
                yield return liana;
            }
            MapEffects.Set(n, field, o);
            yield return n;
        }
    }

    public static IEnumerable<(string Name, string Type)> Deps(NewMapSpec s) =>
        s.Stops.SelectMany(st => Places(s, st))
            .SelectMany(p => p.Kind.Key == "rocher" ? new[] { (p.Kind.Object, p.Kind.Type), (Liana, "DestroyableObjectData") } : new[] { (p.Kind.Object, p.Kind.Type) }).Distinct();
}
