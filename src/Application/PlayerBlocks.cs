using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using OpenSettlers.Domain;

namespace OpenSettlers.Application;

/// <summary>
/// The values the original keeps in a player's block that a rule reads for that player (<c>docs/rules/program-index.md</c>, "Player
/// blocks"), as far as the engine holds them. The owned nodes (<c>+0x112</c>) live in <see cref="Territory"/>. Every player has its
/// knights by level and their strength (<see cref="KnightsAt"/>, <see cref="Strength"/>), the gold its buildings and its castle hold
/// and the morale they set (<see cref="Morale"/>, <c>docs/rules/military-gold.md</c>), its military settings (<see cref="Military"/>),
/// and its count of knights defending the castle.
/// </summary>
public sealed class PlayerBlocks
{
    // The player of the person who plays: a mission's second party is a computer player, never this one (the mission start, 0x41eeeb).
    const int HumanPlayer = 0;

    readonly bool[] _inGame = new bool[Territory.Players];
    readonly bool[] _secondParty = new bool[Territory.Players];
    readonly bool[] _outOfGame = new bool[Territory.Players];
    readonly ComputerPlayer?[] _computer = new ComputerPlayer?[Territory.Players];
    readonly int[] _executorState = new int[Territory.Players];
    readonly GoalLists?[] _goals = new GoalLists?[Territory.Players];
    readonly OpponentFields?[] _fields = new OpponentFields?[Territory.Players];
    readonly CharacterTable? _characters;
    readonly int? _setupShare;
    readonly IReadOnlyDictionary<MilitarySetting, int> _militaryDefaults;
    readonly IReadOnlyDictionary<DistributionSetting, ushort> _distributionDefaults;
    readonly PlayerCastles _castles = new();
    readonly PlayerEmergencyCountdowns _emergencyCountdowns = new();

    // The phases of a cycle: 33 where no player is a computer player, and 49 where one is (the player setup, 0x42055e).
    internal const int PhasesOfAGame = 33;
    const int PhasesWithAComputerPlayer = 49;

    /// <summary>Blocks whose military settings start from <paramref name="militaryDefaults"/> and whose players are the setup's.</summary>
    /// <param name="militaryDefaults">The start values of the military settings (<see cref="RuleTables.MilitaryDefaults"/>).</param>
    /// <param name="setup">The game's setup (<see cref="GameStart.Default"/>: player 0 alone).</param>
    /// <param name="distributionDefaults">The start words of the distribution settings (<see cref="RuleTables.DistributionDefaults"/>); none where the game has no rule tables.</param>
    /// <param name="characters">The six words of each character (<see cref="RuleTables.Characters"/>); null where the set states none, which refuses a setup with a computer player.</param>
    /// <param name="stockLevel">
    /// The start stock level of a computer player whose setup names none: the level the game hands its castles (<c>0x42055e</c> stores
    /// one byte at <c>+0x162</c> that the castle's placement and the castle goal condition both read).
    /// </param>
    public PlayerBlocks(
        IReadOnlyDictionary<MilitarySetting, int> militaryDefaults,
        GameStart? setup = null,
        IReadOnlyDictionary<DistributionSetting, ushort>? distributionDefaults = null,
        CharacterTable? characters = null,
        byte stockLevel = 0
    )
    {
        _characters = characters;
        _setupShare = setup?.MoraleShare;
        _militaryDefaults = militaryDefaults;
        Military = [.. Enumerable.Range(0, Territory.Players).Select(_ => new MilitarySettings(militaryDefaults))];
        _distributionDefaults = distributionDefaults ?? new Dictionary<DistributionSetting, ushort>();
        Distribution =
        [
            .. Enumerable.Range(0, Territory.Players).Select(_ => new DistributionSettings(_distributionDefaults)),
        ];
        foreach (var entry in (setup ?? GameStart.Default).Players)
        {
            if (!Valid(entry.Player))
            {
                throw new ArgumentException(
                    $"Player {entry.Player} is outside 0 to {Territory.Players - 1}.",
                    nameof(setup)
                );
            }

            if (IsInGame(entry.Player) || IsSecondParty(entry.Player))
            {
                throw new ArgumentException($"Player {entry.Player} is in the setup twice.", nameof(setup));
            }

            if (entry.SecondParty && entry.OutOfGame)
            {
                throw new ArgumentException(
                    $"Player {entry.Player} is a second party, which is already outside the game: OutOfGame names a player of the game.",
                    nameof(setup)
                );
            }

            if (entry.SecondParty && entry.Player == HumanPlayer)
            {
                throw new ArgumentException(
                    "Player 0 is the economy player and cannot be a second party.",
                    nameof(setup)
                );
            }

            if (entry.Computer is { } computer)
            {
                if (entry.Player == HumanPlayer || entry.SecondParty)
                {
                    throw new ArgumentException(
                        $"Player {entry.Player} is no computer player: player 0 and a second party are not.",
                        nameof(setup)
                    );
                }

                if (characters is null)
                {
                    throw new ArgumentException(
                        "The content set states no character tables, so no player can be a computer player.",
                        nameof(characters)
                    );
                }

                if (entry.OutOfGame)
                {
                    throw new ArgumentException(
                        $"Player {entry.Player} is a computer player, whose bit 7 comes with bit 6: it cannot be out of the game.",
                        nameof(setup)
                    );
                }

                _computer[entry.Player] = computer;
                _goals[entry.Player] = new GoalLists();
                // 0x42055e stores the second start parameter byte at +0x162 for every player in the game.
                _fields[entry.Player] = new OpponentFields { StartStock = entry.StockLevel ?? stockLevel };
            }

            // A second party is not in the game (0x42055e, 0x41eeeb): see IsSecondParty.
            if (entry.SecondParty)
            {
                _secondParty[entry.Player] = true;
                StartSecondParty(entry.Player);
            }
            else
            {
                _inGame[entry.Player] = true;
                _outOfGame[entry.Player] = entry.OutOfGame;
            }
        }

        // The setup is fixed when the game starts, so the count is too.
        InGame = Enumerable.Range(0, Territory.Players).Count(HasGameBit);
    }

