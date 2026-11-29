# MC附魔台 — 开发环境与工程说明

本文保存工程方法、兼容边界和踩坑经验。当前完成度见 `PROJECT_STATUS.md`；玩法目标见 `DESIGN.md`。

## 1. 项目与路径

- Codex 工作目录：`D:\AAAPKBC\Files\Mods\StS2`
- Git 根目录：`D:\AAAPKBC\Files\Mods\StS2\MCEnchantingTable`
- Game resources：工作目录相对路径 `Game_Resources/`，绝对路径 `D:\AAAPKBC\Files\Mods\StS2\Game_Resources`
- Reference mods：工作目录相对路径 `References/`，绝对路径 `D:\AAAPKBC\Files\Mods\StS2\References`
- 当前游戏安装：`D:\AAAPKBC\Apps\Steam\steamapps\common\Slay the Spire 2`
- 当前游戏程序集：上述安装目录下 `data_sts2_windows_x86_64/`

相对路径若未特别说明，均以 Git 根目录为起点。

反编译源码：

| 用途 | Stable | Beta |
| --- | --- | --- |
| v0.1.5 已发布基线 | `StS2_Decompiled_Stable_v0.107` | `StS2_Decompiled_Beta_v0.111` |
| 当前构建目标（实机待验证） | `StS2_Decompiled_Stable_v0.111.1` | `StS2_Decompiled_Beta_v0.114` |
| 仅供静态源码审计，未适配、构建、实测或发布 | — | `StS2_Decompiled_Beta_v0.113.1` |

五个目录均位于 `Game_Resources/`，并已确认各自 `.godot/mono/temp/bin/Debug/` 含 `sts2.dll`、`0Harmony.dll`、`GodotSharp.dll`、`Steamworks.NET.dll` 等编译依赖。新目录存在不等于项目已经迁移。

当前 Steam appmanifest 和 `release_info.json` 只确认一个 public-beta v0.114.0 安装（commit `a7b9a9c0`、build ID `26909018`）。没有独立 Stable/Beta 安装目录；Stable v0.111.1 实机测试必须由用户切回 public 或提供隔离安装。分支切换会复用同一安装目录。

## 2. 仓库目录树与职责

```text
MCEnchantingTable/
├─ Loader/                         无游戏业务 API 静态依赖的加载层
├─ MCEnchantingTableCode/
│  ├─ Ancient/                    Ancient 机会和同步入口
│  ├─ Assets/                     res:// 路径集中管理
│  ├─ Compatibility/              Stable/Beta API 与 RNG 差异
│  ├─ Config/                     Unified Settings v2
│  ├─ Enchanting/                 候选、Session、应用、安全规则
│  ├─ Models/                     StrangeBook
│  ├─ Networking/                 自定义消息与 16-bit Amount Patch
│  ├─ Patches/                    Harmony/生命周期注入
│  ├─ RestSite/                   火堆入口、机会、多人协调
│  ├─ Rewards/                    BookReward
│  ├─ Rules/                      发书与会话规则
│  └─ UI/                         EnchantScreen、Ancient、Overlay
├─ MCEnchantingTable/             Godot/PCK 资源根
├─ config/                        默认 Gameplay Config 真源
├─ docs/                          项目文档
├─ artifacts/                     忽略的本地构建/发布产物
├─ .variant-obj/                  忽略的双 Content 中间产物
├─ .godot/                        忽略的 Godot/.NET 中间产物
├─ MCEnchantingTable.csproj       Loader、双变体构建、打包与部署
├─ MCEnchantingTable.Content.csproj 共享 Content 的变体编译
├─ Sts2PathDiscovery.props        游戏/Mods 自动路径发现
├─ Directory.Build.props          Godot 4.5.1 可执行路径
├─ export_presets.cfg             PCK 过滤与导出配置
├─ MCEnchantingTable.json         Mod manifest
└─ mc-enchanting-variants.manifest Loader 变体清单
```

`MCEnchantingTable/config/` 当前为空；运行时 JSON 来自根目录 `config/MCEnchantingConfig.json` 的嵌入/导出流程，不要误把空目录当第二份配置源。

## 3. 构建引用与版本选择

`MCEnchantingTable.csproj` 的 v0.1.5 历史默认值：

