// 遗物袋传送：待传送队列、计时、落点选择、移动与特效
//
// 10 秒内未被拾取 → 传送到主潜艇（己方袋子优先复生点，否则 Cargo 出生点）。
// 传送特效与传送时序参照 Protagonist Never Die (C#)：先播特效 → 200ms 后移动 → 再播一次。
// 只在服务端（单机 / 主机 / 专用服）执行。
using System;
using System.Collections.Generic;
using Barotrauma;
using Barotrauma.Extensions;
using Barotrauma.Items.Components;
using Barotrauma.Networking;
using FarseerPhysics;
using Microsoft.Xna.Framework;

namespace DespawnButtonTransportDuffelBag;

internal sealed class RelicBagService
{
    private const float TeleportDelay = 10f;      // 生成后多久传送（秒）
    private const int TeleportFxDelayMs = 200;    // 传送前播特效的提前量（与 PND 一致）

    private static readonly Identifier RespawnPointId = "respawn_point".ToIdentifier(); // Protagonist Never Die 的复生点

    private sealed class PendingBag
    {
        public required Item Bag { get; init; }
        public required double Due { get; init; }
        public required bool OwnSub { get; init; }
    }

    private sealed class DelayedAction
    {
        public required double Due { get; init; }
        public required Action Action { get; init; }
    }

    private readonly Plugin plugin;
    private readonly List<PendingBag> pending = new List<PendingBag>();
    private readonly List<DelayedAction> delayed = new List<DelayedAction>();

    public RelicBagService(Plugin plugin) => this.plugin = plugin;

    /// <summary>清空队列（插件卸载时调用）。</summary>
    public void Clear()
    {
        pending.Clear();
        delayed.Clear();
    }

    // ---------------------------------------------------------------------
    // 登记
    // ---------------------------------------------------------------------
    /// <summary>原版 Despawn 生成的容器回调到这里：先定性外观，再清除偷窃标记，最后决定是否登记传送。</summary>
    public void RegisterBag(Item? bag) => Plugin.SafeRun("Registering duffel bag", () =>
    {
        if (bag == null || bag.Removed) return;

        BagClassification classification = BagAppearance.Classify(bag);
        plugin.Appearance.Apply(bag, classification);

        // 先归类再清标记：ID 卡本身也可能带偷窃标记，提前处理不影响阵营判断，但保持顺序更直观
        StolenMarkCleaner.ClearIn(bag, plugin.Settings);

        if (!TeleportPolicy.ShouldTeleport(classification, plugin.Settings)) return;

        pending.Add(new PendingBag
        {
            Bag = bag,
            Due = Timing.TotalTimeUnpaused + TeleportDelay,
            OwnSub = classification.OwnSub,
        });
    });

    // ---------------------------------------------------------------------
    // 每帧驱动
    // ---------------------------------------------------------------------
    public void Tick() => Plugin.SafeRun("Duffel bag tick", TickCore);

    private void TickCore()
    {
        if (!Plugin.IsAuthority())
        {
            // 纯客户端只负责偷窃标记的本地显示同步，传送计时一律由服务端驱动
            StolenMarkCleaner.SweepLocal(plugin.Settings);
            return;
        }

        double now = Timing.TotalTimeUnpaused;

        for (int i = delayed.Count - 1; i >= 0; i--)
        {
            if (delayed[i].Due > now) continue;
            Action action = delayed[i].Action;
            delayed.RemoveAt(i);

            Plugin.SafeRun("Running scheduled action", action);
        }

        for (int i = pending.Count - 1; i >= 0; i--)
        {
            PendingBag item = pending[i];

            // 被拾取 / 进了容器 / 被销毁 → 取消传送与计时
            if (item.Bag.Removed || item.Bag.ParentInventory != null)
            {
                pending.RemoveAt(i);
                continue;
            }

            if (now < item.Due) continue;

            pending.RemoveAt(i); // 只执行一次
            Teleport(item);
        }
    }