    /// <summary>The whole state of the blocks as values.</summary>
    internal PlayersState State() =>
        new() { DecayClock = _decayClock, Blocks = [.. Enumerable.Range(0, Territory.Players).Select(BlockOf)] };

    PlayerState BlockOf(int player) =>
        new()
        {
            Weight = Weight[player],
            Strength = Strength[player],
            GoldInBuildings = GoldInBuildings[player],
            GoldRoom = GoldRoom[player],
            CastleGold = CastleGold[player],
            JoblessCountdown = JoblessCountdown[player],
            Morale = Morale[player],
            StrengthRatio = StrengthRatio[player],
            GoldTotal = GoldTotal[player],
            MoraleAdjustment = MoraleAdjustment[player],
            CastleSettler = CastleSettler[player],
            Defenders = Defenders[player],
            KnightsAt = [.. KnightsAt[player]],
            FreedCastleItem = FreedCastleItem[player]?.State(),
            Military = Military[player].State(),
            Distribution = Distribution[player].State(),
            ExecutorState = _executorState[player],
            Castle = CastleOf(player),
            Emergency = Emergency(player).State(),
            Countdowns = Countdowns(player).State(),
            Opponent = _fields[player]?.State(_goals[player]!),
        };

    /// <summary>
    /// Takes back the state <see cref="State"/> gave into the blocks of a new game with the same setup; <paramref name="catalog"/> is the one of its
    /// storages. Throws <see cref="ArgumentException"/> where the state holds more or fewer blocks or values, or an opponent for other players than the
    /// computer players of the setup.
    /// </summary>
    internal void Restore(PlayersState state, ContentCatalog catalog)
    {
        StateList.Check(state.Blocks, Territory.Players, nameof(state.Blocks));
        _decayClock = state.DecayClock;
        for (var player = 0; player < Territory.Players; player++)
        {
            RestoreBlock(player, state.Blocks[player], catalog);
        }
    }