- `ReleaseSts2DataDir=../Game_Resources/StS2_Decompiled_Stable_v0.107/.godot/mono/temp/bin/Debug`
- `BetaSts2DataDir=../Game_Resources/StS2_Decompiled_Beta_v0.111/.godot/mono/temp/bin/Debug`
- Loader 的 `sts2.dll` 引用来自旧 Release 目录。
- `0Harmony.dll`/`GodotSharp.dll` 通过 `SharedGameDataDir`，默认由当前安装的 `data_sts2_windows_x86_64` 提供。

`MCEnchantingTable.Content.csproj` 用 `StS2Target=Release/Beta` 选择上述目录，并定义 `STS2_RELEASE`/`STS2_BETA`。它实际引用 NuGet `Alchyr.Sts2.BaseLib 3.4.5` 和 `Alchyr.Sts2.ModAnalyzers 0.1.9`。本机 NuGet BaseLib 仅确认 `C:\Users\REW\.nuget\packages\alchyr.sts2.baselib\3.4.5`。

旧构建路径可能同时读取“旧 sts2 API 快照”和“当时游戏安装目录的共享 Harmony/Godot 依赖”。新版迁移必须成组更新并检查，不能只替换一个 `sts2.dll` 路径。

## 4. 构建结构、输出与部署

- `MCEnchantingTable.csproj`：Loader 和最终打包。
- `MCEnchantingTable.Content.csproj`：以不同常量/引用编译 release/beta Content。
- `Loader/`：不静态引用游戏业务类型，选择并加载变体。
- `MCEnchantingTableCode/`：共享 Content 源码。
- PCK：资源、本地化、图片和音频。

命令：

```powershell
dotnet build .\MCEnchantingTable.csproj
dotnet publish .\MCEnchantingTable.csproj -c ExportRelease
```

发布必须确认 Loader、两套 Content、PCK、manifest/config 来自同一次产物。Godot headless 类型扫描可能因缺少完整宿主上下文报告无法解析 `EnchantScreen`；若 DLL/PCK 生成且实机加载正常，这是已知非致命日志，不应通过改变程序集复制策略掩盖。

输出位置：

- Loader 常规输出：`.godot/mono/temp/bin/<Configuration>/`
- Content 变体：`artifacts/variants/<Configuration>/beta|release/`
- 最终包：`artifacts/publish/MCEnchantingTable/`
- 最终包结构：Loader DLL、manifest、变体 manifest、PCK、`lib/beta/`、`lib/release/`。

当前这些目录中的文件时间为 2026-09，是历史 v0.1.5 产物，不可作为当前源码已构建的证据。

部署与实机目录：

- 默认 `dotnet publish` 目标：当前游戏安装下 `mods/MCEnchantingTable/`；该目录目前不存在。
- `PublishBetaTest`/`PublishReleaseTest` MSBuild target 需要显式传入 `BetaModsPath`/`ReleaseModsPath`；项目没有保存两套固定测试路径。
- 当前实际 Workshop 包：`D:\AAAPKBC\Apps\Steam\steamapps\workshop\content\2868840\3789781705`。
- Workshop 目录是已安装发布包，不是开发部署目标；未经发布任务不得直接覆盖。

项目没有独立 `.ps1/.cmd/.bat/.sh/.py` 构建脚本；构建、PCK 导出和复制逻辑都在 csproj targets、`Directory.Build.props`、`Sts2PathDiscovery.props`、`export_presets.cfg` 中。Godot 可执行文件为 `D:\AAAPKBC\Apps\Godot\Godot_v4.5.1-stable_mono_win64\Godot_v4.5.1-stable_mono_win64.exe`，审计时存在。

## 5. 双版本原则

- Loader 架构冻结；只有确切 Loader 证据才修改。
- 业务逻辑共用，Stable/Beta 差异收敛到 Compatibility/Patch。
- `STS2_RELEASE`/`STS2_BETA` 是正式条件编译，不是临时测试代码。
- 宿主选择必须基于当前版本可靠特征；旧 `HostVersionDetector` 对新 Stable/Beta 的分类已知需要迁移。
- 不能因某个 Content 偶然在另一版本载入成功就认定兼容。

## 6. BaseLib 与注册

