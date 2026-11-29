// 官方插件系统入口（IBarotraumaPlugin）
// 仅负责服务装配与日志；具体逻辑在 Runtime/ 下的服务类中。
using System;
using Barotrauma;
using Barotrauma.Networking;
using Barotrauma.Plugins;
using HarmonyLib;
using Microsoft.Xna.Framework;

namespace DespawnButtonTransportDuffelBag;

public partial class Plugin : IBarotraumaPlugin
{
    /// <summary>同一批错误最多打印多少条，避免每帧刷屏。</summary>
    private const int MaxErrors = 5;

    public static readonly IDebugConsole DebugConsole = PluginServiceProvider.GetService<IDebugConsole>();

    /// <summary>网络服务：用于把服务端的属性变更 / 状态效果广播给客户端。</summary>
    public static readonly IGameNetwork GameNetwork = PluginServiceProvider.GetService<IGameNetwork>();

    /// <summary>当前程序集的插件实例；Harmony 补丁是静态方法，通过它转发到服务。</summary>
    internal static Plugin? Instance { get; private set; }

    /// <summary>本插件的 Harmony 实例，由 IHarmonyProvider 创建，插件卸载时自动释放。</summary>
    public static Harmony? HarmonyInstance { get; private set; }

    internal GameApiBridge Api { get; private set; } = null!;
    internal ModSettings Settings { get; private set; } = null!;
    internal DespawnService Despawn { get; private set; } = null!;
    internal RelicBagService RelicBags { get; private set; } = null!;
    internal BagAppearance Appearance { get; private set; } = null!;
    internal ContainerCapture Capture { get; } = new ContainerCapture();

    private static int errorCount;

    public void Init()
    {
        Instance = this;

        Api = new GameApiBridge();
        Api.ReportMissing();

        Settings = new ModSettings(PluginServiceProvider.GetService<ISettingsService>());
        Settings.Register();

        Appearance = new BagAppearance();
        RelicBags = new RelicBagService(this);
        Despawn = new DespawnService(this);

        HarmonyInstance = PluginServiceProvider.GetService<IHarmonyProvider>().GetHarmony();
        DespawnPatches.Apply(HarmonyInstance, Api);

        DespawnPulseAction.Register(PluginServiceProvider.GetService<IStatusEffectService>());

        InitProjectSpecific();
        Log("Despawn Button (C#) loaded.");
    }

    /// <summary>客户端 / 服务端各自实现的初始化钩子。</summary>
    public partial void InitProjectSpecific();

    /// <summary>内容包加载完成后的回调（本模组无需额外处理）。</summary>
    public void OnContentLoaded() { }

    public void Dispose()
    {
        RelicBags?.Clear();
        Capture.Reset();
        Settings?.Dispose();
        HarmonyInstance?.UnpatchSelf();
        Instance = null;
        errorCount = 0;
        Log("Plugin unloaded.");
    }

    // ---------------------------------------------------------------------
    // 公共服务
    // ---------------------------------------------------------------------
    /// <summary>单机 / 主机 / 专用服返回 true；纯客户端返回 false。</summary>
    internal static bool IsAuthority()
    {
        NetworkMember? net = GameMain.NetworkMember;
        return net == null || net.IsServer;
    }

    public static void Log(string message) => DebugConsole.NewMessage(message, Color.Lime);

    internal static void LogError(string message) => DebugConsole.NewMessage(message, Color.Red);

    /// <summary>执行可能抛异常的逻辑，避免异常进入游戏主循环。</summary>
    public static void SafeRun(string context, Action action)
    {
        try { action(); }
        catch (Exception e)
        {
            if (errorCount >= MaxErrors) return;
            errorCount++;
            LogError($"{context}: {e}");
        }
    }
}
