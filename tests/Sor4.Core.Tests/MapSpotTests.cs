using Sor4.Core.Levels;
using Xunit;

namespace Sor4.Core.Tests;

/// <summary>Places choisies dans l'éditeur visuel : relatives à la zone de l'étape, bornées à la zone et au sol, gardées à l'écriture.</summary>
public class MapSpotTests
{
    static NewMapSpec Spec()
    {
        var s = new NewMapSpec { WidthPx = 12000, HeightPx = 1408, FloorBottomPx = 60, FloorTopPx = 420 };
        s.Stops.Clear();
        s.Stops.Add(new MapStop { Position = 0.2, Crates = 2, GroundItems = 2, Trap = TrapKind.Steam, Traps = 2 });
        s.Stops.Add(new MapStop { Position = 0.7, Crates = 1 });
        return s;
    }

    [Fact]
    public void AllerRetourEtBornes()
    {
        var s = Spec(); var st = s.Stops[0];
        var p = new MapSpot { X = 0.3, Depth = 0.25 };
        var (x, y) = p.ToGame(s, st);
        var back = MapSpot.FromGame(s, st, x, y);
        Assert.Equal(0.3, back.X, 3); Assert.Equal(0.25, back.Depth, 3);
        // Hors de la zone ou du sol : ramené dedans.
        var far = MapSpot.FromGame(s, st, x + 500, y - 500);
        Assert.Equal(MapSpot.MaxX, far.X); Assert.Equal(MapSpot.MinDepth, far.Depth);
    }

    [Fact]
    public void PlacesChoisiesUtiliseesSinonAutomatiques()
    {
        var s = Spec(); var st = s.Stops[0];
        var auto = NewMapBuilder.CratePlaces(s, st).ToList();
        st.CrateSpots = new List<MapSpot> { new() { X = 0.9, Depth = 0.9 } };   // seul le premier est choisi
        var now = NewMapBuilder.CratePlaces(s, st).ToList();
        Assert.Equal(new MapSpot { X = 0.9, Depth = 0.9 }.ToGame(s, st).X, now[0].X, 3);
        Assert.Equal(auto[1].X, now[1].X, 3);
        Assert.Equal(auto[1].Y, now[1].Y, 3);

        st.TrapSpots = new List<MapSpot> { new() { X = 0.1, Depth = 0.5 } };
        Assert.Equal(new MapSpot { X = 0.1, Depth = 0.5 }.ToGame(s, st).X, MapEffects.TrapPlaces(s, st).First().X, 3);
        st.GroundSpots = new List<MapSpot> { new() { X = 0.5, Depth = 0.1 } };
        var g = MapEffects.GroundPlaces(s, st).ToList();
        if (g.Count > 0) Assert.Equal(new MapSpot { X = 0.5, Depth = 0.1 }.ToGame(s, st).Y, g[0].Y, 3);
    }

    [Fact]
    public void SuitEtapeDeplaceeEtCopie()
    {
        var s = Spec(); var st = s.Stops[0];
        st.CrateSpots = new List<MapSpot> { new() { X = 0.5, Depth = 0.5 } };
        double before = NewMapBuilder.CratePlaces(s, st).First().X;
        st.Position = 0.4;
        double after = NewMapBuilder.CratePlaces(s, st).First().X;
        Assert.Equal(NewMapBuilder.StopX(s, st) + NewMapBuilder.ArenaWidth * 0.5, after, 3);
        Assert.True(after > before);
        var copy = s.Clone();
        copy.Stops[0].CrateSpots![0].X = 0.1;
        Assert.Equal(0.5, s.Stops[0].CrateSpots![0].X);   // copie profonde
        var json = System.Text.Json.JsonSerializer.Serialize(s);
        var again = System.Text.Json.JsonSerializer.Deserialize<NewMapSpec>(json)!;
        Assert.Equal(0.5, again.Stops[0].CrateSpots![0].X);
        Assert.Null(again.Stops[1].CrateSpots);
    }
}
