// 自定义状态效果动作：替代原 LuaCs 的 <LuaHook name="despawnpulse" />
// XML 写法：<StatusEffect ...><DbsDespawnPulse /></StatusEffect>
using System.Xml.Linq;
using Barotrauma;
using Barotrauma.Plugins;

namespace DespawnButtonTransportDuffelBag;

/// <summary>把按钮的 OnUse 状态效果转成一次「清除尸体」脉冲。</summary>
internal sealed class DespawnPulseAction : IStatusEffectAction
{
    private const string ActionName = "DbsDespawnPulse";

    public DespawnPulseAction(StatusEffect statusEffect, XElement element) { }

    public void Apply(StatusEffectParams effectParams) => Plugin.Instance?.Despawn.Pulse();

    public static void Register(IStatusEffectService service)
    {
        Plugin.SafeRun("Registering status effect action", () =>
            service.RegisterAction(new StatusEffectActionFactory(ActionName,
                (statusEffect, element) => new DespawnPulseAction(statusEffect, element))));
    }
}
