// 官方插件系统入口（IBarotraumaPlugin）：服务获取、补丁注册、自定义状态效果动作注册
using Barotrauma;
using Barotrauma.Plugins;
using HarmonyLib;
using Microsoft.Xna.Framework;

namespace DespawnButtonTransportDuffelBag;

public partial class Plugin : IBarotraumaPlugin
{
    public static readonly IDebugConsole DebugConsole = PluginServiceProvider.GetService<IDebugConsole>();

    /// <summary>网络服务：用于把服务端的属性变更 / 状态效果广播给客户端。</summary>
    public static readonly IGameNetwork GameNetwork = PluginServiceProvider.GetService<IGameNetwork>();

    /// <summary>本插件的 Harmony 实例，由 IHarmonyProvider 创建，插件卸载时自动释放。</summary>
    public static Harmony? HarmonyInstance;

    public void Init()
    {
        HarmonyInstance = PluginServiceProvider.GetService<IHarmonyProvider>().GetHarmony();

        RegisterStatusEffectActions();
        PatchAll();

        InitProjectSpecific();
        Log("[Despawn Button] 插件已加载");
    }

    /// <summary>客户端 / 服务端各自实现的初始化钩子。</summary>
    public partial void InitProjectSpecific();

    /// <summary>内容包加载完成后的回调（本模组无需额外处理）。</summary>
    public void OnContentLoaded() { }

    public void Dispose()
    {
        StopRelicBagTicker();
        HarmonyInstance?.UnpatchSelf();
        Log("[Despawn Button] 插件已卸载");
    }

    public static void Log(object? msg, Color? color = null)
    {
        DebugConsole.NewMessage($"{msg ?? "null"}", color ?? Color.Cyan);
    }
}
