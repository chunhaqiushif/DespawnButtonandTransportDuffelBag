# Despawn Button and Transport Duffel Bag (C#)

清除尸体按钮 + 遗物袋传送，基于 Barotrauma 官方插件模板（`IBarotraumaPlugin`），不依赖 LuaCs。

本仓库由原 LuaCs 版本（`IAssemblyPlugin`）移植而来。

## 功能

1. **清除尸体按钮**：按原版逻辑打包尸体并移除。
2. **阵营灯色**：遗物袋按袋内 ID 卡的阵营显示不同灯光——己方绿、友方 NPC 黄、其余红。
3. **10 秒自动传送**：遗物袋生成后 10 秒内未被拾取，则传送至主潜艇（己方袋子优先复生点，否则 Cargo 出生点）。
4. **怪物尸体**：怪物死亡不生成遗物袋；用按钮清除怪物尸体时，若身上有道具则生成一个遗物袋。

## 构建

需要 .NET 8 SDK。

```
dotnet build ServerProject/WindowsServer.csproj
dotnet build ClientProject/WindowsClient.csproj
```

输出会按 `UserBuildData.props` 中的 `ModDeployDir` 复制到游戏的 `LocalMods` 目录。
一次性构建全部平台可用 `PluginToolbox`（`dotnet run --project PluginToolbox -- --build`）。

## 结构

- `SharedProject/SharedSource/` — 插件入口、Harmony 补丁、遗物袋逻辑、自定义状态效果动作（客户端与服务端共用）
- `ClientProject/`、`ServerProject/` — 两端各自的初始化钩子（`InitProjectSpecific`）
- `ContentPackageBuilder/Content/` — 物品 / 粒子 / 文本 / 贴图 / 音效
- `ContentPackageBuilder/filelist.xml` — 内容包清单，同时挂载 `PluginInfo.xml`

## 实现要点

- 按钮的 `OnUse` 状态效果用自定义动作 `DbsDespawnPulse`（注册于 `IStatusEffectService`），对应原 LuaCs 的 `<LuaHook name="despawnpulse" />`。
- `Character.UpdateDespawn` 采用**最小拦截**：仅按钮脉冲有效时接管，其余情况交还原版，避免把游戏更新后的原版逻辑回退成旧快照。
- `Character.Despawn`、`CharacterParams.DespawnContainer` 在 1.15 起不可直接访问，分别通过反射调用与 private setter 反射赋值。

### 关于游戏版本

NuGet 上的 `Barotrauma.ReferenceAssemblies` 目前最新为 1.15.24，而实际游戏可能更新（例如 1.15.33）。二者之间 `Character.Despawn` 的参数个数发生过变化：

```csharp
// 1.15.24
private void Despawn(bool createNetworkEvents)
// 1.15.33+
private void Despawn(bool createNetworkEvents, bool force)
```

因此该方法**不写死签名**，而是扫描「名称为 Despawn、参数全为 bool」的重载，并按参数名构造实参（`createNetworkEvents = true`、`force = false`）。若未来再出现差异，日志会打印当前可用的全部销毁相关方法签名。


## 文档

https://regalis11.github.io/BaroModDoc/Plugins/GettingStarted.html
