using System.Collections.Generic;
using System.Linq;
using OpenSettlers.Domain;
using OpenSettlers.Import;
using OpenSettlers.MapView;

namespace OpenSettlers.MapView.Testing;

// The terms the road pass of the views (TerrainQuads.Edges) hands its source, in the order it hands them: every road
// strip and every border post of the map, or of an area of it.
public static class EdgeTerms
{
    public static List<object> Of(Map map, ViewArea? area = null)
    {
        var source = new Recorder();
        TerrainQuads.Edges(map, source, new ImageLayers(), area);
        return source.Terms;
    }

    public static List<RoadStrip> Strips(Map map, ViewArea? area = null) => [.. Of(map, area).OfType<RoadStrip>()];

    public static List<BorderPost> Posts(Map map, ViewArea? area = null) => [.. Of(map, area).OfType<BorderPost>()];

    // Records each strip and post it is asked for and draws nothing.
    sealed class Recorder : IGraphicsSource
    {
        public List<object> Terms { get; } = [];

        public ObjectImage? Draw(TerrainTriangle triangle) => null;

        public ObjectImage? Draw(BuildMarker marker) => null;

        public IReadOnlyList<Flame> Flames(BuildingType type, bool earlySite) => [];

        public ObjectImage? Draw(FlameDraw flame) => null;

        public ObjectImage? Draw(DistanceMarkDraw mark) => null;

        public ObjectImage? Draw(BoatDraw boat) => null;

        public ObjectImage? Draw(AttackCrossDraw cross) => null;

        public ObjectImage? Draw(RoadMarker marker) => null;

        public ObjectImage? Draw(RoadStrip strip)
        {
            Terms.Add(strip);
            return null;
        }

        public ObjectImage? Draw(BorderPost post)
        {
            Terms.Add(post);
            return null;
        }

        public ObjectDrawing? Draw(MapObjectDraw draw) => null;

        public ObjectDrawing? Draw(BuildingDraw draw) => null;

        public ObjectDrawing? Draw(GoodAtFlag draw) => null;

        public ObjectDrawing? Draw(SettlerDraw draw) => null;

        public RippleImage? Draw(WaterRipple ripple) => null;

        public int ObjectHeadroom => 0;
    }
}
