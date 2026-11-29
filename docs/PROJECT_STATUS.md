# MCEnchantingTable Project Status

> 最近文档与路径审计：2026-11-25。本文是当前状态的唯一汇总；实现以代码为准，玩法目标以 `DESIGN.md` 为准。

## 1. 基线

- Mod ID：`MCEnchantingTable`
- 当前 manifest 与用户确认的 Steam 创意工坊正式版本：`v0.1.6`；历史正式版本：`v0.1.5`
- Git 分支：`main`
- 审计时 HEAD：`5593257 chore: update decompiled source and reference mod paths`
- 发布结构：一个 Loader + `lib/release/MCEnchantingTable.Content.dll` + `lib/beta/MCEnchantingTable.Content.dll` + 一个共享 PCK。
- v0.1.5 已发布游戏基线：Stable v0.107、Beta v0.111。当前工作树编译依赖仍为 BaseLib 3.4.5。
- 当前工作树构建目标：Stable v0.111.1、Beta v0.114.0，双变体构建通过，用户已确认完成实机测试并发布，逐项测试记录仍待补齐。Beta v0.113.1 仅用于静态源码审计，没有代码适配、构建、实机测试或发布。

### 当前机器环境快照

- 当前唯一 Steam 安装已切到 public-beta v0.114.0（`release_info.json` commit `a7b9a9c0`；appmanifest `BetaKey=public-beta`，build ID `26909018`）。
- 没有独立 Stable 安装目录；当前可做 Beta v0.114 实机验证，但 Stable v0.111.1 实机验证前必须切回 public 或提供隔离安装。
- 五套反编译工程（Stable v0.107/v0.111.1，Beta v0.111/v0.113.1/v0.114）的 `.godot/mono/temp/bin/Debug` 均存在 `sts2.dll`、`0Harmony.dll`、`GodotSharp.dll` 等核心依赖。
- 当前两个 csproj 已接入新版快照。实际 Steam Beta 安装程序集另行通过编译。
- 项目实际 BaseLib 包为 3.4.5；`References/BaseLib` 是 3.4.8 源码参考，不能混同。
- `artifacts/publish/MCEnchantingTable` 与 Workshop 目录中的现有包均是 2026-09 的历史 v0.1.5 产物，不代表当前未提交文档或未来兼容修改已发布。

## 2. 状态词

- **已实现**：当前源码存在完整调用链。
- **已验证**：有对应版本实机或明确测试记录；编译不算实机验证。
- **已设计**：规则已经确定但源码尚未实现。
- **已废弃**：旧方案不得继续作为当前实现依据。
- **待确认**：现有证据不足，不得当作事实。

## 3. 已实现功能

### 核心进度与奖励

- `StrangeBook` 开局遗物、书本计数和 Act 2/3 普通战进度 Overlay。
- 普通战、精英和 Boss 的书本奖励；事件子战斗通过 `ParentEventId` 排除。
- Act 2/3 幕末余数补偿。
- `BookReward` 自定义奖励、领取动画和保存恢复。
- 书本规则与 Gameplay Config 保存于遗物实例和统一配置中。

### 附魔流程

- 火堆和 Ancient 独立入口；可用、无合法卡、已使用状态及灰色资源。
- EnchantScreen：选卡、移除/替换、确定性候选、候选选择、确认、取消和暂停恢复。
- 候选使用原版 `CanEnchant` 加 `MCEnchantCompatibility` 安全层。
- 最终应用使用 canonical model → mutable model → `CardCmd.Enchant`；Amount 固化在卡牌附魔实例。
- 22 个原版附魔的配置元数据；8 个 UsesAmount 附魔可调 Amount。
- 候选会话按 encounter、玩家和具体卡牌身份确定；重复查看不推进 Run RNG。
- 成功后播放独立随机音效和视觉反馈。

### 机会、保存与 SL