    void RestoreBlock(int player, PlayerState block, ContentCatalog catalog)
    {
        if (block.Opponent is null != _fields[player] is null)
        {
            throw new ArgumentException(
                $"The state's Opponent of player {player} does not fit the setup, which makes the player {(_fields[player] is null ? "no" : "a")} computer player.",
                nameof(block)
            );
        }

        Weight[player] = block.Weight;
        Strength[player] = block.Strength;
        GoldInBuildings[player] = block.GoldInBuildings;
        GoldRoom[player] = block.GoldRoom;
        CastleGold[player] = block.CastleGold;
        JoblessCountdown[player] = block.JoblessCountdown;
        Morale[player] = block.Morale;
        StrengthRatio[player] = block.StrengthRatio;
        GoldTotal[player] = block.GoldTotal;
        MoraleAdjustment[player] = block.MoraleAdjustment;
        CastleSettler[player] = block.CastleSettler;
        Defenders[player] = block.Defenders;
        StateList.Take(block.KnightsAt, KnightsAt[player], nameof(block.KnightsAt));
        FreedCastleItem[player] = block.FreedCastleItem is { } freed ? new StorageItem(catalog, freed) : null;
        Military[player] = new MilitarySettings(_militaryDefaults, block.Military);
        Distribution[player] = new DistributionSettings(_distributionDefaults, block.Distribution);
        _executorState[player] = block.ExecutorState;
        if (block.Castle is { } castle)
        {
            PlaceCastle(player, castle);
        }

        Emergency(player).Restore(block.Emergency);
        Countdowns(player).Restore(block.Countdowns);
        if (block.Opponent is { } opponent)
        {
            _fields[player]!.Restore(opponent, _goals[player]!);
        }
    }

    static bool Valid(int player) => player is >= 0 and < Territory.Players;

    /// <summary>The state's word <c>+0x5a</c> for one player in the game: <c>0x421cdc</c> multiplies the number of players by it.</summary>
    const int ShareOfOnePlayer = 0x2800;

    /// <summary>
    /// The player's weight counter (the dword <c>+0x116</c>, 0 at the player setup <c>0x42055e</c>; <c>0x1d</c> for a mission's second party,
    /// <c>0x41eeeb</c>): the castle's placement adds the weight of its catalog entry (20 in the original), a finished building adds its type's weight and a removed one takes it off
    /// (<see cref="BuildingEntry.Weight"/>), and a captured building moves it for both owners. The threshold decay reads it
    /// (<see cref="GoalTimers.Decay"/>). It wraps as a 32-bit word does.
    /// </summary>
    public uint[] Weight { get; } = new uint[Territory.Players];

    /// <summary>The player's knight strength (the dword <c>+0x11a</c>): each knight weighs 2 to the power of its level.</summary>
    public int[] Strength { get; } = new int[Territory.Players];

    /// <summary>The player's count of knights of each level 0 to 4 (the words <c>-0xe</c>, <c>-0xc</c>, <c>-0xa</c>, <c>-8</c>, <c>-6</c>).</summary>
    public int[][] KnightsAt { get; } =
    [.. Enumerable.Range(0, Territory.Players).Select(_ => new int[Knight.LastLevel + 1])];

    /// <summary>The gold the player's military buildings hold, summed by their handlers since the last morale step (the dword <c>+0x17c</c>).</summary>
    public int[] GoldInBuildings { get; } = new int[Territory.Players];

    /// <summary>The room for gold of the buildings that added their gold to <see cref="GoldInBuildings"/> (the dword <c>+0x178</c>).</summary>
    public int[] GoldRoom { get; } = new int[Territory.Players];

    /// <summary>The gold the player's storages hold, summed by their handlers since the last morale step (the dword <c>+0x180</c>).</summary>
    public int[] CastleGold { get; } = new int[Territory.Players];

    /// <summary>
    /// The countdown of the storages' request for a settler without a job (the word <c>+0x160</c>, <c>docs/rules/storehouse.md</c>): the tail of a
    /// storage's handler counts it down, and where it runs out it starts again at 5 and asks (<see cref="JoblessCountdownStart"/>). It is 0 at
    /// a game's start, so that the first turn of a tail that runs asks at once (the emulator's recordings of settler-searches.txt).
    /// </summary>
    public int[] JoblessCountdown { get; } = new int[Territory.Players];

    /// <summary>The value the countdown <see cref="JoblessCountdown"/> starts at and starts again at.</summary>
    public const int JoblessCountdownStart = 5;

    /// <summary>The morale each morale step wrote (the word <c>+0x184</c>); 0 before the first step.</summary>
    public Morale[] Morale { get; } = new Morale[Territory.Players];

    /// <summary>The strength ratio each morale step wrote (the word <c>+0x186</c>).</summary>
    public int[] StrengthRatio { get; } = new int[Territory.Players];

    /// <summary>The gold total each morale step wrote (the word <c>+0x188</c>).</summary>
    public int[] GoldTotal { get; } = new int[Territory.Players];

