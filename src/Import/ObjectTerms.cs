using OpenSettlers.Domain;

namespace OpenSettlers.Import;

/// <summary>
/// One draw term of the map's objects, named in game terms (INV-0010): a map object, a building, or a good at a flag.
/// <c>Row</c> is the tile row that orders it, and <c>X</c> and <c>Y</c> the position in map pixels the source's image
/// offsets hang the image from. A term holds no entry number, archive, or palette index.
/// </summary>
public abstract record ObjectTerm
{
    /// <summary>The tile row that orders the term.</summary>
    public required int Row { get; init; }

    /// <summary>The horizontal position in map pixels the source's image offsets hang the image from.</summary>
    public required int X { get; init; }

    /// <summary>The vertical position in map pixels the source's image offsets hang the image from.</summary>
    public required int Y { get; init; }

    /// <summary>Asks <paramref name="source"/> what it draws for this term.</summary>
    public abstract ObjectDrawing? Ask(IGraphicsSource source);
}

/// <summary>A map object: its kind and the animation step (the game's frame counter) it is drawn at.</summary>
public sealed record MapObjectDraw : ObjectTerm
{
    /// <summary>The kind of map object.</summary>
    public required MapObject Object { get; init; }

    /// <summary>The animation step (the game's frame counter) the object is drawn at.</summary>
    public required ushort Step { get; init; }

    /// <summary>The player a flag belongs to, 0 to 3, which picks its colour; 0 for every other object.</summary>
    public int Player { get; init; }

    /// <inheritdoc />
    public override ObjectDrawing? Ask(IGraphicsSource source) => source.Draw(this);
}

/// <summary>
/// A building, by its type: the castle, a finished building, or a building site. A site and the
/// castle under construction carry the progress word of their building (<c>SiteProgress</c>, null for a building that stands), which
/// picks the drawing of the construction stage: a source draws the stage a site that has not started shows
/// (<c>docs/rules/build-sites.md</c>), and the castle grown by the word (<c>docs/rules/construction.md</c>).
/// </summary>
public sealed record BuildingDraw : ObjectTerm
{
    /// <summary>The building's type.</summary>
    public required BuildingType Type { get; init; }

    /// <summary>The progress word of the site's building or of the castle under construction, which picks the drawing of its construction stage; null for a building that stands.</summary>
    public ushort? SiteProgress { get; init; } = null;

    /// <inheritdoc />
    public override ObjectDrawing? Ask(IGraphicsSource source) => source.Draw(this);
}

/// <summary>
/// One flame over a burning building (<c>CONTEXT.md</c>, "Flame"): its size and its phase, 0 to 7. <c>X</c> and <c>Y</c>
/// already hold the flame's offset from the building. A source draws the flame with no shadow.
/// </summary>
public sealed record FlameDraw : ObjectTerm
{
    /// <summary>The flame's size.</summary>
    public required FlameSize Size { get; init; }

    /// <summary>The flame's phase, 0 to 7.</summary>
    public required int Phase { get; init; }

    /// <inheritdoc />
    public override ObjectDrawing? Ask(IGraphicsSource source) =>
        source.Draw(this) is { } image ? new ObjectDrawing { Image = image, Shadow = null } : null;
}

/// <summary>
/// The mark a military building flies on its flag (<c>CONTEXT.md</c>, "Enemy distance"): the building's <c>EnemyDistance</c>, 0 to 3, and the
/// phase of its waving, 0 to 3. <c>X</c> and <c>Y</c> already hold the mark's place, raised with the knights inside. A source draws the mark
/// with no shadow.
/// </summary>
public sealed record DistanceMarkDraw : ObjectTerm
{
    /// <summary>The enemy distance of the building, 0 to 3.</summary>
    public required int Distance { get; init; }

    /// <summary>The phase of the waving, 0 to 3.</summary>
    public required int Phase { get; init; }

    /// <inheritdoc />
    public override ObjectDrawing? Ask(IGraphicsSource source) =>
        source.Draw(this) is { } image ? new ObjectDrawing { Image = image, Shadow = null } : null;
}

/// <summary>
/// The cross of an attackable building: another player's finished, occupied building at the enemy distance 3 whose catalog entry states an
/// attack (INV-0014), judged from the building's own state (INV-0016). <c>X</c> and <c>Y</c> already hold the cross's place above the building. A source draws it with no shadow;
/// a source with no cross image draws none.
/// </summary>
public sealed record AttackCrossDraw : ObjectTerm
{
    /// <inheritdoc />
    public override ObjectDrawing? Ask(IGraphicsSource source) =>
        source.Draw(this) is { } image ? new ObjectDrawing { Image = image, Shadow = null } : null;
}

/// <summary>
/// The boat a boat builder's house holds, drawn beside the house from its progress alone (<c>0x44e64b</c>,
/// <c>docs/rules/boat-builder.md</c>, "The drawing"). <c>X</c> and <c>Y</c> already hold the boat's place. A source draws it with no shadow.
/// </summary>
public sealed record BoatDraw : ObjectTerm
{
    /// <summary>The progress of the boat, 1 to 7.</summary>
    public required int Progress { get; init; }

    /// <inheritdoc />
    public override ObjectDrawing? Ask(IGraphicsSource source) =>
        source.Draw(this) is { } image ? new ObjectDrawing { Image = image, Shadow = null } : null;
}

