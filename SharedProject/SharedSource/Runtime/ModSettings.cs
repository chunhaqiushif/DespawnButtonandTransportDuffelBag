// MOD 设置：三类遗物袋是否传送 + 生成时是否清除偷窃物品
//
// 同步策略统一为 ServerAuthority：
//   单机 / 主机（无远端客户端）本地即可修改；
//   专用服务器上只允许持有 ManageSettings 权限的客户端修改，服务端校验后把值下发给所有玩家；
//   服务端加载时读档、变更时写档，保证重开服务器设置不丢。
using System;
using System.Collections.Generic;
using Barotrauma;
using Barotrauma.Extensions;
using Barotrauma.Networking;
using Barotrauma.Plugins;

namespace DespawnButtonTransportDuffelBag;

internal sealed class ModSettings
{
    private static readonly Identifier TeleportFriendlyId = "relicbag.teleport.friendly".ToIdentifier();
    private static readonly Identifier TeleportNeutralId = "relicbag.teleport.neutral".ToIdentifier();
    private static readonly Identifier TeleportHostileId = "relicbag.teleport.hostile".ToIdentifier();
    private static readonly Identifier ClearStolenMarksId = "relicbag.clearstolenmarks".ToIdentifier();

    private const bool DefaultTeleportFriendly = true;
    private const bool DefaultTeleportNeutral = false;
    private const bool DefaultTeleportHostile = true;
    private const bool DefaultClearStolenMarks = false;

    private readonly ISettingsService? service;
    private readonly Dictionary<Identifier, BooleanSetting> registered = new Dictionary<Identifier, BooleanSetting>();

    public ModSettings(ISettingsService? service) => this.service = service;

    /// <summary>友方遗物袋（袋内是己方潜艇阵营 ID 卡）是否传送。</summary>
    public bool TeleportFriendly => Read(TeleportFriendlyId, DefaultTeleportFriendly);

    /// <summary>中立遗物袋（袋内是中立 NPC ID 卡）是否传送。</summary>
    public bool TeleportNeutral => Read(TeleportNeutralId, DefaultTeleportNeutral);

    /// <summary>敌方遗物袋（敌方 ID 卡或无 ID 卡）是否传送。</summary>
    public bool TeleportHostile => Read(TeleportHostileId, DefaultTeleportHostile);

    /// <summary>生成遗物袋时是否清除袋内物品的偷窃标记。</summary>
    public bool ClearStolenMarks => Read(ClearStolenMarksId, DefaultClearStolenMarks);

    /// <summary>注册全部设置项并从磁盘读取；服务不可用时改用默认值，不阻断模组其余功能。</summary>
    public void Register()
    {
        if (service == null)
        {
            Plugin.LogError("Settings service unavailable; duffel bag settings will use defaults.");
            return;
        }

        Plugin.SafeRun("Registering duffel bag settings", () =>
        {
            Add(new PersistedBooleanSetting(TeleportFriendlyId, DefaultTeleportFriendly,
                TextManager.Get("relicbagsetting.teleport.friendly"), SaveIfAuthority)
            {
                ToolTip = TextManager.Get("relicbagsetting.teleport.friendly.tooltip"),
            });

            Add(new PersistedBooleanSetting(TeleportNeutralId, DefaultTeleportNeutral,
                TextManager.Get("relicbagsetting.teleport.neutral"), SaveIfAuthority)
            {
                ToolTip = TextManager.Get("relicbagsetting.teleport.neutral.tooltip"),
            });

            Add(new PersistedBooleanSetting(TeleportHostileId, DefaultTeleportHostile,
                TextManager.Get("relicbagsetting.teleport.hostile"), SaveIfAuthority)
            {
                ToolTip = TextManager.Get("relicbagsetting.teleport.hostile.tooltip"),
            });

            Add(new PersistedBooleanSetting(ClearStolenMarksId, DefaultClearStolenMarks,
                TextManager.Get("relicbagsetting.clearstolenmarks"), SaveIfAuthority)
            {
                ToolTip = TextManager.Get("relicbagsetting.clearstolenmarks.tooltip"),
            });

            // 游戏不会自动读档，注册完必须自己 Load
            service.Load();
        });
    }

    private void Add(BooleanSetting setting)
    {
        // 服务端权威：客户端侧只有拿到 ManageSettings 权限才允许改，其余只读
        setting.SyncMode = SettingSyncMode.ServerAuthority;
        setting.IsAllowedToSet = IsAllowedToSet;
        setting.ShowInUI = true;

        service!.RegisterSetting(setting);
        registered[setting.Identifier] = setting;
    }

    /// <summary>localhost / 主机玩家为 null；远端客户端要求 ManageSettings 权限。</summary>
    private static bool IsAllowedToSet(ISetting setting, Client? client)
        => client == null || client.HasPermission(ClientPermissions.ManageSettings);

    /// <summary>值变更后落盘；客户端不写，避免把服务器下发的值存成自己的本地设置。</summary>
    private void SaveIfAuthority()
    {
        if (!Plugin.IsAuthority()) return;
        Plugin.SafeRun("Saving duffel bag settings", () => service?.Save());
    }

    /// <summary>插件卸载时从游戏的服务列表注销，避免重新加载后出现重复设置项。</summary>
    public void Dispose()
    {
        (service as IDisposable)?.Dispose();
        registered.Clear();
    }

    private bool Read(Identifier identifier, bool fallback)
        => registered.TryGetValue(identifier, out BooleanSetting? setting) ? setting.Value : fallback;
}