    /// <summary>
    /// The adjustment of the morale (the word <c>+0x15e</c>): the capture of a castle raises the conqueror's by 1 (<c>0x43058d</c>), and the
    /// take-down of a castle whose worker is inside lowers its owner's by 1 (<c>0x4617fd</c>). The morale step moves the morale by it
    /// (<see cref="Domain.Military.Morale.Of"/>).
    /// </summary>
    public short[] MoraleAdjustment { get; } = new short[Territory.Players];

    /// <summary>
    /// The slot of the settler the castle's placement made first (the word <c>+0x16e</c>, <c>0x442f0c</c>): the castle's own settler, job 4,
    /// whom the castle's take-down sends home as a carrier. -1 where no castle was placed.
    /// </summary>
    public int[] CastleSettler { get; } = [-1, -1, -1, -1];

    /// <summary>
    /// The item of the player's castle after the castle fell, per player (null while the castle stands or never did). The original frees only the
    /// bit of the item's slot (<c>Table120_Free</c>), and the player word <c>+0x108</c>, which names the castle's slot, keeps naming it, so
    /// <c>Player_CheckWarnings</c> (<c>0x42abed</c>) goes on reading the freed item until the allocator gives the slot to another item.
    /// </summary>
    public StorageItem?[] FreedCastleItem { get; } = new StorageItem?[4];

    /// <summary>The knights that stand as defenders in the player's castle, state <c>0x4b</c> (the word <c>+0x18c</c>).</summary>
    public int[] Defenders { get; } = new int[Territory.Players];

    /// <summary>The player's military settings (the bytes <c>-4</c> to <c>-1</c>, byte 2 bit 1, and the word <c>+0x18a</c>).</summary>
    public MilitarySettings[] Military { get; }

    /// <summary>The player's distribution settings (<c>docs/rules/distribution.md</c>): each player's own words, read for the requests of its buildings.</summary>
    public DistributionSettings[] Distribution { get; }

    /// <summary>
    /// The number of players in the game: the economy players the setup names, without a second party and without a player that replays a
    /// recording out of the game (<see cref="PlayerSetup.OutOfGame"/>): the verbs of such a recording run no player setup, so the players' start
    /// bytes that <c>0x421cdc</c> counts for the morale share stay 0 (the share <c>+0x5a</c> of the castle recordings is below 356: <c>m=0800</c> with 2 gold of 712).
    /// </summary>
    public int InGame { get; }

    /// <summary>Whether any player in the game is a computer player.</summary>
    public bool HasComputer => _computer.Any(computer => computer is not null);

    /// <summary>
    /// The phases of a pass cycle (the state's word <c>+0x286</c>): 49 where a computer player is in the game, as the player setup
    /// <c>0x42055e</c> sets it, and 33 in every other game, a second party's included (<c>docs/rules/timing.md</c>).
    /// </summary>
    public int PhaseCount => HasComputer ? PhasesWithAComputerPlayer : PhasesOfAGame;

    /// <summary>
    /// Whether the player is a computer player: its block's byte 2 holds both bit 7 and bit 6, as the player setup <c>0x42055e</c> sets
    /// them for a player in the game whose character is from 1 to 11. The phases 33 to 48 draw for such a player, and the survey runs for it
    /// (<c>0x4293f6</c>, <c>0x429580</c>).
    /// </summary>
    public bool IsComputer(int player) => Valid(player) && _computer[player] is not null;

    /// <summary>The character and intelligence of a computer player; null for a player that is none.</summary>
    public ComputerPlayer? ComputerOf(int player) => Valid(player) ? _computer[player] : null;

    /// <summary>The goal lists of a computer player (<c>+0x434</c>, empty at the start); null for a player that is none.</summary>
    public GoalLists? GoalsOf(int player) => Valid(player) ? _goals[player] : null;

    /// <summary>The fields of a computer player's block that the goal conditions read (<see cref="OpponentFields"/>); null for a player that is none.</summary>
    public OpponentFields? FieldsOf(int player) => Valid(player) ? _fields[player] : null;

    /// <summary>
    /// The threshold a draw of phases 33 to 48 must stay below to give the executor its turn (the word <c>+0x1ae</c>): 13535 plus 1300 for each step
    /// of the player's intelligence. The setup stores it for every player in the game; the engine holds it for a computer player.
    /// </summary>
    /// <exception cref="InvalidOperationException">Where the player is no computer player.</exception>
    public int Threshold(int player) =>
        ComputerOf(player)?.Intelligence.Threshold
        ?? throw new InvalidOperationException($"Player {player} is no computer player.");

