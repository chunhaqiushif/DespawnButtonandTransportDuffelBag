// 遗物袋捕获契约
//
// 原实现用一个静态 bool 在 Despawn 前缀 / 生成队列前缀 / Despawn 后缀之间传状态，
// 隐含依赖「Despawn 必定同步调用一次 AddItemToSpawnQueue」。此处改为显式作用域：
//   Enter()        -> Despawn 开始
//   TryConsume()   -> 生成队列命中，认领本次容器（一次 Despawn 只认领一个）
//   Exit()         -> Despawn 结束，记录本次认领结果供调用方自检
namespace DespawnButtonTransportDuffelBag;

internal sealed class ContainerCapture
{
    private int depth;
    private int consumed;

    /// <summary>最近一次完成的 Despawn 作用域内认领到的容器数量。</summary>
    public int LastConsumed { get; private set; }

    /// <summary>进入 Despawn 作用域。支持嵌套调用。</summary>
    public void Enter()
    {
        if (depth == 0) consumed = 0;
        depth++;
    }

    /// <summary>离开 Despawn 作用域，最外层结束时记录结果。</summary>
    public void Exit()
    {
        if (depth == 0) return;
        depth--;
        if (depth == 0) LastConsumed = consumed;
    }

    /// <summary>生成队列命中时调用；每次 Despawn 只认领第一个容器。</summary>
    public bool TryConsume()
    {
        if (depth == 0 || consumed > 0) return false;
        consumed++;
        return true;
    }

    /// <summary>插件卸载时复位。</summary>
    public void Reset()
    {
        depth = 0;
        consumed = 0;
        LastConsumed = 0;
    }
}
