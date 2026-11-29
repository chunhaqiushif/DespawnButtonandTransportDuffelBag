// 设置行的尺寸修正（仅客户端）：把行高从「父容器高度的 7%」改为由字体行高决定
//
// 内置 BooleanSetting.CreateUI 把整行高度定为父容器高度的 7%，勾选框再按「行高 = 方块边长」
// 撑成正方形，因此行高随容器高度变化时勾选框会一起放大。这里在基类建完界面后把行高上限钳到
// 「字体行高 × 系数」，让行高与勾选框只跟随字体缩放，各分辨率表现一致。
using System;
using Barotrauma;
using Microsoft.Xna.Framework;

namespace DespawnButtonTransportDuffelBag;

internal sealed partial class PersistedBooleanSetting
{
    /// <summary>行高上限 = 字体行高 × 该系数，可按视觉需要微调。</summary>
    private const float RowHeightFactor = 1.8f;

    public override void CreateUI()
    {
        base.CreateUI();

        if (MainUI == null) return;

        // 字体随分辨率变化，每次进入界面刷新一次上限，避免换分辨率后沿用旧值
        MainUI.OnAddedToGUIUpdateList = _ => ClampRowHeight();
        ClampRowHeight();
    }

    /// <summary>把整行高度限制在字体行高的固定倍数内；勾选框边长等于行高，因此一并收敛。</summary>
    private void ClampRowHeight()
    {
        if (MainUI == null) return;

        float fontLineHeight = MathF.Max(GUIStyle.Font?.LineHeight ?? 0f, GUIStyle.SmallFont?.LineHeight ?? 0f);
        if (fontLineHeight <= 0f) return;

        int cap = (int)MathF.Ceiling(fontLineHeight * RowHeightFactor);

        RectTransform rectTransform = MainUI.RectTransform;
        Point maxSize = rectTransform.MaxSize;
        if (maxSize.Y == cap) return;

        rectTransform.MaxSize = new Point(maxSize.X, cap);

        // 方块边长在 ResizeBox 里取自行高，改完行高需要重算一次
        TickBox?.ResizeBox();
    }
}
