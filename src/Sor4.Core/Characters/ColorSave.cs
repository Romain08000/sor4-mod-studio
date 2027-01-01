using System.Text.Json;
using Sor4.Core.Textures;

namespace Sor4.Core.Characters;

/// <summary>Une partie recolorée : son repère (partie nommée ou zone cliquée) et la couleur choisie.</summary>
public sealed class ColorChoice
{
    /// <summary>Partie nommée (« cheveux », « jupe »…) ; null pour une zone cliquée ou une teinte.</summary>
    public string? Part { get; set; }
    public double FromHue { get; set; }
    public double Tolerance { get; set; }
    public double MinS { get; set; }
    public double MaxS { get; set; } = 1;
    public double MinV { get; set; }
    public double MaxV { get; set; } = 1;
    public bool Grey { get; set; }
    public int[]? RegionBins { get; set; }
    public int[]? Bins { get; set; }
    public double[]? Average { get; set; }
    public string? Name { get; set; }
    /// <summary>Couleur choisie : teinte, saturation, luminosité.</summary>
    public double[] Color { get; set; } = new double[3];

    public static ColorChoice Of(RecolorRule zone, Hsv color) => new()
    {
        Part = zone.Model != null && zone.Part >= 0 ? zone.Model.Parts[zone.Part].Key : null,
        FromHue = zone.FromHue, Tolerance = zone.Tolerance, MinS = zone.MinS, MaxS = zone.MaxS, MinV = zone.MinV, MaxV = zone.MaxV, Grey = zone.Grey,
        RegionBins = zone.RegionBins?.Order().ToArray(), Bins = zone.Bins?.Order().ToArray(),
        Average = zone.Average is { } a ? new[] { a.H, a.S, a.V } : null, Name = zone.Name, Color = new[] { color.H, color.S, color.V },
    };

    public Hsv Chosen => ToHsv(Color);

    /// <summary>La zone d'origine ; null si sa partie nommée n'existe plus sur cette tenue.</summary>
    public RecolorRule? Zone(IReadOnlyList<Zone> named)
    {
        if (Part != null) return named.FirstOrDefault(z => z.Pixels > 0 && z.Rule.Model != null && z.Rule.Model.Parts[z.Rule.Part].Key == Part)?.Rule;
        return new RecolorRule(FromHue, FromHue, Tolerance)
        {
            MinS = MinS, MaxS = MaxS, MinV = MinV, MaxV = MaxV, Grey = Grey, RegionBins = RegionBins?.ToHashSet(), Bins = Bins?.ToHashSet(),
            Average = Average is { Length: 3 } a ? ToHsv(a) : null, Target = Average is { Length: 3 } t ? ToHsv(t) : null, Name = Name,
        };
    }

    private static Hsv ToHsv(double[] v) => v.Length == 3 ? new Hsv(v[0], v[1], v[2]) : throw new InvalidDataException("Couleur illisible.");
}

/// <summary>
/// Couleurs choisies pour un personnage créé à l'étape ④, pour pouvoir les reprendre plus tard. Aucune image du jeu n'y est copiée.
/// </summary>
public sealed class ColorSave
{
    private const string FileName = "couleurs-choisies.json";

    /// <summary>Tenue choisie en ① (dossier d'images ou de palette), qui peut différer de celle dont partent les images.</summary>
    public string Outfit { get; set; } = "";
    public List<ColorChoice> Choices { get; set; } = new();

    public static bool Exists(string dir) => File.Exists(Path.Combine(dir, FileName));

    public void Write(string dir)
    {
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, FileName), JsonSerializer.Serialize(this));
    }

    public static ColorSave Read(string dir)
    {
        try { return JsonSerializer.Deserialize<ColorSave>(File.ReadAllText(Path.Combine(dir, FileName))) ?? throw new InvalidDataException("Couleurs du personnage illisibles."); }
        catch (JsonException ex) { throw new InvalidDataException("Couleurs du personnage illisibles.", ex); }
    }
}