/// <summary>A good lying at a place of a flag; <c>X</c> and <c>Y</c> already hold the place's offset from the flag.</summary>
public sealed record GoodAtFlag : ObjectTerm
{
    /// <summary>The good.</summary>
    public required Good Good { get; init; }

    /// <inheritdoc />
    public override ObjectDrawing? Ask(IGraphicsSource source) => source.Draw(this);
}

/// <summary>
/// The build marker of a node (<c>CONTEXT.md</c>, "Build-site overlay"): <c>Column</c> and <c>Row</c> name the node, and
/// <c>X</c> and <c>Y</c> its position raised by its height, where an object of the node stands. A source draws the marker
/// with no shadow.
/// </summary>
public sealed record BuildMarkerDraw : ObjectTerm
{
    /// <summary>The column of the node.</summary>
    public required int Column { get; init; }

    /// <summary>The marker the node shows.</summary>
    public required BuildMarker Marker { get; init; }

    /// <inheritdoc />
    public override ObjectDrawing? Ask(IGraphicsSource source) =>
        source.Draw(Marker) is { } image ? new ObjectDrawing { Image = image, Shadow = null } : null;
}

/// <summary>
/// A road marker on a node while a road is drawn (<c>CONTEXT.md</c>, "Road marker"). <c>Column</c> and <c>Row</c> are the
/// node's, unwrapped as the road's nodes are.
/// </summary>
public sealed record RoadMarkerDraw : ObjectTerm
{
    /// <summary>The column of the node.</summary>
    public required int Column { get; init; }

    /// <summary>The marker the node shows.</summary>
    public required RoadMarker Marker { get; init; }

    /// <inheritdoc />
    public override ObjectDrawing? Ask(IGraphicsSource source) =>
        source.Draw(Marker) is { } image ? new ObjectDrawing { Image = image, Shadow = null } : null;
}

/// <summary>
/// The ripple of a tile with a water triangle at an animation step. <c>Tile</c> is the tile's record index (row times
/// width plus column), which varies the ripple from tile to tile.
/// </summary>
public sealed record WaterRipple
{
    /// <summary>The tile row that orders the ripple.</summary>
    public required int Row { get; init; }

    /// <summary>The horizontal position in map pixels the source's image offsets hang the image from.</summary>
    public required int X { get; init; }

    /// <summary>The vertical position in map pixels the source's image offsets hang the image from.</summary>
    public required int Y { get; init; }

    /// <summary>The tile's record index (row times width plus column), which varies the ripple from tile to tile.</summary>
    public required int Tile { get; init; }

    /// <summary>The animation step.</summary>
    public required ushort Step { get; init; }
}

/// <summary>The three images a settler is drawn with, in the order they are drawn.</summary>
public enum SettlerPart
{
    /// <summary>The settler's figure, which its shadow comes before.</summary>
    Figure,

    /// <summary>The figure's colour overlay, filled with the player's colour.</summary>
    Overlay,

    /// <summary>The second figure, which some jobs draw over the first two.</summary>
    SecondFigure,
}

/// <summary>
/// The facts of the node a waiting carrier or boatman stands off: its column, whether it holds the lake mark, and the roads
/// that leave it. A source picks the figure and its offset by them.
/// </summary>
public sealed record WaitingNode
{
    /// <summary>The column of the node.</summary>
    public required int Column { get; init; }

    /// <summary>Whether the node holds the lake mark.</summary>
    public required bool LakeMark { get; init; }

    /// <summary>The roads that leave the node.</summary>
    public required RoadSet Roads { get; init; }
}

/// <summary>
/// One image of a settler, named in game terms (INV-0010). It names the settler's job, activity, heading (null for an
/// activity with none), and the frame of its walk. It also names the animation step, its player, and the good it carries
/// (none for none). The animation step is the time left of its step in clock units. For a waiting carrier or boatman, it
/// is the game's clock. <c>X</c> and <c>Y</c> are the
/// settler's position in map pixels, placed by the shared step offsets, and <c>Row</c> is the tile row that orders it.
/// <c>Part</c> says which of the settler's images this term asks for. <c>Node</c> is set for a carrier or boatman that
/// waits off its node.
/// </summary>
public sealed record SettlerDraw : ObjectTerm
{
    /// <summary>Which of the settler's images the term asks for.</summary>
    public required SettlerPart Part { get; init; }

    /// <summary>The settler's job.</summary>
    public required Job Job { get; init; }

    /// <summary>The settler's activity.</summary>
    public required Activity Activity { get; init; }

    /// <summary>The settler's heading; null for an activity with none.</summary>
    public required Heading? Heading { get; init; }

    /// <summary>The frame of the settler's walk.</summary>
    public required int Frame { get; init; }

    /// <summary>The animation step: the time left of the settler's step in clock units. For a waiting carrier or
    /// boatman, it is the game's clock.</summary>
    public required int Step { get; init; }

    /// <summary>The settler's player.</summary>
    public required int Player { get; init; }

    /// <summary>The good the settler carries; none for none.</summary>
    public required Good Carried { get; init; }

    /// <summary>The node a carrier or boatman waits off. It is null for any other settler.</summary>
    public WaitingNode? Node { get; init; } = null;

    /// <inheritdoc />
    public override ObjectDrawing? Ask(IGraphicsSource source) => source.Draw(this);
}
