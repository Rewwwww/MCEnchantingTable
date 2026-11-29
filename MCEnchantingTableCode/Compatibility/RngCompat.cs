using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Random;

namespace MCEnchantingTable.MCEnchantingTableCode.Compatibility;

internal static class RngCompat
{
    internal static ulong ReadRunSeed(Player player) => player.RunState.Rng.Seed;

    internal static Rng CreateDeterministic(ulong seed) => new(seed);
}