    /// <summary>
    /// The six words a computer player's character gave it (<c>0x420ba0</c>, the words <c>+0x18e</c> to <c>+0x198</c>).
    /// </summary>
    /// <exception cref="InvalidOperationException">Where the player is no computer player.</exception>
    public ImmutableArray<ushort> WordsOf(int player) =>
        ComputerOf(player) is { } computer
            ? _characters!.Of(computer.Character)
            : throw new InvalidOperationException($"Player {player} is no computer player.");

    /// <summary>
    /// The state of each computer player's executor (the word <c>+0x1b4</c>, the index of the routine the executor's entry <c>0x46986d</c> jumps
    /// to); 0 at the start, where the executor sites the castle. Only the executor and the castle's placement write it.
    /// </summary>
    public IReadOnlyList<int> ExecutorState => _executorState;

    // The clock at the last decay of the goal timers (0x42a74a copies the units elapsed since and resets them).
    ushort _decayClock;

    /// <summary>
    /// The threshold decay (<c>0x42a74a</c>, at phase 32 while the clock runs): each computer player's goal timers rise by their share of the clock units
    /// elapsed since the last decay, and the word <c>+0x1b8</c> falls by the same units and is refilled from the player's owned nodes
    /// (<c>+0x112</c>, <paramref name="owned"/>) and <see cref="Weight"/>.
    /// </summary>
    internal void DecayGoalTimers(ushort now, Func<int, int> owned)
    {
        var elapsed = ClockUnits.Since(now, _decayClock);
        _decayClock = now;
        for (var player = 0; player < Territory.Players; player++)
        {
            if (_fields[player] is { } fields)
            {
                GoalTimers.Decay(fields, elapsed, (uint)owned(player), Weight[player]);
            }
        }
    }

    /// <summary>Sets the executor state of a computer player (the executor's own writes and the castle's placement, <c>0x474d7e</c>).</summary>
    internal void SetExecutorState(int player, int state) => _executorState[player] = state;

    /// <summary>
    /// Whether the player is in the game, the engine's command gate (the mission start <c>0x41eeeb</c> and the player setup <c>0x42055e</c>): the
    /// setup names it as an economy player. The player setup sets byte 2 bit 6 only for a player whose start parameters give it a non-zero start
    /// byte, so a player outside 0 to <see cref="Territory.Players"/> - 1 and a second party are in none. A player of a replay world gives its
    /// commands but may lack the bit (<see cref="HasGameBit"/>).
    /// </summary>
    public bool IsInGame(int player) => Valid(player) && _inGame[player];

    /// <summary>
    /// Whether byte 2 bit 6 of the player's block is set: the player is in the game and its setup does not leave the bit clear
    /// (<see cref="PlayerSetup.OutOfGame"/>). The player check <c>0x42abed</c> returns at once without it, so the castle's placement starts
    /// no emergency program for such a player (<c>docs/rules/emergency-program.md</c>), and <c>Player_MakeSettlers</c> (<c>0x428a75</c>) and
    /// the settler caps (<c>0x42a3f1</c>) pass it by.
    /// </summary>
    public bool HasGameBit(int player) => IsInGame(player) && !_outOfGame[player];

    /// <summary>
    /// Whether the setup marks the player as a second party: a player with buildings and no castle that is not in the game. Its
    /// start byte is 0, so <c>0x42055e</c> leaves it out of the game, and the mission start <c>0x41eeeb</c>, which runs after it, sets
    /// only its castle bit (byte 2 bit 0) and places its buildings.
    /// </summary>
    public bool IsSecondParty(int player) => Valid(player) && _secondParty[player];

    /// <summary>
    /// The state's word <c>+0x5a</c>: the share each player's gold is scaled by (<c>0x421cdc</c>, the players in the game times <c>0x2800</c>), or
    /// the word the setup states (<see cref="GameStart.MoraleShare"/>).
    /// </summary>
    public int Share => _setupShare ?? InGame * ShareOfOnePlayer;

    /// <summary>
    /// Whether the player's castle bit is set (bit 0 of byte 2 of its block, <c>docs/rules/castle.md</c>): the player's castle was placed.
    /// The bit is state of the player and stays set where the castle's storage item is gone. Throws <see cref="System.ArgumentOutOfRangeException"/>
    /// for a player outside 0 to 3, naming it.
    /// </summary>
    public bool HasCastle(int player) => _castles.HasCastle(player);