当前项目 NuGet 基线是 BaseLib 3.4.5。参考源码位于工作目录相对路径 `References/BaseLib/`，其 manifest/csproj 为 3.4.8，并依赖当前 References 中缺失的 sibling `BaseLibCompatibilityHelper` 项目；因此不能直接把该目录当作可构建的项目依赖。升级前重点比较：

- `CustomRelicModel` / `CustomReward`
- `ICustomUiModel`
- `ICustomTargetedMessage`
- `[SavedProperty]` 类型发现与 net ID
- `SimpleModConfig`
- multiplayer message patches

动态 Content 必须完成 TypeDiscovery 和 AssemblyAssociation，确保模型、消息、Harmony 和 SavedProperty 类型都归属当前 Mod。长期有价值的 LoaderDiagnostics/RuntimeValidationBridge 日志应保留；一次性生命周期 ENTER/EXIT 输出不得进入发布版。

## 7. 配置、本地化与资源

- 默认 Gameplay Config 唯一真源：`config/MCEnchantingConfig.json`。
- 运行时资源：`res://config/MCEnchantingConfig.json`。
- 玩家配置：BaseLib `GameplayJson`。
- 资源路径统一放 `MCEnchantingTableAssets.cs`，业务代码不散写路径。
- 所有文本走 Localization；本地化 key 与关键词高亮分工明确。
- 设置详情见 `UNIFIED_SETTINGS_V2.md`。

PCK 资源目录：

- 本地化：`MCEnchantingTable/localization/eng/`、`zhs/`。
- 图片：`MCEnchantingTable/images/ancient|enchant|events|relics|rest_site/`。
- 音频：`MCEnchantingTable/audio/enchant/`。
- Godot 工程/导出：`project.godot`、`export_presets.cfg`。

`export_presets.cfg` 明确排除 Loader、业务源码、docs、artifacts、`.variant-obj`、csproj/props/manifest 等开发文件。

## 8. 保存与模型状态

`StrangeBook` 的 `[SavedProperty]` 必须修改当前 Run 中实际 relic 实例，而不是 canonical model 或临时副本。卡牌附魔由原版序列化保存 Amount。

关键经验：

- 不需要为 SavedProperty 调用臆测的 MarkDirty；应验证 `RunState.ToSave` 实际读取实例。
- Encounter key 不能包含 `MapPointHistory.Count/TotalFloor`。
- 不在附魔确认后主动 `SaveRun`；否则立即 SL 语义被改变。
- 卡牌附魔与机会消费必须同生共灭：都留在内存，后续由原版存档点一起落盘。
- Missing Mod 问题不能由 Mod 自己在完全未加载时解决；未来需要框架预验证或 Safe Uninstall。

## 9. RNG 与候选会话

- Gameplay RNG 不使用 `System.Random`、时间或 Guid。
- Stable/Beta 原生 RNG 构造差异由 `RngCompat` 处理。
- EnchantSession 缓存整个 encounter，不只缓存当前选中卡。
- 身份至少包含 encounter、玩家和具体牌实例；不能按名称/ModelId 缓存。
- 第一次生成消耗确定输入；再次查看只读 cache，不推进 RNG。
- 音效/VFX 可用独立随机，不影响 Run。

## 10. 原版附魔链

正确应用：canonical model → `CanEnchant` → `ToMutable` → `CardCmd.Enchant(mutable, card, amount)`。

禁止：

- 直接改 CardModel 数值、描述或图标；
- 修改 ModelDb canonical `Amount`；
- 战斗时重新读取本地配置计算已附魔牌的 Amount；
- 用全局 Patch 改原版 `CanEnchant`。

MC 安全层只影响随机候选。新版原版附魔行为变化必须重新审计描述、Amount、Disabled 时机和目标流程。

## 11. 多人

### UI ownership

原版同步 Option callback 可能在所有 Peer 执行。个人 Screen 必须显式区分 local chooser 与 remote waiter；不能用“远端提交最终被拒绝”代替 UI 隔离。

### Gameplay ownership

- Host 提供 ActiveSessionConfig 和权威提交验证。
- Client LocalCurrent 不应改变活动 Run。
- 结果消息携带 Amount，远端不重新查自己的配置。
- HP、机会和卡牌修改归属发起玩家。
- Screen 同步与 gameplay result 同步是两件事；只同步最终权威结果。

### Amount 协议

