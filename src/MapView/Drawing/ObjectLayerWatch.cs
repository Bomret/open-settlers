using OpenSettlers.Domain;

namespace OpenSettlers.MapView.Drawing;

/// <summary>
/// Tells the view when the objects it draws changed: a tree cut, a stump gone, a log laid on a flag. The castle, the
/// flags, the roads, and the huts are counted by the view. This watches the map objects, the heights, the goods on the
/// flags, and the progress of the building sites and of the castle under construction. It also watches the boat in a
/// boat builder's house. All of these change with no count changing.
/// </summary>
public sealed class ObjectLayerWatch
{
    ulong? _last;
    long _tick = -1;

    /// <summary>
    /// True when a map object or a flag's goods differ from the last look (the first call is a change). Only a
    /// tick changes them, so the objects are read once for each tick count and a call at the same count is no change.
    /// </summary>
    public bool Changed(Game game)
    {
        if (_last is not null && game.TickCount == _tick)
        {
            return false;
        }

        _tick = game.TickCount;
        var hash = Fnv1a.Offset;
        var map = game.Map;
        for (var index = 0; index < map.Count; index++)
        {
            hash = Fnv1a.Add(hash, map.At(index).Object);
            // The digger changes heights with no object changing; the ground and what stands on it are drawn by them.
            hash = Fnv1a.Add(hash, (ulong)map.At(index).Height);
        }

        foreach (var flag in game.Flags)
        {
            foreach (var place in flag.Places)
            {
                hash = AddGood(hash, place.Good);
            }
        }

        // The boat beside a boat builder's house is drawn by its progress, which the strokes move with no object changing. A site
        // and the castle under construction are drawn by their progress word (SiteStages, ObjectDraws), which the builder's blows and
        // the castle's first settler move with no object changing. The progress word of a building that stands leaves the hash.
        foreach (var building in game.Buildings)
        {
            hash = Fnv1a.Add(hash, (ulong)building.BoatProgress);
            if (building.Constructing)
            {
                hash = Fnv1a.Add(hash, building.Progress);
            }
        }

        var changed = _last != hash;
        _last = hash;

        return changed;
    }

    // A good is hashed by its stable name, so a good with no original code is told from an empty place (no name) and from any other good.
    // The separator keeps two places' names apart.
    static ulong AddGood(ulong hash, Good good)
    {
        foreach (var letter in good.Name)
        {
            hash = Fnv1a.Add(hash, letter);
        }

        return Fnv1a.Add(hash, ulong.MaxValue);
    }
}
