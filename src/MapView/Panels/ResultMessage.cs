namespace OpenSettlers.MapView.Panels;

/// <summary>
/// The text that tells the person the game's result, a win or a loss, once: it shows for <see cref="Seconds"/> of real time, a pause included, and does not
/// come back. The person plays player 0.
/// </summary>
/// <param name="winnerAtStart">
/// The winner when the view took the game, or null. A winner who stands then is not told: a game without an opponent has one from its start, and a loaded
/// game can have one from before the save.
/// </param>
public sealed class ResultMessage(int? winnerAtStart)
{
    /// <summary>How long the text shows, in seconds of real time.</summary>
    public const double Seconds = 10;

    bool _told = winnerAtStart is not null;
    double _left;

    /// <summary>The text, or empty before the result and after its time.</summary>
    public string Text { get; private set; } = "";

    /// <summary>Takes the game's winner after a frame of <paramref name="seconds"/>.</summary>
    public void Update(int? winner, double seconds)
    {
        if (_told)
        {
            _left -= seconds;
            if (_left <= 0)
            {
                Text = "";
            }
        }
        else if (winner is not null)
        {
            _told = true;
            _left = Seconds;
            Text = winner == 0 ? "You have won the game." : "You have lost the game.";
        }
    }
}
