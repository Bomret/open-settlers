namespace OpenSettlers.Domain.Settlers;

/// <summary>
/// A settler: one item of the original's settler table (<c>Table16</c>, <c>docs/rules/settlers.md</c>), one object for its
/// whole life. It holds its identity and body (the node it stands on, its player, its 16-bit wrapping timer and stamp, and
/// the frame of its walk), a <see cref="Domain.Jobs.Job"/> that can change, and one <see cref="Activity"/> that holds only that
/// activity's data. The slot in the <see cref="SettlerTable"/> is the settler's number and its thing ID.
/// </summary>
/// <remarks>A settler of <paramref name="job"/> and <paramref name="player"/> on the node, in <paramref name="activity"/>.</remarks>
/// <param name="job">The job; not null.</param>
/// <param name="player">The player.</param>
/// <param name="x">The node's column.</param>
/// <param name="y">The node's row.</param>
/// <param name="stamp">The clock (16 bits) at the settler's last turn.</param>
/// <param name="activity">What the settler does first.</param>
public sealed class Settler(Job job, int player, int x, int y, ushort stamp, Activity activity)
{
    /// <summary>A settler in the state <paramref name="state"/> holds.</summary>
    public Settler(SettlerState state)
        : this(state.Job, state.Player, state.X, state.Y, state.Stamp, state.Activity)
    {
        Frame = state.Frame;
        Timer = state.Timer;
    }

    /// <summary>The job. A settler without a job becomes a carrier when it takes a road; the settler stays the same.</summary>
    public Job Job { get; private set; } = job ?? throw new System.ArgumentNullException(nameof(job));

    /// <summary>
    /// The settler takes up <paramref name="job"/>: a jobless settler a worker request sends out, a worker who becomes a carrier, a
    /// knight promoted. It stays the same object in the same slot, so its thing ID and its history go on.
    /// </summary>
    public void TakeUp(Job job) => Job = job ?? throw new System.ArgumentNullException(nameof(job));

    /// <summary>The player.</summary>
    public int Player { get; } = player;

    /// <summary>The frame of the walk: the shape of the last step, which picks the walk's animation.</summary>
    public int Frame { get; set; }

    /// <summary>The time left in clock units until the settler acts again; a wrapped value is a debt.</summary>
    public ushort Timer { get; set; }

    /// <summary>The node the settler stands on, column.</summary>
    public int X { get; set; } = x;

    /// <summary>The node the settler stands on, row.</summary>
    public int Y { get; set; } = y;

    /// <summary>The clock (16 bits) at the settler's last turn.</summary>
    public ushort Stamp { get; set; } = stamp;

    /// <summary>What the settler does now.</summary>
    public Activity Activity { get; set; } = activity;

    /// <summary>The whole state of the settler as values, which its later turns leave alone.</summary>
    public SettlerState State() =>
        new()
        {
            Job = Job,
            Player = Player,
            Frame = Frame,
            Timer = Timer,
            X = X,
            Y = Y,
            Stamp = Stamp,
            Activity = Activity,
        };

    /// <summary>
    /// Whether the settler takes one more turn every pass where the game gives the settlers in view their turns: its activity says so
    /// (<see cref="Activity.TakesEveryPassTurn"/>), and the dying figure of a fight (the job 0x1b) takes it whenever its activity is drawn,
    /// whatever state the fight left it in (<c>fight-draws.txt</c>).
    /// </summary>
    public bool TakesEveryPassTurn => Job.Equals(Dying.Figure) ? Activity.IsDrawn : Activity.TakesEveryPassTurn;
}
