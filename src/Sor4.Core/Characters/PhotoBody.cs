namespace Sor4.Core.Characters;

/// <summary>Un corps du jeu utilisable pour un personnage d'après photo : tout ce qui change d'un corps à l'autre.</summary>
/// <param name="Of">Comme dans « les coups d'Axel ».</param>
/// <param name="Prefix">Début du nom de ses images numérotées.</param>
/// <param name="Previews">Poses montrées avant la création ; la première sert au portrait.</param>
/// <param name="Parts">Noms des couleurs : peau, cheveux, puis trois parties de la tenue.</param>
public sealed record PhotoBody(string Key, string Name, string Of, bool Woman, string Outfit, string Prefix, IReadOnlyList<string> Previews, IReadOnlyList<string> Parts, string? Note = null)
{
    public string Label => (Woman ? "Femme" : "Homme") + $", avec le corps {Of}";
    public string Texture(string number) => $"{Outfit}/{Prefix}{number}";
    public string FirstPose => Texture(Previews[0]);

    /// <summary>Couleurs de départ quand la photo ne les montre pas.</summary>
    public PhotoColors Adapt(PhotoColors c) => Key switch
    {
        // Les côtés des bottes de Blaze suivent les bottes.
        "blaze" when c.Trousers == PhotoColors.Default.Trousers => c with { Trousers = c.Shirt },
        // La chemise d'Adam et le haut de Cherry prennent la couleur du vêtement du dessus ; gants, genouillères et bottes restent noirs tant qu'on ne les change pas.
        "adam" or "cherry" => c with { Shirt = new(30, 28, 32) },
        _ => c,
    };

    public static readonly IReadOnlyList<PhotoBody> All = new PhotoBody[]
    {
        new("axel", "Axel", "d'Axel", false, PhotoCharacter.BodyOutfit, "axel_anim", new[] { "0000", "0046", "0252", "0468", "0538" }, new[] { "Peau", "Cheveux", "Veste", "Tee-shirt et chaussures", "Pantalon" }),
        new("blaze", "Blaze", "de Blaze", true, PhotoCharacter.BlazeOutfit, "blaze_", new[] { "0000", "0066", "0262", "0248", "0293" }, new[] { "Peau", "Cheveux", "Veste", "Haut, jupe et bottes", "Côtés des bottes" },
            "Les longs cheveux de Blaze restent dans le dos, à la couleur de la photo, même si la personne a les cheveux courts."),
        new("adam", "Adam", "d'Adam", false, PhotoCharacter.AdamOutfit, "adam_", new[] { "0000", "0051", "0213", "0119", "0300" }, new[] { "Peau", "Cheveux", "Chemise et chaussures", "Gants, genouillères et bottes", "Pantalon" }),
        new("cherry", "Cherry", "de Cherry", true, PhotoCharacter.CherryOutfit, "cherry_", new[] { "0000", "0026", "0336", "0254", "0138" }, new[] { "Peau", "Cheveux", "Haut", "Bottes et brassière", "Pantalon" },
            "Les bandages des bras de Cherry restent blancs."),
        new("floyd", "Floyd", "de Floyd", false, PhotoCharacter.FloydOutfit, "floyd_", new[] { "0000", "0287", "0495", "0545", "0231" }, new[] { "Peau", "Cheveux", "Chaussures", "Ceinture", "Pantalon" },
            "Floyd est torse nu : ses tatouages et ses bras de métal restent."),
        new("shiva", "Shiva", "de Shiva", false, PhotoCharacter.ShivaOutfit, "shiva_", new[] { "0000", "0066", "0344", "0454", "0111" }, new[] { "Peau", "Cheveux", "Kimono et chaussures", "Corde de la ceinture", "Poignets et chevilles" },
            "Shiva est torse nu. Sur les quelques poses où sa tête est cachée, sa longue chevelure reste, à la couleur de la photo."),
    };

    public static PhotoBody ByOutfit(string outfit) => All.FirstOrDefault(b => string.Equals(b.Outfit, outfit, StringComparison.OrdinalIgnoreCase)) ?? All[0];
}
