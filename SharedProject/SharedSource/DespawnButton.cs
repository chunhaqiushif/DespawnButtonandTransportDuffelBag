// 按钮清除逻辑：脉冲计数、Character.UpdateDespawn 最小拦截、遗物袋生成捕获
//
// 与 1.13 的差异（1.15 起）：
//   Character.Despawn 变为 private → 统一通过反射调用同一个方法，保证与补丁挂载点一致
//   CharacterParams.DespawnContainer 变为只读属性 → 通过其 private setter 反射赋值
using System;
using System.Linq;
using System.Reflection;
using Barotrauma;
using Barotrauma.Extensions;
using HarmonyLib;

namespace DespawnButtonTransportDuffelBag;

public partial class Plugin
{
    /// <summary>按钮脉冲的失效时刻；用绝对时间而非帧计数，重复触发不会叠加。</summary>
    internal static double DespawnPulseUntil;

    /// <summary>为 true 时，下一次 EntitySpawner.AddItemToSpawnQueue 产生的容器视为遗物袋。</summary>
    private static bool captureNextContainer;

    private static MethodInfo? despawnMethod;
    private static Action<CharacterParams, Identifier>? setDespawnContainer;
    private static int patchErrorCount;

    /// <summary>注册本模组对游戏方法的全部改动。</summary>
    private static void PatchAll()
    {
        try
        {
            // 每帧一次：脉冲倒计时 + 遗物袋计时
            MethodInfo? updateAll = AccessTools.Method(typeof(Character), "UpdateAll");
            if (updateAll != null)
            {
                HarmonyInstance!.Patch(updateAll,
                    prefix: new HarmonyMethod(typeof(Plugin).GetMethod(nameof(Character_UpdateAll_Prefix), AccessTools.all)));
            }
            else Log("未找到 Character.UpdateAll，遗物袋计时不可用");

            // 按钮触发的强制清除
            MethodInfo? updateDespawn = AccessTools.Method(typeof(Character), "UpdateDespawn");
            if (updateDespawn != null)
            {
                HarmonyInstance!.Patch(updateDespawn,
                    prefix: new HarmonyMethod(typeof(Plugin).GetMethod(nameof(Character_UpdateDespawn_Prefix), AccessTools.all)));
            }
            else Log("未找到 Character.UpdateDespawn，按钮无法清除尸体");

            // 原版 Despawn：打标志位以捕获它生成的遗物袋
            despawnMethod = FindDespawnMethod();
            if (despawnMethod != null)
            {
                HarmonyInstance!.Patch(despawnMethod,
                    prefix: new HarmonyMethod(typeof(Plugin).GetMethod(nameof(Character_Despawn_Prefix), AccessTools.all)),
                    postfix: new HarmonyMethod(typeof(Plugin).GetMethod(nameof(Character_Despawn_Postfix), AccessTools.all)));
            }
            else Log("未找到 Character.Despawn，遗物袋不会自动登记");

            // CharacterParams.DespawnContainer 的 private setter
            MethodInfo? containerSetter = AccessTools.PropertySetter(typeof(CharacterParams), "DespawnContainer");
            if (containerSetter != null)
            {
                setDespawnContainer = (p, v) => containerSetter.Invoke(p, new object[] { v });
            }
            else Log("CharacterParams.DespawnContainer 无 setter，怪物尸体不再生成遗物袋");

            PatchSpawnQueue();
        }
        catch (Exception e) { LogPatchError($"PatchAll：{e}"); }
    }

    /// <summary>
    /// 原版 Despawn 生成遗物袋时会走这个重载，借它的回调把袋子接过来登记传送。
    /// </summary>
    private static void PatchSpawnQueue()
    {
        MethodInfo? spawnQueue = AccessTools.Method(typeof(EntitySpawner), "AddItemToSpawnQueue",
            new Type[] { typeof(ItemPrefab), typeof(Microsoft.Xna.Framework.Vector2), typeof(float?), typeof(int?), typeof(Action<Item>) });

        if (spawnQueue == null)
        {
            Log("未找到 EntitySpawner.AddItemToSpawnQueue，遗物袋不会传送");
            return;
        }

        HarmonyInstance!.Patch(spawnQueue,
            prefix: new HarmonyMethod(typeof(Plugin).GetMethod(nameof(Spawner_AddItemToSpawnQueue_Prefix), AccessTools.all)));
    }

    /// <summary>
    /// 查找 Character.Despawn。该方法在不同游戏版本中参数个数不同
    /// （1.15.24 为 createNetworkEvents，1.15.33 起追加 force），因此按特征匹配而非写死签名。
    /// </summary>
    private static MethodInfo? FindDespawnMethod()
    {
        MethodInfo[] candidates = typeof(Character)
            .GetMethods(AccessTools.all)
            .Where(m => m.Name == "Despawn" && m.GetParameters().All(p => p.ParameterType == typeof(bool)))
            .OrderByDescending(m => m.GetParameters().Length)
            .ToArray();

        if (candidates.Length == 0)
        {
            string all = string.Join(" / ", typeof(Character).GetMethods(AccessTools.all)
                .Where(m => m.Name.Contains("Despawn"))
                .Select(m => $"{m.Name}({string.Join(",", m.GetParameters().Select(p => p.ParameterType.Name))})"));
            Log("可用的销毁相关方法：" + all);
            return null;
        }

        return candidates[0];
    }

