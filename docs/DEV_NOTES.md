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

### 离线 Amount 提取原型

本地忽略目录 artifacts/research/amount 含 Extract.ps1、Verify.ps1 和性能记录。原型用 PE 元数据枚举方法，不加载或执行第三方程序集。无私有方法名匹配，识别有限数组构造和简单条件随机规则。真实样本提取了 EnchantedOfferings 29 条池记录与 MoreEnchantStandalone 一条未绑定模型的范围规则。池中两个委托仅标记待解；没有把证据标成可生成。

测试覆盖内容、宿主、来源身份、依赖、输入模型集合、预算及损坏缓存的失效。正式方案需在模型与网络注册完成后按已加载来源分析，限定方法数、IL 和总工作预算，缓存与玩家偏好分开；不让本机耗时决定多人候选集合。启动分析仅作诊断候选，须经目标宿主测量和双端验证后决定是否启用。此原型未接入正式工程、候选或存档。

### 发行包扩展验证

离线提取器增加了带 IL 指令边界校验的泛型固定 decimal 调用、简单 Attack 池条件，以及每程序集累计 IL 字节预算。Verify-Releases.ps1 对发行清单中 16 个不同 SHA-256 的 Content DLL 做完整性核对并重复运行，保存 release-evidence.json 和 release-performance.csv。新增证据为 Heavy 和 Loyal 的固定 1；EnchantedOfferings 两条 Attack 过滤仅确认是源池谓词；MoreEnchantStandalone 范围仍未绑定具体模型；UniversalSpiral 继承链和 YuWanCard 包装函数外层参数仍待解析。全部结论为离线证据，不能授予候选资格。

空缓存批次中位 1306.34 ms、最大 1830.85 ms，全部命中中位 84.52 ms、最大 88.33 ms。原型留在 Git 忽略目录。正式迁移应将验证过的规则及测试夹具迁入受版本控制、与游戏项目独立的目录，并用显式清单保证不会误编入 Content。参考 DLL 与本地缓存保持独立。

#### 发行 DLL 的有限跨方法追踪

独立离线研究位于 `artifacts/research/amount/flow`。`Trace.ps1` 使用 Mono.Cecil 0.11.6 读取 IL，并保留原有 PEReader 提取器作为基线。`Verify-Flow.ps1` 校验 16 份发行样本，`flow-evidence.json` 记录每份 DLL 的模型、方法、指令偏移和未知来源。工具未加入正式工程。

HextechRunes 三个变体均恢复 `UniversalSpiral = 1`，证据为闭合泛型类型、异步状态机的模型字段及常量属性。MoreEnchantStandalone 两份正式版本各恢复四个显式 Type 的特殊入口；较旧未确认样本仅恢复 BellCurse。条件规则为 ShowAmount 真时等概率取整数 1–3，否则取 1。普通奖励选池仍缺少完整的集合来源证明；YuWanCard 的选项对象与外层回调仍未自动关联。参数证据保留为离线研究，特殊初始化、安全准入和实机兼容状态需独立验证。

#### 模型自身行为研究

v0.1.7 的离线研究优先检查模型的 Amount 依赖和标准应用条件。既有 PEReader 和 Mono.Cecil 获取入口提取保留为原生参数证据。维持 Plan B，本阶段不提供公共 API、SDK、兼容 API Mod 或作者接入文档。

本地研究目录 `artifacts/research/amount/flow` 中，`Behavior.ps1` 对 16 份已核验 Content DLL 输出逐版本 IL 证据，`Summarize-Behavior.ps1` 导出逐模型 CSV，`Verify-Behavior.ps1` 核对合成模型和预算拒绝。初次扫描约 27.57 秒，独立复跑约 27.95 秒。以完整类型名去重的 121 个模型中，9 个观察到效果路径读取 Amount，1 个观察到文本补丁读取且未发现效果路径读取，111 个没有观察到上述读取。部分版本之间存在差异。无读取命中只描述扫描范围，不能用来赋予候选资格。原生参数自动关联仍为 15/121。

优先用已知的原生 Amount 对照 Heavy、UniversalSpiral 和 EnchantedOfferings 固定模型进行隔离测试。Stable 和 Beta 的原版应用链都会设置 Amount，并在首次应用和读档执行 ModifyCard；序列化保存实际 Amount，叠加也能改变它。固定战斗效果不构成 0 与 1 的完整语义等价。带 SavedProperty、自身状态或拾取钩子的模型应分别核查初始化、恢复及发生时机。本轮未决定通用参数，未为任何模型增加实机准入记录。

#### 固定效果隔离验证与准入契约草案

本地 `artifacts/research/amount/isolation` 的独立 .NET 9 程序使用指定游戏快照。Stable 和 Beta 分进程运行，仅注册白名单模型，使用独立可变卡牌，不运行游戏入口。Beta 另以双 SHA-256 锁定已审查的 HextechRunes 0.10.3 Content 与宿主快照。离线结果为 `Stable_v0.111.1.json`、`Beta_v0.114.json`；`Build-BatchPlan.ps1` 生成 278 条逐版本计划，未审核模型只记录证据和阻塞。

原版 Imbued 与 Sharp 在双版本均通过 Amount 0/1 的标准应用、可变附魔和卡牌对象复制。Sharp 伤害修正分别为 0/1。Beta UniversalSpiral 同样通过，重放计数在相同输入下均从 1 变为 2。它的 DisplayAmount 分别为 0/1，ShowAmount 均为 false。上述样本的标准同类叠加均被 CanEnchant 拒绝。原版 SerializableEnchantment DTO 的 JSON 往返保留 0/1，Equals 区分它们。完整卡牌持久化依赖 ModelIdSerializationCache，初始化进入 Godot 原生日志时独立 Stable 进程发生 0xC0000005。战斗作用域复制也缺少 CardScope。需在隔离真实宿主验证预览、整场战斗、作用域复制、读档及补丁组合。

契约草案优先保留已证实的原生参数和条件。按已运行的宿主版本、模型身份、来源及依赖判断证据是否适用。自动检查模型已注册且为具体类型、目标卡满足 CanEnchant 与现有安全规则，并在独立可变实例走标准生命周期。对缺少原生参数者，仅在效果、显示、恢复、叠加和当前外部补丁组合均有适用证据时评估统一值。缺少宿主证据、外部状态或有拾取依赖时记录原因。暂不确认统一 Amount 或扩大正式准入。

真实宿主下一阶段需单独授权。为对应版本准备独立安装及隔离的操作系统用户数据目录，禁用云同步，校验实际 Godot user://、模组根目录及存档路径均指向测试位置再启动。只将白名单测试工具、匹配发行包及必要依赖放入测试安装。用新测试 Run 核对日志、预览、战斗、复制、保存恢复，最后由用户决定保留或移除测试目录。生产 Steam 安装、订阅缓存和玩家存档不用于测试。

#### Beta 隔离游戏宿主验证

临时工具位于本地忽略目录 `artifacts/research/amount/host`。复制 Beta v0.114.0（a7b9a9c0、Build 26909018）到独立目录，逐进程指定 APPDATA、LOCALAPPDATA、临时目录和日志，先以仅输出 Godot 路径的脚本验证，再以 force-steam=off 启动。日志与探针确认 Steam 未初始化，只有隔离目录内的 HextechRunes 0.10.3 和 MCIsolationProbe 加载。索引发行副本缺少变体标记，从 DLL 哈希匹配的本地 Workshop 包只读补齐到隔离目录。

UniversalSpiral（ENCHANTMENT.UNIVERSAL_SPIRAL，原生 Amount 1）的 0/1 均通过 ModelDb、CanEnchant、原版应用、本地化动态说明、额外重放计数、作用域复制、卡牌文件恢复和生成房间后的测试 Run 文件恢复。同类叠加均由 CanEnchant 拒绝。Imbued 为固定效果对照，Sharp 的伤害加成和说明区分 0/1。UniversalSpiral 的隐藏 DisplayAmount 与存盘原值差异未影响已测项目。实际打牌动作、候选 UI、菜单 Continue、多人和其他补丁组合仍待验证；目前不确认统一 Amount 或扩大正式准入。

本机只有完整 Beta 安装；Stable v0.111.1 资源是反编译快照，YuWanCard 待完整 Stable 环境。MoreEnchantStandalone 现有包与标签未给出可确认的宿主版本，暂不加载。正式游戏配置、Mod、Steam 云存档及项目功能代码未修改。

#### 第三方发行宿主排查与自动出牌验证

MoreEnchantStandalone v0.12.2（afb0f37，包内 manifest 0.12.1）和 v0.12.3.1（ba837e0）在两个独立 Beta v0.114.0 会话各注册 103 个 ModelId，和各自静态类型清单完全一致。两者的 Entry.Init 均因 CardFactoryMerchantMoreEnchantPatchCardType 的三参数 CreateForMerchant 目标不存在而失败。Stable v0.111.1 快照仍有这个重载，适合作为下一候选，但原始编译宿主及 Stable 运行结果未确认。注册成功不代表 Mod 完成初始化，本轮不对这些模型进行正常兼容批测。重放脚本和逐包日志在本地忽略目录 artifacts/research/amount/host。

Stable v0.111.1 对应 Windows depot 2868841、manifest 5729339753299691508、Build 26655341。本地仅有 depot manifest 缓存和反编译快照。Steam 控制台可用 download_depot 2868840 2868841 5729339753299691508 下载到独立 depot 目录，确保不把文件覆盖到正式 Beta 安装。需要有游戏许可的 Steam 登录态。EnchantedOfferings v0.0.7 有 v0.110.1 源码证据，Heavy 0.0.2 确切宿主未证实。

Beta 战斗脚本在隔离 HextechRunes 配置关闭 Mayhem 选符文玩法后，进入 SlimesWeak 测试战斗，调用真实 CardCmd.AutoPlay 并核对目标生命和玩家格挡。UniversalSpiral 的 0/1 均造成 12 点，Sharp 分别造成 6/7 点，原版 Defend 获得 5 格挡。完整 Mod 仍加载，Mayhem 打开组合在自动进战斗前等待选择关口，仍需另测。探针覆盖实际出牌、重放伤害与格挡对照；状态、费用、牌堆调度及联机断言尚未复用到当前样本。新增第三方完整准入仍为 0。

#### Stable v0.111.1 隔离验证

从当前 Steam public 安装只读复制到各自的隔离目录。宿主为 cc1f9462、Build 26655341，sts2.dll SHA-256 为 3FB1FA1BF0249087B706A5D0F062A60579E2F5B08DF4EE477DDD6F2607F654D5。Godot 路径经预检，Steam 未初始化。此前 Beta 测试环境保留。

MoreEnchantStandalone 两包均注册 103 个唯一 ModelId，与各自静态清单一致。v0.12.2 在 Stable 的 CurseEndTurnPenaltyHookPatch 因 Hook.BeforeTurnEnd 目标缺失而失败。v0.12.3.1 的 MoreEnchantSettingsStore.Get 尝试访问真实 Windows Roaming 目录，被权限边界拒绝。进程 APPDATA 隔离不覆盖 Windows Known Folder API；该包需要隔离用户或虚拟机，现有启动脚本禁止以当前方式重跑。未在部分初始化状态执行这两包的模型。

YuWanCard v0.5.13 正常选中 0.111.1 Content。六个模型的 0/1 均通过应用、作用域复制、卡牌文件恢复及同一测试 Run 内的文件恢复。MytesNormal 实战中，ArthropodKiller 对 10 格挡目标两组均造成 6 点生命损失并保留格挡，SweepingBlade 均溅射 3 点，Venomous 均施加 3 层中毒。Loyal 在真实战斗中由探针直接触发原生回合开始钩子，0/1 分别获得 0/5 格挡；Snake 生成 0/1 张，Bite 施加 0/7 层。全部六个模型仍沿用原生 Amount 1。前三者战斗效果及动态描述在已测场景等价，但 ShowAmount 为真，候选 UI 仍待核对。后续仍需标准菜单 Continue、多人、其他补丁组合和额外场景验证。本轮不变更正式准入规则。

#### MoreEnchantStandalone 的 Windows 用户隔离阻塞

v0.12.3.1 的标签源码顺序为 Harmony.PatchAll、Godot 脚本注册、RitsuLib 兼容探测、MoreEnchantSettingsStore.Get。上一轮 Stable 日志已到达 Get，因此当前路径阻塞发生在 PatchAll 返回之后。该标签已迁移为 BeforeSideTurnEnd(ICombatState, CombatSide, IEnumerable<Creature>)，与 Stable 对照吻合；Beta 仍有独立的商店重载阻塞。发行说明只记录图标修复，不声明原始宿主。Stable 优先复验，2026-07-25 的 public-beta Windows manifest 2023974840531822935 仅作为必要时的历史调查线索。

本机报告 Windows 家庭中文版 EditionID CoreCountrySpecific，当前进程非管理员，未发现 Windows Sandbox 或已装虚拟机工具。不尝试绕过系统组件限制。最低成本路径是由用户授权新增独立 Windows 标准本地测试账号，首次交互登录生成独立用户配置，复用现有 Stable 隔离文件。游戏以 force-steam=off 启动，先核对 Known Folder、Godot user://、执行路径及 Steam 状态，只允许测试目录写入。研究目录 stable/Test-LocalProfile.ps1 提供只读账户与路径检查，已验证拒绝当前正式账号。新账号和独立会话尚未授权创建，未执行新的 MoreEnchant 模型。本轮新增实测 0 个，保留此前 7 个模型验证记录。

#### 模型自主默认参数（v0.1.7 研究）

通过模型 IL 识别标准 OnEnchant 中 Amount <= 0 时写入正整数的确定性默认规则。More Enchantments 0.4.14 的 65 个命中均为固定常量，其中 60 个方法只做条件赋值。另有 5 个继续修改卡牌费用或关键词。自主初始化只提供参数证据，模型仍需满足标准单附魔链和兼容准入条件。保留原生输入与预期生效值两个概念。

Stable v0.111.1 隔离使用标准 CardCmd.Enchant 完成 12 个模型、24 次输入的应用和复制，卡牌与 Run JSON 恢复均保留生效值。两次同种子独立战斗按相同动作序列重放，12 个模型的输入 0 与显式默认值在记录指标上相同。Lightweight 还执行费用修改，保留为单独生命周期验证样本。原始共用战斗的逐对结果受回合状态污染，仅作为诊断。未调用 MoreEnchantStack.Apply，未验证菜单 Continue、第三方补丁组合或多人一致性。

当前 CreateDisplayModel 只对可变附魔赋值并调用 RecalculateValues；12 个模型输入 0 的显示模型 Amount 仍为 0，动态描述恰好与实际一致。候选应独立保存原生输入和预计生效值。纯规则允许在临时展示模型投影预计值，正式应用仍用原生输入，并核对实际生效值。卡牌相关初始化和副作用不明时才另做隔离验证；无安全预览的模型暂缓。活动目录一致性应覆盖模型、参数规则、宿主与补丁组合，多人仍待实测。正式工程本轮未改动。

#### v0.1.7 第一阶段内部证据目录

正式 Content 在 OneTimeInitialization.ExecuteEssential 后读取实际 ModelDb.All，通过游戏的 AssemblyInfo 区分原版默认池、其他原版、第三方和未关联模型。目录记录完整 ModelId、类型、程序集、Mod ID、版本及可用的 Workshop ID。证据读取只用 .NET System.Reflection.Metadata/PEReader，不调用第三方获取入口、getter 或初始化方法。此阶段目录没有候选系统消费者。所有第三方证据保持等待验证或显式不支持。

参数证据支持直接泛型 CardCmd.Enchant 的固定值、多个调用值和直接整数 RNG 区间，也读取受限结构的固定附魔池。固定池委托条件未解释，原生调用证据保留部分或歧义标记。模型 OnEnchant 的已验证条件赋值模式区分输入 0 和预计生效值，额外指令标为部分证据。固定效果分类记录未观察到效果路径读取和待验证值 1。跨程序集调用、运行时补丁、多层包装、复杂条件和初始化仍保留不确定性。

缓存写入独立 user://MCEnchantingTable/analysis-cache。键包含宿主与已加载程序集内容哈希、可唯一匹配的直接依赖哈希、注册模型集合、规则版本及预算。关联不足时只读分析。损坏或模型集合不匹配时重新分析。程序集级超限结果不写入缓存，模型级超限保留不完整诊断。限制为 24 个待分析程序集，每程序集 15000 个方法、1500000 字节 IL、2048 个模型，每模型 512 个方法状态和 4 层追踪深度。缓存记录最多保留 32 份。

独立测试用 Stable 和 Beta 的程序集引用分别编译并通过。Boninall 81 个类型扫描复现 65 个规则、60 个纯分支和 12 个既有实测默认值描述，19 个模型带追踪上限诊断。YuWanCard 6 个模型无自主默认命中，Loyal、Heavy 的直接固定值以及 EnchantedOfferings 部分固定池证据通过。测试还验证了真实 ModelDb 与合成来源映射、顺序、预算和缓存恢复。实机启动钩子、多人与预览投影未在本阶段验证。独立测试用法见 tests/ThirdPartyEnchantments/README.md。

只读 MSBuild 编译清单检查确认正式 Content 纳入五个新库文件，本轮独立测试源码与生成物均不进入其 Compile 清单。旧 artifacts/research 中 17 个临时 C# 文件仍被现有正式工程通配规则纳入，需在下一次正式构建前隔离或排除。此次未修改正式工程文件，未构建发行包。

#### v0.1.7 第二阶段准入与附魔应用

Content 的 Compile 项限定为 MCEnchantingTableCode，Loader 限定为 Loader。Stable 和 Beta 各评估出 56 个 Content 源文件，Loader 为 8 个。研究和独立测试都在正式编译范围之外。

ThirdPartyCandidate 将参数证据、模型级准入与实际卡牌适用性分开。固定、离散及范围原生参数、自主默认值和固定效果暂定值共用同一入口。只有匹配模型身份、规则版本、参数和值域条件的独立验证记录才可通过已验证准入。隔离验证记录还限定到具体 Card ModelId。目录和缓存不提供验证记录。展示投影使用独立的可变附魔实例和预计生效值，跳过 OnEnchant。CardCmd.Enchant 使用冻结的原生输入，检查实际附着的模型、目标和生效值。异常或不匹配会返回失败，卡牌可能已经改变。真实候选系统接入前需要处理这个失败边界。

Stable v0.111.1 实际发现 More Enchantments v0.4.14 的 81 个模型，其中 65 个有自主默认规则。11 个纯默认模型通过隔离准入，FirstStrike、Tempered、Thunderclap 的输入 0 分别生效为 4、5、8。四个固定效果模型通过参数 1 的组合验证。Lightweight 因费用预览未验证继续暂停。其余 53 个自主默认模型本轮未进入动态准入。Stable 的 YuWanCard 注册了六个模型，其中 ArthropodKiller、SweepingBlade、Venomous 使用 1 通过。Loyal 有原生 1 的证据但行为分析未完成，Bite 与 Snake 未取得当前正式分析器可用的参数规则。Beta v0.114.0 注册并验证 UniversalSpiral，当前正式分析走固定效果路径，既有离线证据亦支持 1。19 个隔离组合都核对了数字标签、动态说明、费用、关键词、目标类型、复制和卡牌文件恢复。此前战斗与 Run 恢复作为既有证据保留；本轮未复测完整 Run、菜单继续、第三方补丁组合或联机。

隔离无第三方附魔 Mod 的 Stable 启动获得 22 个默认池模型和 2 个其他原版模型。More Enchantments 首次分析约 181 ms，缓存命中约 100 ms，损坏后重建约 162 ms。Beta 和 YuWanCard 也观测到命中。耗时为目录构建日志。缓存键包含宿主和目标程序集指纹、相关已加载依赖指纹或未加载标记、注册集合及分析规则版本。

开发验证结果留在 artifacts/phase2，包括 Run-Phase2.ps1、Probe.cs、各宿主的日志与 JSON。本轮未连接正式随机生成。后续接入需明确验证记录传播与适用卡牌范围，打通 EnchantOptionSlot、EnchantController 和 Host 冻结目录的接口，并验证异常处理和多人重现。

#### v0.1.7 第三阶段自动准入与候选调用