原版 `SerializableEnchantment.Amount` 旧网络宽度不足以支持 999；当前 Patch 对称写读 16 bit。ProtocolVersion=2 只用于日志/诊断。把 protocol 拼入 Gameplay Mod identity 会造成 Stable 握手时序差异，已废弃；不同 Mod 版本由原版 manifest 校验阻止混联。

## 12. Rest 与 Ancient

### Rest

- 入口由 `RestSiteOption.Generate` 注入并防重复。
- NoValidCard 保留灰色可 hover 按钮，按下立即返回并显示本地化错误提示。
- 成功回血是独立 `CreatureCmd.Heal`，绝不调用完整 Rest/Sleep。
- 原版/其他 Mod 新 Rest 选项可能影响布局，需实机检查。

### Ancient

- Side button 挂在 `NAncientEventLayout`，不替换原选项。
- 状态每次点击前重新计算，不能只信缓存字段。
- 入场 Position/Alpha tween 与 hover Scale tween 独立；动画期间允许输入。
- AlreadyUsed/NoValidCard 灰色但保留 hover，点击不打开 Screen。
- 新 Ancient/event layout 和多人重进需重新验证。

## 13. UI 生命周期

- 暂停/设置或进入选牌层不销毁 EnchantScreen；保持 Book、选卡、候选和状态。
- 空候选槽不接收 hover；子图标/文本 `MouseFilter` 不遮挡父按钮。
- 选牌点击即完成，不增加自定义二次确认；候选确认使用独立按钮。
- 入场、hover、press tween 不共用会 Kill 彼此的字段。
- 彩色描述必须使用原版可解析控件/链，不能删除标签或手拼 BBCode 颜色。

## 14. 文本规范

- zhs/eng 是最低完成标准。
- 数值、原版动作、MC 特殊关键词分别使用原版约定颜色。
- “附魔”已确定为紫色系统关键词。
- 不修改 Label Modulate 模拟关键词颜色。
- 不在 C# 硬编码玩家可见“附魔/升级/牌组”等文案。

## 15. Git 与发布

- 不自动 commit/push/tag。
- 发布前检查 `git status --short`、diff、未跟踪文件、临时日志/备份/测试产物。
- `git diff --check` 是文档和代码修改的最低检查。
- ExportRelease/PCK 不应包含源码、obj/bin、日志、Git、反编译源码或 API 快照。
- Loader 的 variant/binding/model/type discovery 错误日志属于正式诊断，不应一概删除。
- 根目录 `on README.md MCEnchantingTable.Content.csproj` 是已跟踪的旧 diff 文本，不属于构建系统；后续清理需单独授权。

## 16. 历史踩坑与已废弃方案

- 旧 Phase 文档曾将 Rest/Ancient 描述为仅入口骨架；完整附魔链已实现。
- 旧 Ancient/Rest key 含 `TotalFloor`，跨 SL 不稳定，已移除。
- 强制保存解决机会回滚会破坏房间 SL 语义，已移除。
- 所有 Peer 打开 EnchantScreen 是同步 Option callback 误用，已改为 local chooser/remote waiter。
- gameplay identity 注入 `-protocol2` 会造成 ModMismatch，已删除。
- 密集表格/小 SpinBox 设置 UI 已由折叠纵向原生风格替代。
- 旧“Phase 4/5/6”只是历史路线，不代表已承诺版本；未来工作以 `PROJECT_STATUS.md` 为准。

## 17. 迁移前计划（历史）

新 Stable v0.111.1 / Beta v0.114 已有反编译资源，但尚未成为构建基线。Beta v0.113.1 保留用于直接差异审计；当前 Steam 安装只有 Beta v0.114，Stable 实机需切回 public 或使用隔离安装。更新时顺序应为：

1. 修正 HostVersionDetector 和引用路径；
2. 静态核对所有 Harmony 目标、消息序列化和模型 API；
3. 核对 BaseLib 版本；
4. 同一包分别启动两版本；
5. 依次验证设置、核心单人、Save/SL、多人和新版内容；
6. 最后才进入第三方附魔兼容开发。

不要把技术 API 兼容等同于玩法兼容。新版 Fool/Blitz/Dread、变形/特殊费用和改变过的原版附魔需要定向测试，尚待用户决定的玩法规则不得擅自实现。

