// 布尔设置项：值被改动（本地修改或被服务端下发）后触发回调，用于落盘
//
// 设置界面的尺寸修正只在客户端存在（服务端程序集没有 GUI 方法），拆在
// ClientSource/PersistedBooleanSetting.Client.cs 的分部里。
using System;
using Barotrauma;
using Barotrauma.Networking;
using Barotrauma.Plugins;

namespace DespawnButtonTransportDuffelBag;

internal sealed partial class PersistedBooleanSetting : BooleanSetting
{
    private readonly Action onChanged;

    public PersistedBooleanSetting(Identifier identifier, bool defaultValue, LocalizedString label, Action onChanged)
        : base(identifier, defaultValue, label)
    {
        this.onChanged = onChanged;
    }

    public override void Set(bool newValue)
    {
        base.Set(newValue);
        onChanged?.Invoke();
    }

    public override void ReadMessage(IReadMessage readMessage)
    {
        base.ReadMessage(readMessage);
        onChanged?.Invoke();
    }
}
