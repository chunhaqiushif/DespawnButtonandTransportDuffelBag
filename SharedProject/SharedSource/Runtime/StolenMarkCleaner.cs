// 偷窃标记清理：生成遗物袋后，取消袋内物品的偷窃标记（不删除物品）
//
// 标记来源：Item.SpawnedInNonPlayerOutpostOrSubmarine —— 在非己方阵营的哨站 / 潜艇生成的物品。
// 该标记为 true 时 Item.Illegitimate 为 true，游戏即视其为偷窃物品（中立 NPC 身上的装备属于此类）。
// 置为 false 后物品本身保留，只是不再被判定为偷窃。
//
// 同步：标记不在物品属性同步范围内，服务端改完不会推给客户端，客户端会继续显示红色偷窃图标。
// 因此服务端负责改真实状态，客户端另做一次本地镜像清理（只影响自己的显示，不回传服务端）。
using System.Collections.Generic;
using Barotrauma;
using Barotrauma.Extensions;
using Barotrauma.Items.Components;

namespace DespawnButtonTransportDuffelBag;

internal static class StolenMarkCleaner
{
    private static readonly Identifier RelicBagPrefabId = "duffelbag".ToIdentifier();
    private const double ClientSweepInterval = 0.25; // 客户端本地清理的轮询间隔（秒）

    private static double nextSweep;

    /// <summary>服务端：清除刚生成的遗物袋内物品的偷窃标记。</summary>
    public static void ClearIn(Item bag, ModSettings settings) => Plugin.SafeRun("Clearing stolen marks", () =>
    {
        if (!settings.ClearStolenMarks) return;
        if (bag == null || bag.Removed) return;

        ClearBag(bag);
    });

    /// <summary>客户端：定期把本机已知的遗物袋内容做同样的清理，保持显示与服务端一致。</summary>
    public static void SweepLocal(ModSettings settings) => Plugin.SafeRun("Sweeping stolen marks", () =>
    {
        if (!settings.ClearStolenMarks) return;

        double now = Timing.TotalTimeUnpaused;
        if (now < nextSweep) return;
        nextSweep = now + ClientSweepInterval;

        List<Item>? items = Item.ItemList;
        if (items == null) return;

        for (int i = 0; i < items.Count; i++)
        {
            Item bag = items[i];
            if (bag == null || bag.Removed || bag.Prefab == null) continue;
            if (bag.Prefab.Identifier != RelicBagPrefabId) continue;
            ClearBag(bag);
        }
    });

    private static void ClearBag(Item bag)
    {
        ItemContainer? container = bag.GetComponent<ItemContainer>();
        Inventory? inventory = container?.Inventory;
        if (inventory == null) return;

        // recursive=true：物品可能被塞进袋内的工具包 / 箱子里
        List<Item> marked = inventory.FindAllItems(IsMarkedStolen, true);
        for (int i = 0; i < marked.Count; i++)
        {
            marked[i].SpawnedInNonPlayerOutpostOrSubmarine = false;
        }
    }

    private static bool IsMarkedStolen(Item item)
        => item != null && !item.Removed && item.Illegitimate;
}
