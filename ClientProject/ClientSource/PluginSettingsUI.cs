// 插件设置页：ISettingsService.OverrideUI 的唯一持有者，自绘标题与四个开关
//
// 设置项本身以 ShowInUI = false 注册，官方自带界面不渲染；这里手工构建控件，
using Barotrauma;
using Barotrauma.Networking;
using Barotrauma.Plugins;
using Microsoft.Xna.Framework;

namespace DespawnButtonTransportDuffelBag;

internal static class PluginSettingsUI
{
    private const float TitleHeight = 0.08f;
    private const float RowHeight = 0.07f;

    /// <summary>接管本模组的设置页；服务不可用时不接管（退化为无设置界面）。</summary>
    internal static void Install(ModSettings settings)
    {
        if (settings.Service == null)
        {
            Plugin.LogError("Settings service unavailable; mod settings UI not installed.");
            return;
        }

        settings.Service.OverrideUI = content => Build(content, settings);
        Plugin.Log("Settings UI installed.");
    }

    private static void Build(GUIFrame content, ModSettings settings)
    {
        var layout = new GUILayoutGroup(new RectTransform(Vector2.One, content.RectTransform));

        new GUITextBlock(new RectTransform(new Vector2(1f, TitleHeight), layout.RectTransform),
            TextManager.Get("relicbagsetting.title"), null, GUIStyle.SubHeadingFont);

        AddToggle(layout, settings, ModSettings.TeleportFriendlyId, "relicbagsetting.teleport.friendly");
        AddToggle(layout, settings, ModSettings.TeleportNeutralId, "relicbagsetting.teleport.neutral");
        AddToggle(layout, settings, ModSettings.TeleportHostileId, "relicbagsetting.teleport.hostile");
        AddToggle(layout, settings, ModSettings.ClearStolenMarksId, "relicbagsetting.clearstolenmarks");

        AddReadOnlyHint(layout, settings);
    }

    private static void AddToggle(GUILayoutGroup parent, ModSettings settings, Identifier identifier, string textKey)
    {
        BooleanSetting? setting = settings.Find(identifier);
        if (setting == null) return;

        var box = new GUITickBox(new RectTransform(new Vector2(1f, RowHeight), parent.RectTransform),
            TextManager.Get(textKey))
        {
            ToolTip = TextManager.Get(textKey + ".tooltip"),
        };

        // 初始化不触发回调，避免打开设置页就写盘
        box.SetSelected(setting.Value, callOnSelected: false);

        bool editable = IsEditable(setting);
        box.Enabled = editable;
        if (!editable) box.TextColor = GUIStyle.TextColorDim;

        box.OnSelected = tickBox =>
        {
            if (!editable) return false;

            // Set 内部会再校验一次权限，并在有权端落盘
            setting.Set(tickBox.Selected);
            return true;
        };
    }

    /// <summary>只读提示：无修改权限的客户端在选项下方给出说明。</summary>
    private static void AddReadOnlyHint(GUILayoutGroup parent, ModSettings settings)
    {
        BooleanSetting? probe = settings.Find(ModSettings.TeleportFriendlyId);
        if (probe == null || IsEditable(probe)) return;

        new GUITextBlock(new RectTransform(new Vector2(1f, 0.1f), parent.RectTransform),
            TextManager.Get("relicbagsetting.readonly"), GUIStyle.TextColorDim, null, Alignment.TopLeft, true);
    }

    /// <summary>与服务端同一套判定：本机玩家为 null（单机 / 主机）或持有 ManageSettings 权限时可改。</summary>
    private static bool IsEditable(BooleanSetting setting)
        => setting.IsAllowedToSet(setting, GameMain.Client?.MyClient);
}
