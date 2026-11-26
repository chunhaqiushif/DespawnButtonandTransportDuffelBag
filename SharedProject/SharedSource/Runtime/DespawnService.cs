// 清除尸体业务逻辑：按钮脉冲、强制清除、容器改写
//
// 打包本身完全复用原版：Character.Despawn 会给「有 despawncontainer 的生物」生成容器
// （人类走 Tags.DespawnContainer，怪物走 Params.DespawnContainer），并把尸体内的物品搬进去。
// 这里只负责：怪物没容器, 生成一个 duffelbag，让原版走打包分支。
//
// 只在服务端（单机 / 主机 / 专用服）执行。
using System.Linq;
using Barotrauma;
using Barotrauma.Extensions;

namespace DespawnButtonTransportDuffelBag;

internal sealed class DespawnService
{
    /// <summary>按钮脉冲持续时间。用绝对时间而非帧计数，两端程序集重复注册也不会互相干扰。</summary>
    private const double PulseDuration = 0.05;

    private const string RelicBagPrefabId = "duffelbag";

    private readonly Plugin plugin;
    private double pulseUntil;

    public DespawnService(Plugin plugin) => this.plugin = plugin;

    /// <summary>按钮按下：开启一次清除窗口。</summary>
    public void Pulse() => pulseUntil = Timing.TotalTimeUnpaused + PulseDuration;

    /// <summary>
    /// 挂在 Character.UpdateDespawn 上的最小拦截：只在脉冲有效时接管，其余情况交还原版。
    /// </summary>
    public void OnUpdateDespawn(Character character, ref bool runOriginal)
    {
        if (Timing.TotalTimeUnpaused > pulseUntil) return;
        if (character == null || character.Removed) return;
        if (!Plugin.IsAuthority()) return;
        if (!character.EnableDespawn || !character.IsDead) return;
        if (character.SelectedBy != null) return;

        runOriginal = false;
        ForceDespawn(character);

        //清除后关掉自动清除，避免下一帧重复调用、生成多个遗物袋
        character.EnableDespawn = false;
    }

    /// <summary>强制清除一个角色，并让它身上的道具走原版打包流程。</summary>
    public void ForceDespawn(Character character) => Plugin.SafeRun("Despawn failed", () =>
    {
        if (character == null || character.Removed) return;

        bool hadItems = HasAnyItem(character);
        Identifier originalContainer = default;
        bool containerOverridden = false;

        try
        {
            if (!character.IsHuman && plugin.Api.CanOverrideContainer)
            {
                originalContainer = character.Params.DespawnContainer;

                if (hadItems && originalContainer.IsEmpty)
                {
                    //有掉落物但没配 despawncontainer：临时补一个 duffelbag，走原版的打包分支
                    plugin.Api.SetDespawnContainer(character.Params, RelicBagPrefabId.ToIdentifier());
                    containerOverridden = true;
                }
                else if (!hadItems && !originalContainer.IsEmpty)
                {
                    //身上没有任何道具：临时清空 despawncontainer，不生成空袋子
                    plugin.Api.SetDespawnContainer(character.Params, Identifier.Empty);
                    containerOverridden = true;
                }
            }

            if (!plugin.Api.TryDespawn(character))
            {
                Plugin.LogError("Character.Despawn is not callable in this game version; corpse left in place.");
                return;
            }

            // 自检：有道具却没认领到容器，说明游戏改动破坏了「Despawn 同步入队」的假设
            if (hadItems && plugin.Capture.LastConsumed == 0)
            {
                Plugin.LogError("No duffel bag container captured; corpse items may not have been packed (game logic may have changed).");
            }
        }
        finally
        {
            if (containerOverridden) plugin.Api.SetDespawnContainer(character.Params, originalContainer);
        }
    });

    private static bool HasAnyItem(Character character)
    {
        return character.Inventory != null && character.Inventory.AllItemsMod.Any();
    }
}
