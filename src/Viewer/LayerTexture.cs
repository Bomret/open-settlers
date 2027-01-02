using System.Collections.Generic;
using Godot;

namespace OpenSettlers.Viewer;

/// <summary>
/// The images of one kind of draw on the GPU: the array texture that holds the images of <see cref="Layers"/>, and the material that
/// samples it.
/// </summary>
/// <param name="shader">The name of the shader file, without its extension.</param>
/// <param name="what">What the images show, for the problem's text.</param>
sealed class LayerTexture(string shader, string what)
{
    // The layer limit the view assumes of a GPU array texture: the 2048 layers Metal allows and desktop Vulkan devices
    // report. Nothing queries the device (the layers Vulkan guarantees are 256).
    const int MaxArrayLayers = 2048;

    // The layers as the CPU holds them, which a new image is drawn into before its layer is uploaded again.
    readonly List<Image> _pages = [];
    Texture2DArray? _texture;
    ShaderMaterial? _material;
    (int Layers, int Width, int Height) _shape;
    int _drawn;

    /// <summary>The images and their places.</summary>
    public ImageLayers Layers { get; } = new();

    /// <summary>
    /// The material over every image in <see cref="Layers"/>. An image a draw added is uploaded with its layer; the texture is built again
    /// only where the shape of the layers grew. Null, with the <paramref name="problem"/>, where the images pass the GPU's layer limit.
    /// </summary>
    public ShaderMaterial? Material(out string? problem)
    {
        var shape = Layers.Shape;
        if (shape.Layers > MaxArrayLayers)
        {
            problem = $"{what} need {shape.Layers} layers, more than the {MaxArrayLayers} layers of the GPU";

            return null;
        }

        problem = null;
        if (_texture is null || shape != _shape)
        {
            _pages.Clear();
            for (var layer = 0; layer < shape.Layers; layer++)
            {
                _pages.Add(Image.CreateEmpty(shape.Width, shape.Height, false, Image.Format.Rgba8));
            }

            _drawn = 0;
            DrawNew();
            _texture = new Texture2DArray();
            _texture.CreateFromImages([.. _pages]);
            _shape = shape;
            _material ??= new ShaderMaterial { Shader = GD.Load<Shader>($"res://src/Viewer/{shader}.gdshader") };
            _material.SetShaderParameter("sprites", _texture);
        }
        else
        {
            foreach (var layer in DrawNew())
            {
                _texture.UpdateLayer(_pages[layer], layer);
            }
        }

        return _material;
    }

    // Draws the images that came since the last call into their pages, and gives the pages it drew into.
    SortedSet<int> DrawNew()
    {
        var pages = new SortedSet<int>();
        for (; _drawn < Layers.Images.Count; _drawn++)
        {
            var image = Layers.Images[_drawn];
            var place = Layers.Of(image);
            _pages[place.Layer]
                .BlitRect(
                    Image.CreateFromData(image.Width, image.Height, false, Image.Format.Rgba8, image.Rgba),
                    new Rect2I(0, 0, image.Width, image.Height),
                    new Vector2I(place.X, place.Y)
                );
            pages.Add(place.Layer);
        }

        return pages;
    }
}