    /// <summary>The node of the player's castle, or null while the castle bit is clear. It stays with the player beside the bit.</summary>
    public Castle? CastleOf(int player) => _castles.CastleOf(player);

    /// <summary>The player's castle stands on <paramref name="castle"/>: the castle bit is set.</summary>
    public void PlaceCastle(int player, Castle castle) => _castles.PlaceCastle(player, castle);

    /// <summary>The emergency program of the player (the bytes <c>+0x163</c> to <c>+0x16c</c> of its block).</summary>
    public EmergencyState Emergency(int player) => _emergencyCountdowns.Emergency(player);

    /// <summary>The countdowns of the player the settler pass runs down (the words <c>+0x1b0</c>, <c>+0x1b2</c>, and <c>+0x170</c>).</summary>
    public ComputerCountdowns Countdowns(int player) => _emergencyCountdowns.Countdowns(player);

    /// <summary>
    /// The countdowns of <c>Player_MakeSettlers</c> (<c>0x428a75</c>) for each player in the game, in player order: where the player's byte 2
    /// has bit 7 (the computer player's test, <see cref="IsComputer"/>) the words <c>+0x1b2</c> and <c>+0x1b0</c> count down to 0; where it has
    /// bit 2 (<see cref="ComputerCountdowns.SurgeRuns"/>) the word <c>+0x170</c> counts down by one, and the bits that name its stretch change at
    /// 0 and at <c>0x3ff</c>.
    /// </summary>
    public void StepCountdowns() => _emergencyCountdowns.StepCountdowns(HasGameBit, IsComputer);

    /// <summary>A knight of a level is made (<c>0x44333d</c> and <c>0x41f2d2</c>): its count and the player's strength rise.</summary>
    public void KnightMade(int player, int level = 0)
    {
        KnightsAt[player][level]++;
        Strength[player] += 1 << level;
    }

    /// <summary>A knight is promoted from a level (<c>0x439635</c> and its siblings): its count moves up a level and its weight doubles.</summary>
    public void KnightPromoted(int player, int level)
    {
        KnightsAt[player][level]--;
        KnightsAt[player][level + 1]++;
        Strength[player] += 1 << level;
    }

    /// <summary>
    /// The morale step of the phase routine (<c>0x42b18d</c>, once for each of the four player blocks, in player order, whether the player is in the game or not, as the recordings of the emulator show): the gold the buildings and the castle added
    /// since the last step sets the player's gold total, morale, and strength ratio, and the accumulators go back to 0.
    /// </summary>
    /// <param name="totalGold">The gold of the whole game (the state's word <c>+0x4c</c>, <see cref="Map.Resource1Total"/>).</param>
    public void StepMorale(long totalGold)
    {
        for (var player = 0; player < Territory.Players; player++)
        {
            var held = (long)GoldInBuildings[player] + CastleGold[player];
            GoldTotal[player] = Domain.Military.Morale.GoldTotal(GoldInBuildings[player], CastleGold[player]);
            var morale = Domain.Military.Morale.Of(held, totalGold, Share, MoraleAdjustment[player]);
            Morale[player] = morale;
            var others = Enumerable
                .Range(0, Territory.Players)
                .Where(other => other != player)
                .Sum(other => (long)Strength[other]);
            StrengthRatio[player] = Domain.Military.Morale.StrengthOf(Strength[player], morale, others);
            GoldInBuildings[player] = 0;
            GoldRoom[player] = 0;
            CastleGold[player] = 0;
        }
    }

    /// <summary>
    /// Gives the player the military settings the mission start writes for a mission's second party (<c>0x41eeeb</c> stores
    /// <c>0x44444444</c> at <c>-4</c> of its block, before its first building): occupation 4 and kept minimum 4 on all four lines, so its
    /// buildings want their full room whatever the enemy distance, and the word <c>+0x116</c> to <c>0x1d</c>. A game with no second party never calls it and keeps its digest.
    /// </summary>
    void StartSecondParty(int player)
    {
        Weight[player] = 0x1d;
        for (var line = 0; line < MilitarySetting.Lines; line++)
        {
            Military[player].TrySet(MilitarySetting.Occupation(line), 4);
            Military[player].TrySet(MilitarySetting.Kept(line), 4);
        }
    }
}