    // ---------------------------------------------------------------------
    // 传送
    // ---------------------------------------------------------------------
    private void Teleport(PendingBag item)
    {
        Plugin.SafeRun("Teleporting duffel bag", () =>
        {
            Item bag = item.Bag;
            if (bag.Removed) return;

            Submarine? mainSub = Submarine.MainSub;
            if (mainSub == null) return;

            Vector2? destination = null;

            // 己方潜艇阵营的遗物袋优先送回复生点
            if (item.OwnSub)
            {
                Item? respawnPoint = FindRespawnPoint(mainSub);
                if (respawnPoint != null) destination = respawnPoint.WorldPosition;
            }

            // 没有复生点（或不是己方袋子）：退回 Cargo 出生点
            if (destination == null)
            {
                WayPoint? waypoint = WayPoint.GetRandom(SpawnType.Cargo, null, mainSub);
                if (waypoint == null)
                {
                    Plugin.LogError("No cargo spawn point on the main submarine; duffel bag teleport skipped.");
                    return;
                }
                destination = waypoint.WorldPosition;
            }

            Vector2 target = destination.Value;

            PlayTeleportFx(bag);
            delayed.Add(new DelayedAction
            {
                Due = Timing.TotalTimeUnpaused + TeleportFxDelayMs / 1000.0,
                Action = () =>
                {
                    if (bag.Removed || bag.ParentInventory != null) return;
                    MoveItem(bag, target);
                    PlayTeleportFx(bag);
                }
            });
        });
    }

    /// <summary>主潜艇上任意一个复生点（Protagonist Never Die 的 respawn_point）。</summary>
    private static Item? FindRespawnPoint(Submarine mainSub)
    {
        List<Item>? allItems = Item.ItemList;
        if (allItems == null) return null;

        List<Item> candidates = new List<Item>();
        for (int i = 0; i < allItems.Count; i++)
        {
            Item item = allItems[i];
            if (item == null || item.Removed || item.Prefab == null) continue;
            if (item.Prefab.Identifier != RespawnPointId) continue;

            // 静态摆放的复生点有时 Submarine 还没赋值，用所在舱室兜底
            Submarine? itemSub = item.Submarine ?? item.CurrentHull?.Submarine;
            if (itemSub == null || itemSub.ID != mainSub.ID) continue;

            candidates.Add(item);
        }

        if (candidates.Count == 0) return null;
        return candidates[Rand.Int(candidates.Count)];
    }

    private static void MoveItem(Item item, Vector2 worldPosition)
    {
        // 与 Character.TeleportTo 同样的做法：先脱离潜艇坐标系，再按世界坐标落位并重新找舱室
        item.Submarine = null;
        item.SetTransform(ConvertUnits.ToSimUnits(worldPosition), item.Rotation, findNewHull: true);
        item.FindHull();
    }

    private static void PlayTeleportFx(Item item)
    {
        if (item == null || item.Removed) return;

        Plugin.SafeRun("Playing teleport effect", () =>
        {
            // 袋子 Holdable 上的 OnUse 状态效果：粒子 relicbag_teleporter + 三个 teleport 音效随机其一
            // deltaTime 用 1f（与原生 ApplyStatusEffects 一致），0f 时粒子发射器不会生成粒子
            item.ApplyStatusEffects(ActionType.OnUse, 1f, null, null, null, true, item.WorldPosition);

            // 专用服务器本身没有客户端，上面的调用只跑逻辑、不出画面；这里按原版 ApplyTreatment 的做法
            // 把状态效果广播给客户端，客户端收到后自己播放粒子与音效
            if (GameMain.NetworkMember is { IsServer: true })
            {
                Plugin.GameNetwork.CreateVanillaEntityEvent(item,
                    new Item.ApplyStatusEffectEventData(ActionType.OnUse, null, null, null, null, item.WorldPosition));
            }
        });
    }
}
