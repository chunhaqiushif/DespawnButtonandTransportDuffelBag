// 传送策略：唯一决定「某个遗物袋要不要被传送回主潜艇」的地方
//
// 与「外观」完全解耦——灯色和是否传送分别判断，互不影响。
// 规则按阵营分成三项 MOD 设置，各自独立开关。
namespace DespawnButtonTransportDuffelBag;

internal static class TeleportPolicy
{
    public static bool ShouldTeleport(BagClassification classification, ModSettings settings)
    {
        return classification.Faction switch
        {
            BagFaction.Friendly => settings.TeleportFriendly,
            BagFaction.Neutral => settings.TeleportNeutral,
            _ => settings.TeleportHostile,
        };
    }
}
