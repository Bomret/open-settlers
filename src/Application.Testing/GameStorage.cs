using OpenSettlers.Domain;
using OpenSettlers.Simulation;

namespace OpenSettlers.Application.Testing;

/// <summary>
/// Reads of a game's storage items for the tests of the games where each player holds only its castle: the player's first item
/// of the storage table (<see cref="StorageTable.Of"/>).
/// </summary>
public static class GameStorage
{
    extension(Game game)
    {
        /// <summary>The first storage item of player 0, which is its castle's.</summary>
        public StorageItem CastleStock => game.Storages.Of(0);

        /// <summary>The number of settlers leaving player 0's first storage item.</summary>
        public int CastleLeavingCount => game.Storages.Of(0).LeavingCount;

        /// <summary>The first storage item of the player.</summary>
        public StorageItem StorageOf(int player) => game.Storages.Of(player);

        /// <summary>The number of settlers leaving the player's first storage item.</summary>
        public int LeavingCountOf(int player) => game.Storages.Of(player).LeavingCount;

        /// <summary>The slot of the settler that waits in player 0's first storage item for the job, 0 for none.</summary>
        public int CastleWaitingSlot(Job job) => game.Storages.Of(0).Waiting(job);

        /// <summary>The slot of the settler that waits in the player's first storage item for the job, 0 for none.</summary>
        public int WaitingSlotOf(int player, Job job) => game.Storages.Of(player).Waiting(job);
    }
}
