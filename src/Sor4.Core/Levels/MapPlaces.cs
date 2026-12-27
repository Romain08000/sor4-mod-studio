using System.Collections.Concurrent;
using Sor4.Core.Textures;

namespace Sor4.Core.Levels;

/// <summary>
/// Lieux des cartes : chaque lieu a ses propres éléments de décor (lance-flammes, supports de flammes, murs de la grille
/// et de la porte) et ses propres objets cassables, pour qu'un sac poubelle ne se retrouve pas dans un penthouse.
/// Le lieu vient de la description de la carte, ou du choix de l'utilisateur (<see cref="NewMapSpec.Place"/>).
/// </summary>
public static class MapPlaces
{
    /// <summary>Un lieu : ses mots (forts : 3 points, faibles : 1 point ; « mot* » = début de mot), ses dessins, ses objets du jeu.</summary>
    public sealed record Place(string Key, string Label, string[] Strong, string[] Weak, string Nozzle, string Wall, string Fire, string Torch, string[] Crates);

    private const string O = "objects/object_";

    public static readonly Place[] All =
    {
        new("rue", "🏙️ Rue, ruelle, pont", new[] { "ruelle", "rue", "avenue", "boulevard", "trottoir", "pont suspendu", "marché", "street", "alley" }, new[] { "poubelle", "lampadaire", "enseigne", "vitrine", "graffiti", "ville", "voiture" },
            "rue", "brique", "metal", "fer", new[] { O + "garbage_can", O + "garbage_standart", O + "big_crate", O + "garbage_can" }),
        new("toits", "🌆 Toits de la ville", new[] { "toit" }, new[] { "gratte-ciel", "cheminée", "antenne", "climatiseur", "château d'eau" },
            "usine", "brique", "metal", "fer", new[] { O + "barrel_blue", O + "big_crate", O + "barrel_red" }),
        new("chantier", "🏗️ Chantier", new[] { "chantier", "échafaudage", "construction" }, new[] { "ciment", "grue", "parpaing", "gravats" },
            "chantier", "beton", "metal", "fer", new[] { O + "barrel_red", O + "big_crate", O + "barrel_blue" }),
        new("usine", "🏭 Usine, entrepôt", new[] { "usine", "entrepôt", "fonderie", "aciérie", "raffinerie", "chaufferie", "chaîne de montage", "volcan", "factory", "warehouse" }, new[] { "machine", "cuve", "tuyau", "presse", "chariot élévateur", "caisse", "lave" },
            "usine", "tole", "metal", "fer", new[] { O + "big_crate", O + "barrel_blue", O + "barrel_red", O + "big_crate", O + "barrel_explosion" }),
        new("labo", "🧪 Laboratoire", new[] { "laboratoire", "labo", "high-tech", "laboratory" }, new[] { "chimique", "ordinateur", "éprouvette", "scientifique", "cuve" },
            "labo", "labo", "metal", "fer", new[] { O + "tactical_box", O + "barrel_toxic", O + "water_distrib" }),
        new("metro", "🚇 Métro, égouts", new[] { "métro", "égout", "rame", "subway", "sewer" }, new[] { "quai", "rail", "carrelé", "carrelage", "souterrain" },
            "metro", "carrelage", "metal", "fer", new[] { O + "garbage_can", O + "garbage_standart", O + "barrel_blue" }),
        new("port", "⚓ Port, navire", new[] { "docks", "dock", "le port", "du port", "conteneur", "porte-avions", "navire", "bateau", "cargo", "harbor" }, new[] { "quai", "grue", "fleuve", "mer", "cale" },
            "port", "tole", "metal", "fer", new[] { O + "big_crate_bateau", O + "barrel_blue", O + "barrel_red", O + "big_crate" }),
        new("luxe", "💎 Lieu luxueux, musée", new[] { "penthouse", "luxe", "luxueu*", "musée", "galerie", "hôtel", "opéra", "manoir", "palais", "centre commercial", "museum" }, new[] { "marbre", "statue", "tableau", "tapis", "salon", "fontaine", "baie vitrée", "baies vitrées" },
            "luxe", "boiserie", "luxe", "luxe", new[] { O + "vase", O + "chair" }),
        new("club", "🎶 Club, bar, concert", new[] { "club", "discothèque", "boîte de nuit", "piste de danse", "concert", "casino" }, new[] { "bar", "dj", "laser", "enceinte", "scène" },
            "club", "club", "metal", "luxe", new[] { O + "bar_chair", O + "bar_table", O + "bar_chair_right" }),
        new("temple", "🏯 Temple, ruines, dojo", new[] { "temple", "dojo", "pagode", "arène", "antique", "maya", "crypte", "catacombe", "grotte" }, new[] { "ruine", "pilier de pierre", "piliers de pierre", "jungle", "lanterne", "brasero", "dalle" },
            "temple", "pierre", "pierre", "pierre", new[] { O + "vase", O + "vase", O + "big_crate" }),
        new("chateau", "🏰 Château", new[] { "château fort", "donjon", "forteresse", "castle", "salle du trône" }, new[] { "château", "armure", "blason", "médiéva*" },
            "temple", "pierre", "pierre", "pierre", new[] { O + "vase", O + "armor", O + "vase" }),
        new("militaire", "🪖 Base militaire", new[] { "militaire", "base secrète", "bunker", "caserne", "military" }, new[] { "jeep", "hangar", "radar", "missile" },
            "usine", "beton", "metal", "fer", new[] { O + "tactical_box", O + "barrel_explosion", O + "tactical_box", O + "barrel_red" }),
        // « museum_chair » est une chaise pliante, « chair » un fauteuil rouge (vus en jeu).
        new("bureau", "🏢 Bureaux, commissariat", new[] { "bureau", "commissariat", "tour de contrôle", "tour ultra-moderne", "prison", "hôpital", "police" }, new[] { "casier", "étage", "cellule", "couloir", "tour", "baies vitrées", "baie vitrée" },
            "labo", "beton", "metal", "fer", new[] { O + "water_distrib", O + "museum_chair", O + "museum_chair_right" }),
    };