- Rest key：`ActIndex:column:row`。
- Ancient key：`ActIndex:column:row:ancient.Id`。
- 成功后立即更新内存中的机会消费；不由 Mod 强制 `SaveRun`。
- 立即 SL 时附魔与机会一起回退；正常推进到原版存档点后两者一起保存。
- 火堆附魔成功后独立恢复配置比例生命（默认 10%），不调用 Rest/Sleep；Ancient 默认 0%。

### 设置与多人

- Unified Settings v2：书本规则、候选槽、重复权重、22 个附魔、入口开关/回血、恢复默认。
- zhs/eng 本地化；纵向折叠设置页、原生风格 checkbox、Slider + 可编辑数值框。
- Host-authoritative ActiveSessionConfig、指纹和加载中 Run 恢复。
- Rest 本地 chooser/远端 waiter；Ancient 结果和机会同步。
- `SerializableEnchantment.Amount` 16-bit 网络补丁，配置范围 1–999。
- ProtocolVersion 2 只用于诊断；已废弃把 protocol 拼入 gameplay mod identity 的方案。

## 4. 已验证范围

- v0.1.5 以前的旧基线曾完成 Loader 双变体加载、模型注册、基础 Save/Continue/SL 及若干单人/多人回归。
- Unified Settings v2 有纯配置断言和双 Content 编译记录。
- 16-bit Amount 和正常 gameplay identity 已在代码层确认。

这些记录基于旧 Stable/Beta 与当时依赖，不自动证明新 Stable v0.111.1 / Beta v0.114 可用。新版本实机验证均应重新执行。

## 5. 当前阻塞和已知风险

### 迁移前阻塞记录（当前构建和验证状态见文末）

1. `Loader/HostVersionDetector.cs` 的探针仍以旧 API 家族为依据。v0.114 源码仍有 `Rng(ulong)` 与 `AbstractModel.BeforeCombatRewardOffered`，静态上会落入 Beta，但 Stable v0.111.1 的选择结果和同包双分支仍须重新验证。
2. 两个 csproj 仍引用旧反编译程序集；新版引用迁移与混用检查尚未完成。
3. BaseLib 3.4.8 是当前参考源码版本，但项目仍使用 3.4.5；升级策略和新版多人 Patch 行为待确认。
4. 当前只有 Beta v0.114 实机安装；Stable v0.111.1 回归需要切回 public 或提供隔离安装。切分支后必须重新读取 `release_info.json`/appmanifest，不能靠目录名判断。

### Beta v0.114 初步静态审计（未适配、未验证）

- 新资源目录完整存在，含 3907 个 C#、791 个 JSON、1060 个场景文件及 21 个 Debug 编译依赖文件；`sts2.dll` 与 v0.113.1 不同，不能混用。
- v0.113.1 → v0.114 间，当前直接 Patch 目标 `RestSiteOption`、`NEventLayout`、`NAncientEventLayout`、`NRewardButton`、`NDeckCardSelectScreen`、`SerializableEnchantment`、`ModelDb`、`MessageTypes`、`ReflectionHelper`、`StartRunLobby` 和 `RunState` 文件哈希未变。此结论只说明静态目标稳定，不等于 Patch/运行时已验证。
- `RunManager.SetUpSavedSingleplayer/Multiplayer`、`SaveManager.SaveRun`、`CardCmd.Enchant`、`CreatureCmd.Heal` 的签名保持不变；所在文件有其他行为变化，仍需构建和实机回归。
- `RunManager` 新增 `Hook.BeforeActEntered` 并调整 `ActEntered` 时机；这是幕切换、Dread/Blitz 和余数补偿的高风险验证点。
- `Clone` 现在通过 `TryModifyRestSiteOptions` 注入原版 `CloneRestSiteOption`；MC 通过 `CardCmd.Enchant` 获得的 Clone 应走原版链，但必须回归火堆选项共存、保存和多人。
- `NSettingsTabManager` 的 Hotkey binding 新增 owner 参数。当前设置页不直接调用该方法，但 BaseLib 3.4.5 是否适配需单独验证。
- `CardCmd` 新增保留附魔的 `RemoveAllUpgrades`；伤害管线与若干卡牌有变化。暂未确认 MC 不兼容，但 22 附魔的定向组合需复测。