ThirdPartyPool 按来源已加载、完整 ModelId、程序集身份和 MVID、IL 证据及参数规则建立会话快照。自动准入不读取隔离测试的模型白名单或验证记录。纯 OnEnchant 默认赋值可以使用 0 和预计生效值。明确参数规则优先，当前调用点仅部分验证、歧义或有未解必要条件时暂停。缺少原生参数的固定效果路径只接收生命周期、显示及效果依赖均符合窄契约的模型。分析保留未解析调用和状态的诊断。遇到特殊初始化、未知依赖、额外保存状态或预算不足时继续暂停。

内部测试会话显式启用后，先使用原版 RNG 确定槽位等级，再按实际位置判断第三方池。概率每本书增 4 个百分点，15 本封顶，按已成功生成的条数减半。先按完整 ModelId 均匀抽取，再确定参数，已选第三方模型不重复。空池、0 概率及被屏蔽的位置不推进来源 RNG。会话固定目录和配置，启用测试以外沿用现有候选路径。第三方位置不参与原版 I–IV 等级显示。普通多人、新旧普通 Run 均未开放。内部设置保留独立来源和 ModelId 位置掩码，阶段四再接正式读写、默认恢复与界面。

Stable v0.111.1 的 More Enchantments 注册 81 个模型、识别 65 个自主默认规则，其中 Guarded 和 Spark 两个自动准入。探针在真实 EnchantScreen 控件中生成混合候选、重复展示并调用确认。Guarded 与 Spark 的显示和实际生效分别为 2、3，实际输入为 0，成功仅调用一次提交回调。机会预检不通过时卡牌未变且未提交，随后仍可确认。人为模拟应用后提交失败时，卡牌已经附魔，当前 Session 被停止，重复确认没有再次调用提交。这项测试使用独立提交回调，正常游戏的机会与持久化事务语义仍需另测。阶段二的 YuWanCard 三个模型与 Beta UniversalSpiral 继续作为已验证样本，但本轮自动规则未准入它们。无第三方附魔 Mod 的 Stable 上，空目录和原版路径在同种子下候选快照及下一次 RNG 值相同。

第五阶段需确定 Host 冻结目录及端间验证、活动配置持久化、旧 Run 迁移、重连与真正机会提交后失败的处理。第三阶段的摘要基于宿主模块、来源身份、规则与配置快照，供开发比对，当前不写入正式消息或存档。探针和运行器位于本地忽略目录 artifacts/phase3，真实宿主记录位于 artifacts/phase2/host-*/phase3-warm.json。

#### v0.1.7 第三阶段补充验证

对三个隔离宿主实际注册的 88 个模型导出逐模型诊断。原规则把全模型扫描中的未知调用和遍历超限作为全局阻塞。More Enchantments 的 79 个旧拒绝中，首个阻塞为外部行为 51、遍历未完成 19、额外初始化或保存状态 9。原因可叠加，原先首个错误掩盖了后续问题。

分析新增独立生命周期遍历，从构造、附加、展示、克隆、适用性以及其他未明确归类的宿主覆盖开始。已确认仅在附加后调用的战斗钩子单独保留诊断；若生命周期调用到这些方法，仍沿调用边检查。该放宽仅用于已识别的纯自主默认值规则。继续暂停生命周期未解决、保存字段、额外初始化、未解析适用性和参数证据不足的词条。固定效果及原生参数路径保留原有证据要求。扫描缓存规则版本改为 10。

More Enchantments 的自动准入从 2 增至 35，都属于 60 个纯默认模型。35 个模型用 Strike 和 Defend 各测一次，63 个适用组合通过预计生效值、说明和可见数字、标准应用、卡牌状态、复制与卡牌文件恢复。7 个组合被适用性过滤。Tempered 和 Despondent 通过真实候选控件和确认入口；Guarded 用于模拟应用后提交失败并确认会话停止。YuWanCard 和 HextechRunes 的原隔离组合回归通过，当前自动资格仍为 0。19 个阶段二组合全部有复测证据，其中 Thunderclap 使用正式自动批测路径。当前 19 个模型中有 11 个自动准入。双版本独立测试各通过 77 项断言。

逐模型 CSV、原因统计及复现脚本在本地忽略路径 artifacts/phase3。记录把阶段二组合验证、自动资格和具体卡牌条件分列。保留对实际费用预览（Lightweight）、反射构造链（Fortress）、固定效果真值（YuWanCard、UniversalSpiral）等专项缺口的跟踪。以上验证限隔离环境；当前会话权限、正式多人、正式存档和设置界面均沿用上一阶段边界。

#### v0.1.7 第三阶段最终调用契约

自动准入对可靠参数使用标准附魔生命周期，并将普通战斗钩子的未解证据保留为诊断。适用性允许有界的本程序集只读辅助方法，以及宿主费用、动态变量键及未附魔卡牌的重放计数查询。当前卡类型和 CanEnchant 仍由原生接口在候选生成及实际应用时判断。拒绝写状态的适用性方法与未解的关键依赖。准入结果区分自动通过、通过但有诊断、卡牌不适用、证据不足和模型明确不受支持。

正式参数扫描新增两种有限的标准应用链识别。闭合泛型模型工厂、同一异步状态机字段和常量虚 getter 将 UniversalSpiral 对应到输入 1。带只读属性的类型选项、卡牌谓词和标准 CardCmd.Enchant 包装链将当前 YuWanCard 包的三个伤害附魔、Bite 和 Snake 对应到输入 2，将 Loyal 对应到 1。更早的 1 对照样本仍保留。原生调用链只记录证据并在候选时使用已确认参数，不执行第三方入口，不复用原获取流程及权重。未知参数继续暂缓。

SavedProperty 的 bool 和 int 可在已确认的参数路径上准入，条件包括同一私有实例字段的直接读写、未见模型实现之外的赋值入口、标准复制与解析关键链无已知阻塞。运行时将属性在独立测试卡上设置为非默认值，确认原版克隆和卡牌 JSON 恢复保留它。复杂字段、入口可能注入的值、额外初始化或依赖具体卡牌的未证实变量继续暂缓。缓存规则版本为 14。

Stable 的 More Enchantments 为 43/81，YuWanCard 为 5/6，Beta 的 HextechRunes 为 1/1，合计 49/88。通过 87 个卡牌组合的实际应用、展示、克隆和卡牌恢复，其中 15 个组合检查了非默认额外保存值。另有 11 个组合由卡牌适用性正确拒绝。19 个既有模型中 15 个自动通过。真实候选控件、失败保护、原版 RNG 对照通过。双版本独立测试各 88 项。本轮未把卡牌文件恢复作为完整 Run 或联机验证。

预览仍使用独立附魔展示实例，投影可确定的生效 Amount。CardCmd.Enchant 会调用 ModifyCard、FinalizeUpgradeInternal，并可能记录牌组附魔历史。复制卡牌本身不足以隔离拥有者、Run 和 Harmony 补丁。Lightweight 等会变更费用的模型继续暂缓，直到有可靠的费用投影及恢复契约。后续未进入设置阶段。使用共享隔离宿主，准入审计和复现记录见 artifacts/phase3/call-contract-audit.csv 和 Run-Contract.ps1。

#### v0.1.7 第三阶段收尾与隔离测试存储

共享宿主在一个锁内进行 Mod 暂存、主目录切换、运行、恢复和回收。正常运行只保留 Mod 版本与 SHA-256 清单、指向受保留发行档或内容哈希归档的来源、测试输出和会话数据。若 Mod 写入新的输出，验证副本后再回收暂存。异常会保留暂存现场。宿主恢复日志允许下次运行恢复一次未完成切换；发现无日志的备份须人工核实。现有阶段启动器支持 ReplayManifest 精确重建历史 Mod 布局。清理白名单、实际 D 盘释放记录及宿主数盘点见本地 artifacts/phase3/storage-cleanup-result.json 和 artifacts/Get-IsolatedHostInventory.ps1。

正式分析对两个宿主均已核对的战斗钩子按实例、返回值和参数签名判定，只改变生命周期分析根。构造、附加、预览、复制、恢复或适用性实际调用到这些方法时，仍检查该调用边。保留状态、原生条件、参数和预览约束。缓存证据版本 15。合成样本覆盖只在进入战斗后调用的未知钩子，以及被预览重算调用而仍需拒绝的钩子。

最终实际自动准入 64/88。More Enchantments 58/81，YuWanCard 5/6，HextechRunes 1/1。原 49 个没有回退。15 个新增来自 More Enchantments。Comet 的静态构造及 EchoingDiscount 的额外重算仍待确认。检查当前发行 DLL 的 1,710 个方法，未找到 CursedMight、Planned、ReboundToDrawTop 可复用的标准原生参数路径，维持现有状态。

Bite 原生输入 2 的展示、应用、初次复制及恢复均显示 14。将复制品 Amount 改为 3，变量仍为 14。将原附魔实例 Amount 改为 4，复制品变量随原实例变为 28。恢复实例的 Amount 改为 5 后正确显示 35。该行为直接证明复制后私有引用没有被重绑，本阶段不接入专用修补。正式多人和完整 Run 恢复仍留待后续阶段。逐模型数据在 artifacts/phase3/final-stage3-audit.csv，实机数据在 artifacts/shared-sessions/final-*，无需再复制完整游戏。

#### v0.1.7 第四阶段第三方设置

第三方设置由 UnifiedSettingsUi、ThirdPartyPreferences 及 GameplaySettings 的 ThirdPartyJson 组成。复用第三阶段目录与自动资格。仅隔离单人测试入口读取偏好快照。正式活动配置、同步及存档边界保持不变。独立测试验证稀疏默认、非法掩码回退、缺席 Mod 与模型覆盖往返、独立槽位、快照以及概率参数生效。隔离控件树验证和报告见本地 artifacts/shared-sessions/ui-*；测试本地化覆盖 PCK 只用于隔离宿主。

#### v0.1.7 第五阶段交叉兼容

火堆、先古之民与选牌界面通过 EnchantSession 查询候选资格。隔离模式使用同一会话的第三方池快照，按实际书本档位、启用配置和卡牌条件判断。资格查询不调用 RNG，也不保证第三方来源抽中。空结果按卡牌索引缓存，没有可确认选项时可返回，机会仍保留。同一会话重选同一张卡复用结果。普通 Run 仍沿用原版候选路径。

Stable 的 Pig 初始遗物与奇异的书共存，五种初始牌覆盖了原版和第三方候选应用、克隆及卡牌 JSON 恢复。Stable 与 Beta 的隔离资格矩阵及准入目录记录在本地 artifacts/shared-sessions/phase5-*。真实图形界面、完整奖励推进和两种自然附魔入口仍需独立验收。

第五阶段补充：来源概率只在两池同时合法时使用。已选 ModelId 在第三方后续槽位中排除，唯一第三方来源生成成功也推进衰减。原版筛选复用实际等级、Amount、有效权重及组合规则。固定及离散第三方模型在来源判定前检查展示，范围参数抽到后再检查展示，不为失败值重抽。

墨影 `ENCHANTMENT.INKY` 是目标条件回归。普通原生 `CanEnchant` 之外，MC 要求 `AnyEnemy` 或 `AllEnemies`。对原版和第三方卡一视同仁。回归应分别验证有敌方目标的标准应用和出牌、无目标卡被排除，以及其他合法候选仍可用。不能用应用成功替代战斗验证。

Stable 隔离战斗以受控活体敌人复测。原版打击与猪打击各自实际触发墨影 1 层虚弱、ADROIT 3 格挡，以及 ME_POISONED 输入 0 生效 2 层中毒。原版防御与猪防御均被墨影目标规则拒绝。记录见本地 artifacts/shared-sessions/phase5-source-*。本次探针通过标准接口启动游戏并进入战斗；图形界面、自然火堆和先古之民入口、奖励领取及机会恢复仍需完整验收。