    /// <summary>按参数语义构造 Despawn 的实参：正常广播网络事件，不强制跳过原版检查。</summary>
    private static object?[] BuildDespawnArgs(MethodInfo method)
    {
        ParameterInfo[] parameters = method.GetParameters();
        object?[] args = new object?[parameters.Length];
        for (int i = 0; i < parameters.Length; i++)
        {
            args[i] = parameters[i].Name switch
            {
                "force" => false,
                _ => true,
            };
        }
        return args;
    }

    // ---------------------------------------------------------------------
    // 每帧驱动：脉冲倒计时 + 遗物袋计时
    // ---------------------------------------------------------------------
    public static void Character_UpdateAll_Prefix()
    {
        TickRelicBags();
    }

    // ---------------------------------------------------------------------
    // 按钮触发的强制清除
    // ---------------------------------------------------------------------
    /// <summary>
    /// 只在按钮脉冲有效时接管，其余情况一律交还原版 UpdateDespawn。
    /// </summary>
    public static void Character_UpdateDespawn_Prefix(Character __instance, ref bool __runOriginal)
    {
        if (Timing.TotalTimeUnpaused > DespawnPulseUntil) return;
        if (__instance == null || __instance.Removed) return;
        if (!IsAuthority()) return;
        if (!__instance.EnableDespawn || !__instance.IsDead) return;
        if (__instance.SelectedBy != null) return;

        __runOriginal = false;
        DespawnWithRelicBag(__instance);

        //清除后关掉自动清除，避免下一帧重复调用、生成多个遗物袋
        __instance.EnableDespawn = false;
    }

    // ---------------------------------------------------------------------
    // 遗物袋生成捕获：只要走原版 Despawn，就登记它生成的容器
    // ---------------------------------------------------------------------
    public static void Character_Despawn_Prefix() => captureNextContainer = true;

    public static void Character_Despawn_Postfix() => captureNextContainer = false;

    public static void Spawner_AddItemToSpawnQueue_Prefix(ref Action<Item> onSpawned)
    {
        if (!captureNextContainer) return;
        captureNextContainer = false;

        Action<Item> original = onSpawned;
        onSpawned = item =>
        {
            original?.Invoke(item);
            RegisterBag(item);
        };
    }

    // ---------------------------------------------------------------------
    // 清除尸体：复用原版 Despawn 的打包逻辑
    // ---------------------------------------------------------------------
    /// <summary>
    /// 按钮触发的清除（只改怪物这一侧）：
    /// 有掉落物且没配 despawncontainer → 临时补一个 duffelbag 让原版打包；
    /// 身上一个道具都没有 → 临时清空 despawncontainer，不生成空袋子。
    /// </summary>
    public static void DespawnWithRelicBag(Character character)
    {
        if (character == null || character.Removed) return;

        Identifier originalContainer = default;
        bool overridden = false;

        try
        {
            if (!character.IsHuman && setDespawnContainer != null)
            {
                originalContainer = character.Params.DespawnContainer;
                bool hasItem = HasAnyItem(character);

                if (hasItem && originalContainer.IsEmpty)
                {
                    //有掉落物但没配 despawncontainer：临时补一个 duffelbag，走原版的打包分支
                    setDespawnContainer(character.Params, RelicBagPrefabId.ToIdentifier());
                    overridden = true;
                }
                else if (!hasItem && !originalContainer.IsEmpty)
                {
                    //身上没有任何道具：临时清空 despawncontainer，不生成空袋子
                    setDespawnContainer(character.Params, Identifier.Empty);
                    overridden = true;
                }
            }

            DespawnAndRegisterBag(character);
        }
        catch (Exception e) { LogError(e); }
        finally
        {
            if (overridden) setDespawnContainer!(character.Params, originalContainer);
        }
    }

    /// <summary>
    /// 调用原版 Despawn；袋子的捕获由 Character.Despawn 前缀完成。
    /// </summary>
    public static void DespawnAndRegisterBag(Character character)
    {
        if (character == null || character.Removed) return;

        try
        {
            if (despawnMethod != null) despawnMethod.Invoke(character, BuildDespawnArgs(despawnMethod));
            else Log("[Despawn Button] 无法调用 Character.Despawn，尸体未清除");
        }
        catch (Exception e) { LogError(e); }
    }

    private static bool HasAnyItem(Character character)
    {
        return character.Inventory != null && character.Inventory.AllItemsMod.Any();
    }

    private static void LogPatchError(string detail)
    {
        if (patchErrorCount >= 5) return;
        patchErrorCount++;
        Log("[Despawn Button] 补丁注册失败：" + detail);
    }
}
