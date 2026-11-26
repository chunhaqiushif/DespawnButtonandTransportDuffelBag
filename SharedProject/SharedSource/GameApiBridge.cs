// 游戏 API 兼容层：集中处理反射查找与方法调用
//
// 这里是唯一需要随游戏版本维护的文件。其余业务代码只调用语义方法，
// 不直接接触反射、签名匹配或参数个数。
//
// 已知版本差异：
//   1.15.24  Character.Despawn(bool createNetworkEvents)
//   1.15.33  Character.Despawn(bool createNetworkEvents, bool force)
using System;
using System.Linq;
using System.Reflection;
using Barotrauma;
using HarmonyLib;
using Microsoft.Xna.Framework;

namespace DespawnButtonTransportDuffelBag;

internal sealed class GameApiBridge
{
    private static readonly Type[] SpawnQueueSignature =
    {
        typeof(ItemPrefab), typeof(Vector2), typeof(float?), typeof(int?), typeof(Action<Item>)
    };

    private readonly Action<CharacterParams, Identifier>? setDespawnContainer;

    /// <summary>Character.Despawn，参数全为 bool 的重载中参数最多的一个。</summary>
    public MethodInfo? DespawnMethod { get; }

    /// <summary>Character.UpdateDespawn(float, bool)，每帧的尸体清除判定。</summary>
    public MethodInfo? UpdateDespawnMethod { get; }

    /// <summary>Character.UpdateAll(float, Camera)，每帧一次的公共更新入口。</summary>
    public MethodInfo? UpdateAllMethod { get; }

    /// <summary>EntitySpawner.AddItemToSpawnQueue(ItemPrefab, Vector2, float?, int?, Action&lt;Item&gt;)。</summary>
    public MethodInfo? SpawnQueueMethod { get; }

    public bool CanDespawn => DespawnMethod != null;
    public bool CanOverrideContainer => setDespawnContainer != null;

    public GameApiBridge()
    {
        DespawnMethod = FindDespawnMethod();
        UpdateDespawnMethod = AccessTools.Method(typeof(Character), "UpdateDespawn");
        UpdateAllMethod = AccessTools.Method(typeof(Character), "UpdateAll");
        SpawnQueueMethod = AccessTools.Method(typeof(EntitySpawner), "AddItemToSpawnQueue", SpawnQueueSignature);
        setDespawnContainer = FindContainerSetter();
    }

    /// <summary>调用原版 Despawn，正常广播网络事件且不跳过原版检查。</summary>
    public bool TryDespawn(Character character)
    {
        if (DespawnMethod == null) return false;
        DespawnMethod.Invoke(character, BuildDespawnArgs(DespawnMethod));
        return true;
    }

    /// <summary>改写角色参数里的遗物袋容器（该属性为只读，只能走 private setter）。</summary>
    public void SetDespawnContainer(CharacterParams parameters, Identifier containerId)
    {
        setDespawnContainer?.Invoke(parameters, containerId);
    }

    /// <summary>把实际遇到的问题一次性报告出来，避免逐条补丁静默失效。</summary>
    public void ReportMissing()
    {
        if (DespawnMethod == null)
        {
            string available = string.Join(" / ", typeof(Character).GetMethods(AccessTools.all)
                .Where(m => m.Name.Contains("Despawn"))
                .Select(m => $"{m.Name}({string.Join(",", m.GetParameters().Select(p => p.ParameterType.Name))})"));
            Plugin.LogError("Character.Despawn not found; corpses will not be removed. Candidates: " + available);
        }

        if (UpdateDespawnMethod == null) Plugin.LogError("Character.UpdateDespawn not found; the despawn button will not work.");
        if (UpdateAllMethod == null) Plugin.LogError("Character.UpdateAll not found; duffel bag timers will not run.");
        if (SpawnQueueMethod == null) Plugin.LogError("EntitySpawner.AddItemToSpawnQueue not found; duffel bags will not be registered for teleport.");
        if (setDespawnContainer == null) Plugin.LogError("CharacterParams.DespawnContainer has no setter; monster corpses will not produce duffel bags.");
    }

    /// <summary>
    /// 按特征而非固定签名查找 Despawn：名称匹配、参数全为 bool，取参数最多的一个。
    /// </summary>
    private static MethodInfo? FindDespawnMethod()
    {
        return typeof(Character)
            .GetMethods(AccessTools.all)
            .Where(m => m.Name == "Despawn")
            .Where(m => m.GetParameters().Length > 0 && m.GetParameters().All(p => p.ParameterType == typeof(bool)))
            .OrderByDescending(m => m.GetParameters().Length)
            .FirstOrDefault();
    }

    private static Action<CharacterParams, Identifier>? FindContainerSetter()
    {
        MethodInfo? setter = AccessTools.PropertySetter(typeof(CharacterParams), "DespawnContainer");
        return setter == null ? null : (p, v) => setter.Invoke(p, new object[] { v });
    }

    /// <summary>
    /// 按参数名构造实参：广播网络事件、不强制跳过原版检查。
    /// 未知的 bool 参数一律取 true，保持与「正常清除」一致。
    /// </summary>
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
}
