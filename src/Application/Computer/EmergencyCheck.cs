namespace OpenSettlers.Application.Computer;

/// <summary>
/// The player check of the phase routine (<c>0x42abac</c>, <c>Player_CheckWarnings</c>, <c>0x42abed</c>, <c>docs/rules/emergency-program.md</c>),
/// run for each player in the game at the last phase of each cycle. While a player's emergency program is on (<see cref="EmergencyState.Over"/>
/// clear) it sets the flags of a shortage of planks or of stones from the player's castle, pays the planks and stones the castle's placement set
/// aside back when the shortage has lasted two checks, notes each of the three first buildings (woodcutter, sawmill, stonecutter) as ready, and
/// ends the program with that payment once all three are. **Not ported:** the messages 10 and 11 it posts (the engine has no messages).
/// </summary>
/// <param name="players">The players' blocks: who is in the game, and the program of each.</param>
/// <param name="storages">The storages: the planks and stones of each player's castle. The original reads the item the player block's word <c>+0x108</c>
/// names, the castle's, and no other (<c>0x42abed</c>), so a storehouse's goods count for nothing; the engine reads the player's first item, the castle's,
/// and the item the castle held once it fell (<see cref="PlayerBlocks.FreedCastleItem"/>).</param>
/// <param name="buildings">The building table: the first three sites.</param>
public sealed class EmergencyCheck(PlayerBlocks players, StorageTable storages, BuildingTable buildings)
{
    // The checks a shortage waits before the owed goods come back (0x42ace6).
    const int ShortageTimer = 2;

    /// <summary>Checks each player in player order.</summary>
    public void Run()
    {
        for (var player = 0; player < Territory.Players; player++)
        {
            // 0x42abed: the check returns for a player that is not in the game (byte 2 bit 6), and where the program is over (bit 0).
            if (players.HasGameBit(player) && !players.Emergency(player).Over)
            {
                Check(players.Emergency(player), CastleOf(player));
            }
        }
    }

    // The item the word +0x108 names: the standing castle's, which is the player's first item. Where the castle fell, the freed item (what the slot
    // held then) until another item takes the slot, then that one.
    StorageItem CastleOf(int player) =>
        players.FreedCastleItem[player] is { } freed
            ? storages.IsUsed(freed.Slot)
                ? storages[freed.Slot]
                : freed
            : storages.Of(player);

    void Check(EmergencyState state, StorageItem castle)
    {
        if (!state.PlankShortage && castle.Planks == 0)
        {
            state.PlankShortage = true;
            state.Restricted |= !state.StoneShortage;
            state.Timer = ShortageTimer;
        }

        if (!state.StoneShortage && castle.Stones == 0)
        {
            state.StoneShortage = true;
            state.Restricted |= !state.PlankShortage;
            state.Timer = ShortageTimer;
        }

        if (state.Timer != 0 && --state.Timer == 0)
        {
            if (state.PlankShortage)
            {
                PayPlanks(state, castle);
            }

            if (state.StoneShortage)
            {
                PayStones(state, castle);
            }
        }

        if (!state.WoodcutterReady && state.FirstWoodcutter != 0 && Ready(state.FirstWoodcutter))
        {
            state.WoodcutterReady = true;
            state.FirstWoodcutter = 0;
        }

        if (!state.SawmillReady && state.FirstSawmill != 0 && Ready(state.FirstSawmill))
        {
            state.SawmillReady = true;
            state.FirstSawmill = 0;
        }

        if (!state.StonecutterReady && state.FirstStonecutter != 0 && Ready(state.FirstStonecutter))
        {
            state.StonecutterReady = true;
            state.FirstStonecutter = 0;
        }

        if (state.WoodcutterReady && state.SawmillReady && state.StonecutterReady)
        {
            state.Over = true;
            state.Restricted &= !(state.PlankShortage || state.StoneShortage);
            state.PlankShortage = false;
            state.StoneShortage = false;
            PayPlanks(state, castle);
            PayStones(state, castle);
        }
    }

    static void PayPlanks(EmergencyState state, StorageItem castle)
    {
        castle.Add(Good.Plank, state.OwedPlanks);
        state.OwedPlanks = 0;
    }

    static void PayStones(EmergencyState state, StorageItem castle)
    {
        castle.Add(Good.Stone, state.OwedStones);
        state.OwedStones = 0;
    }

    // A first site is ready where it stands built, or where what it holds on site, counted as the original counts it, is what it needs
    // (0x42ae6c to 0x42aedc): the byte sum of the two fill bytes shifted right by 4 against the byte sum of the two needs. **Oddity:** the sum
    // carries the low nibbles (the goods on the way) into the high one, so a site with goods on the way is not ready when the sum shows more.
    bool Ready(int slot)
    {
        var site = buildings[slot];
        if (!site.Constructing)
        {
            return true;
        }

        var held = ((site.FillLow + site.FillHigh) & 0xff) >> 4;
        var needed = ((site.Site?.Planks ?? 0) + (site.Site?.Stones ?? 0)) & 0xff;

        return held == needed;
    }
}
