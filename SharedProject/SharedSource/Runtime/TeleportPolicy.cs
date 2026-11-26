// 传送策略：唯一决定「某个遗物袋要不要被传送回主潜艇」的地方
//
// 与「外观」完全解耦——灯色和是否传送分别判断，互不影响。
// 以后要加规则（例如敌方袋子不传送、某难度不传送、按距离判断），只改这里。
using Barotrauma;

namespace DespawnButtonTransportDuffelBag;

internal static class TeleportPolicy
{
    public static bool ShouldTeleport(Item bag, BagClassification classification)
    {
        // 当前行为与旧版一致：所有生成的遗物袋都登记传送
        return true;
    }
}