### 玩法兼容风险

- Beta v0.113.1 引入并在 v0.114 继续演进的 Fool、Blitz、Dread 等内容，需要在 v0.114 重新做安全筛选和书本规则定向测试。
- 新版原版附魔行为有变化，重点包括 ADROIT、GLAM、INKY、NIMBLE、SOWN、SWIFT、TEZCATARAS_EMBER。
- Wuppy 等新增 Rest 选项可能与火堆 UI 布局交互。
- 变形卡、星号/X 费用及重放机制是否需要额外限制仍待决定。
- Ancient 固定位置按钮在新事件布局下需视觉与多人回归。
- `EnchantController.TryApplyCardEnchant` 先调用 `CardCmd.Enchant`，再提交机会；若极少见的机会提交失败，方法会报错并返回 false，但原版卡牌修改已经发生且没有通用回滚。正常路径会在调用前复核机会，仍需通过故障注入确认是否需要更强的事务保护。

### 发布前待验证

- Stable/Beta：Loader 选择、模型注册、BaseLib、Harmony、PCK 和设置页。
- zhs/eng 设置 UI：裁切、输入、滚动和 Reset。
- 单人全链：奖励、Rest、Ancient、Save/Continue、立即 SL 与正常推进保存。
- 多人：本地 Screen 隔离、Host 配置、Amount 1/255/256/999、重连和机会同步。
- 新内容高风险卡牌与 22 附魔的定向组合。

## 6. 已设计但未实现

- 第三方卡牌和第三方附魔注册/兼容协议。
- 铁砧、多附魔及其 UI/保存/冲突规则。
- Minecraft 主题问号事件。
- 新游戏模式专属书本掉落规则（若最终决定需要）。
- Missing Mod 的通用预验证或 Safe Uninstall。

## 7. 已废弃方案

- 单 DLL 靠运行时兼容所有宿主；当前采用 Loader + 双 Content。
- 把 `protocol2` 拼入 Gameplay Mod ID/Version。
- 使用 `TotalFloor` 组成附魔机会 encounter key。
- 附魔成功后由 Mod 主动 `SaveRun`。
- 所有 Peer 同时打开同一个 EnchantScreen。
- UI 自行修改卡牌字段或重写附魔效果。
- 旧的密集表格/狭窄 SpinBox 设置页。

## 8. 需要用户决定

- Blitz 的普通战进度与书本奖励是否沿用普通 Act 规则。
- Dread 双 Boss 应按一场还是两个 Boss 奖励结算。
- 变形/替换卡是否允许进入随机附魔池。
- 星号/X 费用和特殊目标卡是否采用更严格的通用规则。
- 所有自定义游戏模式是否始终发放 StrangeBook。

在决定前不要擅自改变默认玩法。

## 9. 下一阶段计划

1. 更新前先做 Loader 识别、程序集引用和 BaseLib 差异的最小兼容修复。
2. 分别构建 Stable/Beta Content，进行静态 API/Harmony/序列化审计。
3. 用同一发布包完成两版本启动、设置、核心单人和多人烟雾测试。
4. 对新版内容执行定向附魔安全矩阵。
5. 完成发布审计后再决定第三方附魔兼容开发。

## 10. 当前仓库非功能性注意项

- 根目录已跟踪文件 `on README.md MCEnchantingTable.Content.csproj` 是一段旧 Git diff，不参与构建；是否删除需要单独授权。
- `.godot/`、`.variant-obj/`、`artifacts/` 被 `.gitignore` 排除，是本地产物而非源码真源。
- 当前游戏安装不存在 `mods/MCEnchantingTable` 开发部署目录；实机加载的是 Workshop ID `3789781705` 的目录。默认 publish 会按 `Sts2PathDiscovery.props` 创建/写入游戏 `mods/MCEnchantingTable`，但本轮未执行。

## 11. 关键源码索引

