using System;
using System.Collections.Generic;
using Godot;

namespace OpenSettlers.Viewer;

/// <summary>
/// The nodes that draw one copy of the map (<see cref="MapView.Camera.Copies"/>), from the first painted to the last. The copies draw
/// the same meshes, each at its offset, and a copy keeps its nodes while the meshes change.
/// </summary>
sealed class MapCopy
{
    // One node for each band of the terrain, under everything else.
    readonly Node2D _terrain = new();
    readonly List<(MeshInstance2D Node, Mesh Shown)> _bands = [];

    // The roads are strips over the terrain and under the objects; the border posts are drawn with them, so the objects cover the posts too.
    readonly MeshInstance2D _roads = new();

    // The water ripples paint over the terrain and the roads of their copy where the surface color shows, so the screen is copied after this
    // copy's terrain and roads are drawn. Where no ripple is drawn, no copy is made.
    readonly BackBufferCopy _screen = new() { CopyMode = BackBufferCopy.CopyModeEnum.Viewport };
    readonly MeshInstance2D _water = new();

    // The objects and the settlers paint over the terrain of every copy: an absolute z index above the terrain's 0.
    readonly MeshInstance2D _sprites = Above(1);

    // The work-area tint paints over the objects and the settlers of every copy, so a forest's area stays visible, and under the markers.
    readonly MeshInstance2D _tint = Above(2);

    // The markers paint over the terrain, the objects, and the settlers of every copy; the reach markers paint over the build markers, so both
    // show where Build help is on too.
    readonly MeshInstance2D _markers = Above(3);
    readonly MeshInstance2D _reach = Above(3);

    /// <summary>A copy whose nodes stand under <paramref name="world"/>.</summary>
    public MapCopy(Node2D world)
    {
        foreach (var node in new Node[] { _terrain, _roads, _screen, _water, _sprites, _tint, _markers, _reach })
        {
            Root.AddChild(node);
        }

        world.AddChild(Root);
    }

    /// <summary>The node that holds the copy: its position is the copy's offset, and a copy out of the view is hidden.</summary>
    public Node2D Root { get; } = new();

    /// <summary>Shows the terrain, one mesh for each band of rows from the north.</summary>
    public void SetTerrain(IReadOnlyList<Mesh> bands, Material? material)
    {
        for (var band = 0; band < Math.Max(bands.Count, _bands.Count); band++)
        {
            if (band == _bands.Count)
            {
                var node = new MeshInstance2D { Mesh = bands[band] };
                _terrain.AddChild(node);
                _bands.Add((node, bands[band]));
            }
            else if (band < bands.Count && _bands[band].Shown != bands[band])
            {
                _bands[band].Node.Mesh = bands[band];
                _bands[band] = (_bands[band].Node, bands[band]);
            }

            _bands[band].Node.Visible = band < bands.Count;
            _bands[band].Node.Material = material;
        }
    }

    /// <summary>Shows the roads and the border posts.</summary>
    public void SetRoads(Mesh? mesh, Material? material) => Set(_roads, mesh, material);

    /// <summary>Shows the water ripples.</summary>
    public void SetWater(Mesh? mesh, Material? material)
    {
        Set(_water, mesh, material);
        _screen.Visible = _water.Mesh is not null;
    }

    /// <summary>Shows the objects and the settlers.</summary>
    public void SetSprites(Mesh? mesh, Material? material) => Set(_sprites, mesh, material);

    /// <summary>Shows the work-area tint, the build markers, and the reach markers.</summary>
    public void SetMarks(Mesh? tint, Mesh? markers, Material? markerMaterial, Mesh? reach)
    {
        _tint.Mesh = tint;
        Set(_markers, markers, markerMaterial);
        _reach.Mesh = reach;
    }

    // A mesh without its material draws nothing: its images passed the GPU's layer limit.
    static void Set(MeshInstance2D node, Mesh? mesh, Material? material)
    {
        node.Mesh = material is null ? null : mesh;
        node.Material = material;
    }

    static MeshInstance2D Above(int zIndex) => new() { ZAsRelative = false, ZIndex = zIndex };
}
