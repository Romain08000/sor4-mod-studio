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

    [Fact]
    public void EvenementDeplaceAvecSonMurPeint()
    {
        var s = Spec(); var st = s.Stops[0];
        double ax = NewMapBuilder.StopX(s, st);
        st.Event = StopEvent.Gate;
        Assert.Equal(ax + NewMapBuilder.ArenaWidth / 2, MapEffects.GateX(ax, st), 6);   // place automatique inchangée
        int before = Assert.Single(MapEffects.GatesPx(s));
        st.EventSpot = new MapSpot { X = 0.3 };
        int after = Assert.Single(MapEffects.GatesPx(s));
        Assert.Equal(NewMapBuilder.ArenaWidth * -0.2 * NewMapBuilder.PxPerUnit, after - before, 0);
        st.Event = StopEvent.DoorBreak; st.EventSpot = new MapSpot { X = 0 };
        Assert.Equal(ax + MapEffects.EventMarginLeft, MapEffects.DoorX(ax, st), 6);      // jamais hors de la zone
        st.Event = StopEvent.FlameThrowers; st.EventSpot = null;
        double mid = MapEffects.StopFlames(s)[0].Y;
        st.EventSpot = new MapSpot { Depth = 0.9 };
        Assert.True(MapEffects.StopFlames(s).All(f => f.Y > mid));
        Assert.Equal(0.9, s.Clone().Stops[0].EventSpot!.Depth);
    }

    [Fact]
    public void AreneUtiliseToutLeSol()
    {
        var s = Spec(); s.Stops.RemoveAt(1); s.Arena = "survival_dojo_1"; s.WidthPx = 4000;
        var w = NewMapBuilder.ArenaWalk(s);
        var far = MapSpot.FromGame(s, s.Stops[0], 1e6, 0);
        Assert.Equal(w.X0 + (w.X1 - w.X0) * MapSpot.MaxX, far.ToGame(s, s.Stops[0]).X, 3);
    }
}
