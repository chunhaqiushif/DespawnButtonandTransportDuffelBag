// Harmony 补丁：只做静态转发，业务逻辑在 DespawnService / RelicBagService 中
using System;
using System.Reflection;
using Barotrauma;
using HarmonyLib;

namespace DespawnButtonTransportDuffelBag;

internal static class DespawnPatches
{
    /// <summary>按 GameApiBridge 解析结果注册全部补丁。</summary>
    public static void Apply(Harmony harmony, GameApiBridge api)
    {
        Patch(harmony, api.UpdateAllMethod, nameof(UpdateAllPrefix));
        Patch(harmony, api.UpdateDespawnMethod, nameof(UpdateDespawnPrefix));
        Patch(harmony, api.DespawnMethod, nameof(DespawnPrefix), finalizer: nameof(DespawnFinalizer));
        Patch(harmony, api.SpawnQueueMethod, nameof(SpawnQueuePrefix));
    }

    private static void Patch(Harmony harmony, MethodInfo? original, string prefix,
        string? postfix = null, string? finalizer = null)
    {
        if (original == null) return;

        Plugin.SafeRun($"Patching {original.DeclaringType?.Name}.{original.Name}", () =>
            harmony.Patch(original,
                prefix: new HarmonyMethod(typeof(DespawnPatches).GetMethod(prefix, AccessTools.all)),
                postfix: postfix == null ? null : new HarmonyMethod(typeof(DespawnPatches).GetMethod(postfix, AccessTools.all)),
                finalizer: finalizer == null ? null : new HarmonyMethod(typeof(DespawnPatches).GetMethod(finalizer, AccessTools.all))));
    }

    // ---------------------------------------------------------------------
    // 每帧驱动：遗物袋计时
    // ---------------------------------------------------------------------
    public static void UpdateAllPrefix() => Plugin.Instance?.RelicBags.Tick();

    // ---------------------------------------------------------------------
    // 按钮触发的强制清除
    // ---------------------------------------------------------------------
    public static void UpdateDespawnPrefix(Character __instance, ref bool __runOriginal)
        => Plugin.Instance?.Despawn.OnUpdateDespawn(__instance, ref __runOriginal);

    // ---------------------------------------------------------------------
    // 遗物袋捕获：只要走原版 Despawn，就登记它生成的容器
    // ---------------------------------------------------------------------
    public static void DespawnPrefix() => Plugin.Instance?.Capture.Enter();

    /// <summary>
    /// 用 finalizer 而非 postfix：Despawn 抛异常时也能退出捕获作用域，避免标志泄漏。
    /// 原样返回异常即为透传。
    /// </summary>
    public static Exception? DespawnFinalizer(Exception? __exception)
    {
        Plugin.Instance?.Capture.Exit();
        return __exception;
    }

    public static void SpawnQueuePrefix(ref Action<Item> onSpawned)
    {
        ContainerCapture? capture = Plugin.Instance?.Capture;
        if (capture == null || !capture.TryConsume()) return;

        Action<Item> original = onSpawned;
        onSpawned = item =>
        {
            original?.Invoke(item);
            Plugin.Instance?.RelicBags.RegisterBag(item);
        };
    }
}