    /// <summary>Lieu reconnu dans une description (null : aucun mot connu). À égalité, le premier mot cité l'emporte.</summary>
    public static Place? Detect(string? scene)
    {
        if (string.IsNullOrWhiteSpace(scene)) return null;
        // « sol de… » en fin de description ne parle que du sol : il ne décide pas du lieu.
        return All.Select(p => (Place: p, Score: 3 * p.Strong.Count(w => MapEffects.Has(scene, w)) + p.Weak.Count(w => MapEffects.Has(scene, w)),
                    At: p.Strong.Select(w => MapEffects.IndexOfWord(scene, w)).Where(i => i >= 0).DefaultIfEmpty(int.MaxValue).Min()))
            .Where(x => x.Score > 0).OrderByDescending(x => x.Score).ThenBy(x => x.At).Select(x => x.Place).FirstOrDefault();
    }

    /// <summary>Lieu d'une carte : celui choisi par l'utilisateur, sinon celui de sa description.</summary>
    public static Place? Of(NewMapSpec s) => All.FirstOrDefault(p => p.Key == s.Place) ?? Detect(s.Prompt);

    /// <summary>Lieu utilisé pour les dessins, même quand la description ne dit rien.</summary>
    public static Place ForDrawing(NewMapSpec s) => Of(s) ?? All[0];

    /// <summary>
    /// Objet cassable réellement posé : celui de l'étape s'il a été choisi à la main ou s'il va avec le lieu, sinon un objet du
    /// lieu (ils alternent dans l'étape). Lieu inconnu : l'objet de l'étape.
    /// </summary>
    public static string CrateFor(NewMapSpec s, MapStop stop, int index)
    {
        if (stop.CrateChosen || Of(s) is not { } place || s.Arena != null) return stop.CrateKind;
        if (place.Crates.Contains(stop.CrateKind) && index == 0) return stop.CrateKind;
        return place.Crates[(Math.Max(0, s.Stops.IndexOf(stop)) + index) % place.Crates.Length];
    }

    // ---------- Dessins peints, fournis avec le logiciel ----------

    /// <summary>Bouche des lance-flammes dans leur dessin (pixels depuis le coin haut gauche, bouche vers la droite).</summary>
    public static readonly IReadOnlyDictionary<string, (int X, int Y)> Mouths = new Dictionary<string, (int, int)>
    {
        ["chantier"] = (248, 51),
        ["club"] = (244, 52),
        ["labo"] = (233, 67),
        ["luxe"] = (161, 74),
        ["metro"] = (238, 64),
        ["port"] = (226, 61),
        ["rue"] = (123, 25),
        ["temple"] = (212, 109),
        ["usine"] = (239, 76),
    };

    private static readonly ConcurrentDictionary<string, RgbaImage> Cache = new();

    /// <summary>Dessin fourni avec le logiciel (« buse_rue », « mur_brique »…).</summary>
    public static RgbaImage Art(string name) => Cache.GetOrAdd(name, n =>
    {
        using var st = typeof(MapPlaces).Assembly.GetManifestResourceStream("Sor4.Core.Levels.Decors." + n + ".png")
            ?? throw new InvalidDataException("Dessin de décor absent du logiciel : " + n);
        using var ms = new MemoryStream(); st.CopyTo(ms);
        return TextureCodec.DecodePng(ms.ToArray());
    });
}