## 18. Beta v0.114 初步审计记录

本节记录 2026-11-25 的只读证据，不表示已经适配或验证。

### 资源证据

- `Game_Resources/StS2_Decompiled_Beta_v0.114/` 含完整 `src/`、Godot 工程和 `.godot/mono/temp/bin/Debug/`；统计为 3907 个 C#、791 个 JSON、1060 个 TSCN、21 个 Debug 依赖文件。
- v0.114 `sts2.dll` 与 v0.113.1 大小和 SHA-256 均不同；编译时不得混用。目录内没有独立 `release_info.json`，因此版本号依据是用户提供来源与目录快照；当前安装的 `release_info.json` 另行确认 v0.114.0。
- v0.113.1 仍完整保留，可做逐文件比较。

### 直接 Patch/API 结果

- 文件哈希未变：`RestSiteOption`、`NEventLayout`、`NAncientEventLayout`、`NRewardButton`、`NDeckCardSelectScreen`、`SerializableEnchantment`、`ModelDb`、`MessageTypes`、`ReflectionHelper`、`StartRunLobby`、`RunState`。这降低了静态目标漂移风险，但不替代 Harmony 应用日志和实机测试。
- 签名保持：`RunManager.SetUpSavedSingleplayer/SetUpSavedMultiplayer`、`SaveManager.SaveRun(AbstractRoom?, bool)`、`CardCmd.Enchant(EnchantmentModel, CardModel, decimal)`、`CreatureCmd.Heal(Creature, decimal, bool)`。
- `RunManager` 文件发生变化：进入幕时先执行 `Hook.BeforeActEntered(State)`，`ActEntered` 的触发分支也调整。幕末余数补偿、Blitz/Dread 和保存时机必须回归。
- `SaveManager` 增加云同步/配置相关逻辑；`SaveRun` 签名未变。保存、Continue、立即 SL 与正常推进仍须实机确认。
- `NSettingsTabManager.Enable/Disable` 调用 Hotkey manager 时新增 owner 参数。项目不直接调用这些方法，但 BaseLib 3.4.5 设置集成可能受间接影响。

### 内容/玩法变化

- 22 个原版附魔目录中仅 `Clone.cs` 发生变化：它现在在 `TryModifyRestSiteOptions` 中为持有者加入原版 `CloneRestSiteOption`。MC 附魔仍使用 `CardCmd.Enchant`，理论上应被原版识别；需要测试与 MC 火堆入口共存、Clone 卡移除、保存和多人 ownership。
- 卡牌文件新增 `Optimism.cs`，`RapidShot.cs` 被 `TwinShot.cs` 取代，同时多张牌和伤害管线发生变化。现有安全规则不能据此直接判定兼容；需按目标、费用、Block、Exhaust、重放和转换机制筛选定向组合。
- `CardCmd.RemoveAllUpgrades` 明确保留 enchantments/conditions，属于正常机制支持点；转换/替换是否保留附魔仍是独立待确认设计。
- 双 Boss 地图的两个节点都标为 `MapPointType.Boss`；当前 `CombatBookRewardCalculator` 对每个合格 `RoomType.Boss` 都发 Boss 书并在首次消费余数。因此 Dread/双 Boss 的奖励次数和余数时机不是 API 故障，而是必须由用户决定并实机验证的玩法规则。

### 分类

- **已确认变化**：RunManager 幕进入时序、SaveManager 周边、Clone Rest 注入、设置 Hotkey API、伤害/卡牌内容。
- **已确认不兼容**：本轮静态审计尚未发现；项目尚未改指 v0.114，不能由此声称兼容。
- **潜在风险**：Loader 识别、BaseLib 3.4.5、幕末/双 Boss、Clone/MC Rest 共存、设置输入、伤害型附魔、安全筛选、保存与多人。
- **需要构建**：双 Content 编译、Harmony 目标解析、BaseLib 类型注册、PCK 导出。
- **需要实机**：Beta 启动、设置、奖励、Rest/Ancient、Clone、Save/SL、多人 Amount/配置；Stable 在切回 public 后执行同矩阵。

## 新版迁移实现记录