- Loader：`Loader/HostVersionDetector.cs`、`VariantLoader.cs`、`TypeDiscoveryBridge.cs`、`AssemblyAssociationBridge.cs`。
- 配置：`MCEnchantingTableCode/Config/GameplaySettings.cs`、`UnifiedSettingsUi.cs`、`DefaultSettingsFactory.cs`。
- 遗物/奖励：`Models/StrangeBook.cs`、`Rules/CombatBookRewardCalculator.cs`、`Rewards/BookReward.cs`。
- 附魔：`Enchanting/EnchantController.cs`、`EnchantSession.cs`、`EnchantCandidateGenerator.cs`。
- 安全层：`Enchanting/Compatibility/MCEnchantCompatibility.cs`、`EnchantmentCompatibilityRules.cs`。
- 入口：`RestSite/RestSiteEnchantController.cs`、`Ancient/AncientEnchantController.cs`。
- 多人：`RestSite/RestSiteEnchantMultiplayer.cs`、`Networking/*`、`Patches/BookRulesMultiplayerPatch.cs`。
- UI：`UI/Enchant/*`、`UI/AncientEnchantOption.cs`、`UI/StrangeBookProgressOverlay.cs`。

## 新版实现进展

前文阻塞列表保留为迁移前记录。工作树已改指 Stable v0.111.1 / Beta v0.114 快照，并实现五模式开关、Custom OR、极速 1/2/2 掉落、最终 Boss 余数和对应设置项。Loader 保留双 Content，使用发布版本精确选择。新版实机矩阵仍待执行，实际安装程序集与 Beta 快照不同。

构建验证：Loader 与 Stable/Beta Content 通过，终检 0 错误、0 警告。实际 Steam Beta 的独立引用也通过构建。离线断言覆盖了旧设置迁移、自定义旧值保留、极速零掉落及越界回退、指纹变化、中英文 JSON 和实际 Beta 16-bit 包读写（1、255、256、999、1000、32767、65535）。Harmony 安装、实机、多人和打包仍待验证。

火堆单行自适应布局第一阶段已接入。游戏内点击、Hover、长文本、重复刷新与 Stable/Beta 双端四种开关组合仍待验证。超过 0.75 缩放下限仍无法容纳的选项数保留为后备布局用例。

## v0.1.6 正式版更新内容

- 将 Stable 构建目标更新至 v0.111.1，Beta 更新至 v0.114.0。Loader 根据实际游戏发布版本选择对应 Content，两个变体分别引用匹配的游戏程序集。Beta v0.113.1 仅供静态审计。
- 新增标准、每日挑战、极速、恐惧及自定义模式独立开关，默认开启。新版自定义局的基础模式和自定义开关任一开启即可启用；旧式独立 Custom 使用自定义开关。模式在开局确定，多人遵循 Host 活动配置。
- 极速使用独立逐战掉落，默认普通战、精英战、BOSS战分别为 1/2/2，不累计普通战余数。恐惧沿用普通配置，每个 BOSS 发基础书，最终 BOSS 结算幕末余数。
- 设置页将普通、极速掉落归入书本掉落规则，统一中英文标签及折叠菜单缩进。同名附魔重复权重归入附魔生成。
- 新增默认开启、可关闭和可移除的本地火堆布局模块。空间不足时压缩间距并统一等比缩放，极端数量仍可能溢出。本版未实现换行、滚动或分页。
- 保留原版选项身份、16-bit Amount 扩展和本地选牌／远端等待机制。视觉设置独立保存。

迁移期间已完成双变体构建、配置及单行布局离线断言、实际 Beta 的 Amount IL/基础读写检查，以及 v0.1.5 标记的本地测试包导出检查。上述历史测试包不代表 v0.1.6 已打包。完整双版本实机、旧档继续、多人握手及重连、火堆命中与焦点仍需验证。

用户确认 v0.1.6 已完成实机测试并发布至 Steam 创意工坊。具体用例没有逐项记录，本文的待验证矩阵保留。本机 Steam Mods 的 v0.1.6 六个文件与 2026-11-30 本地测试包 SHA-256 一致。归档检查时本机 Workshop 订阅缓存仍为 v0.1.5，正式上传包与源码的对应关系待确认。
