// 遗物袋外观：按袋内 ID 卡的阵营决定灯色，并同步给客户端
using Barotrauma;
using Barotrauma.Extensions;
using Barotrauma.Items.Components;
using Microsoft.Xna.Framework;

namespace DespawnButtonTransportDuffelBag;

/// <summary>遗物袋的阵营归类，用于灯色与传送规则。</summary>
internal enum BagFaction
{
    /// <summary>袋内是己方潜艇阵营的 ID 卡。</summary>
    Friendly,

    /// <summary>袋内是中立 NPC 的 ID 卡。</summary>
    Neutral,

    /// <summary>敌方 ID 卡，或没有可判定的 ID 卡。</summary>
    Hostile,
}

/// <summary>一个遗物袋的阵营归类结果。</summary>
internal readonly struct BagClassification
{
    public BagClassification(CharacterTeamType team, bool ownSub)
    {
        Team = team;
        OwnSub = ownSub;
    }

    /// <summary>袋内 ID 卡的阵营；无卡为 None。</summary>
    public CharacterTeamType Team { get; }

    /// <summary>袋内是否有己方潜艇阵营的 ID 卡。</summary>
    public bool OwnSub { get; }

    /// <summary>三分类结果：己方 &gt; 中立 NPC &gt; 敌方（含无卡）。</summary>
    public BagFaction Faction => OwnSub
        ? BagFaction.Friendly
        : Team == CharacterTeamType.FriendlyNPC ? BagFaction.Neutral : BagFaction.Hostile;
}

internal sealed class BagAppearance
{
    private static readonly Color OwnSubLightColor = new Color(0f, 1f, 0f, 1f);       // 己方：绿
    private static readonly Color FriendlyNpcLightColor = new Color(1f, 1f, 0f, 1f);   // 友方 NPC：黄

    /// <summary>己方潜艇阵营（OwnSub）：主潜艇所属阵营，拿不到时退回 Team1。</summary>
    public static CharacterTeamType GetOwnSubTeam()
    {
        Submarine? mainSub = Submarine.MainSub;
        if (mainSub != null && mainSub.TeamID != CharacterTeamType.None) return mainSub.TeamID;
        return CharacterTeamType.Team1;
    }

    /// <summary>袋内 ID 卡的阵营：己方潜艇阵营 &gt; 友方 NPC &gt; 其它（敌方 / 无卡）。</summary>
    public static BagClassification Classify(Item bag)
    {
        CharacterTeamType ownTeam = GetOwnSubTeam();

        ItemContainer? container = bag.GetComponent<ItemContainer>();
        if (container == null) return new BagClassification(CharacterTeamType.None, false);

        bool hasFriendlyNpc = false;

        // recursive=true：ID 卡可能被塞在袋子里的工具包 / 箱子里
        foreach (Item item in container.Inventory.FindAllItems(i => i.GetComponent<IdCard>() != null, true))
        {
            IdCard? card = item?.GetComponent<IdCard>();
            if (card == null) continue;

            if (card.TeamID == ownTeam) return new BagClassification(ownTeam, true);
            if (card.TeamID == CharacterTeamType.FriendlyNPC) hasFriendlyNpc = true;
        }

        return hasFriendlyNpc
            ? new BagClassification(CharacterTeamType.FriendlyNPC, false)
            : new BagClassification(CharacterTeamType.None, false);
    }

    /// <summary>按归类结果设置灯色：己方绿、友方 NPC 黄，其余保持 XML 的红灯。</summary>
    public void Apply(Item bag, BagClassification classification)
    {
        if (classification.OwnSub) SetLight(bag, OwnSubLightColor);
        else if (classification.Team == CharacterTeamType.FriendlyNPC) SetLight(bag, FriendlyNpcLightColor);
    }

    private static void SetLight(Item bag, Color color)
    {
        LightComponent? light = bag.GetComponent<LightComponent>();
        if (light == null) return;

        light.LightColor = color;

        // 颜色是序列化属性，服务端改了不会自动同步，手动发一次属性变更事件
        if (GameMain.NetworkMember is { IsServer: true }
            && light.SerializableProperties != null
            && light.SerializableProperties.TryGetValue("LightColor".ToIdentifier(), out SerializableProperty? prop)
            && prop != null)
        {
            Plugin.GameNetwork.CreateVanillaEntityEvent(bag, new Item.ChangePropertyEventData(prop, light));
        }
    }
}
