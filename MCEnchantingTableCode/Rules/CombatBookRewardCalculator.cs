using MCEnchantingTable.MCEnchantingTableCode.Models;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Rooms;

namespace MCEnchantingTable.MCEnchantingTableCode.Rules;

internal static class CombatBookRewardCalculator
{
    public static int Calculate(StrangeBook strangeBook, CombatRoom room)
    {
        MapPointType sourceMapPointType =
            room.CombatState.RunState.CurrentMapPointHistoryEntry?.MapPointType ?? MapPointType.Unassigned;

        if (!IsEligibleCombat(room.RoomType, sourceMapPointType, room.ParentEventId is not null))
        {
            return 0;
        }

        var state = room.CombatState.RunState;
#if STS2_BETA
        if (state.GameMode == GameMode.Blitz)
        {
            var drops = strangeBook.RunBlitzDrops;
            return room.RoomType switch
            {
                RoomType.Monster => drops.Monster,
                RoomType.Elite => drops.Elite,
                RoomType.Boss => drops.Boss,
                _ => 0
            };
        }
#endif
        bool finalBoss = state.CurrentMapCoord == (state.Map.SecondBossMapPoint ?? state.Map.BossMapPoint).coord;
        return room.RoomType switch
        {
            RoomType.Monster => strangeBook.AdvanceNormalCombatProgress(room.CombatState.RunState.CurrentActIndex),
            RoomType.Elite => strangeBook.Rules.EliteBookRewardAmount,
            RoomType.Boss => strangeBook.Rules.BossBookRewardAmount + (finalBoss ? strangeBook.ConsumeActRemainderReward() : 0),
            _ => 0,
        };
    }

    public static bool IsEligibleCombat(
        RoomType roomType,
        MapPointType sourceMapPointType,
        bool hasParentEvent)
    {
        if (hasParentEvent)
        {
            return false;
        }

        return roomType switch
        {
            RoomType.Monster => sourceMapPointType is MapPointType.Monster or MapPointType.Unknown,
            RoomType.Elite => sourceMapPointType == MapPointType.Elite,
            RoomType.Boss => sourceMapPointType == MapPointType.Boss,
            _ => false,
        };
    }
}
