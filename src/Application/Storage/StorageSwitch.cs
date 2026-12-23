namespace OpenSettlers.Application.Storage;

/// <summary>The two switches of a storage (<c>docs/rules/storehouse.md</c>, "The switches"): the one for goods and the one for settlers.</summary>
public enum StorageSwitch
{
    /// <summary>The goods switch: the storage takes goods in, refuses them, or sends its stock out.</summary>
    Goods,

    /// <summary>The settlers switch: the storage takes walking settlers and new settlers in, refuses them, or sends its settlers out.</summary>
    Settlers,
}

/// <summary>
/// The setting of one of a storage's switches. The original's panel writes three states for each (<c>docs/rules/storehouse.md</c>,
/// "The switches"); a combination of bits the panel never writes is no setting.
/// </summary>
public enum SwitchMode
{
    /// <summary>The storage takes goods or settlers in (the start state of every storage).</summary>
    Accept,

    /// <summary>The storage takes none in; what it holds stays.</summary>
    Refuse,

    /// <summary>The storage takes none in and sends what it holds out.</summary>
    EmptyOut,
}
