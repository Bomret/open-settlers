namespace OpenSettlers.MapView.Panels;

/// <summary>A text that tells the person the outcome of a key, such as the save slot <c>F5</c> saved to, for <see cref="Seconds"/>.</summary>
public sealed class Notice
{
    /// <summary>How long a text shows, in seconds of real time, a pause included.</summary>
    public const double Seconds = 10;

    double _left;

    /// <summary>The text, or empty before one is shown and after its time.</summary>
    public string Text { get; private set; } = "";

    /// <summary>Shows the text in place of the one before it.</summary>
    public void Show(string text) => (Text, _left) = (text, Seconds);

    /// <summary>Takes a frame of <paramref name="seconds"/> off the text's time.</summary>
    public void Update(double seconds)
    {
        _left -= seconds;
        if (_left <= 0)
        {
            Text = "";
        }
    }
}