Loader 通过 ReleaseInfoManager 的发布版本精确匹配 v0.111.1 与 v0.114.0，未知版本停止加载。Stable/Beta 的游戏、Harmony 与 GodotSharp 引用各自来自同一快照，Loader 使用 Stable 快照。保留 BaseLib NuGet 3.4.5。参考源码 v3.4.8 的 CustomMessagePatches 中 client、host 的目标选择器均指向 NetHostGameService 构造函数，调用 Workshop v3.4.8 程序集的两个 TargetMethod 也均解析为 NetHostGameService，实机 Patch 和消息影响待验证。该 Workshop 包已包含 Helper DLL 与独立 manifest。Steam v0.114.0 的 sts2.dll 与 Beta 快照 SHA-256 不同，两套 Beta 引用均通过构建。已在 Steam 程序集 IL 中确认 Serialize/Deserialize 各有一处 8-bit 宽度调用。

Beta v0.114 的 SerializableEnchantment 源码仍对称使用 8-bit Amount，现有 16-bit 补丁保留。Beta CardModel 分别计算 energyToSpend 与 starsToSpend，Slither 和 SlumberingEssence 调整 EnergyCost，溢出能量仍可能走原版辉星替付 Hook。Star-X 与固定能量可独立表示，但仍需验证付款、重放与同步，本轮保留筛选规则。

待实机回归：双版本 Loader、设置输入及译文、火堆/Ancient（含极速每幕初始坐标）、事件战斗、Clone/Wuppy 共存、Fool 的目标与费用组合、Dread 两 Boss 间 Save/Continue、Host/Client 配置不同及重连、Amount 1/255/256/999 和 GOOPY 增长。

### Beta v0.111 → v0.113.1 累计补查

v0.111 是 v0.1.5 实际发布基线。v0.113.1 只作源码对照；已有的 v0.113.1 → v0.114.0 增量审计见第18节。累计段中，GameMode、RunState、StartRunLobby 和 NGame 引入独立自定义标记及新版启动参数，当前实现已将遗物注入移到 CreateForNewRun 返回后。StartRunLobby、NetHostGameService 还改变了房主握手后、房间建成前的加入路径，应测试客户端早加入后能否使用 Host 配置与正确生成遗物。

RunManager 新增起始遗物完成阶段与 Blitz 地图恢复分支。目标 NGame 在新局中调用 FinalizeStartingRelics，目标 CombatManager 先执行 AfterCombatVictory 再保存房间，支持现有遗物奖励与房间保存链。需实测 v0.1.5 保存档继续、旧自定义局、极速初始 Ancient 和双 Boss 之间重连。ModelDb 增加缓存清理与 RunModel，目标版仍保留 Init。ReflectionHelper、MessageTypes、两个选项同步器及 SerializableEnchantment 在累计段抽查中文件哈希相同。目标版的 _dialogue、_iconContainer、_obtainedTween 和选牌 OnCardClicked 等反射目标仍存在。RestSiteOption 新增禁用描述分支，MC 选项已有对应覆盖。

本次定向核查未发现需要立即补改的 API 缺口。早加入、旧存档迁移、注册生命周期和新模式奖励仍需实机验证。

设置页术语和缩进由 UNIFIED_SETTINGS_V2.md 统一维护。本次将同名附魔重复权重移入附魔生成，嵌套栏目的 BaseLib 组件按层统一缩进，普通与极速使用同一组掉落数量标签。实机需复核不同 UI 缩放下的折叠动画、长文本及右侧控件对齐。

### 火堆单行布局兼容（第一阶段）

AdaptiveRestSiteLayout 在核心 PatchAll 和 Amount 校验后独立注册 NRestSiteRoom.UpdateRestSiteOptions Postfix。仅接管已确认的居中 HBoxContainer，保留原按钮直接父节点、顺序、Option 引用和焦点链。排序及视口变化合并延后测量；离树解绑。以原始间距、缩放和轴心为基线，外部接管时停止并只恢复仍持有的属性。

优先保留原版，再压缩间距，最后对整个容器等比缩放。初始测试值为间距 26、每侧安全边距 24、Hover 单侧预留按钮宽度的 5%、缩放下限 0.75。视口和场景变换用于统一坐标，参数待实机调校。极端单行溢出保留安全压缩并每房间报告一次。换行、滚动和分页在验证原版动画、命中及多人索引后另议。官方修复后可删除独立模块、注册、视觉配置、设置入口和文案；无协议或存档迁移。
