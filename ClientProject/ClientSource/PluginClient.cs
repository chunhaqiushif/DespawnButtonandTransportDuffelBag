using Barotrauma;

namespace DespawnButtonTransportDuffelBag;

public partial class Plugin
{
    /// <summary>客户端专用初始化：接管本模组的设置页界面。</summary>
    public partial void InitProjectSpecific()
    {
        PluginSettingsUI.Install(Settings);
    }
}