第五阶段或完整回归验收加入克隆火堆专项矩阵，见 [PIT-027](KNOWN_PITFALLS.md#pit-027-克隆已附加但缺少火堆功能入口)。Stable 与 Beta 分别核对入口来源、去重、最后一张克隆牌移除、实际复制和机会消费。源码核查已完成，专项实机仍待验证。

第五阶段收尾隔离探针：Pig 的测试夹具使用普通战间隔 2、掉落 1、精英 2、Boss 3、开启余数补偿。调用胜利钩子、RewardsSet 生成和 Reward.SelectUnsynchronized 领取，观察奖励量 0/1/0/2/3/4，遗物计数 0→10，末 Boss 清空余数。此夹具直接推进地图历史并分发胜利钩子，实际战斗结束到奖励界面的完整操作仍需另测。

PIT-027 双版本探针从原版 RestSiteOption.Generate 枚举，再经 RestSiteSynchronizer.ChooseLocalOption 执行选项。无遗物无克隆牌时均为 0；无遗物有牌及遗物与牌共存时均只有一个入口。移除最后一张克隆牌后，Stable 仍有遗物入口，Beta 无入口。Stable 的猪打击和 Beta 的原版打击各完成一次实际复制，原版同步器清空剩余火堆选项。奇异的书状态不随克隆选择改变。记录见 artifacts/shared-sessions/phase5-closure-*。

Stable 图形复验用原版火堆同步器打开 MC 附魔，使用真实选牌界面选中猪防御，生成 Swift、ME_OVERDRAW、Glam 后确认溢抽。生命 65→73。截图和结构化数据见 artifacts/shared-sessions/phase5-closure-Stable-mixed-gui。探针驱动界面回调，先古之民、取消／失败自然路径及特殊卡牌生命周期仍待验。

第五阶段核心隔离复验：测试探针通过原版事件开发入口进入 Neow，使用游戏事件布局推进至末行，确认 MC 侧入口随事件生成。真实图形流程给猪防御应用 ME_LAST_STAND，候选还含 PERFECT_FIT 与 IMBUED。受伤状态确认成功后 65→65，机会变为已用，重复确认和再次打开未产生第二次附魔。对照的火堆流程给另一张猪防御应用 ME_OVERDRAW，65→73。两处均记录同一机会内换牌、返回、重进复用候选对象，以及选牌取消和返回后遗物、HP、目标卡未变。空候选通过在选牌与生成间注入无候选输入验证；提交前拒绝通过隔离回调注入。历史共享应用链的提交失败用例保留，持久化的事务语义仍待存档阶段。报告与截图位于 artifacts/shared-sessions/phase5-core-*。

### v0.1.7 第六阶段活动规则

RunEnchantmentRules 通过显式隔离入口限定新局创建作用域，以 RunState 弱引用键关联冻结数据。现有 Host GameplayJson 同步、加载、握手、卡牌实例及序列化协议保持原路径。CaptureAuthority 可作为后续 Host 构造入口，客户端未接入。规则摘要组合现有玩法指纹、宿主及模型模块身份、规则版本、稳定排序的有效模型槽位与参数规则，不包含文件路径、显示名或视觉配置。本阶段摘要用于本地比较，未接入握手。旧局不补建第三方目录，正式恢复及不一致拒绝待第七阶段。

第六阶段当前检查：双 Content 构建零警告和错误，两个宿主独立测试各 98 项。Stable 在局内关闭本地第三方总开关后，冻结目录仍驱动火堆与 Neow 混合候选，两处均确认第三方附魔。Beta 验证冻结快照保留及克隆。双宿主无第三方 RNG 对照通过，64 个 ModelId 与上一阶段一致。未执行双端联机或完整 Run 恢复，设置逐字段、重置、延迟注册及语言切换尚无完整隔离矩阵。记录见 artifacts/shared-sessions/phase6-*。

### 第七阶段前置审计

- 保留原版握手。Stable 的 HandshakeManager 比较游戏版本、Gameplay Mod 集合与 ModelIdSerializationCache 哈希，非玩法 Mod 差异只告警。该哈希校验序列化模型表，不能证明各端分析结果、参数规则或有效开关一致。复用这一套身份检查，在 MC 活动规则层再比较目录摘要。
- BookRulesMultiplayerPatch 已在 LobbyBeginRunMessage 末尾附带书本快照、GameplayJson 和指纹。现有 GameplayJson 仍按固定玩法模板解析，不能直接塞入 ThirdPartyJson。建议在获得批准后使用有界、版本化的活动规则载荷，包含 Host 第三方有效偏好、规则版本和摘要。新局各端按 Host 输入构建并比较，避免正常开局传输整个目录。若需要各端在开始前确认一致，必须安排可确认的权威预检或响应消息。仅在现有开局包尾追加字段不会自动获得预检确认或覆盖重连。先确定新局和恢复的失败回退，再选复用包尾还是独立消息；当前版本混连由既有 Gameplay Mod 版本检查处理。
- 候选结果仍复用当前选择者与远端等待链。第三方结果需要传达足以验证实际输入、生效值及冻结规则的身份；现有原版 Amount/MCLevel 字段不能直接假定足够。保留原版 ModelId 及牌组实例索引，同时验证目标实例并拒绝失配。
- 复用 StrangeBook.SessionGameplayConfigJson 的恢复时机。建议新增带 schema 和显式状态的 Run 快照，载体先评估 StrangeBook 的 SavedProperty 能否覆盖所有启用场景。保存 Host 冻结配置与有效规则记录及摘要，避免重新分析后把旧局替换为新规则。无标记的旧局保持原版路径；有标记但丢失或不一致时，阻止第三方活动局进入或恢复并报告具体原因。不能用本地偏好替换 Host 规则。已附魔卡本身缺模型时，还须在原版解析失败前查明缺项并阻止，不静默删除附魔或资源。
- 保存机会与候选输入的共同边界，复用稳定 encounter 和具体卡实例。若冻结输入及牌实例映射可完整还原，允许重建同一候选。难以保证时保存该机会已生成的候选纯数据，并保留空结果。切勿以读档为理由重新抽取。应用前复核机会、模型和牌实例；对提交失败优先评估预留后提交的顺序。应用或外部钩子已改变卡牌后不得自动重试，也不能假定恢复 Amount 就能回滚所有副作用。需定义禁止写入部分成功状态的处理和可恢复边界。
- 原版提供 StartENetHost 与 ENetClientConnectionInitializer。建议在共享宿主同一锁内固定 Mod 组合，每个进程分配独立 Godot user://、配置、存档与日志，关闭 Steam，用回环端口运行 Host/Client。先验证同一只读游戏目录支持并行进程和路径隔离，再执行同配置、偏好不同、摘要不一致、断线重连与存档回放。回环方案无需账号；若最终必须覆盖真实 Steam，则需独立登录和用户授权的环境。
- 待确认的设计决策包括载荷与确认时序、第三方缺失时严格拒绝的产品行为、快照载体、候选持久化方式和部分成功的处理策略。本轮只做审计，现有协议、握手及 Run 存档格式沿用原实现。

第六阶段收尾：Stable、Beta 隔离探针逐个修改第三方开关、概率、上限、衰减、来源、单模型和位置。每项本地 JSON 往返成功，当前 Run 摘要保持不变；有效规则变化反映于重新构造的摘要。以空 JSON 读取默认值亦未改变活动规则。探针另调用原版 RunState.CreateForNewRun 建立第二个 Run，使用变更后的本地偏好及关闭的火堆入口，原 Run 仍保留原入口。以目录变更夹具验证迟到条目只进入新快照，以 zh-CN/en-US 文化环境验证摘要，以独立展示实例验证可变 Amount 不共享。完整磁盘配置重启、实际界面恢复默认、切换界面语言、视觉开关和缓存刷新尚未逐项实测。报告位于 artifacts/shared-sessions/phase6-close-*。未发现需要修改冻结机制的新缺陷。

### v0.1.7 第七阶段 A

LobbyRulePreflight 在 BeginRunForAllPlayers 前发出 BaseLib CustomMessageWrapper 提案。LobbyRuleMessage 采用可靠、不转广播、不等待 Run 缓冲的传输，UTF-8 数据限制 48 KiB。提案携带 schema、分析版本、GameplayJson、Host 第三方有效偏好和摘要。应答绑定大厅参与者与尝试编号。未就绪及成员变化清除待确认提案，12 秒超时和规则不匹配走原版 ModMismatch 断开流程，详细原因记录日志。原有 LobbyBeginRunMessage 仍附带书本快照和 GameplayJson，并增加尝试编号。客户端检查已确认对象后才应用 Host 快照。现有握手、结果消息和存档格式不改。

Stable 与 Beta 隔离宿主均通过实际 BaseLib 封包、重新解析、Host 同摘要、本地偏好及配置文件保持、损坏／缺失／未知 schema 拒绝的单进程探针。两个真实 ENet 进程均成功完成独立路径预检，但原版连接在进入规则层前超时。默认执行环境的最小本机 UDP 同样超时，授权重试时共享脚本检测到 Steam 或游戏进程并中止。回环开局、全部确认时序与失配阻断的真实双端验证仍待补。产物见 artifacts/shared-sessions/7a-*。

### 7A 双进程回环复测（2026-12-02）

- 两进程 UDP 对照使用 IPv4 127.0.0.1 和 IPv6 ::1。默认执行环境发送成功但接收超时，授权执行后双向收发均成功。ENet 测试使用 127.0.0.1，监听端采用原版绑定。此前阻断授权启动的是 Steam 及其后台进程，当时未发现运行中的 SlayTheSpire2。
- 测试启动器在明确关闭 Steam 的探针模式下允许 Steam 客户端保持打开，继续拦截任何正在运行的 SlayTheSpire2 进程。以两个独立用户目录复用同版本宿主及原版 JoinFlow，ENet 身份分别为 Host 1 和 Client 42。
- Stable 使用原有依赖时通过原版握手并加入大厅，Host 提案到达 Client，但 BaseLib v3.4.9 未注册 CustomMessageWrapper 的大厅接收器，Host 到期拒绝开局。参考源码的 NetClientCustomMessagePatches 指向 NetHostGameService 构造函数。
- 仅测试探针开启 MC_LOOPBACK_REGISTER_CLIENT 后，Stable 和 Beta 均经真实 ENet 完成提案、确认及两端测试 Run 构造，冻结摘要一致，Client 内存偏好与配置文件不变。正式运行环境的接收器及失配、取消、成员变化、过期确认等真实双端用例仍待验收。

### 7A BaseLib 大厅接收兼容与复测方法

- BaseLib 3.4.5–3.4.7 的对应 tag 在 `RunManager.InitializeShared` 才注册自定义消息。3.4.8 的上游 [PR #408](https://github.com/Alchyr/BaseLib-StS2/pull/408) 提前了注册时序，但该版本及 3.4.9 的 `NetClientCustomMessagePatches.TargetMethod` 都选择 Host 构造函数。Stable/Beta 测试实际使用同一官方 3.4.9 DLL，程序集版本 `3.4.9.0`，产品版本 `3.4.9+774cfc6…`，SHA-256 `FBC867299D10C1D754BD04891DDA02841BB6C4E17386C51ED9404DE07DA19A80`。检查实际 IL 确认两处都 `ldtoken NetHostGameService`。本机回环确认 Client 漏注册、Host 收到一条应答却处理两次。未找到已修复且完成双宿主验证的上游发行版。
- 运行最低版本选用两套宿主已有的 3.4.9，低版本由原版 Mod 管理器按 manifest 报依赖版本并阻止加载。3.4.5 NuGet 仍作为编译接口。补丁只在 3.4.9 生效，对已有 BaseLib Client 构造补丁跳过，对确实错挂的 Host 补丁做去重。重用 BaseLib 的 `Unregister/Register`，只匹配 BaseLib 自己的接收委托。每个网络服务拥有自身接收器，Run 初始化与注销仍沿用 BaseLib 原路径。
- 正式业务拒绝在同一调用内阻止开局，断开延后至收包回调退出，防止原版 ENet 在已关闭连接上继续轮询。每次进入新大厅重置该大厅的拒绝状态。
- 复测先执行 `artifacts/phase3/Test-7ALoopback.py` 对照 IPv4、IPv6 权限。构建当前 Loader/双 Content，并以各自的游戏引用重编译 `artifacts/phase3/Probe.7A.csproj`，设置 `ProbeSource=Probe.7A.txt`、`GameBin` 为匹配宿主的反编译 bin，输出到 `artifacts/phase3/probe-7a-Stable` 或 `probe-7a-Beta`。只验证单场时，在授权执行环境调用 `artifacts/phase3/Run-7A.ps1 -Suite Stable -Scenario Normal -Port 28840`。全量回归调用 `artifacts/phase3/Run-7AMatrix.ps1 -FirstPort 28840`。逐场读取 `artifacts/shared-sessions/7a-*` 内的 `scenario.json`、`mod-reproduction.json`、双端 `result.json` 与 `game.log`。脚本锁住共享宿主，按角色预检并隔离用户目录，退出后恢复 Mod，成功场景回收暂存副本。
- 测试探针已删除临时接收器注册。探针创建原版 ENet 大厅、轮询事件及记录实际业务回调次数。异常用例改动发送的数据或真实调用大厅 API；正式代码仍负责收包、解析、拒绝及确认。两端 `starts` 为创建测试 Run 的次数，`receivedRules` 为规则消息真实派发次数。此流程覆盖的是同机原版 ENet，Steam 联机、跨版本发行包混用及完整 Run 重连需独立验收。

2026-12-03 最终矩阵中两版本的正常开局均为双方各派发一次规则消息、各启动一次，冻结摘要相等，Client 配置文件和本地偏好一致于开局前。失配摘要、损坏 JSON、空载荷、丢失提案和未知版本被拒绝。过期确认被忽略，Host 超时拒绝。双发确认时 Host 收到两条但只开局一次。取消就绪并发送旧确认后，重新就绪需收到新提案才开局。Host 取消、Client 离场均未开局。同一对进程连续建立两个大厅，以及拒绝后同进程新建正常大厅，均验证通过。7 个拒绝卡住的旧测试日志无损归档并逐份校验解压 SHA-256，回收 1,026,740,269 字节。测试仍保留各场景 JSON、日志及 Mod 复现清单。

中断恢复后确认两宿主无存活游戏进程、共享锁可独占、原 `mods` 已恢复，且无切换日志或恢复目录。仅补跑 Stable `-IncludeYuWan`，使用全新进度的解锁状态。此前 `UnlockState.all` 夹具将 `PIG1_EPOCH` 放入大厅响应，原版序列化找不到网络编号。该现象发生在 JoinFlow 阶段，已证实的是全解锁夹具触发的失败，真实 Pig 进度是否触发仍未知。Stable 混合样本冻结 63 个 ModelId，Beta 样本冻结 1 个。两端名单一致，合并后与第三阶段审计的 64 个 ModelId 逐项相同。证据位于 `artifacts/shared-sessions/7a-Stable-ff4e3a5bff6f4f9285b63fa272b721d7` 及 `artifacts/shared-sessions/7a-Beta-1d9548369f2947798050709dec3c42e5`。

同版本矩阵已完成。两端共享同一固定 Mod 目录，实际新旧 MC 发行包混用仍待独立 Mod 根目录的真实验证。丢失提案及未知协议版本的通过记录仅覆盖相应拒绝路径。

### 7A 有条件结项与 7B 前置审查

7A 核心已获用户验收。Stable 和 Beta 的 `ModManager` 均按 `OS.GetExecutablePath()` 扫描可执行文件旁的 `mods`、`mods_STEAMTEST` 和可用的 Workshop 来源。未找到按进程覆盖扫描根目录的原版入口。隔离用户目录或工作目录不会改变扫描根目录。现有共享宿主使用同一可执行路径和锁内固定 Mod 组合，同一 ID 的并列包也会经过原版去重及加载检查。通过链接另建启动根目录理论上可共享游戏数据，但原生依赖解析、实际可执行路径及隔离恢复均缺验证。本轮将实际旧包／开发包双向混用移交第八阶段，不阻塞 7B。

原版 `HandshakeManager` 比较游戏版本、Gameplay Mod 的 manifest ID 与版本组合，以及 ModelId 表哈希。当前开发 manifest 和 v0.1.6 标签中的 manifest 都声明 `MCEnchantingTable-v0.1.6`，因此版本字段本身不能区分这两个包。第八阶段使用真实发行包验证两种 Host/Client 方向，分别记录原版握手和 MC 开局拒绝结果。未完成的测试也包括修复版 BaseLib 的单次派发回归。NuGet 3.4.5 提供编译接口，3.4.9 是经两种宿主验证的最低运行版本，旧版大厅注册缺口及 3.4.9 定向补丁的证据见上节。

7B 优先复用 `EnchantSession` 的机会内候选缓存、原版选牌实例定位，以及火堆的选择等待机制和先古之民的 encounter 路由。当前两条结果消息主要携带 DeckIndex、ModelId、等级和 Amount，接收端无法由这些字段重建第三方候选的完整参数契约。现有 `EnchantController` 还要求通过会话内已缓存候选校验。先古之民也有独立机会消费消息链，须和火堆共享结果校验及幂等语义。

建议先在隔离入口建立 Host 权威选择流程。资格查询沿用冻结规则且不推进 RNG，Host 按本次机会及具体牌实例生成并缓存候选，向 chooser 返回有序纯数据。确认仅引用 Host 缓存内的候选。Host 核对网络发送者、机会、牌实例、活动规则及应用前资格，再广播权威结果。第三方载荷明确区分输入 Amount 和预期生效 Amount，并能从冻结池核对模型、来源、参数规则和槽位。各端独立创建附魔实例，应用一次并按入口消费机会和处理回血。缓存空结果，拒绝过期及重复确认。部分应用异常停止重复应用，持久化恢复留给 7C。

7B 验收覆盖两个入口的 Host 和 Client 选牌、同名实例及牌组变动、原版和第三方混合、模型自主默认 Amount、255／256／999、取消及空结果重进、无效及重复确认、应用失败、机会消费与回血。复用双进程矩阵并增加其他 Mod 自定义消息的实际收发用例，核对无第三方时的原版候选及 RNG。真实 Pig 解锁进度留给 7D。PIT-019 的 16 个附魔状态风险留给 7C／7D，分别验证战内、战后、继续游戏和双端状态。正式存档及重连继续按阶段推进。

### v17 统一准入恢复点

自动路径和隔离探针现在共用身份、原生适用性及关键生命周期拒绝条件。普通调用分析保留读 Amount 与额外状态诊断。暂定固定值遇到不透明调用时，具体拒绝原因改为 `FixedInputMayDependOnOpaqueCall`。隔离探针收据不能授予正式候选资格；可信补充记录只能随 Content 内嵌。外围环境和关键生命周期无法验证时继续暂缓。

设置层保留缺省与两个显式布尔值。Host 将有效关闭项归一化为稀疏覆盖，Client 在已解析模式下不采用本地默认。活动目录摘要覆盖实际候选参数、范围和验证环境。没有随包证据的真实模型沿用自动路径。

结项复核：Loader、Stable 与 Beta 开发构建均为零警告、零错误；Stable/Beta 独立测试各 110 项。三份 `artifacts/shared-sessions/contract-v17-{Stable,YuWan,Beta}/admission-cold.json` 与 v16 按 ID 比对，分别维持 59/81、5/6、1/1，无新增及回退。真实默认关闭为 0，Planned 和 CursedMight 继续保留既有功能证据，尚缺可随包复验的运行环境及对应范围的同行状态断言。

Stable 真实 ENet 会话 `7a-Stable-870363fc9b004f47bf509d99cdb927ae` 验证 Glam 与回顶，Beta `7a-Beta-32e413a67f9e48359d9f2241183a8fe5` 验证 Adroit 与 UniversalSpiral。两次均由 Host 冻结有效规则，完成候选、还原、确认、应用和回执。双方状态摘要一致、回血至 68、机会关闭、候选缓存与未选同名牌保持。隔离环境已恢复，共享锁可独占，未残留游戏进程。首次反射探针失败暂存仅保留作诊断，不处于宿主目录。7C 尚未开始。

### 7C 存档恢复实施点

采用 BaseLib 在 Stable 与 Beta 运行 DLL 都提供的 `ExtendedSaveHandlers<IRunState, SerializableRun>`，让 MC 快照与原版 Run 在同一序列化过程保存。StrangeBook 继续承载旧版玩法快照和机会使用历史，新增冻结目录不依赖持有遗物。读档重建时同时核对规则版本、目录纯数据和活动摘要。无新字段的旧档继续走既有路径。

新增候选与空结果恢复，按玩家、稳定 encounter、存档牌序和牌组摘要重新绑定纯数据，失配关闭机会。事务在应用前预留，提交和回血后完成，读档将中断事务隔离。单人使用明确标记的原版房间检查点。在火堆已结算或不确定时载入地图，不重开原火堆选项。多人沿用原有正常检查点及权威回执，重新连接由 7D 处理。

恢复点：Stable 已取得 Guarded、Planned、Cooling 和原版 Nimble 提交异常的磁盘恢复证据，Beta 已取得 UniversalSpiral 的磁盘恢复证据。Cooling 的 `ExtraPlays` 由夹具设为 2，以验证真实 Run 对非默认值的保存，未据此声称跨战斗效果通过。新版、被篡改摘要和缺失模型的拒绝使用由实际存档加载后复制的夹具验证；去掉整个 MC 键的夹具走旧档分支。

Stable 先古之民初测发现原版 `BeforeEventStarted` 会在未完成古神房间恢复时再次回血。修复只让已恢复的 MC 遭遇对原版进场回血方法使用完成态，事件其余部分仍按真实的完成态生成选项。Stable 新 Harmony 集合的环境记录见 `7c-bind-Stable/admission-cold.json`，已按实测指纹更新 Planned 与 CursedMight 的内嵌证据，适用范围不变。Beta 首次探针等待原版开局事件超时，后续使用真实 Run 设置并直接进入火堆，原版保存及继续路径保持。

最终 Stable 先古之民 Planned 会话为 `7c-ancient-planned-Stable`，附魔前后 HP 均为 60，原事件仍可恢复，MC 机会已用。Beta `7c-spiral-Beta` 的 UniversalSpiral 在火堆后保持 HP 68。两个会话分别通过重新启动游戏进程、读取原版 Run 并完成继续的复验（`admission-restart.json`）。空候选、候选顺序、冻结规则及 Run RNG 对照均未变化。Stable 终版实读 61 个 More Enchantments 契约，两个内嵌行为证据保留，另两参考来源准入机制未改。

Beta 使用同一个磁盘存档，隔离加载时省去 HextechRunes，原版 Run 物化前拒绝缺失的 `ENCHANTMENT.UNIVERSAL_SPIRAL`（`7c-spiral-Beta/admission-missing.json`）。Stable 用旧的真实 Planned 检查点验证，模型仍可发现但冻结证据环境已变化，恢复因目录不匹配中止（`7c-planned-Stable/admission-error.txt`）。没有为这些用例修改原始发行包。

双版本 Content 开发构建均为零警告、零错误。受影响的 7B 真双端事务回归通过，见 `7a-Stable-2617eae5b94b452f8f04c312ad24e5a3`（Planned）和 `7a-Beta-b378cd21549d4a4e9e2490f5bff0f833`（UniversalSpiral）。两端提交后 HP 68、回执一致。两条真实双端记录属于在线结算回归，不能当作多人存档重连证据。当前多人磁盘持久化发生于 Host 原版检查点，未加入每次网络应用前的额外磁盘预留。

复现使用现有 `artifacts/phase3/Run-Final.ps1` 与各宿主对应的 `Probe.7C.txt` 开发 DLL。以 `-SaveModel ME_PLANNED -SaveAncient` 或 `-SaveModel UNIVERSAL_SPIRAL` 生成隔离存档，对同一 RunLabel 以 `-SaveModel RESTART` 再启动读取。测试开局不依赖正常 Steam 存档。

### v17 真实行为证据验收

采集证据环境时发现宿主在多个加载上下文各加载一份完全相同的 System.Runtime。旧指纹要求依赖名只有一个实例，Host 和 Client 都得到空指纹。现优先匹配完整引用身份，同身份同文件 SHA-256 可归并；实际内容有差异或读取失败仍拒绝。两个进程在撤除探针自身 Harmony 补丁后得到相同环境指纹（`7a-Stable-6fc9d8bf000f4c0180efc5226448b73d`）。

在 `config/ReviewedEnchantContracts.json` 内嵌 Planned 与 CursedMight 的匹配宿主证据。两者均以原版防御牌的技能、自身目标、非 X 费条件及输入 1、生效 1 为边界。Stable 实际 ENet 场景 `7a-Stable-d785a20d818e42898e5ac338fec94f9e`（Planned）及 `7a-Stable-4d9ead6b10ed406fbe85038ffb78fcc7`（CursedMight）由正式池发出候选，Client 用 `ReviewedFixed` 还原并确认，两端应用及回执一致。机会关闭、未选同名卡及候选缓存均符合既有保护，双方最终 HP 68。本轮沿用此前隔离实战、复制及恢复证据，未重新全量执行这些用例。

只读目录探针 `reviewed-v17-Stable/admission-cold.json` 复核 Stable More Enchantments 为 61/81。YuWanCard 5/6 和 Beta HextechRunes 1/1 复用未受影响的 v17 证据。总计 67/88，无先前准入 ID 回退。工程仍为 v17，7C 未启动。

### v17 卡牌范围定点复核

Planned 的战斗钩子比较被附魔的卡牌实例、改当场能耗并回顶，CursedMight 的格挡乘算和自施虚弱使用标准卡牌与拥有者。核对相关方法未发现按 CardId 分支。防御牌限制来自原验证范围，因此本轮只移除两条内嵌记录的单卡条件，保留匹配宿主、自身目标、非 X 费技能及标准组合资格。证据仍为有限范围。

Stable 单轮对照 `fixed-lifecycle-Stable-scope/admission-cold.json` 验证 Shrug It Off 与 Flame Barrier 的原卡、复制和文件恢复后实际出牌。Planned 费用分别 1→0、2→1，均回到抽牌堆顶；CursedMight 分别获得 24、36 格挡，均自施 1 虚弱。未装备原获取遗物。换包后通过 `scope-v17-Stable/admission-cold.json` 核对正式还原，两张技能牌对两模型均成功，攻击牌 StrikeIronclad 均被拒绝。既有防御牌双端结果继续有效，本轮未重跑双端。完整 Run 恢复及特殊第三方卡牌留待后续验收。

### v16 固定效果调用契约恢复点

分析器只在签名匹配的直接战斗钩子中接受经实际宿主 IL 证明的值构造。构造器须仅把各参数存入自身字段，不能调用其他代码、写全局状态或具有静态构造器。关键生命周期独立遍历，调用同一方法时继续检查该边。规则版本从 15 升为 16，缓存键和冻结摘要随之更新。

独立合成夹具验证了直接战斗钩子可准入，同一调用进入展示仍被拒绝。隔离目录报告位于 `artifacts/shared-sessions/contract-v16-{Stable,YuWan,Beta}/admission-cold.json`。88 个注册模型复评后，ReboundToDrawTop 新增，原 64 个无回退。

Stable 定向联机发现 Host 禁用其他附魔时，内部属性 `EnabledModels` 未随 JSON 传输，导致目录失配并阻止开局。修复使用 `JsonInclude` 传递已有有效开关，规则载荷框架和消息流程保持。Stable 会话 `7a-Stable-ba96de6fc5594eecbce4e2ee5c2e0266` 验证原版 Vigorous 与回顶（1→1）；Beta 会话 `7a-Beta-509c8a04451f4ab69788feea93d7f601` 验证 Slither 与 UniversalSpiral（1→1）。两端受伤后回血至 68，机会关闭，候选缓存和同名未选卡不变，回执后牌组及生命状态摘要一致。独立测试各 105 项。

Stable 定点验证 `fixed-lifecycle-Stable-boundary/admission-cold.json` 中 Planned 战斗费用 1→0，永久牌组战内及战后均为 1，下一战新实例为 1；CursedMight 原版移牌条件为 true，作者去附魔筛选为 false。首次探针的调试击杀未推动战斗胜利检查，补调实际 `CheckWinCondition` 后完成，正式行为未改。两模型仍因异步效果链的固定输入证据不足暂缓。

### 7B 实施进度

`EnchantSession.GetCandidates` 现在统一检查目标卡的拥有者与实际牌组实例，再调用现有生成器。缓存按卡牌引用区分实例，保留空结果。卡牌换位后重新选牌会继续使用该实例已生成的候选，原位置上的替换卡不继承其候选。首次生成仍用既有 Run 种子、玩家槽位、encounter 哈希与当前 DeckIndex。这里的引用仅用于进程内缓存；跨端实例绑定、Host 请求与确认、权威结果及异常一致性尚待实现。现有网络消息与应用链尚未改变。

续作加入 `HostEnchantOffer`，供后续传输层在每个玩家的有效机会上绑定。Host 以发件人 NetId、运行中的冻结规则、机会资格及有序牌组状态复核提案，复用原版 `NetDeckCard` 和 `SerializableCard`。候选用纯数据表示完整 ModelId、来源、槽位、等级、输入与预计生效 Amount。确认以提案序号及候选索引取回 Host 缓存候选，重新检查牌组及原卡对象、卡牌适用性并单次保留。原版 `NetDeckCard` 只传索引，牌组摘要只能发现序列化状态变化，无法区分两端起初已经对调的序列化完全相同的牌。接传输层时须保留原版一致的牌组顺序前提，并验证同名牌与位置复用场景。当前没有入口调用这条 Host 提案路径，既有联机行为未切换。下一接点是火堆和先古之民的机会注册、Host 请求派发、候选重建及应答，再接权威结果和应用状态回执。
### 固定效果复核及第八阶段功能验收

对照第三阶段 24 个暂缓条目，14 个标有 `NoEffectReadObserved`，该标志只覆盖已分析的路径。CursedMight、Planned、ReboundToDrawTop、Fortress 在这 14 个中已有第二阶段固定输入 1 的卡牌组合证据。该批证据覆盖指定组合的应用、展示、复制和卡牌恢复。按此次复核要求，完整效果和必要状态的多输入等价、独立运行条件仍未验收。因此已完整证明固定效果契约的暂缓条目为 0。逐模型没有条目仅列 `ParameterEvidenceInsufficient`，有 9 个仅列 `ExternalBehaviorUnverified`。后者可能随合法参数取证变化，但现阶段不能归为单纯缺一个数值。Fortress 另有反射构造链证据缺口。Bite 的复制实例引用和 Lightweight 的费用预览为已记录缺陷，ExtraEnchantCarrier 涉及标准单附魔接口未表达的载荷。

当前 `AutomaticContract` 存在固定效果入口，但只接受窄生命周期和展示形态，并要求暂定输入与生效值均为 1。原生参数与自主默认值可以被视作已证实输入，固定效果的等价证据却没有同等地位，外部调用诊断因此可能成为不必要的全局拦截。建议新增独立的已验证固定输入契约，优先复用稳定的模型和生命周期证据，明确分开强度、初始化、适用性、展示及序列化。用各模型标准接口允许的多个合理输入进行对照，再从证实可用的输入中选一个冻结值。用同一通用契约覆盖未知模型夹具，不维护正式候选白名单。ShowAmount、UsesAmount 或描述中的数字只能作为调查线索。必要状态、外部入口、复制引用及费用投影等真正缺口仍应阻断。

若后续采纳该契约，需同步更新分析规则版本和缓存键。固定输入、预计生效值及影响资格的规则证据均进入活动目录摘要。7A 双端使用相同规则重建并比较摘要，7B 继续传 Host 冻结的输入与预计生效值，接收端不自行替换。当前不修改准入器、64 个资格或多人协议。

第八阶段计划保存在附魔兼容性总览及功能验收矩阵。已有代表效果证据为原版 4、第三方 20，其中 4 个明确验证移除 Enchanter’s Table，86 个缺同口径主要效果证据。矩阵中的计划用例与待选卡不计通过。复用 `Probe.integrity.txt` 的结构化效果探针和两套共享宿主，按触发机制补齐用例。每个用例建独立初始状态，同一进程批量运行独立用例，保留未附魔基线与实际触发后的状态差量。异常和超时记录并中断受污染的批次，后续用例使用新状态。对有遗物路径的 16 个模型先确认设计持续范围，再测有无遗物、战斗实例、永久牌组、下一战和恢复。待准入模型只用隔离实验入口，编排与断言可按样本定制。正式代码不读取测试清单。全量功能验收及自动化扩展顺延至第八阶段，7B 网络开发仍优先。
### 7B 候选还原及回执基础

`EnchantOfferItem.Resolve` 使用冻结配置重建原版候选，使用 `ThirdPartyPool.ResolveFrozenCandidate` 重建第三方候选。检查书本档位槽位、原版等级与 Amount、第三方来源和位置限制、冻结参数契约及卡牌适用性。不依赖本机设置，不消耗 RNG。调用方仍需在接收时验证 Host 身份、机会、提案与具体牌实例。

`EnchantApplicationReceipt` 在标准应用完成后可比较原版卡牌序列化、费用、关键词、卡牌和附魔公开动态变量及生命值。该摘要不能证明私有实例引用正确，机会提交仍须以实际提交结果为准。回执汇集器按预期发送者去重，区分等待、全部一致和部分失败；超时、停止操作和诊断仍由待接入的会话路由负责。上述组件尚未切换火堆或先古之民。下一步接入机会注册与消息派发，再绑定权威应用、回执超时和原版断开流程。
### 7B 权威网络接入

冻结规则存在的新多人 Run 上接入火堆和先古之民。BaseLib 可靠消息按请求、提案、确认、应用、回执和完成分发。只给选择者回应候选，确认只引用 Host 提案及候选索引。Host 要求活动玩家全在可广播名单中，并在火堆使用原版 OnSelect 的打开／关闭状态限制请求。各端以原版标准接口应用并实际提交机会。Host 比较公开状态回执后宣布完成；部分失败或回执缺席延迟断开。火堆继续复用原版选择同步，收到原版成功后还须等待 Host 完成。无冻结规则的旧路径维持原状，7A 正常多人 Run 的第三方开关仍显式关闭。

沿用两个共享隔离宿主的 7A 启动器。7B 探针建立原版 ENet 大厅与确认 Run，再准备独立房间，调用正式请求、确认及应用。探针直接驱动会话入口，真实自然火堆鼠标和先古之民图形界面仍是单独的验收项。初次火堆双端发现 Godot 延迟委托返回 Task 转换异常，改用无返回值委托后复测。Stable 的受伤火堆与 Neow 场景已观测各端牌组摘要一致，火堆每人 60→68 HP、Neow 保持 60 HP；两类机会都已消费。

同样的场景在 Beta 通过，Host 和 Client 分别选择、并行提交，四场都得到相同的双端牌组摘要并消费机会。Stable 示例含 HollowReserve、SealedBlade、GeneEcho、IronWill，Beta 样本为 UniversalSpiral。证据文件夹分别为 `7a-Stable-b9038d90a3914065872a983115398b2c`、`7a-Stable-c9cb622e1282442a91cfd9a9fb01db8d`、`7a-Beta-644e690e89e44406ac7938ec7602fb26`、`7a-Beta-79a97a96b69f42b89b8c71dfaba28dc9`。探针驱动的是待测正式网络请求与应用；火堆开始标记由夹具准备，未通过原生选择按钮触发。

双版本实际网络故障注入均通过。篡改 Client 收到的应用牌组摘要触发部分成功检测，Host 本地已应用而 Client 拒绝，失败回执中止连接。丢弃一份实际应用回执后，10 秒 Host 超时中止连接。日志保留已修改牌组的状态，不假定可以回滚。Stable 对调选择再回原卡时记录候选复用，AncestralMark 输入 0 生效 1，Momentum 输入 0 生效 2，双端摘要一致。Beta 换牌重选同样通过。NaturalRest 的第一次失败来自夹具未生成房间且没解除原版开局消息缓冲。启动补齐后 Stable 原版选项通过。Beta 的夹具与原版主菜单预加载发生竞争，顺带揭示附魔界面在权威确认期间被卸载不能提前返回取消。现在以 Host 应用结论完成，不依赖已离树的界面等待下一帧。

用同一隔离宿主执行 `Run-7A.ps1 -Suite <Stable|Beta> -Scenario <场景> -Port <空闲端口>`。`NaturalRest` 在原版火堆选项路径通过（Stable `d21792a46d1e4aecb1f21eecdfd57ee4`、Beta `ce5fb1c9a2da416da771ce9ac6caac23`）。`Enchant` 守卫回归记录（Stable `69478f1062eb4b54bbe536007dfe48f8`、Beta `8f3ceacafca342279eb6c005106be620`）确认两端分别应用、原版和第三方混合、同名副本未变、换牌重选、旧提案、非法索引及重复提交拒绝。另一个测试 Mod 在同一 Run 双向成功发送自己的 BaseLib 消息。SealedBlade 的原版序列化及公开状态回执一致，不能由此推定所有私有外部状态等价。实发回执失败的目录为 Stable `3ca47a902dc2492b88152f3f26270d36`、Beta `64fcb4d8e72541a78c0fbf18287723ce`；回执丢失为 Stable `6fd20457caec408d8530891a486ab93a`、Beta `6c5a0e481af7434dbaf6575c6679719b`。
Neow 自然界面复测使用原版房间、事件同步器、附魔面板及选牌控件。原版所有事件实例初始化后再设受伤基线，排除 Neow 入场本身的回血。Stable `7a-Stable-2e21df26cdcc4bcb9cc7109ecff0ae18` 与 Beta `7a-Beta-ec7e800a3ceb4b5b9bff91436c7eed66` 均为两人成功、同名副本保持原状、机会已消费、两端 60 HP 不变、牌组摘要一致。先古 UI 避免回执后刷新已销毁按钮。取消候选使用独立消息使 Host 当前提案失效，原实例缓存保留。
最终双端防护回归位于 Stable `7a-Stable-358e54039de146b3aea272a5d10fa39c` 和 Beta `7a-Beta-458d24be440445ada16faa6c47e90275`。Client 主动发送冒用 Host 玩家身份的请求，真实 Host 仍能完成自己的正常流程。取消、过期提案及非法索引的真实确认回包均拒绝；重复确认后卡和 HP 保持。Stable 验证了原版 Steady 与 Guarded（输入 0，生效 2），Beta 验证了原版 Adroit 与 UniversalSpiral。最终 Loader、Stable/Beta Content 及两版探针构建为零警告和错误，复用既有准入基线。测试环境采用当前共享宿主和独立用户目录。7B 停在用户验收，固定效果准入优化、7C 和 7D 尚未开始。

### 固定效果专项实测

使用 More Enchantments 0.4.14 的 Stable 隔离宿主。玩家仅装备 Burning Blood。标准 CardCmd.Enchant 给铁甲战士防御牌输入 1，三个模型生效 Amount 均为 1。复用既有展示对照，再实际打出原卡、作用域复制和卡牌序列化恢复实例。三个实例各自持有独立附魔对象。CursedMight 均取得 15 格挡和自身 1 虚弱。原版 IsRemovable 返回 true，发行文本是否指作者专用的去附魔入口待核查。Planned 均回抽牌堆第 0 位，局部费用 1→0。确认打出前序列化的恢复实例仍可触发；打出后的费用能否跨战斗或保存仍待验证。ReboundToDrawTop 均回抽牌堆第 0 位，费用仍为 1。证据在 artifacts/shared-sessions/fixed-lifecycle-Stable-combat/admission-cold.json。

三个已验证组合目前均仅因 ExternalBehaviorUnverified 暂缓。Rebound 的钩子按附魔关联卡牌实例匹配，再构造原版 CardLocation。后续可从这类宿主标准调用提炼通用规则，再检查继承、额外钩子、原生条件和保存边界。本轮未获得自动证明未知模型完整契约的通用依据，因此不改变准入代码或引入名单。其余暂缓项沿用既有逐项证据。只构建并运行 Stable 定点探针，双版本正式构建、64 个准入、原版 RNG 和 7A／7B 沿用既有证据。缓存版本、冻结摘要、协议均未改变。界面离树及 Godot 延迟派发约束保留在 PIT-031、PIT-030。

## 7D 多人恢复实施点

- Stable 与 Beta 的原版 LoadRunLobby 通过 ClientLoadJoinResponseMessage 下发 Host 的 SerializableRun，按原存档玩家身份加入。7C 的 BaseLib Run 扩展随原版载荷传输。预检与实际恢复共用冻结目录校验。
- 原版 RunLobby 的在线重连响应包含 ToSave(null) 和 NetFullCombatState，但两版 NJoinFriendScreen 均拒绝 Running 状态。因此内部重连响应与玩家可以实际恢复游戏是不同的验证项。未增加自定义战斗热重连。
- 已覆盖开发构建后的 ENet 正向回归。Stable 会话 7a-Stable-f48ba65a9a8b429bab455b17c2141c46，Client 实际选用 ME_PLANNED；Beta 会话 7a-Beta-dfbe19d552474143b1d9cea055dafed3。两端成功，HP 均为 68。这些是正常双端附魔的回归证据。
- 两项 ReviewedFixed 证据重新绑定到含恢复补丁的 Stable 环境。环境摘要由 7d-bind-Stable 捕获，适用范围和规则版本仍为 v17。未重新生成兼容性报表。
- 后续最小用例是在原版多人检查点生成后退出 Host，再使用同一 Host 身份和原版 LoadRunLobby 重新打开。对比两端冻结摘要、缓存、下一 RNG、机会和 HP。使用含 Applying / Quarantined 的检查点验证拒绝。仅存在于上次检查点之后的操作须遵循原版回退边界，不承诺通过旧检查点回放或补发。

### 7D 双进程检查点验证

使用 artifacts/phase3/Run-7A.ps1 的 Enchant 和 ResumeCheckpoint 场景。第一轮在隔离目录写出真实 ENet Run 的 ToSave JSON，两个游戏进程退出后，第二轮由新 Host 读取该文件并通过原版 LoadRunLobby 下发，双方在原版开局回调中执行 RunState.FromSerializable。测试采用探针检查点文件，未操作真实用户档。

| 宿主 | 写入会话 | 读档会话 | 附魔 |
| --- | --- | --- | --- |
| Stable | 7a-Stable-0263a4f5fd9d49a5921974c0469190eb | 7a-Stable-bec50bdb5dd847f1aa87de56515264b3 | Glam、Planned |
| Beta | 7a-Beta-5f84df4c78a54f3eb53131fd8d95c64f | 7a-Beta-70b75810fade4dfa95abeb1da7fb13d5 | Adroit、UniversalSpiral |

两版均核对恢复前后摘要、双方牌组及 HP 完全一致。快照两条机会均为 Complete，终态不保存候选。本轮结果只覆盖原版大厅到 RunState 恢复，仍需验证完整的 SetUpSavedMultiplayer、进图与可继续交互的开放机会。

异常夹具基于上述实际检查点制作。Stable 将一条机会改为 Applying（会话 7a-Stable-e84e9e271be24bfb84900847220c4a2c）。Beta 修改冻结摘要（会话 7a-Beta-54c4cc3314f14ac48298e06b2c508732）。两次均经原版读档大厅传输，双方未开局，Host 日志分别记录未确认事务和目录失配。

补查火堆恢复时发现 7C 逻辑假定每个房间只有一名玩家的机会记录。多人同房存在两条记录，SingleOrDefault 会抛异常。现按玩家判断，所有人均完成且原版钩子均要求禁用其余火堆选项时才返回地图，否则保留火堆。普通和空候选的多人房间恢复仍需端到端验收。

火堆多记录修复后重新构建两版，零错误、零警告。环境摘要复测无变化。再次加入两版真实读档大厅并执行原版 SetUpSavedMultiplayer，Stable 会话 7a-Stable-6ea1ead948754aac8e5d41ed3efb30e2，Beta 会话 7a-Beta-1c2ef49a56e54d0394b43e6f8f8ae803，两端均通过。Host 写出隔离 current_run_mp.save。仍未覆盖完整进图及房间实际操作。

### 7D 开放机会及进房结项

本轮只修改隔离探针及验收记录。使用 phase3 的 Run-7A.ps1 先运行 CaptureOpen，从同一火堆的两名玩家实际选牌界面取得普通候选，向另一张同名且合法的卡实例注入空候选，用原版 ToSave 写出隔离检查点。结束双端进程后运行 ResumeOpen，传入捕获会话的 open.save。探针以调试入口建立初始地图坐标，续档经原版 LoadRunLobby、SetUpSavedMultiplayer 和 NGame.LoadRun 加载地图及实际火堆。空候选由夹具构造，用于证明保存过的空结果不会被换成新抽取。

| 宿主 | 检查点会话 | 读档会话 | Host／Client 实际附魔 |
| --- | --- | --- | --- |
| Stable | 7a-Stable-647da21587ed453aa37a4ee8f1efd638 | 7a-Stable-32567257ea134d6193dc14690bbb1000 | ME_SEALED_BLADE／ME_BULWARK |
| Beta | 7a-Beta-60e91844f8704746ab1fa836503f6dcf | 7a-Beta-caf6a6d201f443af8b6c15557ae05f3f | UNIVERSAL_SPIRAL／UNIVERSAL_SPIRAL |

每份检查点均含同一房间的两条开放机会。每条有三个有序普通候选和一条空候选。两端重新选择后核对候选模型、来源、槽位、等级、输入与生效 Amount，均与存档一致，且选择前后的完整 Run RNG 序列化状态一致。经火堆选项及正式界面确认后，真实 ENet 回执允许双方各提交一次。两端牌组摘要、机会已用状态及生命值一致，10% 冻结回血使双方从 60 到 68。重复确认被拒且生命值保持 68。证据为会话中的 host/client result.json、candidate-check.json 及 game.log。

试跑发现探针必须等待原版菜单初始化完成，并在收到加入响应后跨帧再建立读档大厅，避免场景启动竞争与网络消息处理器集合重入。测试最初使用旧夹具的固定回血期望 12，已改为根据存档冻结比例和实际最大生命值计算。本轮没有正式代码变更。继续复用此前双版本构建、已完成附魔续档及异常拒绝证据。共享宿主锁已释放，未留游戏进程。

## 8A 逐模型验收恢复点

8A 未结项。初始矩阵共 110 行，27 个模型已有代表性主要效果证据。现有隔离宿主新增覆盖 48 个不同 ModelId 的至少一项效果断言，通过对照中有 33 个首次补到实际效果证据，合计 60 个具备代表性主要效果证据，50 个仍缺。剩余缺口为原版 7 个、More Enchantments 43 个。效果证据和发布前完整验收分开。Bite 与 Lightweight 为已有的两项确认缺陷，即使目标中毒和生效费用各自通过，也不改变暂缓结论。内部载体仍按架构外机制处理，不拿它作为普通卡牌词条强行执行。

探针使用 artifacts/phase3/Probe.8A.txt 和 Run-Integrity.ps1 的 EffectCases 入口，复用隔离锁和现有两份游戏。输入表按效果拆分。输出保留未附魔基线、实际值、预期差量、标准输入和生效值。一套独立施加与序列化检查只证明对象状态。Sharp、Bulwark、Poisoned、Static Field 另外让原版克隆和 JSON 恢复实例实际出牌，四例的结算差量均通过。普通战斗样本使用 AutoPlay 进入实际效果结算，Cost 字段和消耗牌堆结果不等同于实扣能量验证。需要交互的 Overdraw 和 Fate Thread 使用原版测试选择器完成选牌。

本轮证据从 artifacts/shared-sessions/8a-*/effect-results.json 聚合到 artifacts/phase3/8a-progress.csv，按 110 个完整 ModelId 对齐。案例文件与同会话的 cases.json 可重现。实际触发失败或配置不足保留原始结果，修正夹具后只重试相关样本。首次行动顺序、锁定效果的真实 PowerId、选牌停顿和跨样本敏捷污染均已在后续场景核对，不能将旧夹具的报错当作正式附魔缺陷。

渐强实际永久牌组与两战对照在 8a-crescendo-no-table-Stable、8a-crescendo-with-table-Stable。有原获取遗物时两次出牌后额外 6 点伤害写回并延续到下一战，无遗物时符合发行文本描述的同场成长。暂记配套遗物相关的可观测差异，是否是遗物设计及能否跨存档仍待验证。该实测不能代替另外 15 个含遗物路径模型的验证。

后续先批量补回合边界、自然抽弃牌及下一战的场景，再补费用与特殊卡牌实际支付、必要技术状态和剩余暂缓模型合法输入。8B 建议按实例绑定、费用预览及战斗状态写回三个机制集中处理，先复核作者语义再判断渐强是否需要修复。正式兼容性 Excel、CSV 和功能验收矩阵待 8A 完整结项时统一刷新。

### 8A 渐强发行包核对

对照 More Enchantments 0.4.14 隔离宿主文件。DLL SHA-256 为 6EB42F38F966BB7E648FD952CF02BFE668A6A0A91D52793D36DBA4DEBB3A6287，PCK 为 A78E938E00328964E863DBAD9D3CAA38461010CB48580CBB5163CAEE7ED6EE22。PCK 中 ME_CRESCENDO.description 中英文均注明本场战斗。ENCHANTERS_TABLE.description 说明火堆随机附魔及多附魔代价，没有描述跨战成长。

Crescendo.OnPlay 增加 ExtraDamage，然后调用 MoreEnchantSave.SyncCombatEnchantment。后者经 SyncCombatEnchantments 核对 DeckVersion 与 GetRelic<EnchantersTable>，通过时按同类主附魔克隆到永久牌组，另同步附加载荷并排入保存。保留遗物跨战首击 12 和移除遗物回到 6 的两战实测。结论为已确认的发行说明／实效不一致，观察到的写回由遗物门控。没有证据说明作者将其作为公开的遗物额外收益。无遗物不妨碍渐强的本场主要效果，暂不将持有遗物视为必要状态。未验证该额外成长退出游戏后能否继续恢复。8B 优先核对哪些模型的临时状态经过 PrepareForDeckSync 后仍存活，再按生命周期定位责任，避免全局禁止作者刻意保存的属性。

### 8A 正常共存环境优先

补核 0.4.14 的 MoreEnchantStartingRelicGrant.EnsureForRun。它遍历玩家，缺少 Enchanter’s Table 时调用 RelicCmd.Obtain。既有 Stable 标准新 Run 在主动移除前确有此遗物，因此渐强的有遗物样本属于已验证的正常环境。无遗物样本只说明本场效果可独立触发。此前记录的发行说明与跨战实效不一致仍成立，不能据此推断其它角色、模式或所有生命周期，也不作为默认关闭的理由。

8A 的增量进度记录为 16 个共用写回路径样本标注了已确认的依赖来源、自动发放的验证范围、缺失影响与默认启用建议。逐模型缺失影响仍以各自证据为准。通用规则见 DESIGN.md 和 AGENTS.md，正式准入保持原状。

### 8A 独立运行前提追溯

- RegisteredEnchantmentCatalog.BuildWithCache 的 SourceReady 只检查来源 Mod 已加载且无加载错误。ThirdPartyPool.cs 中 AutomaticContract.Rejections 不检查玩家遗物、联动牌或私有管理器，也没有无遗物才能准入的条件。ModelAnalyzer 把未解析调用按调用位置标为 ExternalBehavior 或 UnresolvedLifecycle。前者可影响固定输入推断（RejectParameter），后者仍直接阻断。这里存在按调用链误判运行时普通写回为关键依赖的可能，不能把所有外部调用统一放行。
- ReviewedBehavior.AppliesTo 对明确填写 Supplement 的记录才要求有／无资源的双侧证据。ModelEvidence.cs 的 DefaultEnabled 对任何已录入 Supplement 默认关闭，缺少“正常环境自动提供”的表达。当前 Planned 和 CursedMight 两条内嵌记录均无 Supplement，实际默认策略未因此收紧。当前范围来自卡牌类型、目标、X 费与行为证据，未发现由遗物要求造成的额外卡牌限制。8B 应先按来源判定是否为可缺失的收益性配套资源，再填写 Supplement 或细化契约，不删除双侧验证。
- 现行 21 个暂缓模型中，详细记录能定位四例共享写回路径：Bloodline Memory、Echoing Discount、Return to Hand（旧报告 Recall）和 Timeless Wisdom。Echoing Discount 有标准模型默认输入，适合优先复核：除写回边外仍有 AfterCardDrawn／ApplyStoredDiscount→AddThisCombat 与自定义生命周期，需正常抽牌、费用支付、跨战边界对照。另三例仍分别有参数／保存证据缺口，或附加改变状态、预览和初始化契约缺口。仅证明遗物开局发放不足以撤销这些限制；目前未确认有模型仅因开局自动资源被拒绝。
- YuWanCard Bite 的复制对象引用与遗物前提无关。YuWanCard 其余已有组合及 HextechRunes UniversalSpiral 的旧记录注明未执行原获取入口，并未逐例证明移除依赖。纠正证据口径，不把该描述升级为独立运行结论。未发现这两个来源被通用门槛要求移除开局资源，也不外推到其它未加载的来源。
- 目前没有正式代码在应用前移除遗物、补发联动牌或替代管理器。隔离探针的显式移除分支仍用于对照，默认保留正常环境。同步摘要的发行包指纹与必要状态保护仍有实际用途。8B 可定点拆开非关键写回诊断与已经证实的必要状态约束，再重估受影响模型。
- 8A 续测在正常共存环境下补测 Eclipse（总力量 9→3、格挡相对基线 +6）及 Clean Cut（击杀路径抽一张；非击杀未附魔对照抽零）。后者基线与击杀目标生命不同，因此仅作为触发结果证据，仍缺同致死条件的未附魔对照，不将报告的伤害差值当作附魔效果。原始记录为 8a-effect-conditions-Stable/effect-results.json。累计 72/110 个具备代表性效果证据，38 项仍缺。8A 尚未结项。

### 8A 同致死对照与首轮回合边界

8a-lethal-control-Stable 使用同场两只存活敌人，各自设为 1 HP、清除格挡，对照同类型未附魔攻击与 Clean Cut 输入 0。两次均致死、伤害差 0，未附魔抽 0、附魔抽 1。Prismatic 暂缓模型以隔离试验输入 1 使用同类型攻击，对照伤害 +6、格挡 +12；此为该组合的实际效果证据，尚未证明完整功能或正式准入。Sacred Geometry 的自动出牌夹具未观察到格挡翻倍，需设定并核实效果计算时实际手牌数量，不当作确定缺陷。

8a-turn-boundary-Stable 在正常保留遗物的宿主中，通过原版 CombatManager.SetReadyToEndTurn 从第 1 回合进入第 2 回合。Steady 与 Royally Approved 的附魔牌仍在手中，未附魔双胞胎均未保留。Slumbering Essence 的费用为 0、对照为 1。Royally Approved 的开局固有、Slumbering Essence 打出后费用回退及实际支付仍待细化。Rooted 组在普通手牌弃置后费用仍为 1，需构造持续留手场景核对触发条件。

本批新增 4 个主要效果证据，累计 76/110，34 个仍缺。上两组报告保留差量和未通过断言，不作为完整验收。8B 两项已由用户确认并记入项目状态，无正式代码变更。

Prismatic 的输入 1 是隔离试验观察值，具备单一攻击组合的标准应用和效果证据。8B 最小缺口是核实参数约束及可推广的卡牌条件、正式候选预览与实际结算一致性，并用独立克隆及还原卡实际出牌，验证状态与联机表示。当前复制往返只证明身份和 Amount，不证明结算契约。现有暂缓继续保留。

### 8A 触发时点与暂缓模型输入批次

Sacred Geometry 的 get_Active 把当前手牌数与 Play 区中的本牌合并计数。隔离用例保留 4 张其他手牌，让结算时等效计数为 5，Defend 格挡 5→10。Rooted 的 AfterSideTurnEnd 要求所属方回合结束时卡仍在手牌。两张对照卡同时追加原版保留，实际结束回合后，原版对照费用 1，输入 0 生效 2 的 Rooted 费用 0。此前不触发的夹具不记为缺陷。

8a-trial-inputs-Stable 七项输入 1、实际生效 1 的隔离观察均通过对应断言。Abyssal Echo 额外格挡 10，Finality 额外格挡 10 且进入消耗堆，Soulbound 额外格挡 5，Return to Hand 回手一张，Soul Drain 获得 2 能量，Shimmer Mirror 与 Rainbow 分别生成 1 和 3 张手牌。以上只证明测试组合中的实效。Abyssal Echo 的易伤、Soul Drain 的生命上限、Soulbound 的开局固有、Return to Hand 的每回合限制和满手边界、生成牌的类型费用／虚无均需补验；仍需一般合法输入、预览、必要生命周期和同步证据，不能将试验值直接加入准入。

8a-turn-effects-Stable 三项通过。Poised 在原生保留后的格挡增量为 2，Doom Clock 下一回合的格挡增量为 12，Hollow Reserve 在拥有正常遗物的场景下进入抽牌堆底。未覆盖三者的全部附加效果与跨战边界。复用其它结果后累计 88/110，剩余 22 个。未结项，8B 未启动。AGENTS.md 已补充逐模型实测与按通用机制修复的约束。

### 8A 开战、抽洗牌、条件钩子续测

本轮新增九项代表效果。Stable 正常共存环境的会话均位于 artifacts/shared-sessions。8a-startup-Stable 的注能开战出牌记录为 1，对照为 0。8a-piles-Stable 的蛇行对照八次均为 1，附魔卡观察到 0、1、2、3；完美契合经实际洗牌置顶并成为随后抽到的牌。8a-native-draw-Stable 的原生重抽使螺旋两次累积格挡 +10，余响减费下一次抽到后费用差为 -1；疾步使后续技能的结算费用差为 -1，实际支付及次数消耗仍待验证。8a-goopy-Stable 通过两战消耗、永久 Amount 写回和下一战格挡 5→6 的对照。8a-condition-hooks-Stable 的风眼通过伤害与格挡同次结算后敏捷 +1；无尽之喉在实际消耗另一张牌后额外结算 5 格挡，生命代价仍待验证。

两个已有实效但暂缓的样本在 8a-native-draw-Stable 补齐次要效果。深渊回响实际附加自身易伤 1，噬魂实际获得 2 能量且最大生命减少 1。仍缺必要的参数、预览或保存同步契约，未改准入。

幻本已改测开战手牌全部实例，两次未见虚无副本；彗星在真实回合 1–4 一直不在常规牌堆，未观察到预期的回手及零费。暂记场景未通过，仍需确认实际注册、战斗实例和原生钩子进入情况，不认定为正式缺陷。载荷分类单列 Enchantment Data。发行文本和 Store／ReplaceExtras 路径确认它仅服务内部额外载荷，不属于普通玩家候选。实际按作者入口进行额外载荷保存及恢复仍未执行。

累计 97/109 个非载体模型具备代表性实际效果证据，12 项尚缺。110 项总表另有 1 个内部载荷模型。代表性证据不等于完整通过。Bite、Lightweight 的已确认缺陷维持，正式代码及权威 Excel、CSV 和验收矩阵均未修改。8A 未结项。

### 8A 作者原生入口与内部载荷

正常共存 Stable 中，作者 MoreEnchantStack.Apply 使用 canonical 模型及与标准接口相同的输入 0。幻本经两条路径均未在开战夹具中生成虚无复制；彗星经两条路径均离开常规牌堆，但到第 4 回合未回手或改费。差异不局限于标准应用路径。本实验调用作者原生应用层，未重放火堆完整获取事件，尚不能排除夹具触发条件、作者获取入口附加状态或第三方自身行为；未执行 MC 正式候选路径，未认定 MC 缺陷。封刃的战中临时卡对照也未观察到限制或增幅，下一步应在开战前对永久牌实例施加。

Enchantment Data 已在作者原生叠加及卡牌保存层通过。对永久防御牌用 MoreEnchantStack.Apply 加主附魔 Bulwark 和额外 Poisoned，经过作者 ToSerializable / FromSerializable 补丁、真实卡牌 JSON 往返，保存包含载体标记，主附魔保留，额外 Poisoned 恢复为独立实例且 Amount 为 2。证据为 8a-carrier-Stable/effect-results.json。完整 Run 与多人额外载荷未测。保留历史 110 行口径（22 原版支持及 88 第三方样本），其中 109 个非载体、1 个内部辅助。载体不计普通效果通过。

8B 修复议题仍按机制归类。已确认缺陷为 Bite 复制绑定和 Lightweight 费用预览，优先用独立实例和值差、正式预览及实际支付回归。参数及调用契约类保留隔离试验与生产准入的区分，落实已确认的 Supplement 语义。状态写回先判断跨战边界，复核此前已定四个模型。未通过的幻本、彗星、封刃继续登记为待定位，不与已确认缺陷混淆。所有处理均未提前实施。

本批代表效果新增 4 项。命定试验输入 1 时额外格挡 15、费用 +1（8a-damage-delay）。镜肤在两次实际伤害中仅第一击减伤 4，第二击差 0（8a-mirror）。遗忘试验输入 1 后用原版弃牌动作触发实际获得 5 格挡（8a-discard-neighbor）。追债在双方首次同致死、次次对高生命目标的夹具里，第二次攻击伤害 +5（8a-debt）。命定的开局固有、虚无及不可移除，遗忘的循环边界和固定输入适用范围，追债的封顶与跨战状态仍待验证。分叉同场两张防御牌总计多 5 格挡，低于预期 10，尚需区分本牌与右邻各自的重放记录。

8A 当前 101/109 非载体模型有代表效果证据，8 项仍缺。作者载荷卡牌往返通过单列。完整验收与权威表更新待后续，未动正式代码。

### 8B 固定输入与普通异步调用

本批针对彩虹、振镜共有的非关键 Task.GetAwaiter 误诊断。ModelAnalyzer 仅在普通战斗路径放行框架非泛型 Task 的实例无参 GetAwaiter，要求返回框架非泛型 TaskAwaiter。任务生产者、泛型结果、其它不透明调用、必要生命周期检查继续适用。缓存键增加扫描修订标记，保留 v17 持久化规则版本。Stable 独立测试通过，发行 DLL 两个目标模型均不再将该框架调用列为依赖。正式候选和恢复结果见对应 8b 会话。

仅识别 GetAwaiter 后两项仍被编译器生成的非泛型 builder／awaiter 路径阻断。后续限定为框架来源的非泛型异步基础调用。Start 与 AwaitUnsafeOnCompleted 还要求可直接定位已索引的本地 MoveNext。泛型结果、外部任务生产者及关键生命周期仍按原规则检查。扫描缓存修订为 3，v17 持久化版本不变。

彩虹、振镜两项实际走 Stable 正式候选和标准应用，输入／生效均为 1。两个 8b-async 会话均验证有序和空候选恢复、无 RNG 推进、实际应用、机会消费、回血及 Run 继续。生成牌主要效果复用 8A 构筑，未修改实际效果实现。暂缓清单中移出这两项的依据是通用规则，未新增版本绑定行为证据。当前新增自动准入实测为 2 个。

重建 Stable Content 后重新绑定已有两条行为证据的实测环境指纹，范围及断言未变。Stable 真双端回环会话 7a-Stable-71e77675a8e140e8919dd6c0990b58e7 验证 Planned 仍可作为正式候选并成功应用。Stable、Beta 开发构建通过，独立证据库测试通过。未执行全目录主键对比，也未对新增两项跑真实双端。Bite、Lightweight 继续保留已确认缺陷保护。

### 8B 异步调用双端闭环与原版资源调用

彩虹、振镜真实 Stable ENet 双端均成功，分别见 7a-Stable-7c80d2ccbdb04256910ece4cc968d158 和 7a-Stable-ea754f0a7d2847da8a2c5f2b3b8268de。目录通过 Stable、Stable＋YuWanCard、Beta 三组实际活动目录合并，逐 ModelId 对照旧 67 项，新增仅上述两项，无回退。证据为 artifacts/phase3/8b-async-directory-diff.json。Stable 首次 Normal 回归中，探针关闭了接收计数钩子，脚本的计数期望不适用；原始双端摘要及目录均一致，脚本随后修正。其余两组正常。

接续的 ModelAnalyzer 资源调用规则仅识别普通战斗路径的宿主 CardModel.Owner、Player.Creature，以及具有精确签名的 PlayerCmd.GainEnergy、CreatureCmd.LoseMaxHp。两项命令使用明确参数且返回非泛型 Task，仍扫描调用者的 Amount 读取与参数计算；涉及必要生命周期的相同调用不受该规则放宽。缓存修订 4。未新增逐模型行为证据。噬魂正式候选与应用、Run 恢复通过（8b-soul-drain-Stable），输入与生效 1。实际结算复用有效 8A 的能量 +2、最大生命 −1 证据。最新 Stable 真双端应用通过（7a-Stable-24fe01b725104618afeaf98208819e8d）。重绑已有两条证据的 Stable 环境指纹后，Stable 目录 63→64，仅增加噬魂，双方均一致。资源规则更新后的完整跨宿主目录尚待复核。独立测试和双变体构建通过。

当前新增累计 3 个自动准入（较 8A 基线），普通暂缓预计剩 17 个，最新 Stable 变化已实证。后续保留最终跨宿主验证，优先补共用关键词初始化投影及写回边界。不能以收益依赖替代必要状态证据，Bite 和 Lightweight 的保护保持。8B 未结项。

8B 关键词：识别标准 OnEnchant 的固定自身卡关键词写入，允许此前已验证的默认 Amount 前缀。同时只接受匹配关键词的直接移除或标准空接收者保护形态。预览显示原版本地化关键词，真实申请仍走 CardCmd.Enchant 并核对卡牌实际关键词。普通路径已验证的宿主值对象构造不再要求直接位于战斗钩子，关键调用链保持原检查。复核并更新两条既有行为证据的实测环境指纹，适用范围未扩大。

关键词批次实机证据：四项完整 Run 恢复见 artifacts/shared-sessions/8b-restore-ME_*-Stable/admission-cold.json。Stable 双端 7a-Stable-6215cd62f99246e78afcd0dcef988133（Soulbound）与 7a-Stable-12815b19b4654b789778e16bacba3913（Ancestral Vigor），Beta 双端 7a-Beta-41e9fe3d489d48db946083dfa8b4b374（Universal Spiral）。双端脚本现可显式断言输入及生效 Amount。

8B 准入放宽回归：四项完整 Run 恢复证据见 artifacts/shared-sessions/8b-contract-restore-ME_*-Stable/admission-cold.json。回档探针优先防御牌，原生契约不允许防御时才取牌组中第一张符合原生适用条件的卡，未预抽候选。Stable 的 Finality 双端报告 7a-Stable-0525b5462f9a4ca4a711723dad445c11，Beta 的 Universal Spiral 双端报告 7a-Beta-6639529dd5be4c7a854f02d2593fee7c。实战主要结算沿用 8A，未重新执行全量效果验收。

最低必要契约批次：Stable、Beta 开发构建及各 128 项独立测试通过。夹具验证不透明展示进入原始描述路径，实际重算中的不透明调用仍被拦截。Stable 已按实测环境重新绑定两条既有行为证据。Finality 通过正式候选、标准应用、机会消费、完整 Run 回档、空候选及 RNG 对照，见 artifacts/shared-sessions/8b-minimum-restore-Stable/admission-cold.json。本轮未做 GUI 视觉验收。

原生边界批次。目录差异见 artifacts/phase3/8b-native-boundary-directory-diff.json，Comet 正式流程见 artifacts/shared-sessions/8b-native-comet-restore-Stable/admission-cold.json。Stable/Beta 开发构建及各 128 项独立测试通过。本轮无第二个模型放行，未改费用模拟或对齐附魔实现。原版 CardCmd.Preview 展示当前卡牌，调用 CardCmd.Enchant 预测费用并不具备副作用隔离。保留原效果描述降级。

8B 批量差分存于 artifacts/shared-sessions/8b-call-diff-Stable/effect-results.json。1 费样本中 Lightweight、Starving Crown 为 0 费，Destiny 为 2 费，其余保持 1 费，卡牌复制、恢复及非战斗重算不改变结果。Lightweight、Starving Crown、Echoing Discount 输入 0 均生效为 1；其余四项保留输入。作者侧执行原生应用层，未复刻完整获取事件。Bloodline Memory 与 Return to Hand 的附加和卡牌级恢复不能确定触发跨战记忆或回手逻辑时的正式输入；Echoing Discount 的非战斗重算也不能替代战斗内折扣重算。Bite 沿用已确认原生复制缺陷，不开发专用补丁。

8B 标准初始化回归：三个新增模型的正式候选、应用、完整 Run 恢复、候选缓存及 RNG 检查通过，见 artifacts/shared-sessions/8b-standard-restore-*-Stable/admission-cold.json。Echoing Discount 在 Bludgeon 上实际出牌并重抽，原生应用层和标准接口的费用均由 3 降到 2，连续重算三次仍为 2。见 artifacts/shared-sessions/8b-echoing-recalc-Stable/effect-results.json；两个场景的手牌计数不同，本用例只断言费用。Fortress 的反射实例构造、Bloodline Memory 与 Return to Hand 的合法输入仍待证据，Bite 保留已确认缺陷阻断。未新建版本绑定证据。

8B 真实双端记录：Stable Lightweight 7a-Stable-c767b0a5ba934935aa66687b1a8499d3，Destiny 7a-Stable-cf08f740fcfe4295bcaa4c6b66608851，Starving Crown 7a-Stable-0882729ebb3a4f6390a416a0798e4470，Echoing Discount 7a-Stable-2c06f33bd63f4c009080bf328d8d0dd2；Beta Universal Spiral 7a-Beta-c2713b4981bf4722b20ca8efcd1ede0f。Echoing Discount 完整 Run 恢复见 artifacts/shared-sessions/8b-discount-restore-Stable/admission-cold.json。候选预览依旧采用原始描述降级，原版 CardCmd.Preview 仅用于显示已实际附魔的卡牌。

Lightweight 真实窗口核查：artifacts/shared-sessions/8b-lightweight-visual-Stable/pig-enchant-candidates.png 显示 1 费猪打击与“本牌耗能减少 1”候选；pig-enchant-applied.png 显示实际 0 费与羽毛附魔图标。测试走新 Run 冻结规则、原版火堆选项、正式选卡及确认，生命 65→73。实际 PlayCardAction 支付场景在能量重置后采样，同组两张牌的未附魔对照扣 2 点、附魔组扣 1 点，见 artifacts/shared-sessions/8b-lightweight-payment-final-Stable/effect-results.json。未找到可通用预测任意第三方属性且不执行附魔业务逻辑的原版接口，保留候选原始描述。

### 8B 最低必要契约开发收尾（2026-12-05）

正式三组目录池为Stable 80、YuWan独立5、Beta 1；逐完整身份并集86，新增Fortress、Bloodline Memory、Return to Hand，无回退。分类84自动、2原有版本绑定、1普通暂缓Bite、1内部载荷排除。普通附魔86/87（98.9%），较8A累计新增19自动模型。普通Run隔离保持。

构造中的不透明外部调用由硬否决降为诊断；动态变量实例绑定相关构造仍保持关键检查。未使用模型、Harmony函数或图标字段白名单。原生获取API采用标准卡牌／附魔／decimal参数签名、两条原生附加路径的未修改传参及实际常量零调用点建立源程序集内共享零输入契约。仅在没有更明确原生／默认参数且观察到Amount读取时使用；当前发行目录仅两项获得该规则，不给无此契约的未知模型猜测0。必要初始化、适用性、来源、保存与已知绑定风险检查保持。缓存修订12，持久化规则17及产品版本不变。

预览独立改进：安全关键词投影在格式化及原始描述两条显示路径统一追加；加入完整、无条件的自身卡EnergyCost.UpgradeBy常量变更静态投影，并显示双语基础耗能变化。只读取IL和纯候选数据，不执行第三方初始化或回调，不改真实卡、Run、RNG。夹具正例投影-1，含额外调用的反例拒绝投影。当前Lightweight等经第三方ChangeBaseEnergyCost辅助方法并记录AppliedEnergyCostChange，未被此受限投影接受；关键词和可靠费用增量是部分预览，不等于任意卡牌最终费用或全部动态属性预测。未知部分保持原始描述。

验证：最新Loader/Stable/Beta开发构建0警告0错误；独立测试各134项通过，新增可靠零输入、Fortress构造、Bite阻断及费用投影正反用例。正式目录见artifacts/phase3/8b-final-directory-diff.json；三组原始报告见artifacts/shared-sessions/admission-{Stable,YuWan,Beta}/admission-cold.json。旧探针Rejections反射重载已修复。探针flow仍报Test plans did not all run，本轮不将其作为完整正式应用流程通过；目录中的Pool Count及身份判断可独立核对。此前有效实机、恢复与双端证据复用，未运行大规模效果、完整Run恢复、联机或未知Mod验收。

直接Content项目--no-restore使用旧还原状态曾缺BaseLib类型；改用既有Loader根项目编排Restore;Build后双变体成功。首次目录失败为旧探针反射歧义，修复后重跑目录成功。宿主均复用并按共享锁脚本恢复，失败暂存按现有规范保留。此前“执行预算限制”停止记录属于自主判断，不是已经触发的系统硬限制，不再作为停止理由。

### 8C 部分原生卡面与完整预演隔离边界（2026-12-05）

正式代码新增NativeCardPreview.CreatePartial，并在EnchantScreen选择候选时接入。目标仍由_selectedCard持有真实实例，预览副本只交给EnchantCardSlot/NCard，确认及机会消费继续使用原实例。使用原生ClonePreservingMutability保留升级、本地费用、关键词及动态变量数据；不使用会登记到Run的CardScope.CloneCard，复制后清空Owner、设置IsEnchantmentPreview。仅把已有可靠关键词／常量费用数据交给原生AddKeyword、EnergyCost.UpgradeBy及FinalizeUpgradeInternal，不执行第三方模型初始化／重算／属性钩子。无投影、第三方卡牌、已有附魔／负面附魔或第三方动态变量时，在克隆前降级原卡，不清除原卡状态。标明部分预览／原卡降级，避免误认为完整附魔后卡面。

修复选择预览后切回普通候选时仍留旧副本的问题；ShowCard等待一帧后同时校验容器、当前节点和对象有效性；选中状态也校验候选与真实目标实例，避免快速切换和关闭后更新旧节点。源卡、资源、Session和候选参数均不被预览替换。不增加模型、Mod或辅助函数允许名单，不扩充IL识别作为8C主要路径，技术准入仍86/87。

完整原生实验使用正式候选合法参数和原第三方模型，在现有隔离宿主中执行EnchantInternal→ModifyCard→FinalizeUpgradeInternal，再由NCard显示，与CardCmd.Enchant实际结果对照。Stable五例：Lightweight(0→1，原生预演费用0)、BloodEdge(0→3)、Bulwark(0→5)、AncestralVigor(0→1)、TimelessWisdom(0→1)；Beta为UniversalSpiral(1→1)。升级卡费用、关键词、动态变量、附魔身份／Amount和描述一致。源卡未变。正式候选选择、重复6次选择与关闭的对照中，源卡、金币、HP、Gameplay RNG未变，机会提交回调0次。部分投影重复12次的副本无Owner、无CardScope且未登记到Run；RNG序列化显式IncludeFields，不能用空JSON作不变证据。

正式界面的AncestralVigor、TimelessWisdom现在能在卡面显示新增消耗及相应原生描述；Soulbound、InheritedGuard共享同一投影路径但本轮没有另做窗口实测。当前正式Lightweight仍显示原卡1费并明确降级；隔离实验0费不等于已接入正式实时完整预览。BloodEdge、Bulwark、UniversalSpiral的完整附魔卡面计算也仅是隔离实验，正式界面继续降级。尚未接入通用伤害／格挡／第三方动态属性／附魔标记的安全完整卡面。

开发验证：Loader/Stable/Beta构建0警告0错误；Stable、Beta独立测试各138项（包含20次升级及原费用／事件不变、克隆前拒绝带陷阱的第三方卡牌、无投影降级）。稳定宿主的5项图形用例及Beta的1项图形用例已取得有效结果并正常退出；固定证据在artifacts/shared-sessions/8c-preview-{Stable,Beta}/admission-cold.json，截图candidate-Lightweight.png、candidate-AncestralVigor.png及preview-cards.png。本轮只执行预览针对性用例，不执行全110项生命周期／联机，也不重跑8B全目录。

测试修正：升级后的预览高亮与实际收尾文字曾不同，统一FinalizeUpgradeInternal后一致。测试宿主旧PCK缺新本地化键，改为从源JSON在已隔离的探针初始化中用原生PckPacker建立临时覆盖包，最终截图文本正确；独立Godot打包器因用户目录／启动问题未成功，未将它计为通过。Beta探针必须使用Beta程序集编译（UpgradeInternal有可选bool参数），不能复用Stable探针。Beta早期主菜单启动未结束就退出导致超时／退出异常，推迟到启动稳定后再运行已正常退出；失败现场继续按宿主规范保留，没有把失败轮记为通过。

未解决的实际技术阻碍：NEnchantPreview不是执行沙箱；CloneCard会登记真实Run，复制保留Owner，ModifyCard进入任意第三方回调，脱离Owner也不能阻止静态单例／管理器／异步任务访问真实游戏。现有游戏API没有可提供这些隔离保证的通用上下文接口。不能在真实进程先试跑，再依靠快照回滚或异常捕获宣称无副作用。独立测试进程中的成功不能授予正式进程回调安全性。更广完整预演需要真正的执行隔离或原生纯属性计算契约；本轮没有实现产品级隔离工作进程，8C完整目标未结项。已可安全落地的部分原生卡面已实装，而不是仅记录可行性分析。

### 核心契约开发及集中验收收尾

按最新授权将完整卡面降为辅助，暂停回调沙箱与新增IL投影规则；并未将隔离实验宣传为正式全属性预览。正式修改：ModelAnalyzer将CanonicalVars识别为展示提供器，独立不透明显示路径降诊断，实际初始化／保存／复制路径仍检查；扫描缓存修订13。Bite因此通用准入，默认开启，无逐模型或私有字段逻辑。ThirdPartyCandidate不再因CustomPresentation强制原始未格式化描述。EnchantOptionSlot始终尝试原生Title／ShowAmount／DisplayAmount／DynamicDescription，异常才降级原始本地化说明和可靠Amount，并标记降级；图标错误不影响说明。

窗口复核发现并修复MC实际缺陷：手动加载IconPath绕过第三方对原生Icon getter的补丁，UniversalSpiral出现NOPE占位图。现优先displayModel.Icon，失败才路径降级；Beta实际复核nativePath与shownPath均为spiral.png，而IconPath仍missing_enchantment.png，窗口已查看确认正确。87项displayAudit全部通过原生图标一致、原名称和动态说明一致；没有第三方初始化预演。

目录Stable80+YuWan6+Beta1=87，85通用+既有2版本绑定；较8B只新增Bite，无回退，内部载荷仍排除。图形真实宿主中87真实第三方模型依次经过正式候选生成、实际UI词条、选择与ConfirmEnchant，应用模型／参数正确、只消费一次、重复确认无二次提交。不是87场真实战斗。61项额外记录原生说明应用前后一致；其余26项已有参数和原生格式化证据，不为新增测量重复已通过应用。负向102组原生不适用组合+87组已附魔卡=189组通过，空候选不产生可用候选。现有书本4%／15本上限／50%衰减、槽位和三级设置未改。

代表窗口已查看8项：AbyssalEcho、Destiny、LastStand、Lightweight、SealedBlade、ArthropodKiller、Bite、UniversalSpiral。Lightweight羽毛和原生减费说明正确，正式候选卡面仍原费用并明确原卡标签。Bite说明14中毒，实际效果读取自身Amount；复制说明绑定属于已知第三方展示缺陷，不再当严重风险。历史第三方84/87代表效果达预期，Bloodline Memory／Comet／Phantom Copy三项预期未达保留，不能因此宣称87完整功能通过，也未认定MC责任。

本轮Bite完整Run恢复：core-bite-restore-YuWan，input2/effective2、相同规则／候选、Gameplay RNG不变，版本／目录／缺模型拒绝通过。真实双端7a-Stable-d267c15882034f23bd1cd02499af96e2，Host Sharp3、Client Bite2成功，重复／过期／状态一致验证通过。首次本地网络连接在应用前失败，7a-Stable-3f134bb1cb50412798cf0625d99e6fdd保留；经自动审批允许127.0.0.1重试后通过，不能把首次失败算成功。未逐附魔重做完整生命周期和双端。

必要验证：core-build.log Loader和双Content构建0警告0错误；core-spec-Stable/Beta.log各138独立断言（包含合成契约与真实DLL元数据，不是138游戏实测）。图标修复只涉及UI读取，复用有效应用／恢复／联机证据，仅追加87展示复核，cases.applicationEpoch保留实际应用构建。Run-CoreAcceptance.ps1按模型保存结果、支持批次／续跑，DisplayOnly与LegalityOnly独立；三套Suite共享锁必须顺序执行。一次试图同时启动Beta被共享锁拒绝，未启动游戏，Stable结束后顺序重试成功。两个现有宿主finally恢复，不新建完整副本。所有固定报表更新；未提交、改版本、发布、改Steam安装或开放普通Run。

### K06 三项同条件效果对照完成（2026-12-10）

Stable v0.111.1、MoreEnchantments0.4.14，取证与运行DLL SHA256一致6EB42F38F966BB7E648FD952CF02BFE668A6A0A91D52793D36DBA4DEBB3A6287。复用原宿主、相同种子／DefendIronclad／未升级／作者EnchantersTable／原生开局管理器。作者组调用商店与作者附魔台实际使用的MoreEnchantStack.Apply、Decimal.Zero；MC组走正式Session候选、SelectCandidate和ConfirmEnchant。未完整自动化作者商店支付及选择UI；对照覆盖其真实应用入口及后续战斗，不把该范围写成完整获取UI验收。MC夹具需要测试隔离池，清除测试Session冻结规则引用并添加15书只发生在夹具，未修改正式玩法或开放Run。

Bloodline Memory：旧测试输入1与可靠原生0不一致，已纠正。两组均在第一场将战斗实例费用设0后出牌，第二场费用1。观察证据显示OnPlay运行、LastCost=0写回永久牌组；管理器实例存在、回合代理运行，下一场未调用该模型AfterCardEnteredCombat，因此恢复费用代码未执行。当前原生实现将开局恢复放在该Hook，但游戏PopulateCombatState对永久牌组克隆后DrawPile.AddInternal，不调用该Hook；CardPileCmd在新卡入战时才调用。属于当前版本原生开局生命周期缺陷，非MC参数／调用差异。不补写第三方效果。

Phantom Copy：两组输入0→1，永久牌组附魔后入战，均没有新增虚无副本。观察只有回合代理，无PhantomCopy.AfterCardEnteredCombat；其唯一生成入口依赖该Hook且要求DeckVersion存在。与上述原生初始牌组入战路径不触发Hook一致。当前版本原生生命周期缺陷，不实施MC代发Hook或专用复制逻辑。

Comet：两组0→1，第4回合（推进3次）均有新复制卡回到手牌，费用0，附魔已按作者设计移除；原实例仍在牌堆外。旧断言追踪原实例，因此错误报告未返回。已修正观测新生成卡与手牌，而非改第三方业务；两组effect-pass。作者原代码CreateDetachedCardCopy与PendingReturns保存新卡，TickReturns将其加入手牌，符合实测。

证据入口：Probe.MatchedEffects.cs、Run-Integrity.ps1；matched-core-{bloodline,comet,phantom}-Stable/effect-results.json为正式MC调用组，matched-{bloodline,comet,phantom}-native-Stable为作者应用组；matched-observed-*记录无副作用观察前缀的callback-observations.jsonl与state-diagnostics.jsonl；Comet最终正确断言在matched-return-{mc,native}-Stable/effect-results.json。旧失败报告保留，不覆盖成成功。初轮夹具冻结规则拒绝及后续修正单独保留，不计效果验收。

结论：三项已定位，无MC独有业务缺陷，无必要正式代码修复；实际修改为针对性测试夹具、Comet断言及固定记录。87/87技术准入、85通用+2绑定保持。当前第三方代表效果达预期85/87（原84加Comet），2项原生开局缺陷；含原版非载荷代表效果107/109，非完整兼容率。未追加全87、Beta、多人或全生命周期重复测试。本轮测试探针构建通过，未改产品代码因此不重复双产品构建与138项旧回归。

唯一队列K06：验收通过（异常定位及测试修正范围）。剩余发布前风险：两项原生效果缺陷须向玩家明确；Bite复制说明绑定诊断继续保留；版本绑定2项仍有适用版本范围；完整生命周期及联机仅代表覆盖；普通Run发布前验收与开放仍需用户授权。完整卡面／沙箱／未知Mod测试仍暂停。下一可执行工作是发布前范围确认后开展正常Run入口与设置／保存／多人代表场景验收，复用现有有效证据，不重复本轮三项。

### 安全属性投影增量（2026-12-10）

本轮正式实现：ModelEvidence新增AddedKeywords／RemovedKeywords集合，冻结候选复制并去重，兼容原单AddedKeyword；NativeCardPreview在安全原生副本上逐项增删关键词，冲突或无效枚举在克隆前降级。沿用已有完整单次关键词变更识别器接入OnEnchant RemoveKeyword，不增加逐模型／Mod／辅助函数名单，不将结果用于准入否决。缓存扫描修订14。费用沿用原生EnergyCost.UpgradeBy计算并由NCard渲染最终值，新增X费和负费用保护，避免把特殊费用当普通数值。原卡／部分卡面标签保留，未绑定真实Owner／Run，不执行第三方OnEnchant／ModifyCard。

实际限制：集合投影消费通道已支持多增删，但现有自动数据生产者仍只提供能可靠识别的单次直接变更，不能宣称未知多步骤初始化已支持。Lightweight辅助函数从Amount求负增量并通过ChangeBaseEnergyCost写费用，现有直接写入投影数据不包含该结果；原生CardEnergyCost仅负责计算给定变化，不提供第三方未知变化的声明式查询。没有增加该辅助函数名单或执行它，因此Lightweight正式卡面仍原费用，描述正确。通用最终费用仅对已有可靠EnergyCostDelta成立，并非本轮新覆盖Lightweight。伤害／格挡原生EnchantDamageAdditive／Multiplicative及EnchantBlock*均为可覆写第三方回调，不能在本轮前提下直接执行；动态变量接口可以展示已知数值，但没有可靠变更数据不能猜测填入。未新增伤害／格挡业务推算，原生动态说明继续使用候选EffectiveAmount，InputAmount只用于正式应用。

独立回归Stable/Beta各140项通过（新增集合隔离和冲突降级断言，沿用20次预览源卡不变与升级保留），partial-preview-spec-*.log。Loader和双Content构建见partial-preview-build.log；本轮无新窗口／战斗／联机测试，不重复87模型验收。87/87技术准入不受预览影响。

唯一队列补充：P01集合消费与费用特殊值保护已实施并开发回归；P02 Lightweight等辅助函数费用来源仍存在具体技术缺口：未提供声明式投影数据，当前不能在不运行回调且不扩大代码解释的情况下获得增量；P03伤害／格挡可靠数据来源同样缺失。不是完整安全卡面结项。继续保留现有原卡／部分预览降级；沙箱、逐模型补丁及未知Mod测试不启动。

### 8C 安全属性投影可行边界确认（2026-12-10，当前权威状态）

本轮按用户要求只核实通用数据来源，不扩大IL识别，不执行第三方初始化或业务回调。结果：当前宿主与已登记模型未发现可供MC直接读取的通用、可靠、尚未应用的属性变更描述表，因此不新增正式预测代码，也不为Lightweight／Destiny设置字段或函数名单。既有140项双版本回归复用，本轮未修改产品代码，不重复构建、87模型或实机测试。

费用：CardEnergyCost.GetWithModifiers(CostModifiers.None)读取当前基础费用（包含已有升级／永久修改），Canonical只表示原始费用，不能代替当前基础值；UpgradeBy执行给定增量并处理非负下限，不能自行推导附魔的增量。Lightweight.OnEnchant先规范Amount，再以-Amount调用ChangeBaseEnergyCost，返回实际变化后写AppliedEnergyCostChange；该字段是应用后用于撤销的记录，不是候选应用前已存在的预测数据。默认0也不能当成“没有费用变化”。同名字段、保存属性或参数类型不证明通用语义。合法InputAmount／EffectiveAmount只确定输入与生效参数，不定义费用公式；不读取名称或说明反推业务。既有EnergyCostDelta有证据时，使用原生接口在无Owner独立副本上计算最终基础费用并由NCard显示；X费／特殊负费用维持保护。不保证全局遗物或战斗环境下的实际支付费用。

关键词：AddedKeywords／RemovedKeywords消费端支持去重集合与冲突降级；自动数据生产者仍仅接入既有完整单次直接AddKeyword／RemoveKeyword模式，不能宣称覆盖常见所有初始化。Destiny包含连续两次AddKeyword及辅助费用写入，现有规则不会提取该整体；循环、条件、Amount依赖、辅助函数及后续生命周期变更仍不预测。原生EnchantmentModel没有声明式关键词增删列表，卡牌当前Keywords只描述附魔前状态。集合通道具备不等于多操作模型自动覆盖，保持降级，不新增分支识别。

伤害／格挡／动态变量：现有卡牌DynamicVar.BaseValue是当前卡牌数据，可安全保留；UpgradeValueBy可以写入已知增量，但未提供第三方附魔增量的来源。DamageVar／BlockVar及Calculated*Var计算会调用EnchantDamageAdditive／Multiplicative、EnchantBlockAdditive／Multiplicative等虚方法；UpdateCardPreview的runGlobalHooks=false仅关闭全局钩子，不关闭附魔回调，不能视作纯计算开关。不调用未知回调，不把EnchantedValue／PreviewValue或描述中的数字当作通用属性变更。原生NEnchantPreview仍需EnchantInternal／ModifyCard，不是满足本轮限制的新入口。

证据：Stable/Beta游戏src/Core/Entities/Cards/CardEnergyCost.cs、src/Core/Models/EnchantmentModel.cs、src/Core/Localization/DynamicVars/{DynamicVar,DamageVar,BlockVar,CalculatedDamageVar,CalculatedBlockVar}.cs及Beta src/Core/Nodes/Cards/NEnchantPreview.cs；实际MoreEnchantments0.4.14同DLL取证core-effect-all-il.txt的Lightweight.OnEnchant／AppliedEnergyCostChange、Destiny.OnEnchant及MoreEnchantmentModel.ChangeBaseEnergyCost。只复用已有方法取证核对，不新增分析器规则。

|任务|当前状态|已实现或尚未支持及原因|接续条件|
|---|---|---|---|
|P01 可靠数据的原生部分渲染|已实施，既有回归通过|原卡升级／动态变量保留，可靠费用增量、关键词集合，无Owner副本和原生节点；原卡／部分标签|维护现有范围，不扩大解释器|
|P02 辅助函数费用来源|边界确认完成，保持降级|应用后记录不能预测应用前；参数无通用费用语义；Lightweight仍原费用|未来存在明确声明式投影数据契约时才接入，无本轮待实施代码|
|P03 关键词常见修改覆盖|边界确认完成，保持降级|集合通道支持多增删，当前自动来源未覆盖连续／条件／辅助函数变更|不以扩大IL规则填满覆盖率|
|P04 伤害／格挡与未知动态效果|边界确认完成，保持降级|原生计算入口仍需第三方回调；没有可直接复用的可靠增量|将来有独立可靠数据再接入，不增加逐模型补丁|
|P05 Amount与原生描述|已实施，保留|展示用EffectiveAmount，标准应用用InputAmount；不将Amount通用映射为费用或伤害|描述异常继续现有明确降级|

本轮边界评估完成；不将8C写成任意附魔完整卡面完成。当前约束内无新的可靠通用来源或待实施修复，不继续投入静态识别／沙箱。完整卡面不是准入条件，87/87不变；技术准入、代表效果和发布前验收仍分列。未提交、改版本、发布、开放普通Run或测试未知Mod。

### References更新及发布前评估：本轮最终事实与未解决条件

核心范围：原三Mod仍87个普通附魔+1内部载荷，22原版不变，核心110行保留。新版实际身份没有新增／删除。More0.4.15的新MVID为c0325bfd-edd2-439d-b2cf-ab85e4cf10d8，不匹配旧0.4.14的两条版本绑定收据；不得延长旧证据。当前Planned、CursedMight依据自身通用固定输入推断重新通过准入并以1→1实际确认，故当前核心87通用自动、0版本绑定；85+2只属于历史环境。

验证分类：Loader双Content构建0警告0错误。独立项目最终各143个PASS（含1个当前包哈希及2个新版事件回归；历史140项明确读取历史fixture，不冒充当前全模型效果）。图形宿主正式候选／确认Stable80、YuWan6、Beta三Mod共87全部通过；Beta前81项与后加6项为增量批次，来源包哈希明确。新版合法性Stable80模型与Beta87模型负向均通过，不把组合数当模型数。人工窗口本轮查看Lightweight与Bite两张，不能声称逐87人工窗口验收；原生图标对象和动态说明自动化随正式流程检查。新增模型ID无，完全未知Mod盲测仍未开展。

实际战斗：本轮新版Bloodline Memory跨战0费、Phantom Copy开局虚无副本、Comet第三次推进后新复制卡0费回手均通过。其他效果引用历史证据，未逐新二进制重测；固定矩阵累计109/109（含原版）代表证据不是当前包全效果签核。Bite的Stable内容来源26cac1b不变，Beta只适配动态变量展示API，捕获实例机制仍存在；保留原生复制说明诊断，无实际中毒／存档／同步损坏证据，不改默认。

生命周期：Bite Stable完整Run恢复、Bloodline Stable完整Run恢复、Phantom Beta完整Run恢复均identical／emptyRestored／rngUnchanged／sameRules／applied为true。Beta恢复首轮用旧probe缺少新模型选取条件失败，更新通用探针并按Beta ABI重编后通过，旧失败文件保留，当前成功以新admission-report／cold.json为准，不能只看残留error.txt。真实本地双端7a-Stable-d3951db556064a3e9a4f01685fbc0485通过；不是全部组合多人签核。全部测试沿用两份宿主，无新游戏副本。

MC正式修复仅涉及宿主Before/After事件根节点分类，保留初始化实际调用边检查，修复新版两项误阻断；未添加逐模型规则。脚本新增SessionLabel／ProfileName避免新版本结果混入历史，新增参数均有格式校验。143项通过且References索引46条SHA检查无缺文件或哈希错误，Excel9表无错误单元格。

|队列任务|当前结论／状态|具体未解决条件及恢复入口|
|---|---|---|
|R01 全面盘点|完成|11源码仓库及发行目录已盘点，含依赖、合集、无包SpireCraft；详见REFERENCE_MODS当前表|
|R02 官方源码更新|已实施，部分构建受阻|全部查官方引用并选定源码；Hex双版及Draw Beta编译通过，EnchantedOfferings／SpireCraft Compile目标通过。BaseLib/Jmc当前SDK语言版本限制，Ritsu需要完整多API构建环境，Multi缺编辑器，其他项目私有／变体API构建条件不齐；未改作者业务。Jmc preview无输出重试主动取消，不是系统强制限制|
|R03 More源码专项|已调查，官方源码未找到|已检查Workshop说明、作者公开来源及GitHub名称搜索，未发现可验证源码／源码附件；只保留官方包与明确标记的程序集分析，不声称证明互联网绝对不存在源码|
|R04 正式包更新|可取得包已更新；SpireCraft受阻|More0.4.15、Hex0.10.4、YuWan当前0.5.13变体、Ritsu0.6.18、Jmc1.10.2及BaseLib3.4.9官方附件取得；其余官方无新适配发行。SpireCraft官方无可下载编译附件，不能以源码构建替代|
|R05 验证后清旧|部分完成，保留安全约束|已删除成功替换的More0.4.14、Hex0.10.3、YuWan0.5.12、Jmc1.10.0；其余不一致发布／源码、不同字节或未验证替代包仍保留，不能达到全References唯一一套。未删除唯一可用包、Git历史或证据。不能为满足去重而先删后验|
|R06 模型核对|核心完成；扩展范围未签核|核心87普通身份无变化；已知扩展来源另注册8／103／1模型，需先建立可信合法输入及普通／载荷分类，不能直接算普通分母。Multi0新增；发现结果见Excel发现审计及reference-extra报告|
|R07 兼容回归|核心通过；扩展候选契约未满足|扩展三个来源候选0，存在参数来源或必要初始化证据缺口及可能过严分析诊断，未强给Amount，不宣称已兼容。没有对这些模型逐项调用／战斗验证，不把无法分析当已确认严重缺陷。当前授权下不能安全执行未知合法输入；待取得可靠通用参数来源再开展应用验证|
|R08 已知风险|核心已复核|新版两项开局缺陷已修复，Comet通过，Bite展示诊断保留；完整卡面为非核心降级。旧版本绑定记录保持历史，不迁移成新包证明|
|R09 综合评估|评估完成，全面发布就绪不通过|可以继续准备三核心Mod范围的候选验收资料；不能宣称全部References已去重／源码可构建／扩展附魔均兼容，也不建议按全面兼容口径进入发布。未知Mod盲测无对象，仍待开展；不开放Run、不发布|

停止边界为上述实际缺失条件及未满足输入契约，不是执行预算或系统硬限制。未解决项保持可接续，不包装全面更新任务已全部完成。下一入口R07扩展参数／初始化契约的有据复核，以及R04缺失官方包／R02构建环境补齐；不能重复已通过核心87测试或重新启动完整卡面研究。

## 发布前第二阶段实施记录（2026-12-10）

当前唯一队列和最终统计见PROJECT_STATUS末尾S01–S06；旧R队列为历史。112模型用途分类全部普通（EO8、Standalone103、Heavy1），技术新增92，20自动参数契约待关联（其中1保存字段保护重叠）。现有87保持；总普通199中179技术准入，不等同实际兼容率。

正式变化：AutomaticContract删除普通外部生命周期／预算／自定义复制／适用性解析不完整的独立证明阻断；原生CanEnchant与真实写入、保存、来源、合法参数仍检查。允许唯一已观测Partial固定输入，禁止不完整范围与未知参数强赋。既有适用性写入检查拆分出实际自身实例字段写入，编译器静态缓存及闭包局部不当成实例状态，缓存revision18。144项独立回归各通过，双变体构建0警告0错误，核心目录Stable80／Beta87不变。

Standalone103注册成功不代表初始化成功：其设置存储调用Environment.GetFolderPath，APPDATA环境变量不足以隔离Windows已知目录；临时Probe通用前置映射两个SpecialFolder，临时manifest只给不在探针依赖闭包中的来源增加探针依赖。官方包、用户目录及正式MC逻辑不改。DOTNET_STARTUP_HOOKS未被Godot调用、初次依赖注入循环均保留失败现场，修正后来源Loaded。不得重用这两种失败作为产品缺陷证据。

UI对拥有动态变量且覆盖RecalculateValues的第三方模型保留原生标题／图标／候选Amount，说明走已存在的原始文本安全降级；不调用未知重算函数。修正Handy／Noxious未初始化变量显示0会误导的问题，降级仍不承诺精确数值。7项图形槽、8项正式候选应用、3项实际战斗（Noxious2毒、Terror99易伤、Heavy底部）通过，细分结果见现有会话。未测完整恢复／多人及全部扩展Beta组合。

逐模型字段已并入原有两CSV／9页Excel（222行）；expanded-model-diagnosis.json是可重生成的诊断输入，含类型、MVID、源码类行号、参数拒绝、原生／MC适用性、设置及实际应用／战斗布尔值。MoreStandalone作者原生Reward amount为ShowAmount ? 1..3 : 1，Ultimate事件为1；20项缺的是自动关联而非作者源代码不存在输入，不写逐模型名单、不扩IL。后续入口按S表，不重复本轮有效测试。

## P0／P1发布前专项（2026-12-11）

唯一队列为PROJECT_STATUS的P0/P1表，S/R为历史。原20参数全部关联并正式图形候选确认20/20，技术新增20，当前199/199普通第三方通用技术准入（扩展112/112），内部载荷1不变。纯ShowAmount参数函数与同模型克隆／标准转发关联，以及事件异步sealed typed模板关联，均在现有ModelAnalyzer内完成；不运行作者奖励／RNG提取参数，不写ModelId或Mod规则。switch目标现完整保留，用于判断调用片段是否可被跳入。不是扩大战斗效果分析。缓存revision21。

Guilt风险C：原生标量int属性setter还刷新DynamicVars，原“必须只有赋值+ret”产生保守阻断。原生与MC同卡Amount1对照，counter2复制／分化独立、真实Run磁盘保存重载、0费5格挡及战后counter3通过。正式trial=false复验通过后按通用标量setter放宽，外部写入获取状态的fixture继续拒绝，非标保存字段仍保护。没有私有字段补丁或重写保存，未声明5战移除及全部特殊费用卡安全。

代表战斗本轮10新模型，扩展累计13；其中原92新增7、累计10/92，另新准入20中Guilt和两Ultimate3个。10模型复制状态、7模型完整Run恢复与恢复后战斗；Wave另有Beta变体验证。具体期望与实测见既有矩阵及effect-results，不能把模型数与场次、多变体相加。实际候选扩展35模型、图形槽28模型。复杂联动资源、全生命周期和联机战斗不冒充通过。

新增MC通用联网修复：在BaseLib＋RitsuLib＋Jmc共存的实际双端，短原生消息Serialize钩子未触发，而Deserialize读越界。最终用已有可靠LobbyRuleMessage做begin:digest确认往返，nonce/摘要/Host身份/ready/参与者均约束；不再追加原生开局消息尾部，不按库名称适配。Offer协议2，旧协议拒绝，MC版本不动。双端Spiky3同摘要、一次确认及消费、重复/越权确认保护通过，Invalid负例拒绝通过；仅事务同步，不是联机战斗。closed generic bus修复尝试产生InvalidProgramException已撤销，失败日志保留。基础组合与核心目录只做本次通用修复相关的增量检查，不开展P2。

UI：description不存在而extraCardText存在时通用回退原文，修复Wave槽位空白；仍以额外上下文提示呈现未计算变量，不调用未知RecalculateValues，不发展完整卡面预演。截图p1-wave-display-Vanilla/candidate-Wave.png已查看。

探针纠错：应启用原生shouldSave；清敌后调用原生CheckWinCondition；抽牌计数排除取出被测卡本身；Beta已存在书本也设置用例本数；回合测试沿用原脚本MarkFtueAsComplete避免教程暂停。旧失败与正确结果分开保留，不将夹具错误归因第三方。P0P1 probe支持cases.json按机制续跑，原3场战斗不重复。

本批最后补充：Wave的Block=5与Guilt的Combats/Energy命名动态变量，修改源实例BaseValue后复制实例仍保持原值，p1-copy-wave-vars／p1-copy-guilt-vars均copy-pass，不新增模型数、不重跑战斗。参数默认值读取只在继承链已确认为宿主时采用宿主默认；未知外部基类和非override同名getter不能形成参数证据，缓存修订21。最终Standalone目录仍103/103，来源和规则与已通过候选一致。

## P2发布前综合验收（2026-12-11）

复用P0/P1有效证据，技术准入保持199/199。扩展112的操作队列为artifacts/phase3/p2-model-queue.json；Sync-P2Queue.ps1按有效结果时间合并，Update-P2Reports.py生成固定CSV及9表Excel输入，不重新运行旧P0/P1报表覆盖本阶段结果。112项均已给出实际状态：98正式候选/应用及自动化图形节点通过，89代表战斗通过（本轮新增76、复用13），5战斗异常，4获取专属效果（3通过1异常），14条件阻断，无未执行待办。75模型新增基础复制状态检查不等于深层绑定或完整生命周期。

P2正式代码修复两项：EnchantOptionSlot改用原生14..18文字缩放、滚动、完整文本提示，避免长原生描述裁切；切换候选回到顶部，清空时移除旧提示。EnchantApplicationReceipt不比较原生EnchantedValue显示缓存，继续比较序列化卡牌/身份/Amount、基础动态变量、费用、关键词及HP。原生Vigorous同卡同Amount4，Host本地卡面缓存10、Client远端缓存6，原始卡牌网络字节及HP相同；旧收据误判并停止Run，证据7a-Stable-1dfbc650bd86449b834bcf2cf1555bce双端receipt-1.json。没有为了收据运行未知RecalculateValues，未放松合法参数或真实状态一致性检查。最终针对性复验见p2-c-vanilla-fixed-Stable/Beta、p2-c-bad-apply-fixed、p2-c-heavy-resume-fixed日志。

Probe.P0P1只扩展测试设施：原生选择器、条件手牌、回合/自然抽牌/资源、正常PlayCardAction队列、书本原生RelicCmd.Obtain、唯一encounterKey及fixtureSignature续跑。Probe.7A复用真实双进程ENet、原生Run及保存恢复，等待GameStartupComplete、关闭原生首次启动声明，并记录只读收据/逐卡序列化诊断。GenerateRooms每端一次，不屏蔽原生校验和。Pincer双端战斗为控制原生AutoPlay及选择同步，不称实际玩家输入队列全部通过。

Guilt真正退出PID27636后由PID2312读取原生完整Run，通过连续五战计数1..5及第五战移除；正常队列Whirlwind仍按原生X支付3能量/45总伤害，CloakOfStars不消耗能量及辉星/7格挡。不是新增8个Run恢复模型：原7模型证据复用，本轮加强Guilt跨进程，另Heavy为未确认机会缓存的双端完整Run跨进程恢复（不等于Heavy附魔后战斗恢复）。

第三方当前发行异常经原生对照：Steadfast旧Exhaust返回签名；三种临时Hex与Forge旧反射参数接口；DemonShield缺失controller getter。Standalone0.12.3.1在Beta0.114初始化Harmony商店目标失败，来源NotReady保护生效。EO默认ModifyStarter在NGame.LoadRun→GenerateMap→AfterMapGenerated对未附魔起始牌再次随机附魔，恢复后新增Inky使整副牌Digest变化，MC的7C拒绝重新抽候选；不绕过保护或重写第三方。全部具体证据与发布限制见PROJECT_STATUS和REFERENCE_MODS。

验证分别记录：p2-final-build.log为当前Loader/Stable/Beta0警告0错误；已有独立152×2测试未受本轮UI/收据变化影响，复用而不冒称新执行。协议2Stable13/Beta3场景通过；随后收据修复不改变协议格式或大厅握手代码，以正式确认及异常应用专项复验其事务影响。尚未开展未知Mod盲测、全199生命周期或人工全量窗口签核；不发布、不开放普通Run。

P2断点收尾核验（2026-12-12）：末批Stable b374bb474c1945a5a4d079c774822734、Beta ecc49242f2724342aa81bd95ca94b0d4真实双端确认均已通过，每版4份cache/base/amount正负断言，共8份完整有效结果。仅补记此前未更新的任务状态，未重跑模型或批次。固定Excel9工作表、两CSV各222数据行与JSON逐单元格一致，16协议场景及112模型状态核对通过，无Excel错误；历史拒绝分析明确标为历史准入前，不作为当前阻断。宿主盘点仅原两份完整游戏，锁空闲且无交换/备份残留，无游戏/构建进程。P2当前可执行范围收尾，外部发行及依赖风险保留，不发布或开放Run。


## N原生目标与风险收敛（2026-12-12，实施中）

已修改正式CheckStandardCard移除三类牌限制、Unplayable及重复CanEnchantCardType，仅信任完整原生CanEnchant和必要已有附魔/可变卡/参数范围；异常记录模型及卡ID，只拒组合。原版候选与确认也复用该异常隔离。HasCandidate已是各启用池并集，UI/Host/确认沿用同链，无需改交互。保存字段形状证明降为诊断；静态关键词投影不再使实际应用ResultMismatch。原模型身份、绑定、实际Amount、来源Ready、参数及机会保护不变。

测试：新增合成NativeSelective（类型辅助拒绝但完整CanEnchant接受）和ThrowingEligibility及第三方状态卡。Stable/Beta各164独立断言通过；原生例外日志包含模型与目标。native-target-curse-corrected-Vanilla两项AscendersBane图形/正式确认Passed，各commits1；native-target-negative-corrected-Vanilla各600原生拒绝、已有附魔负向通过。首轮夹具仅收普通三类导致NoLegalTarget，已改收集全部注册卡，失败现场保留。Run-CoreAcceptance暂存改取variants/Debug正式最新产物，不再误取旧phase2/bin。

config/KnownRuntimeIssues.json为独立风险数据，精确发行MVID两项默认关闭及EO来源恢复警示，不参与准入、参数或业务调用。默认关闭使用既有单模型开关并加双语说明，显式开启仍尊重玩家选择；新MVID不继承旧问题。原版22局部安全规则、概率/书本/等级/物理槽位未修改。最终当前代码双版构建native-target-build.log0警告0错误。

既有报表校准：89份战斗记录保留，其中6项PartiallyVerified；10项历史battleEvidence直接索引补齐。复制按同一copyParity标准计78，不因3种Hex战斗失败丢掉其复制通过。获取4项继续单列，明示确认后复制+原生获取同步，非确认即时收益。当前候选100=原P2 98+新2，12环境条件不足，2新目标战斗Untested；技术199保持。Excel在N3风险结论完成后统一更新。


2026-12-12 N阶段完成：正式目标链以完整CanEnchant为主，撤销类型、Unplayable和冗余类型辅助前置否决；保留现有已附魔/所有权/等级槽位/参数/来源就绪/机会保护，原22原版局部兼容安全规则不扩成第三方全局排除。保存形状静态证明降诊断，关键词预览不作应用成功门槛。native-target-build.log双Content+Loader零警告零错误；native-target-spec-Stable/Beta.log各166PASS。真实DarkCandle/Haunting在AscendersBane候选及确认通过，普通不适用目标拒绝；Status/第三方特殊来源使用无业务副作用的代表夹具验证通用链，不冒充对应第三方模型完整实机验收。

EO进一步同条件定位：原生移除MC36补丁remaining0仍恢复新增永久附魔，连续新进程恢复再次变化；作者ModifyStarter=false未保证客户端有效，因为设置消息被开局缓冲。受控双端显式作者初始化关闭后1d76151f7802405abc585f330ad0466a MC恢复通过。产品未调用作者SyncFromConfig、未修改作者字段，使用通用版本风险元数据BlockMultiplayerRestore在管理多人存档的lobby预检及FromSerializable入口保护。ac9bb501b15d44c7b2d12c5e171a4407两端started=false，明确风险拒绝，未进入LoadRun；Heavy73ae9f7958dd467ab847a5d55b552d86双端正常完整恢复，候选/空结果/RNG/一次消费通过。实际EO对照在Stable完成，Beta构建/共享保护单元回归通过，不冒称BetaEO恢复实际验证。

权威9表Excel与两CSV222行一致；Verify-P2Final.py只读复核原16协议/8收据证据。199/199技术准入不变，候选100=98+2，89战斗记录含6局部证明，复制新增78，获取3通过1异常单列，仍12依赖不足；本轮未重测全部199、不做未知Mod和完整预览。唯一队列见PROJECT_STATUS文末N段，旧P2数字保留历史。


### E第三方生态与最终玩家流程（2026-12-16）
正式代码边界检查未发现原版角色ID、固定角色数量/来源或原版卡牌模型类型允许名单。发书逐Player，机会和同步以NetId/牌组位置绑定，原生适用性、实际模型、原生CardCmd及保存链保留。原22局部安全规则为既有MC玩法限制，依赖标签/属性而非卡牌来源；新修复读取第三方Tags等属性异常只拒绝当前原版附魔组合。NativeCardPreview的宿主类型检查仅用于安全投影，第三方卡退回原卡渲染，未成为正式准入条件。

正式新增：KnownRuntimeIssues增加单人及最大幕数风险范围；EO0.0.7精确MVID只在MC管理第一幕SP/MP恢复前拒绝，第二幕起解除该风险规则的过度拦截。EnchantRunSave在最终FromSerializable之前保持保护，正常单人继续按钮另作预检并显示双语来源限制，保留文件、不误称文件损坏。图标/描述第二次降级失败可用模型身份展示，卡牌预览异常保留候选及确认；未知第三方战斗异常不全局吞噬，应用中异常仍不确定锁定，应用前拒绝释放，未改消费或概率。

ecosystem-build.log双Content及Loader0警告0错误；ecosystem-spec-Stable/Beta各170 PASS（原166加单人/幕数及自定义Tags异常组合隔离）。没有扩展ModelAnalyzer IL规则，没有逐Mod/角色/卡牌/附魔的生产兼容适配，没有增加完整宿主。具体新原生玩家链、MP组合、EO原生对照和部分记录集中在ecosystem-results.json原始结果索引及PROJECT_STATUS唯一E队列，9表及CSV沿既有构建脚本更新。

测试条件与纠正：默认GameMode.None不发书，正常测试显式Standard；Beta需既有战斗/洗牌/火堆教程前置。真实角色在Hex强化战斗中可正常死亡，原生删除Run不是保存失败。没有通过改生命/能量、强注附魔或改正常概率来让单人流程通过；改进自动选择攻击与低生命敌人的正常出牌顺序。MP15本/Host17%和目标卡CreateCard获取是明确机制夹具，不能冒充默认掉落完整路线。NativeStart完整执行NGame.StartNewMultiplayerRun，不能再等已关闭的MainMenu；须保留加载阶段记录。网络RequestEnqueue重建动作，原提交对象State不代表实际执行；完成事件必须订阅实际执行实例，并在效果完成后取值。Reprogram集中是负值变化，不能只看CanonicalVars的正BaseValue猜符号。

原生EO Standard清洁牌组安装后未MC获取即在加载新增附魔；关闭作者ModifyStarter单人对照不变。已验证菜单限制提示图形、Save不变/无Run加载，第二幕后规则放行只作策略层验证，不声称完整后续幕原生路径实测。旧目录88误解释额外原版模型已纠正：包含内部载荷ExtraEnchantCarrier，普通核心87，载荷50代表卡原生拒绝并不在普通候选；不把登记调用目录数量当普通兼容率。

当前Steam只读核对为v0.115.0/public-beta、build27301894，Loader目标及本轮宿主仍0.111.1/0.114；0.115源码存在不等于适配完成。Standalone0.12.3.1三参商店补丁对不上Beta0.114四参接口，属上游ABI初始化失败，不影响Stable及其他来源。未擅自适配/替换宿主、不修改Steam、不改MC版本、不提交或开放普通Run。


E断点收尾核对：124962de18364e709be2b45a1d2afe67双方原生执行记录4份Finished，两玩家三项属性变化−1/+1/+1一致，原生跨来源出牌与保存恢复阶段均实际完成，直接复用并归档，没有重测。七组单人及四组双端组合原始JSON完整；现有双Content/Loader0警告0错误、各170独立回归继续有效。本次主要完成缺失归档、报表同步与最终边界核对，无新正式行为代码变更。

命名采用附魔台/Enchantment Table；内部技术名称保留，全面界面/按钮/本地化规范化登记为后续用户安排。未进行无关重命名，也未开放普通Run、改版本或提交。E结果按实际夹具和宿主记录，不宣称自然完整地图或所有第三方机制通过。

2026-12-16断点收尾：复用已完成跨来源联机实战124962de18364e709be2b45a1d2afe67；仅补Pig双端Ancient用例6e014cf921874faaa8fa1fff0785d86f，正式入口/选卡/确认与机会关闭通过，治疗0保持HP60。测试驱动避免重复进入原生Neow，并按Ancient配置读取治疗比例；无新增正式代码改动。既有双版170项及构建直接复用，不重跑199项。

### F阶段：普通游戏正式接入及最小干涉（2026-12-16）
本次用户明确授权第三方兼容进入普通游戏，替代历史开发隔离要求，不授权发布或版本变更。普通新Run由本地偏好创建冻结规则；联机由Host有效设置建立协议2目录，Client沿用Host快照，不能用本地设置重建。旧Run继续保留原冻结规则，不在恢复时悄悄改变概率或启用状态。
EO原作者AfterMapGenerated在第一幕遍历牌组调用TryEnchantInPlace；ModifyStarter是作者公开选项，恢复重新生成地图同样执行，未标记仅新Run。无附魔台补丁原生对照已复现，再加载也可新增永久附魔；不能仅凭此认定附魔台引入数据损坏。移除来源级首幕SP/MP恢复拒绝元数据，不改作者代码、配置、RNG或结果。通用已抽候选摘要失配仍关闭该次机会、防止重抽，不阻止整个Run；未确认事务、冻结目录/版本不匹配及实际网络分歧保护保留。
最低调用条件仍为真实身份/来源初始化、可构造实例、可靠合法输入、原生目标条件及明确技术风险。普通效果不透明、预览不完整、缺少逐项战斗/复制/恢复/联机记录不作独立门槛。历史参数证据只能补充合法输入，不再把当时测试的卡牌范围传入正式候选及确认；原生适用性主导目标。当前未知模型通用夹具及设置/概率回归复用并按改动重跑，不等同未知Mod盲测。
本轮不修改任何正式玩家文案；旧“普通Run不读取”提示保留至后续用户统一审查，此文字不再代表正式运行机制。来源恢复限制提示因对应风险条件移除，不再显示为现行强制限制。

F最终验证入口：formal-open-build.log（Loader+双Content零警告零错误）；formal-open-spec-Stable/Beta各170。生产路径普通开局证据为formal-open-native-curse-corrected-Vanilla、formal-open-pig-Beta、formal-open-no-third-Vanilla；源码探针无隔离启用调用。EO管理单人完整恢复formal-open-eo-managed-Vanilla保留37补丁，第一幕新增Inky/Goopy且规则恢复。多人97852b14e410488b850e4ffff8fade53实际Host/Client启用及概率偏好不同，两端正式候选及确认/状态/未选卡/机会通过。来源设置、单模型及位置掩码、概率/衰减、非法参数和未知合成模型由170项回归覆盖，不将夹具称真实未知Mod盲测。历史16协议/8收据及未受影响效果证据复用。固定Excel/两CSV同步通过，正式文本及manifest哈希未变。

EO本次样本为清洁原版起始牌恢复后出现Strike上的Inky及Defend上的Goopy；源码实际遍历当前永久牌组，不限初始牌身份，按作者设置/概率/原生适用性执行。公开起始牌附魔选项属于明确设计；恢复重复执行是否有意没有单独作者说明。
### 2026-12-16 G 通用调用与恢复

原逻辑把存档内规则完整性与加载时重建的全目录相等混为一项。旧版安装变化拒绝是根据调用链及不同摘要推得，未把每种旧版失败写成实机复现。现保存时保持规则、偏好和有效目录，恢复时先验原摘要再收窄。新规则18，旧17按原结构读取，版本号为内部规则编号。联机大厅及运行消息使用3，16位卡牌表示未扩宽。附魔台未改玩家配置格式、文案或玩法。没有通用公开合法输入查询 API，继续复用模型默认和作者原生关联。未找到证明可安全放行换模型、瞬时解除并保留永久效果的通用依据，保留原绑定保护。

- 实现入口为 EnchantRunSave、RunEnchantmentRules、EnchantSession、ThirdPartyPool、RegisteredEnchantmentCatalog、ModelAnalyzer 及 NativeRoutes、ModelEvidence、EvidenceCache、ThirdPartyCandidate、EnchantController、HostEnchantOffer、LobbyRuleMessage、LobbyRulePreflight、EnchantRunNetwork、EnchantApplicationReceipt、EnchantmentAmountProtocolPatch。EnchantScreen 按原物理槽绑定。tests/ThirdPartyEnchantments 的 Program 与 Fixtures 补充边界。G2 与 G7 共用目录构建逻辑，合并实现以避免重复修改。
- artifacts/phase3/g-build.log 为最后 Loader、Stable 0.111.1、Beta 0.114 构建，0 警告及错误。g-spec-Stable.log、g-spec-Beta.log 各213条 PASS，含原回归。对照 F 的170条新增43条断言。27组模拟来源、提前排序、单一损坏、重扫及缓存、超限默认、重复身份、迟注册、Harmony 改写恒假、实例计数、类型缓存、金币 setter、异常组合、载荷、冲突与分支、选择器零输入正反例、动态结果与边界均在独立夹具中。没有安装27个发行包。
- 以下相对目录均在 artifacts/shared-sessions 下。g-core-Beta/admission-report.json 真实注册88，普通87含 HextechRunes 涡旋，ME_EXTRA_ENCHANT_CARRIER 因依赖独立保存输入而无固定输入推断。g-corestable-Vanilla 同样排除该载荷，未装 HextechRunes 时仅86普通。g-fixed1-Vanilla、g-fixed2-Vanilla、g-dir3-Vanilla 分别103、1、8，均为显式原生固定或范围，不依赖后续修正的固定效果推断。按身份与表格核对199项、默认197项，无普通项目退出。登记不证明实战。
- 初查 g-dir0、1、2 仅用于诊断。KafkaMicroCurrent 的缓存写入及 Heavy 的异步选卡被误判，已修正通用条件。前者缺联动目标仍由原生拒绝。零输入关联到同一谓词、随机选择器及明确类型集合，实际补零为 Bloodline Memory 与 Return to Hand。普通参数仍不得从所有分支不明的入口合并。载荷纠错前的 g-dir0 中87包含载荷，不能当作87普通。
- g-vanilla-Vanilla 与 g-pigbeta-Beta 的 player-flow.jsonl、effect-results.json 为普通开局、获书、正式候选及确认、后续战斗、磁盘重载，分别 Ironclad/Adroit 与 Pig/PigStrike/Sharp。房间放置受控，不宣称自然地图全程通关。g-import-Vanilla/admission-report.json 为将前者真实磁盘档在含86普通模型的新进程反序列化，本局仍0。另对该存档内存副本注入1和65537，原生 JSON 往返及实例恢复原值，摘要不同。g-restore-Vanilla 的 admission-report.json、player-flow.jsonl 用真实新局配合故障夹具核实本地设置变化、坏摘要、挂载缺失、已抽三槽中缺一保留另两槽、再选无重抽或消耗及多人未决拒绝。来源移除、二进制变更、分布变化使用独立目录夹具。
- Stable 双端 7a-Stable-0e9927db4494436a83cecd7bab697ef2 的两端 result.json、receipt-*.json。Pig 原生开局、PigStrike 获 Blood Pact 0→1 与 Last Stand 0→6，牌组摘要一致、未选卡不变、机会关闭。15本与17%等为受控测试条件。7a-Stable-1c03008ad9414736bebcdfd2a4ea0402、7a-Beta-a645c3edd1644d3ea133aa0cdc069220 的 client/invalid-offer.json 确认注入单项坏身份后客户端整组关闭，重选与原三槽完全相同，两端完成确认。Beta 双端 wire-boundary.json 实际写读0、1、255、256、65535，拒绝负1、65536与 Int32 最大值。
- 7a-Stable-04ad6658e02e4069bdca9783b336f5d2 将大厅版本改为2，双方均以 ModMismatch 拒绝。7a-Stable-4ca0b217764241008bc2ad0967f41afa 故障注入应用摘要错误，房主日志明确因回执分歧停止，两端均未报成功。7a-Stable-3465bf0e9af949b69154ff943c92bf27 载入 7a-Stable-97d6c3aec6554aaaaec5563d40dd607c/open.save 真实规则17存档，双方候选相符、空缓存恢复、RNG不变、机会一次消费，重试被拒。历史16组协议2和8组收据保留原证据，不视作协议3全量通过。
- 单人及双端场景按变更点分批验证。载荷修正前的流程证据仅证明对应流程，最终载荷以修正后正式目录为准。复用 F 原生诅咒、E 载荷50目标、EO 原生对照及历史模型战斗证据。没有执行199项实战复测、未知模组盲测或 Beta 0.115 验收。
- 最终载荷修正后 7a-Stable-1cedd5735a3348c2b05b0d2f1b66243f 的 host/original-cached.jsonl 是原槽0、1、2。夹具仅让房主槽0复核失败，client/original-items.json 收到槽1的 Overdraw 与槽2的原版 Spiral。再次注入客户端身份错误后整组关闭，client/invalid-offer.json 显示重选两项不变。双方 result.json 均成功，机会及过期请求保护正常。工作簿9表保留，两个主表分别与CSV的222行按单元格核对一致。

## v0.1.7 · 2026-12-18

- 适配 Stable v0.111.1 和 Beta v0.115.0，BaseLib 编译接口 3.4.5，运行至少 3.4.9。
- 普通新局可使用第三方附魔，支持按来源和单项配置。第三方角色及卡牌可参与附魔，按模型原生条件筛选目标。兼容功能仍在测试，参考集 199/199 仅指普通附魔技术准入，效果、生命周期及多人覆盖另计。
- 改进单人读档的冻结规则恢复、多人候选及确认同步。更新中英文设置和提示，选择词条时保留附魔前卡面，确认后显示实际变化。正式导出排除隔离测试入口。
- GitHub 复用 H8 原始安装包，不重新构建。工坊清单对照及合规待办见 PROJECT_STATUS.md 的 H9。

## v0.1.8 · H10 多重附魔

- 统一 Loader 与双 Content 同步到 0.1.8，保留 BaseLib 最低 3.4.9。不引入多重附魔硬依赖。原生过滤后检查是否能读取真实结果，火堆复制选项也识别额外 Clone。卡牌归属、原生适用、参数和机会检查仍在，未恢复实时预览。单人和多人以原生序列化为准，恢复时检查已附着模型的注册身份和目标。收据摘要覆盖集合，仍须同版联机，未改协议号。
- 发行库实测 3.0.0/1.2.1 双版与 2.6.5/1.1.1 Stable。GetEnchantments 读取实体，GetAdditionalEnchantments 不含主附魔，GetGameplayEnchantments 在旧版另有过滤。默认不解析私有载荷。安装库后相同蛇被原生拒绝，未安装时蛇 2 + 2 合并成 4。独立同名实体按新增引用识别，未取得同名分实例实机样本。
- 最终 ZIP 证据位于 artifacts/shared-sessions。r2multi 两版打击伶俐 3 + 锋利 3，实际 20→11、格挡增 3。r2mxmultimat 双版与 r2mxmulti265 Stable 各 27 次，22 应用、5 原生拒绝，复制一致。上限 2 通过外置夹具设置类型上限，原库自行判定，额外数值改变可改变牌组摘要且还原后一致。r2mxmat-Stable 无库 22 次，12 应用、10 拒绝。r2bmultipig 为真实猪角色卡、战斗掉书、受控书数和来源、火堆选择确认、复制及磁盘恢复。r2mpc 使用两个本机 ENet 进程与正式机会确认。隔离测试有房间/卡牌和参数前置，非自然整局。
- 复用同轮零输入修正前、未涉及额外槽位零输入的测试。v18bare、v18single 为关闭第三方与未加载多重库的基线，v18multicapture / v18multiresume 为关闭第三方的单人跨进程恢复与 7 伤 3 格，v18mpb 为关闭第三方的双端火堆、先古及多人恢复。早期 v18multipig、v18mpc 不能作为成功证据。详见 KNOWN_PITFALLS。旧版 Loader 及文件系统合规任务未处理。


### H12 · v0.1.8 r3 参数与大厅回归

YuWanCard 0.114 与 0.115 的 SelfHelpBookPatch 都在选项构造中传入 2，经同一选项的类型和数值读取调用 CardCmd.Enchant。旧版 CanEnchant 通过 brtrue 跳到谓词，新版用 brfalse 跳至返回 false。两种布局都要求基础检查通过且委托谓词与选项过滤一致。扫描缓存修订为 25，契约版本仍为 18。离线对照 MoreEnchantments 81、HextechRunes 1、YuWanCard 6，完整 Rules 在同一分析器下均一致。H11 与 r3 的两版实测目录只有 Beta 节肢杀手从暂定 1 转为原生固定 2。两版核心来源各有 65 项存在输入与预期生效数值不同的规则，继续分开记录。

BaseLib 3.4.10 的 NetClientCustomMessagePatches.TargetMethod 在实际程序集仍取 NetHostGameService。初版 r3 的 Beta 双端三次超时，客户端提示 CustomMessageWrapper 没有接收器。等待大厅就绪仍复现。正式修复按 Harmony 已安装的错位补丁启用现有接收保护。R3Mp 隔离驱动只同步准备时机，使用游戏实际消息、规则握手和收据。

最终包的 Beta 客户端以 NativeFixed 2 确认节肢杀手，主机确认锋利 3，双方已有伶俐。确认及跨进程恢复的完整牌组摘要一致，重复确认拒绝，同名卡未改。会话 r3mpc-Beta-Enchant-94cecf3f4a494d0096beb683fe45f194 和 r3mpc-Beta-ResumeCheckpoint-869df8af07934212b9863ba2af89e74c。


Stable 0.111.1 的 YuWanCard 内容变体与 Beta 不同。追加节肢杀手 2 时，EnchantLib 1.2.1 的 AttachNewAdditionalEnchantmentStacks 可将一次调用展开为两个独立实例，每个数值 1。旧结果检查会拒绝，触发多人一致性保护。现按同类型、同身份、同目标、独立新实例及总量匹配输入校验，另核对有明确要求的生效值。已存在实例必须保留。收据对全部变化实例标记并记录总量。正式设置、存档与协议版本维持原值。隔离驱动按完整实例及数值比较重试前后状态。

最终 ZIP 的双端确认及恢复已通过。Stable 节肢杀手 1+1，Beta 节肢杀手 2。两端均已保留伶俐 3，重复确认被拒绝，同名卡未改，保存前后牌组摘要一致。证据在 artifacts/shared-sessions 下的 r3mpc-Stable-Enchant-55fa626cc6cb4369b8175adb091ddb23、r3mpc-Stable-ResumeCheckpoint-a985df9116e04421adc356b12a55298d、r3mpc-Beta-Enchant-593f7350cb49456fa7fd43b80ff5406e 和 r3mpc-Beta-ResumeCheckpoint-f401e28ca49842e0b1410129e374aa80。前述 94cecf3f 与 869df8af 属于中间包。
