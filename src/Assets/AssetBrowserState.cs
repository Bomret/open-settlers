using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OpenSettlers.Assets;

/// <summary>
/// The asset browser's state and selection flow: the categories (one per asset kind), the assets of the selected
/// kind, and the preview of the selected asset. Godot-free; the view draws it and calls the Select methods.
/// </summary>
public sealed class AssetBrowserState
{
    readonly IReadOnlyDictionary<string, IAssetKind> _kinds;

    AssetBrowserState(string? message, IReadOnlyDictionary<string, IAssetKind> kinds)
    {
        Message = message;
        _kinds = kinds;
        Categories = kinds.Keys.ToList();
    }

    /// <summary>
    /// Set when the assets port has no usable data (the reason it gives; for a launch it names the content folder and
    /// <c>--content</c>) or when two kinds share a name: the one message the browser shows.
    /// </summary>
    public string? Message { get; }

    /// <summary>The category names, one per kind, sorted by name; empty when <see cref="Message"/> is set.</summary>
    public IReadOnlyList<string> Categories { get; }

    /// <summary>The selected kind's name; null when there are no kinds.</summary>
    public string? SelectedKind { get; private set; }

    /// <summary>
    /// The subject a crash names: the selected asset's file, else the selected kind, else null.
    /// </summary>
    public string? CrashSubject => SelectedAsset?.File ?? SelectedKind;

    /// <summary>The assets of the selected kind in the kind's order; empty when it lists none or could not list them.</summary>
    public IReadOnlyList<Asset> Assets { get; private set; } = [];

    /// <summary>
    /// Set when the selected kind lists no assets ("no unrecovered assets") or could not list them (the reason).
    /// </summary>
    public string? Notice { get; private set; }

    /// <summary>The selected asset; null when the kind lists none.</summary>
    public Asset? SelectedAsset { get; private set; }

    /// <summary>The selected asset's preview; null when it failed to load or none is selected.</summary>
    public Preview? Preview { get; private set; }

    /// <summary>The reason the selected asset failed to load; shown in place of a preview.</summary>
    public string? Failure { get; private set; }

    /// <summary>
    /// Opens the browser on the kinds of the assets port <c>assets</c> and, unless <c>selectFirst</c> is false, selects
    /// the first kind and its first asset. The view passes false so it can guard the first selection itself; the
    /// default serves callers that want the first kind selected on open. Where the port has no usable data (it throws
    /// an <see cref="IOException"/>), with two kinds of one name, or with a <c>previewClash</c> (checked last, from
    /// <see cref="PreviewClash.Of"/>), the state holds <see cref="Message"/> and no categories. Only the first
    /// selection can throw, as <see cref="SelectKind"/> does.
    /// </summary>
    public static AssetBrowserState Open(IAssetsSource assets, bool selectFirst = true, string? previewClash = null)
    {
        IReadOnlyList<IAssetKind> kinds;
        try
        {
            kinds = assets.Kinds();
        }
        catch (IOException e)
        {
            return new AssetBrowserState(e.Message, new Dictionary<string, IAssetKind>());
        }

        var sorted = kinds.OrderBy(k => k.Name, StringComparer.Ordinal).ToList();
        if (AssetCheck.NameClash(sorted) is { } clash)
        {
            return new AssetBrowserState(clash, new Dictionary<string, IAssetKind>());
        }

        if (previewClash != null)
        {
            return new AssetBrowserState(previewClash, new Dictionary<string, IAssetKind>());
        }

        var state = new AssetBrowserState(null, sorted.ToDictionary(k => k.Name));
        if (selectFirst && state.Categories.Count > 0)
        {
            state.SelectKind(state.Categories[0]);
        }

        return state;
    }

    /// <summary>
    /// Selects the kind named <c>name</c>, lists its assets, and selects the first. A name that is no category
    /// changes nothing. A programming error propagates, leaving the kind selected with no assets of the previous kind.
    /// </summary>
    public void SelectKind(string name)
    {
        if (!_kinds.TryGetValue(name, out var kind))
        {
            return;
        }

        SelectedKind = name;
        Notice = null;
        Assets = [];
        SelectedAsset = null;
        Preview = null;
        Failure = null;
        try
        {
            Assets = kind.Enumerate().ToList();
            if (Assets.Count == 0)
            {
                Notice = $"no {name} assets";
            }
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Notice = $"cannot list the {name} assets: {e.Message}";
        }

        SelectAsset(0);
    }

    /// <summary>
    /// Selects the asset at <c>index</c> of <see cref="Assets"/> and loads its preview; a failure to load becomes
    /// <see cref="Failure"/>. An index outside the list changes nothing, except that index 0 of an empty list
    /// clears the selection. A programming error propagates, leaving the asset selected with no preview and no failure.
    /// </summary>
    public void SelectAsset(int index)
    {
        if (Assets.Count == 0 && index == 0)
        {
            SelectedAsset = null;
            Preview = null;
            Failure = null;

            return;
        }

        if (index < 0 || index >= Assets.Count)
        {
            return;
        }

        SelectedAsset = Assets[index];
        Preview = null;
        Failure = null;
        try
        {
            Preview = SelectedAsset.Load();
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Failure = e.Message;
        }
    }
}
