# MCEnchantingTable Project Status

> 最近发布核对：2026-12-18。实现以源码为准，玩法目标见 DESIGN.md。

> 当前唯一任务队列见文末 H13。此前各阶段为历史快照。

## 1. 基线

- Mod ID：`MCEnchantingTable`
- 当前 manifest 为 `v0.1.7`。工坊上传和订阅清单已核实，审核状态未独立确认。
- Git 分支：`main`
- 发布前基线：`e2e2bfe Release v0.1.6`。
- 发布结构：一个 Loader + `lib/release/MCEnchantingTable.Content.dll` + `lib/beta/MCEnchantingTable.Content.dll` + 一个共享 PCK。
- v0.1.5 已发布游戏基线：Stable v0.107、Beta v0.111。当前开发工作树的 BaseLib 编译接口为 3.4.5，最低运行版本为 3.4.9。
- 当前工作树目标为 Stable v0.111.1、Beta v0.115.0。上一版 Stable v0.111.1、Beta v0.114.0，双变体构建通过，用户已确认完成实机测试并发布，逐项测试记录仍待补齐。Beta v0.113.1 仅用于静态源码审计，没有代码适配、构建、实机测试或发布。

### 2026-11-25 机器环境快照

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

## v0.1.7 第五阶段核心验收

Stable v0.111.1 的 Pig 已通过真实火堆和 Neow 事件界面的第三方卡选牌、混合候选及确认。火堆成功后生命 65→73，Neow 成功后生命 65→65，机会状态变化且再次点击不能重新开界面。两处均通过选牌取消、候选返回、换牌选回、重进复用候选、提交前拒绝和空候选退出。空候选与提交前拒绝由隔离探针注入。共享应用链已有提交失败故障注入证据。

Stable、Beta 开发构建通过，独立测试各 97 项。64 个准入 ModelId 无回退，无第三方时原版候选与下一次 RNG 值不变。核心单人流程可交付用户验收。第八阶段补实战结束后奖励界面点击、未覆盖的特殊费用、升级、重放、变形、动态变量与关键词，以及跨宿主图形和入口级底层应用异常注入。DrawAndGuessMod 缺匹配 RitsuLib，继续暂缓。完整 Run 保存恢复和多人权威配置仍归后续阶段。

## v0.1.7 第六阶段冻结基础

新增显式隔离新局快照，火堆和先古之民共享同一 Run 的原版候选配置及第三方池。设置改动作用于本地偏好。Host 端构造基础与本地摘要已实现。正式联机传输、客户端对账、重连和完整 Run 恢复尚未接入，普通 Run 的第三方候选仍关闭。

第六阶段收尾验证补充：双隔离宿主通过本地偏好逐项 JSON 往返、活动摘要不变及第二个 Run 捕获更新偏好。第七阶段前置方案见 DEV_NOTES.md。测试覆盖及余留项以该记录为准，尚未接入实际多人或存档。

## v0.1.7 第七阶段 A

7A 核心验收通过，允许进入 7B。Stable/Beta 开发构建、各 102 项独立测试、同版本真实双端矩阵及 64 个 ModelId 回归采用既有证据。最低运行依赖为 BaseLib 3.4.9，编译接口为 NuGet 3.4.5。实际 v0.1.6 与开发包混用尚未验证，移交第八阶段发布前验收。第三方结果、候选恢复、正式保存及重连尚未接入。

- 7B 验证其他 Mod 的 BaseLib 自定义消息和 MC 结果消息能否共存。BaseLib 首次升级到修复版时，复测 Client 和 Host 各派发一次，纳入第八阶段依赖回归。
- 7D 使用真实解锁进度的 Pig 验证大厅握手与进度序列化。已确认的是全解锁夹具触发 `PIG1_EPOCH` 序列化失败，真实进度影响待验证。
- 7C／7D 延续 PIT-019 中 16 个附魔的状态专项验证，先确认预期持续范围，再验证战斗、永久牌组、保存恢复及双端同步。

7B 开始接入候选缓存基础。当前已集中卡牌归属校验和候选生成，缓存按会话中的实际卡牌实例区分。Loader、Stable 和 Beta 开发构建通过，0 个警告、0 个错误。正式 Host 候选请求、确认及结果同步仍待实现与双端验收。

7B 恢复点：已加入 Host 提案纯数据及单次确认保留逻辑，复用原版牌组索引与卡牌序列化。两个入口的网络接入、应用回执及真实双端测试待完成。

7B 核心实现及双版本验收通过，等待用户验收。火堆及先古之民正式入口已接入权威消息路径。Stable/Beta 真实双端覆盖原版火堆和 Neow 界面、并发应用、同名实例、机会及生命值结算、换牌与取消、过期／非法／重复确认、伪造其他玩家请求、部分应用失败及回执超时。独立测试 Mod 的 BaseLib 消息能与 7B 同局收发。未穷举更多玩家、跨端预先分歧的牌序、全部第三方私有状态或生产 Mod 自定义消息。普通 Run 的第三方开启策略、64 个准入模型及既定 RNG 保持，完整存档和重连仍未接入。

第八阶段已建立 110 个附魔的功能验收矩阵。现有 24 个模型有代表效果证据，86 个待补；64 个第三方开发准入状态保持。24 个暂缓条目中 14 个未观察到效果路径读取 Amount，其中 4 个有固定输入的组合证据，完整的多输入等价与依赖验证留待第八阶段。固定输入通用契约在开发记录中保留为建议，7B 仍为当前开发优先项。

### 固定效果专项验收

v17 统一准入为 67/88，其中 65 个按标准组合条件完整范围准入，2 个按内嵌行为证据有限范围准入。Planned 和 CursedMight 仅在匹配的 Stable／More Enchantments 0.4.14 环境下适用于自身目标、非 X 费技能牌，输入 1、生效 1。真实默认关闭模型为 0。合成用例验证了任选配套资源、范围拒绝、证据过期及单附魔偏好策略。普通 Run 仍未开放，7C 等待验收。

v17 的 Loader、Stable、Beta 构建通过；Stable 与 Beta 独立测试各 110 项，真实 ENet 火堆代表性回归通过。会话结果及目录比对见 [DEV_NOTES.md](DEV_NOTES.md#v17-统一准入恢复点)。统一准入专项等待验收，7C 未启动。

通用规则 v16 复评已完成。注册样本仍为 88 个，开发准入从 64 增至 65，唯一新增为 ReboundToDrawTop。More Enchantments 59/81、YuWanCard 5/6、HextechRunes 1/1，原有 64 个无回退。110 个发布前功能验收样本保持原范围。MoreEnchantStandalone、EnchantedOfferings、HeavyEnchantment 和 SpireCraft 保留为扩展样本，不计入该统计。

Loader 及双变体开发构建零警告、零错误。Stable 和 Beta 独立测试各 105 项通过。完整 Run 及保存恢复仍待 7C，普通 Run 开放策略未变。

Stable 和 Beta 代表性真实 ENet 火堆回归通过，Stable 完成回顶的 Host 候选、Client 还原、确认、标准应用和回执。另修复 Host 有效单模型禁用项未纳入规则 JSON 的问题。验证入口仍仅用于开发隔离测试。

历史基线：用户验收 7B 后，首次固定效果专项在 Stable 验证了 CursedMight、Planned、ReboundToDrawTop 的输入 1、无原获取遗物的主要效果，以及复制和卡牌恢复后的实际效果。当时准入为 64/88，冻结规则及联机机制尚未调整。三项实测证据继续保留。7C 等待用户确认。

### 7C 冻结规则及候选存档

已引入独立于遗物的 Run 存档字段。候选及空结果按实际牌序和序列化摘要绑定，规则不一致时拒绝恢复。Stable 和 Beta 已验证完整 Run 保存、退回菜单继续、关闭进程继续。覆盖原版提交异常、自动契约、输入与生效 Amount 不同、标量保存字段和 v17 行为证据。普通 Run 的第三方开放策略保持，准入仍为 67/88。7D 不在本轮范围。

多人保存状态沿用原版 Host 检查点。已保存但未收齐结果的多人存档拒绝开始。多人冷启动重连、额外战斗状态的跨端持久化及第八阶段用例仍待相应阶段验收。详见 [7C 开发记录](DEV_NOTES.md#7c-存档恢复实施点)。

### 7D 多人恢复实施点

原版 Stable v0.111.1 和 Beta v0.114.0 的好友加入界面收到 Running 状态后显示 RunInProgress 并断开。内部 JoinFlow 能接收重连快照，但当前原版界面未将该快照交给游戏恢复流程。多人恢复应以 Host 重新打开原版多人检查点为准。

已接入读档大厅的就绪与开局预检。两端使用 Host 存档中的冻结规则重建目录，拒绝摘要变化和未确认事务。在线 Host 尚有未确认应用或已隔离事务时拒绝内部重连请求。Stable、Beta 开发构建及现有双端附魔流程回归通过。真实双端已通过 Host 进程重启、原版大厅传输已完成附魔的检查点、恢复冻结摘要及比对两名玩家的牌组和 HP。已补齐两版原版读档大厅开局后进图、加载火堆、恢复同房两名玩家的开放机会及普通和空候选。两端经正式界面及网络确认完成附魔，核对候选顺序、RNG、回执、机会消费、回血及重复确认保护。7D 按 Host 重开原版检查点的边界结项，等待用户确认进入第八阶段。

### 8A 全附魔功能验收进行中

继续从 v17、67/88 第三方准入基线工作。固定 110 行矩阵仍为基线，8A 逐行进度由 artifacts/phase3/Build-8AProgress.py 合并至 artifacts/phase3/8a-progress.csv。续跑时读取该表与对应 effect-results.json，不重跑已获得的同口径证据。首批覆盖伤害、格挡、重放、状态、抽牌、能量及部分暂缓模型的消耗、费用效果。Excel 与正式兼容表留到阶段结项时更新。

渐强有／无 Enchanter’s Table 已执行两场战斗对照。有遗物时临时成长写回永久牌组并带到下一场，与当前发行文本的本场范围不同，待核实遗物设计及相关 15 个模型；未调整准入。Bite 和 Lightweight 已知缺陷仍保留，模型单项结算通过不解除对应阻断。

当前恢复统计为 48 个模型在 8A 取得实际结算对照通过，叠加有效既有证据后为 60/110；仍有 50 个缺主要效果通过证据。4 个代表模型额外完成克隆和卡牌 JSON 恢复后的实际出牌对照。后续优先补回合边界、自然抽弃牌、实际费用支付、跨战斗及剩余暂缓模型。7D 联机与存档证据复用，8B 未启动。

8A 续测新补 7 个模型的代表效果对照，合并证据为 67/110，尚缺 43 个（原版 7，More Enchantments 36）。新增结果见 8a-special-Stable、8a-special-recheck-Stable 的 effect-results.json；Momentum 的出牌历史及 Void Bloom 的手牌空间需以对应夹具为准。Dark Offering 当前仅覆盖打出时的能量增量，Black Lotus 当前仅覆盖消耗时的能量增量。渐强的发行说明／实效不一致已通过 PCK、DLL 和有无遗物双战对照确认。8A 未结项，8B 未开始。

8A 正常共存基线已纳入 DESIGN.md 与 AGENTS.md。Stable 保留正常自动发放的遗物，补测 Gene Echo、Rehearsal、Memory，三者首打及再次打出的对应牌堆数量差量均通过。累计 70/110 有代表效果证据，40 项仍缺（原版 7，More Enchantments 33）。三者的复制牌属性及跨战／跨局边界仍按逐项记录补测。

追溯独立运行前提未发现直接的无资源准入门槛。已定位行为证据默认策略的未来表达缺口和四个仍需单独证实关键契约的共享写回样本。8A 当前 72/110 有代表性效果证据，38 项仍缺。详细见 8A 独立运行前提追溯。

#### 已确认纳入 8B

- 修正 Supplement 的适用语义及默认启用判断。区分目标环境自动提供的依赖与可能缺失的收益性配套资源。复用现有证据与配置，避免新增复杂运行时资源检测。
- 定点复核 Bloodline Memory、Echoing Discount、Return to Hand、Timeless Wisdom 的正常状态写回。以实际关键调用链为依据移除证实过度的限制，保留输入、预览、初始化、保存和联机等必要契约。历史前提审查已验收，不继续扩大。

8A 最新恢复点为 76/110 有代表性效果证据，尚缺 34 个。Clean Cut 同致死对照通过，新增 Prismatic 的有限试验输入及原版三项真实回合边界结果。Sacred Geometry 和 Rooted 需补适用触发状态。见 DEV_NOTES 的 8A 同致死对照与首轮回合边界。

8A 当前恢复点为 88/110 个模型有代表性效果证据，22 个仍缺。Sacred Geometry 与 Rooted 已使用有效触发时点通过；七个暂缓模型取得隔离输入 1 的定点效果证据。正式准入未调整。继续以逐模型进度 CSV 中的未验证行接续。

8A 最新恢复点：97/109 个非载体模型有代表性主要效果证据，12 个仍缺；另有 1 个内部载荷模型，职责已确认，原生载荷往返待测。继续从 8a-progress.csv 剩余项接续。幻本、彗星保留未通过场景，8B 未启动。

#### 8D 未知第三方 Mod 盲测

选取此前未参与规则设计和行为证据编制的第三方附魔 Mod。使用现有隔离宿主及发布候选代码，在首次测试前冻结分析规则与内嵌证据，不添加 Mod／ModelId 特例或候选允许名单。记录已注册和已发现模型、来源与展示、合法参数及阻断诊断。通过正式候选路径验证筛选、抽取、预览、标准应用与代表性实际效果，并检查不满足条件的模型或卡牌组合仍被阻断。分别报告自动准入、行为证据准入、仍需证据或特殊适配；准入和结算通过分开。该项留待 8D，当前继续 8A。8B 按共性契约修复。

8A 最新恢复点：101/109 非载体模型有代表性主要效果证据，8 个仍缺；Enchantment Data 的作者原生卡牌载荷往返通过，完整 Run 与多人载荷尚未覆盖。幻本与彗星在作者应用层和标准应用均复现预期未达，详见开发记录。8A 未结项，未改权威报表，8B 未实施。

### 8A 结项，等待用户验收

110 行均已归类。109 个非载体模型中，106 个有代表性通过证据，3 个场景有实测预期未达并记录继续处理条件（幻本、彗星、血脉记忆）。阶段结项使用已记录的失败与证据缺口，不表示全部模型完整生命周期通过。内部载体 1 个已通过作者原生卡牌往返。已确认的 Bite、Lightweight 缺陷仍在，二者计入具有代表效果证据的 106 个。生产准入维持 65 自动及 2 版本行为证据。第三方含载体 67/88，排除载体 67/87。

本轮新增封刃、银舌、堡垒、不倒翁、分叉代表效果。分叉改走实际出牌动作后格挡对照 10→20。封刃在开战前施加到永久牌后，前三回合可打出状态为否、否、是，解除后格挡 5→17。正常共存银舌首次加 1 张牌，第二次 0。堡垒第二回合格挡 0→43，不倒翁手牌 5→8。血脉记忆隔离试验输入 1，首战改费 0 并出牌，下一战两组费用均为 1，未证明该输入在原生流程中有效。待确认触发及合法输入，不作已知缺陷处理。

8B 集中修复按以下顺序审查。先处理 Bite 的实例绑定及 Lightweight 的费用预览，再补参数和固定输入证据与初始化、关键词预览。按正常依赖和状态生命周期复核共享写回及三项未达预期，随后调整 Supplement 默认策略及必要卡牌范围。继续以通用机制和测试证据驱动。DESIGN.md 已记录现行 v17 的真实分支，未实施修复。固定路径 Excel、两份 CSV 及详细问题清单已更新。

### 8B 开发恢复点

已修改 ReviewedBehavior 的正常依赖语义。NormallyProvidedDependency 使用绑定环境的独立断言，保留默认开启。可能缺失的收益性 Supplement 仍要求双侧证明并默认关闭；共享技术门槛继续适用。Stable 和 Beta 独立测试均通过，包括正反用例。生产代码尚未新增真实准入模型，未执行双端实机回归。

Bite 的参考实现 PoisonAmountVar 构造时捕获具体 Bite 实例。原版 DeepCloneFields 克隆 DynamicVarSet 的通用宿主绑定，不能据此认定第三方私有捕获已重绑。Lightweight 的要求仍是安全投影费用初始化，并区分不同卡牌实扣与恢复。两项保护继续生效，尚未修复。后续先完成这两项定点机制，并复核正式环境证据指纹，阶段结项才刷新权威兼容数据。

8B 普通异步固定输入专项实测新增彩虹、振镜两个自动准入。Stable 正式候选、应用、保存恢复通过，既有 Planned 真双端回归通过。剩余共性准入、状态写回及新增两项的双端回归仍待完成；8B 未结项，权威报表待集中更新。

8B 最新恢复点：彩虹、振镜的真实双端及三组目录差异已验证（67→69，无回退）。其后普通原版资源调用规则实测新增噬魂，已通过正式候选、Run 恢复与 Stable 双端；最新 Stable 目录 63→64 仅多噬魂。继续复核最终全目录及剩余共性初始化、关键词投影、状态写回和适用范围。权威报表待结项更新。

8B 资源调用修订的最终三组目录已核对。Stable 64、Stable＋YuWanCard 67、Beta 1，通过完整 ModelId 取并集得 70。与已验 69 项相比仅新增噬魂，无回退或其它放行；各组双方摘要、身份集合一致。确认基线为 68 自动、2 版本绑定、17 普通暂缓。原始会话与身份见 artifacts/phase3/8b-resource-directory-diff.json。

关键词初始化定点核对：Soulbound 的 OnEnchant 对自身卡执行固定 AddKeyword；Ancestral Vigor、Inherited Guard、Timeless Wisdom 在纯默认 Amount 条件分支之后分别执行同形固定 AddKeyword。现行候选卡槽只显示原卡、候选槽只读取展示模型，无法验证关键字的实际卡牌增量。后续应识别受限的自身卡关键词初始化并投影到候选，不调用第三方 OnEnchant 做预览。还需确认 OnRemove 及跨局状态；不因此放宽费用、存档或写回保护。本轮未改正式代码及权威报表。

8B 关键词投影恢复点。扫描缓存修订 5，保存规则仍为 v17。正式目录并集由 70 增至 74，新增 Soulbound、Ancestral Vigor、Inherited Guard、Timeless Wisdom，无回退。Stable、YuWan 独立加载、Beta 的目录报告位于 artifacts/shared-sessions/8b-keyword-inverse-*/admission-cold.json。双版本开发构建与各 119 项独立测试通过。新增项的实际应用、完整 Run 恢复及联机结果分别核对，完成前不更新权威兼容表。

关键词回归结果：正式目录 72 个自动、2 个版本绑定，剩 13 个普通模型暂缓，另有 1 个内部载荷。四个新增项均通过 Stable 正式候选、标准应用、机会消费、候选与 RNG 不变及完整 Run 恢复。Soulbound（输入 1、生效 1）和 Ancestral Vigor（输入 0、生效 1）均通过 Stable 双端回执及牌组状态对照。现有实战效果引用 8A；图形界面文字显示和跨局状态未重新验收。目录差异见 artifacts/phase3/8b-keyword-directory-diff.json。

8B 准入放宽恢复点：取消全局 AnalysisComplete 和固定效果普通 ExternalBehavior 否决，将标量保存、合法输入独立检查。普通战斗读取卡牌 DynamicVar 不再单独阻断，关键生命周期变量仍要求证据。原生正数规则可与仅非正数触发的默认初始化共存。Stable、YuWan、Beta 目录并集为 78（76 自动、2 版本绑定、9 普通暂缓及1内部载荷），无回退。新增 Abyssal Echo、Finality、Oblivion、Prismatic 均来自放宽而非功能修复，四项通过 Stable 正式生成、应用、回档、缓存和 RNG 对照。目录和剩余具体诊断见 artifacts/phase3/8b-contract-directory-diff.json。分析缓存修订 6，存档规则版本未动。双版本构建与独立测试各125项通过。费用和实例绑定仍是后续功能修复，权威表待8B结项统一更新。

8B 最低必要契约恢复点：资格检查和随机候选不再执行展示 getter。自定义展示或未精确投影的初始化用原始本地化描述。删除特殊初始化的预览否决、自定义重算的覆写否决及固定效果的展示属性覆写否决。标准应用会实际触发的重算、初始化及复制调用边继续检查。目录仍为 78/88（76 自动、2 版本绑定），9 个普通模型暂缓，另有 1 个内部载荷。目录差异见 artifacts/phase3/8b-minimum-directory-diff.json，分析缓存修订 7。

8B 原生调用边界批次：已注册 canonical 的静态构造不再单独阻断准入。三套配置目录并集为 79（77 自动、2 版本绑定、8 普通暂缓、1 内部载荷），仅新增 Comet，无回退。Stable 正式输入 0 生效 1，应用、完整 Run 恢复、空候选、候选 RNG 与已消费机会均通过。迟延回手仍沿用 8A 未定位结果，不计效果通过。缓存修订 8。

8B 余项差分：7 个模型各测输入 0、1、2，每组对照作者 MoreEnchantStack.Apply 与标准 CardCmd.Enchant，21 对的 Amount、费用、关键词、复制与卡牌 JSON 回档、附加后重算完全一致，复制和恢复均为独立附魔实例且指向对应卡牌。正式目录暂维持 79/88。探针未绕过正式池，未执行这些模型的正式候选、双端或完整 Run 恢复。

8B 标准初始化批次：三套目录并集 82/88（80 自动、2 版本绑定、5 普通暂缓、1 内部载荷）。新增 Lightweight、Destiny、Starving Crown，无回退。继续保留既有 Bite 复制缺陷阻断。缓存修订 9，双版本开发构建及各 128 项独立测试通过。实际目录差异见 artifacts/phase3/8b-standard-directory-diff.json。

8B 战斗费用重算批次：原版战斗费用修饰及费用刷新进入已有标准初始化契约。三套目录并集 83/88（81 自动、2 版本绑定、4 普通暂缓、1 内部载荷），仅新增 Echoing Discount，无回退。它通过正式候选、应用、完整 Run 恢复、机会消费、候选与 RNG 对照。Stable 四个新模型及 Beta Universal Spiral 真实双端通过。Stable、Beta 开发构建和各 128 项独立测试通过。分析缓存修订 10，详见 artifacts/phase3/8b-discount-directory-diff.json。

8B 收尾证据与报表：正式目录仍维持 83/88。Fortress 的构造反射委托实为自身图标字段写入，未观察到必要调用障碍，正式诊断未解除。作者附魔台及商店原生获取传入 0；Bloodline Memory、Return to Hand 的证据已更新，正式自动参数规则未接入。Excel、总览 CSV 与验收矩阵已按最新实际目录生成。精确属性预览作为独立功能任务记录，沿用原始说明降级。

### 8B 开发收尾及通用部分预览：已完成任务记录（2026-12-05）

本轮指定开发与必要验证已完成，8B按最低必要契约开发口径收尾，集中实机验收未启动。正式池Stable 80、YuWan独立5、Beta 1，并集86/87普通附魔（98.9%），其中84自动、2版本绑定；Bite暂缓，内部载荷1项排除。较8A新增19自动准入，无原有回退。固定目录证据：artifacts/phase3/8b-final-directory-diff.json；三组admission-cold.json同时记录正式Pool Count。新增仅Fortress、Bloodline Memory、Return to Hand。普通Run开发隔离、设置、玩法、存档规则版本及产品版本保持。

|编号及目标|状态|代码／测试入口|已完成结果及恢复入口|阻碍／剩余|
|---|---|---|---|---|
|B01 最低契约与连续执行|已实施|AGENTS.md、DESIGN.md|合并连续执行条款；禁止把自主预算判断冒充系统硬限制|无|
|B02 构造显示操作降级|已实施|ThirdParty/ModelAnalyzer.cs；Program.cs.test|不透明构造外部调用诊断化，Fortress准入；动态变量构造的绑定保护及Bite回归保留|无|
|B03 可靠原生零输入|已实施|ModelAnalyzer.NativeRoutes.cs、ModelAnalyzer.cs|通用共享获取API零输入契约，两项目录规则0→0；不覆盖明确原生或默认参数，不给无来源契约的未知模型指定0|跨战效果属于集中验收|
|B04 最低必要门槛复核|已实施|AutomaticContract、ModelAnalyzer|复杂普通战斗、展示及完整效果证明不再独立否决；保留身份、来源、参数、原生适用性、必要状态及绑定保护；唯一普通暂缓为Bite|Bite为已知原生复制缺陷，按授权不开发私有补丁|
|B05 安全部分预览|已实施|ModelEvidence.EnergyCostDelta、TryEnergyCostProjection、ThirdPartyCandidate、EnchantOptionSlot|原始描述回退也显示关键词；新增完整无条件原生常量费用变更的静态增量投影及双语文案；正反夹具通过，不执行第三方回调|Lightweight等第三方辅助改费及任意动态属性未被安全投影覆盖，继续描述降级；非万能精确预览|
|B06 必要验证|验收通过|artifacts/phase3/8b-final-build.log、8b-final-spec-{Stable,Beta}.log、8b-final-directory-diff.json|Loader/Stable/Beta开发构建0警告0错误；独立测试各134项通过；实际三组池并集新增3无回退；Bite阻断断言通过|此状态仅指开发验证；旧探针flow报告Test plans did not all run，不作完整流程通过|
|B07 权威报表及阶段报告|已实施|附魔兼容性总览.xlsx、两份CSV、DEV_NOTES.md、未准入附魔详细分析.md|110行、9工作表保留，准入及效果证据分列；报表压缩包检查、错误值检查及汇总图检查完成|无|
|V01 新增三项正式窗口与代表效果|待集中验收|既有Run-Admission、隔离正式候选探针与8A有效effect-results.json|先复用已有Fortress效果、两项0→0应用恢复证据；按机制选代表场景，记录新失败|等待用户决定测试范围；本轮不执行|
|V02 预览窗口与实际费用对照|待集中验收|EnchantOptionSlot、既有Lightweight窗口与支付用例|核对双语费用增量及原始描述关键词显示；Lightweight原费用降级已明确，不误报最终费用预测|等待集中验收|
|V03 必要生命周期与双端抽样|待集中验收|现有7C／7D及7A双端脚本、已有结果JSON|按参数0、费用、关键词、实例机制分批，复用已通过同口径证据；Bloodline Memory跨战与原生对照单列|不启动未知Mod盲测，不重复全110项|

接续方式：用户确定集中验收范围后，从V01-V03选择独立批次执行，按现有会话JSON记录通过、失败、卡牌／参数／宿主和下一未完成场景；不新建复杂测试框架，不重复有效测试。若继续开发更广的安全预览，从B05的受限投影入口扩展，只有能证明无副作用的部分进入展示，不与准入绑定。

此前两次“执行预算限制”的停止是自主结束判断，并未收到明确硬限制提示；该表述已更正。本轮没有因此停止。未提交Git、修改版本、发布、修改Steam安装或开放普通Run。隔离脚本保留首次探针反射歧义失败现场并恢复宿主；修复重载选择后目录重新取得。详细差异及验证边界见DEV_NOTES最新记录。
### 8C 通用卡面预览：历史开发队列（被下方核心契约队列接替）

8B已获用户验收结项；准入保持86/87。8C已实装部分原生卡面，完整通用实时预演仍未解决，**8C不结项**。不得将下列隔离实验成功表述成Lightweight正式候选已经显示0费。

|编号|状态|目标及入口|实际结果／剩余／阻碍|
|---|---|---|---|
|C01 原生隔离边界|已实施|NEnchantPreview、RunState.CloneCard、CardModel.DeepCloneFields|原生CloneCard会登记Run，副本保留Owner；IsEnchantmentPreview不是沙箱；未知回调仍可访问静态单例／管理器／异步状态|
|C02 正式部分原生卡面|已实施|NativeCardPreview.cs、EnchantScreen.SelectCandidate、EnchantCardSlot.ShowCard|选候选后，将已有安全本地属性投影交给不登记Run且无Owner的原生副本，由NCard渲染；保留升级及已有本地值；不调用第三方初始化。AncestralVigor、TimelessWisdom窗口中直接显示新增消耗；其他无法安全处理的候选显示原卡并明确降级。Lightweight正式卡面仍1费，不是0费|
|C03 完整原生实验|验收通过（隔离开发口径）|artifacts/phase3/Probe.8C.cs、Run-8CPreview.ps1|Stable5项（Lightweight、BloodEdge、Bulwark、AncestralVigor、TimelessWisdom）、Beta1项UniversalSpiral，正式合法参数，原模型EnchantInternal/ModifyCard/FinalizeUpgradeInternal及NCard结果与标准附魔一致；Lightweight实验0费。此结果不能授予真实进程任意回调安全性|
|C04 针对性验证|验收通过（开发口径）|8c-build.log、8c-spec-{Stable,Beta}.log、shared-sessions/8c-preview-{Stable,Beta}/admission-cold.json|Loader/双Content构建0警告0错误，独立测试各138项；重复预览20次保留升级及原事件／费用／关键词；克隆陷阱反例在执行前降级；实际候选选择及关闭对照无源卡／金币／HP／Gameplay RNG变化，提交次数0，副本不登记Run；两版图形用例正常退出|
|C05 固定记录|已实施|DESIGN.md、DEV_NOTES.md、PIT-010／011|已区分正式部分卡面、隔离完整实验、未完成能力；不重写8B准入报表、不开展全生命周期与多人测试|
|C06 任意第三方完整实时预演|存在阻碍|原生ModifyCard执行隔离；当前无产品实现|同进程中，无Owner的副本仍不能阻止第三方静态访问和异步副作用；现有SDK没有可提供这些保证的通用上下文。尚未实现真正隔离执行的产品工作进程／纯属性计算契约。不能用回滚、捕获异常、逐模型证明或函数白名单绕过此边界|

恢复入口：C02与C03已分别验证，不要重跑8B或重做原生入口研究。完整目标若继续推进，应从C06的执行隔离架构入手，复用本轮合法候选参数和原生属性对照，明确输入上下文与输出卡面数据边界；不能仅把现有测试宿主改成真实Run中直接ModifyCard。当前正式范围内的安全部分卡面开发已完成，剩余的是完整回调执行隔离，Lightweight费用、通用伤害／格挡／第三方动态变量及附魔标记的正式完整预览仍受此限制。

测试宿主：继续复用现有Stable/Beta，脚本共享锁及finally已恢复，失败现场按规范保留。Beta早期探针ABI、启动时序／退出异常已单独定位，最终使用Beta程序集编译并待启动稳定后执行，退出码0；不把失败轮算通过。源JSON通过隔离探针原生PckPacker打包本地化覆盖，最终窗口文字正确。未提交Git、修改版本、发布、开放普通Run或修改Steam安装，也没有新建完整游戏副本。

### 历史恢复点：核心契约开发及集中验收（已由P0/P1队列接替）

用户最新目标覆盖此前8C完整卡面优先级：核心是发现、建库、合法性筛选、既定概率、原生词条展示和标准调用。完整卡面为辅助功能；暂停沙箱／进程隔离和新增IL投影规则。此前C06不再是当前核心开发阻碍，不能把完整卡面未完成等同于核心不兼容。

当前登记110项：原版22，第三方普通87，内部载荷1。普通技术准入87/87（通用85，既有版本绑定2），较8B仅新增Bite，无回退。内部载荷继续排除。Bite默认开启，复制说明绑定问题降为展示诊断；实际中毒读取自身Amount，不添加专用补丁。

|编号|目标及状态|代码／测试入口|已完成结果与恢复点|剩余／具体阻碍|
|---|---|---|---|---|
|K01 最低核心契约：验收通过|去除独立展示阻断|ModelAnalyzer.CanonicalVars、EvidenceCache修订13、独立测试|说明变量提供器为展示诊断；必要初始化／保存／实际复制调用链保护仍保留；Stable/Beta各138项独立断言通过|无当前开发阻碍|
|K02 原生词条：验收通过|图标、名称、合法参数动态说明|ThirdPartyCandidate、EnchantOptionSlot；Run-CoreAcceptance.ps1 -DisplayOnly|87项原生展示复核通过；Icon优先，IconPath仅降级；修复UniversalSpiral错误占位图；8个代表窗口已查看|异常格式化时保留原始说明并明确降级；不执行OnEnchant预演|
|K03 核心应用：验收通过（图形宿主自动化口径）|87项正式候选／确认|artifacts/phase3/Run-CoreAcceptance.ps1；core-accept-{Stable,YuWan,Beta}/admission-report.json|80+6+1真实第三方模型通过正式候选、参数、应用及一次机会消费／重复确认断言；61项另有应用前后原生描述一致断言|不是87项人工完整战斗或完整Run验收|
|K04 合法性：验收通过|原生不适用与已附魔卡|同脚本 -LegalityOnly、同报告legality字段|87模型，102组原生不适用组合及87组已附魔卡拒绝；空池不生成候选|189为负向组合数，不是新增模型数|
|K05 代表恢复／联机：验收通过|Bite完整Run和真实双端|core-bite-restore-YuWan；7a-Stable-d267c15882034f23bd1cd02499af96e2|恢复规则／参数／候选一致，RNG不变；双端Sharp与Bite成功，防重复与状态一致；首次沙箱网络失败不计通过，获自动审批后本地回环重试通过|未逐87模型重测多人及完整生命周期|
|K06 效果异常定位：验收通过|历史8A effect-results与固定矩阵|附魔功能验收矩阵.csv|第三方85/87代表效果达预期；Comet旧断言纠正通过，另两项当前版本原生开局Hook缺陷|三项已完成原生应用层与MC正式确认对照，完整获取UI未重测；无MC独有差异|
|K07 安全部分卡面：已实施，扩展暂停|NativeCardPreview与既有8C用例|现有安全投影／原卡标签继续使用；Lightweight描述正确，正式卡面仍原费用|按用户指令暂停任意回调隔离／IL扩展，不阻断核心结项|
|K08 固定记录：已实施|AGENTS、DESIGN、DEV_NOTES、固定Excel及CSV|110行／9表保留，技术准入、自动化、窗口、战斗、恢复和多人分列|无额外重复报告|

续跑：核心批次用 `Run-CoreAcceptance.ps1 -Suite Stable/YuWan/Beta -Graphical -BatchLimit 20`；同报告按模型持久化结果，已通过同代码口径不重跑。`-DisplayOnly`只复核展示，`-LegalityOnly`只复核负向。UI图标修复后仅补展示，cases.applicationEpoch保留原应用构建标识，displayEvidenceRevalidated记录复核；不能声称重新执行应用。两宿主共享锁，三套Suite必须顺序运行。

此前指定核心开发及集中验收范围已完成。K06三项同条件原生对照现已完成，详见文末最终恢复点。后续可直接执行K06三项同条件原生效果对照，失败记录复用已有矩阵；如用户重新授权完整卡面，再恢复C06。发布前仍须独立决策和验收，普通Run保持开发隔离。

K06历史中间恢复点（已被下方最终结果接替）：`artifacts/phase3/Probe.MatchedEffects.cs`为本轮专用夹具，源自既有8A，仅运行Bloodline Memory／Comet／Phantom Copy。MatchedApply实验组调用正式Session候选及EnchantScreen确认，作者组调用实际MoreEnchantStack.Apply（尚非完整获取UI）。修正Bloodline输入为0、Comet先附魔永久牌组再入战。首轮MC夹具因活动Run冻结规则拒绝EnableIsolatedThirdParty，在测试夹具中清空该测试入口规则引用并添加15本书后重试，不改正式代码。首轮失败证据matched-*保留；修正后的MC结果matched-core-*，原生组matched-*-native-*。目前Bloodline两组均跨战费用1，不能据此提前判定根因。三项任务仍实施中。
历史顺序批次工具session 53686已结束；当时正在运行，脚本Run-Integrity.ps1共享锁finally恢复。待收集三组结果后，继续核实实际回调分发与作者获取UI，不能把Apply层对照写成完整获取方式已验收。运行DLL与取证DLL SHA256均6EB42F38F966BB7E648FD952CF02BFE668A6A0A91D52793D36DBA4DEBB3A6287。现有core-effect-*-il.txt只是本轮取证，不扩展分析器。原生MoreEnchantHookProxy.Instance由构造赋值，GetCombatHookSubscribers空实例返回空；需要运行时确认其创建及订阅状态。87/87保持，尚无新增严重技术问题证据。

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

### References更新及发布前验收：当前唯一执行队列

用户附件d72289a5明确授权更新全部References源码及正式包，验证替换后清理对应旧版；不提交MC、不改版本、不发布、不开放Run。此前8C边界任务已完成，本队列接替当前执行优先级。

|编号|任务|状态|结果／入口／剩余|
|---|---|---|---|
|R01 全面盘点|实施中|References11个Git源码仓库，全部干净；ReleasedPackages还包含HeavyEnchantment等合集资料。原始HEAD／tag／remote在artifacts/phase3/references-update-inventory.json，发布现状以References/ReleasedPackages/INVENTORY.json为准；仍须逐包对应版本、来源、宿主哈希|
|R02 官方源码更新|实施中|首轮fetch因代理127.0.0.1不可达全部失败；获批require_escalated重试工具session62761运行，日志reference-fetch-<Mod>.log；未切换工作树，必须选择目标游戏兼容提交，不直接拉最新|
|R03 More Enchantments源码调查|实施中|已查官方Workshop3747575739，页面无源码链接；仍须查作者官方渠道。页面当前0.4.15、0.111及0.114分版，明确修复Phantom Copy；不得继续视0.4.14为最新版|
|R04 正式发布文件更新|待实施|优先官方Release与Workshop；不修改Steam安装，先核对本地Workshop正式缓存可用版本与SHA，再获取缺失适配包；不将源码构建当正式发行|
|R05 验证后清旧|待实施|下载完整性、版本对应及安装验证成功才删除References对应旧包，严格核对绝对路径；不删除唯一可用包、测试证据或Git必要历史|
|R06 目录差异|待实施|复用现有自动目录，与原87普通模型比较，不强保数量|
|R07 Stable/Beta回归|待实施|复用两个隔离宿主及共享锁，先保证安装哈希为新选包，再按变化范围测核心／代表战斗／恢复／联机|
|R08 已知风险复核|待实施|PhantomCopy新版本修复需实测；Bloodline／Bite／Comet以及2版本绑定范围跟随选定版本复核，不擅改默认|
|R09 发布前综合评估|待实施|更新固定文档／Excel／CSV，区分源码、正式包、自动化、窗口、战斗、生命周期与多人；未知Mod盲测无对象仍待开展|

当前未删除References资料，未改源码工作树或替换宿主正式包；下步收集session62761结果，继续逐仓库兼容版本选择及包盘点。不得将本恢复点当阶段结项。

R队列最新恢复点（实施中，非结项）：11官方仓库fetch已取得引用；RitsuLib仅dev-build可移动标签冲突，正式v0.6.18已成功获取，未强制覆盖旧标签。源码HextechRunes选择HextechRunes-v0.10.4@8a14323b，RitsuLib选择v0.6.18@8fa4483c，JmcModLib选择v1.10.2@bc30ab4，MoreEnchantStandalone选择v0.12.3.1@ba837e0，YuWanCard快进cfc2b18，其余HEAD与官方当前引用一致（不代表全部对应正式包）。已下载BaseLib3.4.9、Ritsu0.6.18、Jmc1.10.2官方稳定附件。已只读归档本地Workshop More0.4.15、Hex0.10.4、YuWan0.5.13、Ritsu0.6.18、Jmc1.10.0、Draw0.10.1、Heavy0.0.2到References；尚未清理重复或旧版本。新包哈希清单reference-new-*.json，官方发行清单references-official-releases.json，尚须刷新正式INVENTORY。

实际源码验证：Hextech0.10.4分别对Stable/Beta编译成功，各3个上游nullable警告、0错误，不部署。MC必要修复：新版BloodlineMemory.BeforeCombatStart／PhantomCopy.BeforeHandDraw误入关键应用前生命周期；ModelAnalyzer将宿主实际声明的Before/After虚事件作为普通效果入口，仅降根节点诊断，初始化调用它们的边仍检查。无逐ModelId或辅助函数补丁，缓存修订15。Loader双Content构建0警告0错误，独立回归各140通过。首轮新版Stable准入78，修复后80，最终reference-update-final-Stable已80/80正式候选与确认通过。Beta／YuWan顺序批次工具session2639仍在运行，先收集结果。

测试profiles已换为新官方包，旧profiles完整保留在artifacts/shared-mod-archive/pre-reference-update（非游戏副本）；新测试使用独立SessionLabel防止混入旧版本通过记录，脚本Run-CoreAcceptance新增可选标签参数。旧core-accept证据保留。当前References旧文件尚未删除；必须继续R04–R09，特别是两项新版开局修复、Bite／Comet、恢复联机、源码正式包对应及验证后清旧，不能用本中间恢复点代替最终评估。

R队列进一步恢复点（实施中，未结项）：核心新包Stable80/80、YuWan6/6、Beta1/1，以及Beta加载More0.4.15+Hex0.10.4的81/81正式候选确认全部通过；无核心ModelId新增／删除。新包Bloodline Memory、Phantom Copy、Comet战斗均effect-pass；Bite Run恢复reference-bite-restore-YuWan通过，真实双端7a-Stable-d3951db556064a3e9a4f01685fbc0485通过。当前旧两项缺陷已被新版修复，不应写成仍存在。测试程序集历史0.4.14／0.10.3 fixture移至artifacts/shared-mod-archive/reference-baseline并明确按历史版本读取；增加当前0.4.15两项宿主事件钩子回归，当前独立回归143项各通过。

R05只清理已验证核心More0.4.14、Hex0.10.3、YuWan0.5.12，校验后必要历史资料归档于artifacts；其余旧渠道或兼容版本未验证替换，尚保留。源码MoreStandalone构建产生9个已跟踪obj改动，已仅恢复本轮生成的obj，未动作者逻辑。新增官方依赖索引已并入INVENTORY。Jmc preview源码重试4分钟无输出后主动取消（不是系统硬限制），随后单独执行Draw Beta Compile目标通过，Ritsu正确compat重试被未覆盖注册表权限阻断；原始错误日志保留。不据此否定已通过运行加载的正式包。

R07扩展已知参考样本（不是未知Mod盲测）：通过ProfileName参数复用同宿主，四组分别初始化EnchantedOfferings（新增8注册）、MoreEnchantStandalone（新增103注册）、HeavyEnchantment（新增1注册）、MultiEnchantmentMod（0新增）。三组附魔候选池均0；实际诊断有外部BaseLib基类生命周期、OnEnchant关键词命令、自定义Shuffle钩子和合法输入证据不足等。它们此前仅离线参考、不在原87普通模型范围，不能把87/87宣传为这些扩展样本均兼容；也不能将历史没有实测直接记为严重技术风险。当前报告在reference-extra-<Mod>-Vanilla/admission-report.json，仍需逐类最低必要阻断复核及最终范围评估；不强行赋Amount0/1。额外扩展候选未通过，故不删除其唯一可用版本或未验证的替代包。

当前无运行批次残留；继续处理R05未清目录的可替换条件、扩展样本必要限制复核、报表当前版本／效果更新、最终综合评估。任务仍未整体完成，不能以核心新版87项通过代替全部References更新验收。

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

### 发布前第二阶段：112模型诊断队列（历史）

2026-12-10最终记录：本阶段指定的References关系调查、112分类及候选诊断、确认的通用修复和代表测试已实施。全面发布就绪仍不通过，不把诊断完成写成112全效果验收。本表保留当时结论；唯一当前可接续队列为下文P0/P1表。

|编号与目标|状态|代码／测试入口、已完成结果|剩余步骤／具体阻碍与恢复点|
|---|---|---|---|
|S01 References收尾|已实施；公开资源缺口保留|REFERENCE_MODS当前选定表；Multi2.6.5已拆分EnchantLib，与2.5.4不同；Stable/Beta初始化。SpireCraft仅官方源码。新清理26文件，archive/reference-replaced-stage2有逐文件SHA|Multi2.6.5对应f8daa源码未公开核实；SpireCraft无官方包，不能本地产物冒充；工具链构建限制不算MC缺陷|
|S02 112完整身份及分类|已实施|expanded-model-diagnosis.json逐项身份／源码类定位／接口；EO8、Standalone103、Heavy1均普通可选用途。内部载荷、抽象、辅助各0|注册清单不含Standalone抽象基类；原核心内部载荷仍排除，不改其分类|
|S03 候选阶段诊断|已实施|Probe.CoreAcceptance.cs -DiagnoseOnly；112全部发现、来源Loaded、设置允许。EO8/8、Standalone83/103、Heavy1/1技术准入。Standalone603张原生卡（含诅咒／状态）诊断|20项自动参数契约无法关联，其中GuiltCurse还未满足现有保存字段保护。作者奖励入口ShowAmount时1..3否则1、Ultimate事件输入1均有源码，不能误写为作者没有合法输入；自动关联不足不是已确认第三方缺陷|
|S04 通用代码修复|已实施，针对性回归通过|ThirdPartyPool不再以普通生命周期不透明、遍历预算、未证明完整只读及原生复制覆盖独立拒绝；唯一原生固定输入可接受Partial。保留身份／来源／实际实例写入／保存与参数保护。缓存revision18|不扩大IL效果识别，不加模型／Mod规则；剩余输入不能借诊断手工统一强赋。后续优先可复用原生参数数据接口或作者合同，不能为20项写允许名单|
|S05 代表候选／应用／战斗|已实施；其余待集中验收|7项图形候选槽＋正式确认，Terror战斗前正式候选另1项，共8项应用；Noxious中毒2、Terror易伤99、Heavy抽牌堆底共3场战斗通过|EO Handy／Noxious自定义RecalculateValues不会在预览调用，明确原文降级，禁止把0作为准确效果；其余模型战斗、完整恢复、多人、扩展包Beta组合待验收|
|S06 固定记录及发布风险|已实施|原Excel9表与两CSV扩至222行：22原版+199第三方普通+1载荷；当前第三方179/199技术准入，核心87/87，扩展92/112。完整逐模型字段见表和诊断JSON|下一可执行任务：按现有112清单的未测机制组织代表性后续批次，先处理20项参数关联与Guilt保存声明；不重复核心87全量、不新增未知Mod、不发布／开放Run|

候选为0的真实原因：此前Standalone103先注册后因GetFolderPath访问真实AppData失败，SourceReady保护正确。临时探针通用重定向ApplicationData／LocalApplicationData并按依赖闭包提前初始化后恢复Loaded；不修改真实用户配置或官方包。原8+1受到不必要证明门槛影响；当前正式技术目录92。112中72项在当前测试环境存在MC合法目标（EO8+Standalone63+Heavy1），并非72项均实际抽中。另20项已技术准入但无当前目标：2项DarkCandle／Haunting只接受诅咒而MC规则排除；2项DemonShieldShareBlock／PincerFlankingMark要求多人；16项要求Hextech、Astral、Neuvillette、WineFox或Kafka等联动原生条件。未强开条件、改变玩法或凭一张测试卡否定兼容。

20项未准入ModelId后缀（均ENCHANTMENT.）：CHIMERA_BULKY_ENCHANTMENT、CHIMERA_COMPACT_ENCHANTMENT、CHIMERA_GIGANTIC_ENCHANTMENT、CHIMERA_HEAVY_BLADE_ENCHANTMENT、CHIMERA_SOLIDIFY_ENCHANTMENT、EXTRA_HIT_ENCHANTMENT、FEED_ENCHANTMENT、FINALE_CURTAIN_ENCHANTMENT、GUILT_CURSE_ENCHANTMENT、POOR_SLEEP_CURSE_ENCHANTMENT、REAPER_DOOM_ON_DAMAGE_ENCHANTMENT、SCORCHING_ENCHANTMENT、SHRED_DEBRIS_ENCHANTMENT、SIGNATURE_MOVE_ENCHANTMENT、SNAKEBITE_ENCHANTMENT、SOUL_DETACHMENT_ENCHANTMENT、SPECTRAL_ETHEREAL_ENCHANTMENT、STEADFAST_EXHAUST_ENCHANTMENT、ULTIMATE_DEFEND_ENCHANTMENT、ULTIMATE_STRIKE_ENCHANTMENT。不要将FixedEffectProvisional诊断值1当作已证明合法输入。

验证：expanded-contract-build.log双Content及Loader构建0警告0错误；expanded-contract-spec-Stable/Beta.log各144 PASS。expanded-core-regression-Stable/Beta仅低成本目录／原生卡诊断，80／87不变，不冒充重新完成87战斗。expanded-candidates三组有7项真实图形槽与正式应用，expanded-effect-noxious、expanded-effect-terror-corrected、expanded-effect-heavy-corrected有3项effect-pass（均Stable）。Terror初轮错误用了无敌人目标的Defend，换Strike后通过；Heavy初轮错误用未加来源前缀ID，按登记身份修正后通过，均测试条件错误，不是MC效果缺陷。Draw0.10.1 Beta初始化成功；仅测试暂存删除macOS库和非Beta依赖变体以符合128MiB限制，References正式包保持完整。

核心新版More0.4.15下Bloodline Memory、Phantom Copy、Comet战斗通过沿用R队列有效证据；前两项旧版问题只作为历史记录。Bite原生复制显示诊断保留，未新增严重风险。当前没有提交Git、改MC版本、发布、开放普通Run或新增完整游戏副本。未进行112全模型生命周期／联机，也未开展未知Mod盲测。

### P0／P1专项队列（2026-12-11）

本表为已完成P0／P1历史队列，当前队列见下文P2。断点核对实际源码、JSON、日志和截图后修正了旧“实施中／待实施”状态；不重跑有效旧测试。当前普通第三方199/199技术准入，扩展112/112、核心87/87，内部载荷1继续排除。不是完整兼容率或发布许可。

|编号|目标|状态|结果、代码／测试入口及剩余|
|---|---|---|---|
|P0-1|原20项参数关联|验收通过（本批）|18奖励模型通过同一被选模型克隆与纯ShowAmount参数函数的标准转发关联，2事件模型通过sealed typed模板字段／原生克隆／固定输入关联。原20/20图形候选、合法输入、正式确认通过：p0-new-candidates-Vanilla；所有模型仍走原生CanEnchant。没有参数暂缓；不是未知Mod全覆盖|
|P0-2|Guilt保存对照|验收通过（所测范围），分类C|p0-guilt-formal-Vanilla trial=false：作者DirectDeckAdd原生入口（仅控制选中的模型）对比MC正式候选确认；同Defend、无升级、Amount1。两边独立复制、counter2磁盘Run重载、0费5格挡及战后counter3一致。放宽通用标量setter形状，保留外部获取状态／不支持保存字段保护；不是所有生命周期保证|
|P1-1|原92机制分组及代表战斗|本批代表验收通过|原92完成源码多标签分组，原3场不重复；原92新增7、累计10/92战斗。另P0新准入Guilt与两Ultimate共3场，总扩展本轮新增10、累计13。各机制及未测范围见下文与固定矩阵|
|P1-2|代表复制／Run／双端|本批代表验收通过|10模型复制状态，7模型真实Run磁盘重载及恢复后战斗；Wave追加Beta同机制通过。双端Spiky3确认、同摘要、一次开局／消费、重复及越权确认拒绝；Invalid两端拒绝。联机战斗及全面MP未做|
|P1-3|固定表格及收尾核验|已实施|原9表Excel与两CSV已更新、222行身份一致、无错误单元格。基础组合开局f1d340baf0624409b32c390253734f63通过，核心目录80／87无回退，宿主已恢复、锁释放，无游戏／构建进程。P0/P1本批结束，未执行P2。|

正式代码：ModelAnalyzer.NativeRoutes纯参数产生器＋同模型标准调用关联（不执行奖励、RNG或作者回调）；ModelAnalyzer对原生标量setter尾部信任，外部状态初始化保护仍在；InstructionReader保留switch目标，异步方法其他位置有switch不再无条件否决局部无跳入的调用片段。缓存revision21。没有逐ModelId／Mod／辅助函数名称名单，没有统一强赋Amount。PoorSleep保留原生均匀1..3，其余固定输入仍来自实际入口；20个本轮候选恰好抽取1不代表规则改成固定1。

实际战斗：Tiny（0费、伤害4）、Wave（伤害4、格挡5）、Spiky（5格挡、3荆棘、消耗）、QuickDraw（额外抽1）、Replica（生成1张无附魔消耗副本到弃牌堆）、Melt（易伤2→4）、UltimateStrike（伤害20）、UltimateDefend（格挡16）、Guilt（0费5格挡、counter2→3）、Clumsy（首回合ShouldPlay=false，次回合true并实际5格挡）。旧Noxious2毒／Terror99易伤／Heavy沉底复用。单模型多机制、多版本不重复计模型数。

复制10为上述10个模型的原生复制状态／绑定检查，Guilt另有两路径counter分化独立性断言；实际战斗使用原生战斗副本。Run重载与重载后战斗7为Tiny／Wave／Spiky／QuickDraw／Replica／Guilt／Clumsy。通过原生SaveManager保存文件、返回主菜单、LoadRunSave＋RunState.FromSerializable＋SetUpSavedSingleplayer＋LoadRun恢复；不是仅卡牌JSON，不声称全部新模型跨进程恢复。Wave Beta同样通过，不另增模型计数。

真实MC联网缺陷及修复：旧原生LobbyBeginRunMessage短方法的Serialize钩子在共存环境未触发，Client读MC附加数据越界。最终删除原生消息体／尾部改写，复用现有LobbyRuleMessage增加begin:digest确认往返，绑定同attempt，Host收到全部确认且参与者／ready不变后才开局，保留拒绝、取消及延迟断开。Offer协议2；MC版本号未改，旧协议明确拒绝。未增加具体库名称判断。正例7a-Stable-3119d42e4f2742f88cbe2965b555f95f，Invalid负例7a-Stable-2b77f136677349cfadf9c6497d0409b9。closed generic bus尝试因InvalidProgramException已完整撤掉，失败现场保留。

UI通用缺陷：来源仅提供extraCardText时，原description降级会空白。现回退原文extraCardText并标注数值需上下文，未调用未知RecalculateValues；Wave图形p1-wave-display-Vanilla通过，截图已查看，仍显示原卡／部分说明，不宣称精确费用或格挡预览。

验证索引：p0p1-workspace-final-build.log双Content＋Loader0警告0错误；p0-spec-Stable/Beta.log各152 PASS（沿用有效结果）；p0p1-core-directory-Stable/Beta低成本目录80／87不变。p0p1-directory-v21-Vanilla为Standalone103/103最终逐模型诊断。当前603卡环境扩展92模型有合法目标，20已准入模型仍因原生多人／联动条件或MC诅咒类型规则无当前目标；不强开这些条件。

已修正且保留失败证据：shouldSave=false无Run文件不是存档损坏；手动清敌后需原生CheckWinCondition推进战后事件；QuickDraw需扣除从Draw取出被测卡的移动；Beta已有StrangeBook也需设置本用例15本；回合探针漏标完成FTUE导致教程暂停，Clumsy在p1-turn-ftue-corrected-Vanilla后通过。默认工具环境UDP连接失败与MC业务故障分开，放宽执行权限后才取得真实双端结果。

剩余发布风险：原92尚82项未有实际战斗证据；扩展112尚99项未测战斗，未测不标失败。第三方联动资源／角色／多人专属效果、关键词移除、手动弃牌选择、更多生成共享状态、多战及跨进程恢复、联机实际战斗、Guilt五战移除及特殊费用卡均未全面签核。未知Mod盲测与P2明确未开展。下一阶段需用户选择P1更多机制或P2范围；不自动启动P2、不发布／开放普通Run。

当前恢复点：本轮指定P0与有限代表P1验收均完成，无正在执行任务或未完成写入。后续仅按用户选择继续P1未测机制或启动P2，复用本轮有效证据。实际未测范围见上，不作为已通过。

### P2发布前综合验收唯一任务队列（2026-12-11）

本节为P2历史结项队列；唯一当前队列见文末N阶段，前文数字为对应时点快照。2026-12-12断点核验：上次最后收据正负断言、报表同步和宿主盘点均已实际完成，按原始证据补记状态。本次未重跑A/B/C通过批次。P2当前可执行范围已完成，形成有明确边界的阶段结论；具体条件阻断不描述为全面通过。

|编号|目标|状态|代码／测试入口、结果及恢复点|
|---|---|---|---|
|P2-A|199核心调用及扩展候选/展示/应用|已实施|Run-CoreAcceptance.ps1与Run-7A.ps1；核心87有效证据复用，扩展98/112正式候选/确认及自动化图形节点通过，14具体条件阻断。199均有状态，不把节点断言当人工全量视觉签核|
|P2-B|扩展112逐项实际效果状态|已实施|Probe.P0P1.cs；p2-model-queue.json无Pending/Running。89战斗通过（新增76、复用13）、5战斗异常、4获取专属效果（3通过1异常）、14条件阻断；不强行测试无战斗业务或缺少依赖的模型|
|P2-C|双版、原玩法、真实跨进程恢复、多人及协议2|验收通过（代表范围）|Run-P2ReceiptRegression.ps1四场景通过；p2-c-receipt-cache-Stable/Beta两组真实双端确认均通过，8份cache/base/amount正负断言完整有效。EO默认恢复和第三方版本限制单列，不冒称全部组合通过|
|P2-D|既有9表Excel/两CSV及发布风险|验收通过|Sync-P2Queue.ps1→Update-P2Reports.py→Build-Compatibility.mjs已完成。Verify-P2Final.py核对9表、222身份、两CSV与Excel逐单元格一致、16协议与8收据断言；公式检查无错误，历史拒绝表已标历史，git diff --check通过，双宿主恢复/锁释放|

技术准入保持199/199（核心87＋扩展112），内部载荷1仍排除。核心旧版效果证据不自动升级为当前包全量签核。没有增加逐ModelId/Mod产品规则，没有改变等级、概率、槽位、三级设置、书本或普通Run隔离。

|扩展来源|普通模型|候选/应用及图形节点|实际战斗通过|战斗异常|获取专属效果|条件阻断|
|---|---:|---:|---:|---:|---|---:|
|MoreEnchantStandalone 0.12.3.1|103|89|80|5|3通过、1异常|14|
|EnchantedOfferings 0.0.7|8|8|8|0|0|0|
|HeavyEnchantment|1|1|1|0|0|0|
|合计|112|98|89|5|4（不算战斗通过）|14|

P2正式代码修复：
- `UI/Enchant/EnchantOptionSlot.cs`：长候选原生描述不再被固定字号区域裁掉；复用原生14..18字号计算，允许滚动并提供完整文字提示。切换候选复位滚动、清空时移除旧提示。Stable Pincer截图8126c1f7eb924c73b8c48d83e5e7fec6已查看完整描述；Beta Heavy322f6bc03e494d00bebd6e6d77114f6d图形及正式确认通过。原卡/部分属性展示策略不变，不新增完整卡面预演。
- `Networking/EnchantApplicationReceipt.cs`：移除EnchantedValue显示缓存的权威比较，保留序列化卡牌、身份/Amount、基础动态变量、费用、关键词和HP。修复前1dfbc650bd86449b834bcf2cf1555bce同一Vigorous Amount4、BaseValue6、相同原始卡牌字节及HP68，但本地渲染缓存10/远端未渲染缓存6，旧收据误停止Run。未执行第三方重算回调来同步缓存。

P2-C有效证据及范围：
- `p2-final-build.log`：当前Loader及Stable/Beta Content，0警告0错误。独立测试原152×2在未受影响范围复用，不冒称本轮新执行；两版测试探针构建通过。
- `p2-protocol-results.json`：Offer协议2，Stable13场景、Beta3场景通过，含未知版本/错误摘要/缺失及丢包/过期及重复确认/重试/取消/离开/重复大厅。UI和应用收据修改未改变协议格式或大厅握手代码，复用有效结果；事务代码另做新正负回归。
- `p2-c-beta-eo-Beta/effect-results.json`：Tiny正常队列0费4伤害；Spiky消耗1能量、5格挡/3荆棘/消耗，通过。Beta支持组合初始化注册121模型，两项实际候选Cunning/Handy通过，不冒称旧核心探针按指定ID测试Heavy/Spiky。
- `7a-Stable-d36070979b404e949bb47ab446005aa9`：Pincer双端实际原生战斗，2夹击及队友12伤害一致；受控AutoPlay/原生选择同步，不称所有玩家输入队列已验收。
- `p2-c-guilt-process-Vanilla`：真实退出PID27636→新进程PID2312原生完整Run恢复，五战counter1..5及第五战移除通过。`p2-c-guilt-special-Vanilla`正常PlayCardAction：Whirlwind原生X支付3能量/45总伤害，CloakOfStars不消耗能量或辉星/7格挡。
- 新增75模型基础复制状态检查；原10复制及7模型Run磁盘恢复/恢复后战斗证据复用。加强的Guilt跨进程仍是原7模型之一，不虚增恢复模型数量。
- Heavy完整多人未确认机会保存97d6c3aec6554aaaaec5563d40dd607c，新双端进程恢复e5f7e0fbc467419e84832c44b8eb972a通过；修复后95ce09dcd3d24458b59ef0e8cf0ad64c再次通过。候选与空缓存恢复、重复选择不推进RNG、只确认一次、两端机会均消费。此项是机会缓存跨进程，不是Heavy附魔后战斗恢复。
- 收据修复后纯MC原生火堆Stable1390c86268894c26aaab54cb11c59538／Beta08dbec2deb884bad9cf6184fffb2e65e通过，两端HP60→68，保留10%治疗规则。BadEnchantApply 6bfd218b8f444fa087e046262e1c965e故意应用异常被停止并断开，无机会重用。原生先古28c6ebc88be649e68e93a306e1e4f780两端Spiky3及0治疗通过。

具体第三方问题（保留199准入，不能据此承诺完整兼容）：
1. SteadfastExhaust：MC与作者DirectDeckAdd均在OnPlay调用旧Exhaust返回签名而MissingMethodException。
2. Silver/Gold/PrismaticHextech：MC与作者原生路径均因Standalone旧三参数ObtainRandomRunes不匹配Hex0.10.4当前API，实际无遗物收益。
3. HextechForge：MC与原生获取均无收益；旧二参数ObtainRandomForges与官方五参数接口不同，计获取异常。
4. DemonShieldShareBlock：MC及标准CardCmd.Enchant同卡/Amount1/upgrade0均调用不存在的controller getter；客户端异常后另一端等待原生选择。标准对照3cff14f83c044763b1bf62d526527b75。未据此断言存档损坏，未写业务补丁。
5. Standalone官方0.12.3.1在Beta0.114商店CardFactory Harmony目标初始化失败，103虽注册但来源NotReady，MC拒绝候选正确；不能把Stable逐项结果迁移为Beta兼容。
6. EO默认ModifyStarter在NGame.LoadRun→GenerateMap→AfterMapGenerated再次附魔起始牌。保存前无附魔的Strike恢复后新增Inky，逐卡原始字节证明牌组改变，7C拒绝重抽。e2e3678d34284263a7911e732d1f7e7b/open.save.before与ef7566ae7c8e4a7581de0cd2b47ada48/host/restore-diagnostic.json。此默认组合的未确认机会恢复未通过；未绕过保护，未验证作者额外设置规避。
7. 14项条件阻断：DARK_CANDLE/HAUNTING仅诅咒卡，与MC玩法域不同；Astral5、WineFox3、Neuvillette3、Kafka1缺少现有官方联动发行包。完整身份/参数/具体条件在逐模型队列及两CSV，不编造Amount或依赖，不做未知Mod盲测。

发布前结论：不建议将现有所有第三方组合直接按“全面兼容”开放。MC核心调用与代表性事务可形成有边界验收结论；上述当前第三方发行ABI、Beta初始化、EO默认保存变化及依赖缺口需在发布说明/支持范围中明确，或待对应官方修复包到位再执行原失败用例。技术准入率不等于兼容完成率。未知Mod、全部199逐项完整Run/多人生命周期、人工全量窗口仍未开展，非本轮自动扩大范围。

当前恢复点（2026-12-12）：P2-A/B/C/D当前范围完成，无未完成写入、游戏或构建进程，双宿主无交换日志/备份残留，共享锁可独占取得；仍仅有原Stable/Beta两份完整宿主。盘点见p2-host-inventory.log。下一步仅按用户授权处理发布准备或新官方包的定向复验；现有6模型原生效果异常、Standalone Beta初始化、EO默认恢复及12个缺少联动包模型均已有具体外部阻碍。所有已有有效结果按模型/夹具/来源及宿主版本复用，不重跑已完成批次。不提交Git、不改1.6版本、不发布、不开放普通Run。

最后核验入口：artifacts/phase3/Verify-P2Final.py（只读比对权威表与原始JSON，不重跑模型）。原生问题复验沿用现有p2-b-choices／p2-b-hex／p2-b-hex-forge和Run-7A相应用例；必须待对应官方包或必要依赖到位，再仅跑原失败/阻断项。


### N原生目标与风险收敛历史队列（2026-12-12）

|编号|目标|状态|实际结果及恢复入口|
|---|---|---|---|
|N1|正式原生目标筛选及非必要准入限制清理|已实施|CheckStandardCard撤销类型/Unplayable全局排除及重复CanEnchantCardType；候选、冻结解析、确认复核共用；保存字段形状及关键词投影不再作硬门槛。保留身份/参数/所有权/已有附魔/配置/等级槽位/机会事务|
|N2|两个诅咒目标及通用回归|验收通过（限定范围）|native-target-curse-corrected-Vanilla两项AscendersBane正式候选/应用；native-target-negative-corrected-Vanilla各600次原生拒绝检查。Stable/Beta独立各166 PASS，含Status/特殊卡、异常组合隔离与确认复核。新两项战斗Untested|
|N3|当前发行风险局部保护及EO原生对照|已实施/针对性验收通过|Steadfast/Demon精确发行默认关闭；Hex与Forge收益问题Degraded。EO无MC补丁原生加载及重复加载改变永久附魔；受控两端初始化关闭后MC恢复通过，正常作者设置消息存在缓冲。已增加来源精确MVID的管理多人存档加载前保护，EO恢复拒绝ac9bb501b15d44c7b2d12c5e171a4407两端started=false、7D明确风险原因；Heavy正常恢复73ae9f7958dd467ab847a5d55b552d86两端success、候选/空结果/RNG/一次消费一致|
|N4|权威报表及证据状态校正|已完成|199/199不变；候选100=历史98+新2；89战斗记录含6部分验证；12缺依赖；复制新增78。9张工作表、两CSV与Excel222身份逐单元格一致、公式与编码检查通过；原16协议/8收据只复核有效历史产物，没有重新执行|

本轮双Content及Loader构建native-target-build.log：0警告0错误；独立native-target-spec-Stable/Beta.log各166。Beta登记调用目录原始eligible=88包含ME_EXTRA_ENCHANT_CARRIER内部载荷，普通核心仍87；旧文误称额外原版UNIVERSAL_SPIRAL已更正。内部载荷不计普通分母，E定向50卡原生拒绝/候选缺席通过；Standalone目录103/103，defaultOff仅2。目录检查不冒称199模型重测。

EO证据：原生移除全部36个MC补丁remaining0的b96c4cebabeb4b87947d474e8feaa385加载新增Inky/Swift/Tiny；从其存档再进程加载10fa8e39d56f436cbeff890dc879dc26又新增Wave。仅配置false的2affe1b4ec4942c8ab2e9ef6ca44da8b中Client仍修改远端牌组；作者消息ShouldBuffer=true。显式在两端执行作者配置初始化的受控夹具1d76151f7802405abc585f330ad0466a正常MC恢复、缓存/RNG/消费通过；不宣称已修复作者正常网络同步。风险保护不依赖MC候选开关，不改作者代码或用户配置。


N阶段最终恢复点：本轮指定正式修改及针对性验收完成；不再将上述P2历史14项全部作当前条件阻断。现为12外部依赖阻断、2诅咒候选/应用已过但战斗未测。原89战斗记录中6项PartiallyVerified，未以状态替代完整效果证据；复制新增78而非75。获取4项范围为确认后复制加原生获取同步，不等于确认瞬间全部收益。历史协议/收据证据不冒称本轮新构建的重跑结果。

当前发布准备仅能按限定来源/宿主/机制范围继续，不能宣称199完整兼容。两个上游确定异常默认关闭、Hex/Forge降级、Standalone当前Beta初始化不支持、EO当前精确发行多人继续已保护拒绝、12外部依赖仍缺失；已安装Hex包不是“缺依赖”而是ABI不匹配。当前无需继续扩大测试或模拟业务。下一条可执行任务须以用户授权的发布准备为范围，或在官方修复包/缺失依赖到位后只复验对应失败/阻断项；EO应先复验正常网络设置初始化及原生恢复，再按实际新MVID更新风险数据，不去掉现有保护绕过验证。不提交、不改版本、不发布、不开放普通Run。


### E第三方生态与最终验收队列（2026-12-16）

N及P2为历史证据，本表为唯一当前队列。199技术准入、100扩展候选/确认、89战斗记录含6部分验证保持；不重测未受影响旧批次。

|编号|目标|状态|入口、结果、剩余与阻碍|
|---|---|---|---|
|E1|EO单人/仅安装/关闭配置与恢复保护范围|已实施/限定范围验收通过|Probe.Ecosystem.cs及eo-sp-default/install-only/disabled.json；原生移除MC补丁，实测完整LoadRun；默认样本同进程本次未新增；清洁起始牌组eco-eo-sp-install-only-Vanilla原生加载新增附魔，关闭配置eco-eo-sp-disabled-Vanilla不变。均移除全部MC补丁remaining0、无MC获取。正式保护已改第一幕单人/多人，后续幕数放行；真实单人存档eco-eo-single-guard-Vanilla已拒绝；guard-ui-corrected中正常菜单点击出现本地化来源限制提示、存档不变且未加载Run，图形产物已检查。最终guard-ui-final已验证单个“了解了”按钮，完整清晰截图已检查，无继续加载或存档写入|
|E2|Standalone Beta及异常隔离|已实施/针对性回归通过|复用已定位初始化错误，仅核对版本、Loader和保护；审查发现/显示/筛选/应用的局部异常，不接管战斗异常|
|E3|角色/卡牌/关键词资源通用边界|已复核/代表验收通过|正式源码检索未发现固定原版CharacterModel依赖，沿用原生模型/序列化；继续实证YuWan及可用其他来源卡牌|
|E4|跨来源组合与玩家流程|验收通过（代表范围）|eco-player-mc-only-Vanilla已通过：Standard开局、原生出牌胜利、自然书本0→1、正式火堆候选ADROIT/确认/后续战斗/完整Run磁盘恢复。房间位置为夹具；无候选/附魔/概率强制。Pig首轮等待原生Hex选择，后续已加入作者提供选项的正常选择操作|
|E5|双版/多人/恢复定向回归|验收通过（限定宿主/场景）|仅按改动影响范围和新角色组合验证，复用旧协议及收据证据|
|E6|权威记录与发布建议|已完成（限定范围）|既有设计、状态、开发记录、踩坑、References及9表Excel/CSV更新，不新增重复报告|

不提交、不改版本、不发布、不开放普通Run；测试隔离的拟生产配置不会改变普通Run隔离边界。


E增量恢复点：正式新增保护涉及KnownRuntimeIssues、EnchantRunSave及双语提示；描述双重降级及卡面渲染失败保留正式确认，原版局部兼容规则读取自定义卡牌属性异常仅拒绝该组合。下一步完成eco-cross各角色/卡牌组合、正常核心/缺可选收益组合、SP保护负例、Beta玩家流程及Pig双端保存恢复。ecosystem-spec-Stable/Beta各170 PASS已核实，含自定义Tags异常仅拒绝GOOPY组合、ADROIT仍可用。当前长期测试运行于Run-CoreAcceptance，宿主锁由脚本持有，不能另开重叠游戏。


E已落盘玩家流程：eco-player-mc-only-Vanilla（仅必要BaseLib+MC）；eco-player-pig-own-Vanilla（Pig/PigStrike/Vigorous）；eco-player-pig-hex-Vanilla（Pig/Hextech Reprogram/SlumberingEssence，目标卡通过原模型克隆及Run.AddCard/Deck.AddInternal场景添加，作者开局实际提供的GluttonsFeastRune正常选择）；eco-player-core-Vanilla；eco-player-optional-Vanilla；eco-player-native-curse-Vanilla（标准A10原生AscendersBane/DarkCandle1）。六项正常概率、自然战斗书本和正式确认、后续战斗、复制/全Run磁盘恢复通过。房间由测试设施布置，不等于完整自然地图路线；不将后续战斗直接记成附魔所有效果分支通过。新增特殊卡创建夹具不冒充正常获取证据。

Beta单个Pig流程在确认后被shuffle_ftue模态暂停，前段成功；仅修正此用例的教程前置后续验，未定性MC/上游战斗缺陷。首次原生MP启动5eab916da1a3438896a456d0fc19321e在50秒宿主观察期限内未写完整结果，不能认定失败；未做已通过断言。现沿原Run-7A加入可选原生NGame.StartNewMultiplayerRun驱动及阶段记录，180秒加载期限，继续单个CaptureOpen跨源用例，成功后用其原生存档执行ResumeOpen，不重跑P2协议场景。当前MP为未结项，不得把阶段记录更新作为整体结束点。


E已确认原生多人：a6703c6bb44a464f8c03b415b2821a75两端经NGame.StartNewMultiplayerRun真实开局，Pig/Hextech Reprogram/More候选生成后完整Run落盘；eeb417e4df29462c8aabf5f25fd18953新双端LoadRun恢复后正式确认通过，Host ReboundToDrawTop1、Client Momentum1，状态摘要一致、缓存与空结果恢复、RNG不重抽、机会一次消费。目标卡为真实正式包模型，经原生CreateCard添加，两端各15本/Host17%偏好是机制夹具，不当默认玩家掉落概率证据。默认概率实际第三方确认另有A10 DarkCandle完整流程。

版本核对（2026-12-16）：Steam正式安装release_info现v0.115.0、commit5b7e59a8、public-beta、build27301894；未修改。当前隔离宿主及Loader目标仍Stable0.111.1/Beta0.114.0，本轮Beta证据不覆盖0.115。已有0.115反编译目录不等于已适配/已实机验证，不擅自扩大本轮至新宿主迁移或创建完整副本。当前Beta0.115的Loader精确版本边界是发布支持范围的实际限制，不能仅凭本轮0.114通过便宣称当前Steam Beta可用。


E最终验收进度：七类来源组合已覆盖。原生多人Pig/PigStrike/More为799bec1bd78a4a5f97b0a138ce249a9b，Ironclad/HextechReprogram/More为c148eb36781d4eb38558e0ff78775ff4，Pig/原版Strike/More为502fbbb607614f68b380f657dd78020f；均确认成功、两端状态相同、未选同卡不变、机会关闭。两组Pig非Hex环境还读取mc-heal两端各2份，MC实际请求8、原生60→68，未执行额外治疗回调来比对。

Beta0.114在eco-pig-more-beta中，eco-player-pig-beta-supported-Beta完成Pig/PigStrike/Sharp、获书、确认、后续战斗及完整Run保存恢复。先前含Hex强化的Beta场景已记录角色原生战败，不能算MC损坏；普通游戏死亡删除Run为原生行为。尚未把完整Hex Beta链列通过。当前补充跨来源多人恢复后实战使用实际执行实例完成事件，旧请求对象State不会随网络重建更新；Reprogram源码为Focus-1、Strength+1、Dexterity+1，须等全部异步步骤完成后采样，早采样不算不同步。该最终战斗结果尚待归档，之后只余权威报表及最终宿主核对。

EO现有第一幕管理存档明确暂不支持继续，保留文件；原版版本/目录冻结仍适用，因此不承诺简单升级上游版本即可迁移旧存档。无MC管理数据的旧存档不被本保护接管，不能把当前保护宣称为EO所有保存路径修复。没有修改第三方代码、私有字段或玩家牌组。


### E最终恢复核验及交付（断点续跑）

实际断点：最后一组跨来源联机战斗已在124962de18364e709be2b45a1d2afe67完成，但ecosystem-results及唯一队列尚未归档。此次直接核对双方result、ecosystem-combat及4份actual-play执行完成记录：两端success/战斗passed、最终属性数组相同，两个玩家均集中0→−1、力量各+1、敏捷各+1。原生执行实例Finished，非仅提交请求、候选或应用日志。补记证据，没有重新运行该测试或任何已通过批次。

已核实并复用：Stable/Beta构建零警告零错误；双版独立各170 PASS；Stable6+Beta0.114一组真实正式包单人片段流程；四组双端确认/恢复组合；EO原生单人开关对照、原多人对照、首幕恢复拒绝/文件未变/无Run加载及清晰图形提示；内部载荷50卡原生拒绝。历史199准入、100扩展候选、89战斗记录（含6部分）、78新增复制、16协议和8收据专项维持原口径，未全量重跑。新跨源出牌只证明所列卡牌效果与状态同步，不自动补全所有附魔业务分支。

当前七类来源模式均有真实模型证据：原版/原版/附魔台原有附魔；原版/原版/第三方附魔；Pig/Pig牌/附魔台原有附魔；Pig/Pig牌/More；Pig/Hextech牌/More；原版/Hextech牌/More；Pig/原版牌/More。自定义目标获取、指定房间及移牌入手等夹具与正常原生操作分列，多人15本与17%设置不冒充默认掉落。单人自然获书、正式概率、选择/词条/确认、后续战斗及磁盘恢复已验证；完整自然地图连续路线/整局通关未实施，不能将场景片段写成此项已通过。Ancient原有入口复用历史证据；本次补充Pig双端Ancient入口，见下方定向结果，仍不声称所有联动均已实测。

发布建议：通用机制及已验证组合可进入限定支持范围的发布准备；目前不能以“当前Stable/Beta全面支持”名义正式开放。当前Steam Beta0.115被现有精确Loader范围拒绝，需单独适配和宿主安排后验收；此次支持证据仅0.111.1/0.114。EO0.0.7管理第一幕恢复不支持且已阻止风险路径，旧目录/版本冻结不保证升级迁移；Standalone0.12.3.1在Beta0.114初始化失败属于上游ABI，Stable和其他来源保持独立。12外部依赖及可选收益缺失、未全测内容不自动当通用兼容失败或发布阻断。

仍保留的具体部分记录：含Hex强化的Beta角色正常战败（原生删除Run）；46bd02462a724743bac264feb5faf809随机Hex交互的原生火堆转场未完成；8f19e249fede4a85aeb0206f4ad6a80e双端HP70一致但旧固定68断言不成立，额外2HP来源未单独定位。它们不改写为完整通过，也不推断附魔台引入缺陷。替代范围的实际角色/卡牌组合和治疗请求8、60→68有独立完整证据。未知Mod盲测及全部自定义资源/关键词/多人生命周期未开展。

命名规范：正式称呼“附魔台 / Enchantment Table”；内部项目、程序集、命名空间及协议标识不动。E7登记为“待用户后续安排”：自定义界面文本、提示、设置、按钮与双语本地化全面规范化；本轮未提前批量改界面。后续仅在用户授权新的工作范围后执行，不以该待办阻断本轮收尾。

E最终补验：7a-Stable-6e014cf921874faaa8fa1fff0785d86f两端Pig原生开局、Ancient入口、PigStrike选卡及正式确认均success，Host Snake2、Client Loyal1，状态摘要一致、未选副本不变、机会关闭。两端各两份原生治疗观察均配置0、请求0、60→60。15本/17%为多人机制夹具，不冒充默认自然流程。测试驱动仅修正原生开局后重复进入Neow及Ancient治疗配置读取；未修改正式玩法代码。当前指定可执行工作完成；E7界面规范化待用户另行安排，0.115适配及缺失依赖仍为后续范围。

E最终文件核对：兼容性总览9表、CSV/XLSX222身份逐单元格一致，公式/编码与git diff --check通过；199技术准入、历史16协议/8收据口径保持。新增Ancient结果已入ecosystem-results及统计汇总。两个宿主均无swap journal或备份，shared-host.lock独占打开成功，无遗留游戏/构建进程。当前队列E1—E6完成（各项限定范围保持），E7待后续用户安排。

### F兼容机制与普通游戏接入队列（2026-12-16）
用户最新授权普通游戏接入；E及更早阶段为历史，旧“不开放普通Run”由本次授权替代。禁止发布/改版本/提交及界面文本改动仍有效。
|任务|状态|实际结果与下一入口|
|---|---|---|
|F1 原生恢复干涉|已实施/单人定向通过|复用无补丁原生EO加载及重复加载证据：AfterMapGenerated给未附魔起始牌随机附魔，作者ModifyStarter控制；不是附魔台重复调用。移除来源级强制恢复数据；保留通用事务及冻结目录保护，牌组变化导致已抽候选无法绑定时仅关闭该机会；通用现有恢复逻辑及历史证据复用，未声称本轮测试全部EO联机场景。|
|F2 最低调用及未知模型|已实施/双版独立回归通过|已读发现/参数/自动契约；不扩充IL，已核对现有参数限制及无人工签核夹具，取消正式路径历史测试卡牌范围。|
|F3 普通游戏及设置|已实施/定向验收通过|OnNewRun普通路径改CaptureAuthority；大厅EffectivePreferences改正式读取Host设置，协议2不变。默认概率/书本/等级/槽位未改。|
|F4 针对性双版/单多人验证|限定范围验收通过|构建、独立回归及现有生产路径探针，禁止通过测试启用钩子替代普通接入证据。|
|F5 权威记录与报表|已完成|最终更新现有设计/记录/兼容报表；旧恢复限制文字本轮不润色，状态提示条件应随机制失效。|

F增量证据：formal-open-native-curse-corrected-Vanilla在普通NGame原生开局、未调用CreateIsolatedRun/EnableIsolated的情况下，自然一战获书0→1，AscendersBane正式候选DARK_CANDLE1，确认、后续战斗及整Run磁盘恢复均通过。前一用例误装只有More来源的profile，目标诅咒无合法附魔导致Single选择失败，是夹具来源选择错误，保留现场不算产品缺陷。
formal-open-eo-managed-Vanilla移除补丁0、保留正式补丁37；作者ModifyStarter从false对照切到true后原生整Run恢复成功、managedRulesRestored=true，第一幕牌组新增Inky/Goopy，未调用附魔台获取或改作者业务。此测试只证明单人无机会缓存的管理Run恢复，不冒充全部多人同步或已抽候选恢复。旧局冻结目录和事务检查继续保留。最终构建formal-open-build.log双Content/Loader零警告零错误；当前双版独立各170通过，包括移除历史卡牌测试范围的正式候选/确认回归。

F运行证据已落盘ecosystem-results.json/formalOpen。普通单人：诅咒/DarkCandle正式链通过；Beta0.114 Pig/PigStrike/Sharp及整Run恢复通过，production-rules显示普通开局、isolationOptIn=false、87项池及4%/15/50%原始设置；无第三方来源eco-only普通流程同样通过，池0且原有ADROIT、获书及保存不变。普通多人97852b14e410488b850e4ffff8fade53两端Pig开局，Host启用17%、Client禁用73%仍按Host规则执行，Host BloodPact输入0生效1、Client Despondent输入0生效2，两端状态相同，未选卡不变，机会关闭、HP68。15本/17%和房间为机制夹具，不冒充自然地图默认概率。
多人首轮298123c4ceff4c32a4e015909a8369b7加载了错误的Ecosystem探针，根因两测试项目同AssemblyName且共用obj；已用BaseIntermediateOutputPath=obj/formal-mp-stable独立构建恢复，修正后通过。此项为测试设施故障，不计产品通过或失败。所有已通过历史协议/收据/模型全量结果复用，未重跑199项。

F最终收尾：F1—F5指定机制修正及必要定向验收已完成。兼容性总览9张表、222身份逐单元格与CSV一致；公式/编码及git diff --check通过；玩家文本、UI、本地化和manifest逐文件哈希保持原样。两个宿主已恢复、无swap/备份，锁独占打开成功，无遗留游戏/构建进程。当前技术准入199/199，不新增来源/模型允许名单，不重测199全量效果。
真正剩余边界：未知模型无法可靠取得合法输入、来源实际初始化失败、原生不适用及确定性事务/同步异常仍限制对应组合；Steadfast/DemonShield现有精确发行默认关闭保留。EO作者恢复仍可能改变牌组及RNG，附魔台不覆盖结果，旧已抽候选可能因此关闭该机会。EO多人所有设置/缓存分支未重测，不宣称上游同步已修复。Beta0.115尚未支持；此次构建和实证限0.111.1/0.114。新局正式接入，旧局保留冻结规则；没有提交、改版本、发布或修改Steam。下一阶段玩家文案由用户另行审查，旧普通Run提示不再准确但本轮按授权未改写。
### G 通用兼容与发布前风险修正（当前唯一执行队列，2026-12-16）
继承 F 普通新局接入。下表为当前状态，详细证据按 G 编号查阅 DEV_NOTES.md 同日记录。无提交、版本、发布、文案或玩法变更。

|任务|状态|入口、结果与剩余边界|
|---|---|---|
|G1 存档与冻结目录|验收通过（定向）|EnchantRunSave、RunEnchantmentRules、ThirdPartyPool、EnchantSession。g-import-Vanilla 实档新增来源不入局。g-restore-Vanilla 故障与设置夹具通过。移除、更新仅目录夹具。多人原成员缺失或版本不一致仍拒绝。|
|G2 资源隔离|验收通过（定向）|RegisteredEnchantmentCatalog、ModelAnalyzer，27组排序、来源失败、缓存失效、局部超限回退通过。超限无可靠默认的来源仍可能缺参数。|
|G3 网络数值|验收通过（定向）|单人原生 JSON 1与65537往返及摘要不同，Beta 双端 wire-boundary.json，输入与生效边界夹具通过。|
|G4 实际适用性|验收通过（定向）|Harmony 恒假改写、无害实例字段、类型缓存、直接写金币和异常组合通过。未知间接副作用不能完全隔离。|
|G5 实际生效值与输入|验收通过（定向）|ThirdPartyCandidate、收据、ModelAnalyzer.NativeRoutes。已验证动态接受、负值和越界防护、原生零值仅关联作者集合、条件分支和重复证据。|
|G6 多人异常|验收通过（定向）|HostEnchantOffer、EnchantRunNetwork。房主过滤保留槽位，客户端未能还原则整组关闭。规则17的 Heavy 旧档双端恢复通过，摘要分歧停止及旧握手拒绝通过。|
|G7 目录边界|验收通过（定向）|迟注册、重复身份、来源隔离、初始化载荷。与G2共用构建入口，合并实施。首轮类型缓存、选卡分支误判均已修正。|
|G8 回归与权威记录|已实施并完成定向验收|双版本开发构建零警告错误，独立断言各213。两份CSV与9表工作簿同步。联机协议3仍无全场景签核。|

**最新恢复点**　普通新局保持开放。规则版本18兼容读取17，配置无需转换，联机全员须使用相同协议3构建。以 artifacts/shared-sessions/g-core-Beta、g-fixed1-Vanilla、g-fixed2-Vanilla、g-dir3-Vanilla 下 admission-report.json 的实际 ModelId 并集核对，87+103+1+8 共199项普通技术准入，默认197项。内部载荷独立排除。g-corestable-Vanilla 不含 HextechRunes，86普通。初查 g-dir0 同名额包含载荷，不能代替最终普通名单。未将目录结果批量写成效果通过。

**续接范围**　G1至G8本轮工作完成。定向证据路径见 DEV_NOTES.md 末尾，构建与独立回归在 artifacts/phase3/g-build.log、g-spec-Stable.log、g-spec-Beta.log。后续发布审查优先评估不同安装组合的多人续局、协议3跨版本与异常分支、EO恢复重入及已知上游发行差异。历史回执不重复执行。Beta 0.115未适配。未修改玩家文案、版本号或发布状态。

### H 第三方附魔关闭后的独立运行（2026-12-17，现行唯一队列，G 已完成）

- H1 已实施。RegisteredEnchantmentCatalog 延迟到实际需要，RunEnchantmentRules、ThirdPartyPool、EnchantCandidateGenerator、EnchantRunSave、KnownRuntimeIssues、LobbyRuleMessage 和 LobbyRulePreflight 按本局或房主冻结状态工作，保留快照、摘要、现有存档和协议 3。UnifiedSettingsUi 仅隔离管理目录故障，保留管理统计所需的显式设置页读取。未改文案、布局、版本、玩法或发布状态。
- H2 定向验收通过。artifacts/phase3 下 off-ui-build.log 双版本正式代码零警告错误，off-Stable-spec.log 与 off-Beta-spec.log 各 215 项。tests/ThirdPartyEnchantments/Program.cs.test 增加坏目录不可枚举及关闭目录联机往返。隔离入口为同目录下的测试设施 Run-Off.ps1、Probe.Off.cs、Probe.OffSettings.cs、Run-OffMp.ps1 和 Probe.OffMp.cs（位于 artifacts/phase3）。
- H3 定向验收通过。下列会话均在 artifacts/shared-sessions。off-a-Vanilla、off-b-Vanilla、off-c-Vanilla、off-d-Beta 对应仅附魔台及前置、普通附魔来源、已知异常来源加目录和抽取故障拦截、猪猪角色与卡牌。player-flow.jsonl、effect-results.json 记录四组每组 576 次无池同种子对照，实战获书、火堆、伶俐触发及同进程磁盘重载。受控房间，非自然地图。off-old-Vanilla 启用局在选定前后更改偏好仍保留候选，确认后存档读回原附魔与冻结摘要。为验证总开关将每书概率设为 100%，原版权重未改。
- H4 定向验收通过。7a-Stable-8b8f18fc20b64727be185eb0fa9e376f 的 host、client 下 off.json、off-options.json、exhaust.json、result.json 记录受控 15 本先古之民双端及独立消耗牌补样。7a-Stable-dc52f527ced74f9fba0ed716efa86e10 同路径的 off.json、result.json 记录火堆同步、缓存及无效确认拒绝。房主关客户端开。off-ui-Vanilla 与 off-ui2-Vanilla 的 admission-report.json 证明目录异常原先阻断设置页，修复后恢复默认按钮可用，正常两种状态的文本序列一致。界面为宿主节点断言。
- H5 文本已复核，待用户逐项决定。不生成文本审查文件。后续如需扩大验证，未覆盖 0.115、所有版本两两组合及跨进程多人续局。关闭只影响新局，其他模组原生行为未被禁用。

### H5 续接（2026-12-17，文本定向回归完成）
2.1 标题及作者已更新。11.2 火堆按本局比例分支。6.6 设置说明复用富文本，简单变量缺值显示三个问号，复杂表达式不猜测。设置页收集原池拒绝原因，未改变准入、抽取或候选展示。第四部分及测试阶段说明未动。artifacts/phase3/ui-next-build.log 两版零警告错误，nextui-Stable-spec.log、nextui-Beta-spec.log 各225项通过。artifacts/shared-sessions/nextui-1-Stable 和 nextui-1-Beta 的 effect-results.json 为隔离宿主双语节点验证，开局分别0%和27%，本地改为9%仍按本局显示。稳定版猪猪6项，测试版两个来源86项支持生成，内部载荷提示额外初始化数据。复用H3、H4关闭状态流程，未重跑全目录、发布包或图形窗口验收。

### H6 续接（2026-12-17，v0.1.7 开发收尾完成，等待本地测试包授权）

- H6.1 已完成。清单 v0.1.7，Loader 和两个 Content 文件及程序集 0.1.7.0，信息版本 0.1.7 加原有提交后缀。Workshop 仍记 v0.1.6。存档、缓存、通信协议和玩法未变。
- H6.2 已完成定向验收。原版卡与原版附魔的独立副本调用原生预览，并关闭全局钩子重算伤害和格挡。描述会克隆并重置临时值，故仅将预览结果写至显示副本。artifacts/shared-sessions/v17f-sharp-{Stable,Beta}/1.png、2.png、3.png 均为打击+ 9→锋利Ⅱ选中12→确认12。确认记录的原始基础变量仍为9，实际牌面含+3。v17d-ME-{LIGHTWEIGHT,ANCESTRAL-VIGOR,BULWARK,CRESCENDO}-Stable 同名图和 player-flow.jsonl 记录四项原卡降级，费用、消耗、打出格挡和战斗递增看原模组描述。截图用15本、指定启用项和升级卡，经正式火堆选择、确认、牌面检查，无第三方预执行。v17a 有公告遮挡，b/c 测试配置断言不适用，d/e 锋利为修复前证据。
- H6.3 已完成定向验收。Stable 0.111.1 和 Beta 0.115.0（5b7e59a8）精确选版。复用已有 0.115 反编译资料，开发程序集取自本机实际安装。原位更新 Beta 宿主的 sts2.dll、XML、资源和版本文件，哈希见 artifacts/phase3/v17-host.log。卡牌所在牌堆查询内部变化，相关公开调用无需分叉。BaseLib 编译 3.4.5、运行 3.4.9。v17-final-build.log 双版开发构建零警告错误，v17-final-{Stable,Beta}-spec.log 各225通过。
- 单人证据在 artifacts/shared-sessions/v17e-off-{Stable,Beta}/player-flow.jsonl 和 effect-results.json。关闭第三方，各576次同种子比较、22项登记抽中21种，战斗掉书、火堆伶俐实际格挡+3、后续战斗、磁盘恢复及冻结摘要一致。v17e-pig-Beta 为猪猪0.5.13角色和打击 + MoreEnchantments 0.4.15 ME_FORKED 确认、出牌、恢复一致（每书100%测试设置）。房间定向进入，同进程读盘。v17e-ui-Beta 双语设置与27%火堆说明正常。
- 双进程证据 v17mp-{Stable,Beta}-{NaturalAncient,Enchant}-*/{host,client}/{off,result}.json。各两组状态一致、机会关闭、同名副本未改，房主关闭覆盖客户端开启，目录未启动。Enchant 复用缓存并拒绝错误确认。协议2数值往返通过。两宿主已恢复且锁释放。
- 余项与边界。Stable 的 MoreEnchantments 商店遗物购买补丁找不到方法，未阻断本轮流程。隔离日志有引擎加载、无图形渲染及退出资源警告。未覆盖跨版本旧存档迁移、跨版本联机、全目录或最终包。下一步仅在用户确认后制作本地测试包并核对实际共享资源和双变体，未导出、未发布。

### H7 本地测试包（2026-12-17，已授权，仅本地）
H7.1 ExportRelease 独立构建完成，artifacts/phase3/dist17-final.log，artifacts/EnchantmentTable-v0.1.7-local 下六文件与同名 ZIP 字节一致，SHA256 c3a24f92f056d64afbef00eb22ad840b701d42f7f5b13b64fa695e5713c95fd4。H7.2 从 ZIP 解压至隔离会话，禁用开发资源覆盖，核对 installed-hashes.txt 后执行单人、双语资源和双端。

H7.2 已核实 pkg17-ui-Beta、pkg17-base-Beta 和 pkg17-pig-Beta。0.115.0 实际 ZIP 中英设置各948条节点文本，14个图像及音频资源加载，默认第三方开启4%/15/50%。无额外内容模组时首战获书、火堆伶俐、实战格挡+3、存档恢复一致。猪猪打击+壁垒两次出牌格挡0→5，击杀最后一敌后记录为0，恢复一致。该场景外部工具经玩家配置提高第三方概率并限定词条，未向安装包写入。猪猪隐私弹窗遮挡截图，未操作授权，另用 pkg17-sharp 补验。后续 pkg17-off、Stable、pkg17mp、pkg17-sharp 依次复用宿主。

H7.2 单人及资源两版完成。artifacts/shared-sessions/pkg17-{ui,base,pig,off}-{Stable,Beta} 各会话 installed-hashes.txt 六文件均匹配。ui 双语页面及14个资源成功。base 无第三方内容模组，off 安装 More Enchantments 后关闭第三方附魔，均伶俐实战+3，off 未启动目录。pig 角色、打击、壁垒组合 Stable 三次格挡0→5，Beta 两次0→5。六组单人均完成战斗获书、火堆正式确认、后续战斗和磁盘恢复。下一步核实 pkg17mp 两端结果及 pkg17-sharp 卡面。

H7.3 已完成，等待用户实际游玩。pkg17mp-{Beta,Stable}-Enchant-* 两个独立进程确认成功，状态相等、机会关闭、缓存复用、拒绝错误确认、主机关闭覆盖客户端开启。pkg17-sharp-{Beta,Stable} 以 admission-report.json、player-flow.jsonl 和 1/2/3.png 为准，卡面9→12→12。最终 ZIP 1,827,549 字节，安装目录 2,531,526 字节。12次会话解压核对六文件均与交付目录相同，未加载开发目录资源覆盖。双宿主复核通过，无残留交换或游戏进程，锁释放。仅本地，未发布。Stable 仍见 MoreEnchantments 0.4.15 自身商店补丁缺目标。实际外网联机、跨版本旧档迁移及全量第三方效果未重测。

### H8 续接（v0.1.7 本地包，保留 H7）
H8.1 已关闭选择后的左卡重绘，移除两种提示及专用投影，保留右侧原生说明。隔离测试仅限独立测试项目或 Debug 指定 EnchantTestHooks=true，非 Debug 构建拒绝 ENCHANT_TESTS。双版独立测试各225通过。H7 的12份 mod-reproduction.json 外部驱动哈希与原文件匹配。ui 只覆盖配置，base/off/pig/sharp 经 StartNewSingleplayerRun、火堆和正式确认，pig 限词条并调概率，sharp 设书、升级和词条。MP 由测试环境建立联机房间和前置条件，CreateForNewRun、房主 Select/Confirm，另有无效请求负例。未见隔离候选、参数或应用旁路。
H8.2 首次 Godot 保存后异常退出不交付。artifacts/phase3/h8-final.log 已重新正式导出至 artifacts/EnchantmentTable-v0.1.7-H8-local，ZIP SHA256 8c0ee0f9cf9f9cc4de6b2e5fe3f31b798786cdd96abe5e69dfa36ea1c97369d4，待核实方法体及 h8-* 实机结果。

H8.3 新 ZIP 两版 Content 方法体检查见 artifacts/phase3/h8-il.txt。SelectCandidate 只更新选择和确认按钮，ApplyChecked 仅三个参数且检查资格、适用性、输入、联机范围、原生调用及结果。两版 Rejections 状态机含 RejectParameter 且无试验开关。Beta 锋利左右卡面9→9→12，猪猪壁垒／轻量／活力切换同一节点，确认壁垒后两次格挡+5。继续核对 h8-off、Stable、h8mp 和 h8-cost。

H8.4 已完成双版 h8-{sharp,pig,off}-{Beta,Stable} 六次安装包单人回归。artifacts/shared-sessions 各会话 player-flow.jsonl、effect-results.json、installed-hashes.txt 为依据。30 次选择不换节点、实例或属性。锋利两版 9→9→12，第三方猪猪打击壁垒实战+5格挡，关闭第三方伶俐+3，六次读盘恢复规则摘要均一致。测试控制房间和偏好，部分设书和升级，不证明默认概率分布。继续核对双端和轻量。

H8.5 已完成，等待用户本地游玩。双版 h8-cost-* 轻量卡面 1→1→0 费，截图同 sharp 的 1/2/3.png。八次单人共44次选择的节点、模型、卡面快照一致。h8mp-{Beta,Stable}-Enchant-*/{host,client}/{off,result}.json 两组本机双进程，房主关闭覆盖客户端开启、状态一致、缓存复用、拒绝非法确认、机会关闭。10次会话安装文件与 ZIP 六文件相同，12份游戏日志核对版本及变体。Stable 的 MoreEnchantments 商店补丁警告及引擎退出资源提示仍需区分，未测公网或全199项。已复核双宿主、无交换残留、无游戏进程且锁可独占后释放。H7 ZIP 原哈希不变。

H8 交付目录 `artifacts/EnchantmentTable-v0.1.7-H8-local/MCEnchantingTable`，同级 `EnchantmentTable-v0.1.7-H8-local.zip`（1,818,561 字节，SHA-256 同 H8.2）。安装文件 2,505,030 字节，字节数及 SHA-256 如下。

- `MCEnchantingTable/MCEnchantingTable.dll` 24576 `d0f1712dd87063db7990e0acc1d138b062a21275fce648c337b5519ab6f28030`
- `MCEnchantingTable/MCEnchantingTable.json` 632 `7758c1ca4299d26971ea3534e69e92f566365b4acec2e0a5ac8e65168644e951`
- `MCEnchantingTable/MCEnchantingTable.pck` 1471452 `e0d52941850082a495d5c22ffa48916a34e76588b50e803143fe37322441872a`
- `MCEnchantingTable/lib/beta/MCEnchantingTable.Content.dll` 504320 `aeee296fe93dcb5f3dfc7197a88ff2111a9c676dcb1c33969bf0ab480cc14706`
- `MCEnchantingTable/lib/release/MCEnchantingTable.Content.dll` 503808 `bfb3489606ba1d662dfd32173a81016ffe1c73ee94fe8695ca46be4f0f5d2ea4`
- `MCEnchantingTable/mc-enchanting-variants.manifest` 242 `f475ee0c279d234d3ffe77dff2dd8c241d3ca37a6376748f357177ba2d593fb1`

### H9 · v0.1.7 发布同步及后续队列（2026-12-18）

- H9.1 已核实。Steam 日志记录 12 月 17 日上传成功，工坊项目 3789781705 的上传和订阅清单均为 8616057766591571817。未查到官方审核结论，下载成功不等于审核通过。
- H9.2 GitHub 发布基线为 H8 的原始 ZIP，1,818,561 字节，SHA-256 `8c0ee0f9cf9f9cc4de6b2e5fe3f31b798786cdd96abe5e69dfa36ea1c97369d4`。上传源、工坊回下载目录和 ZIP 的六个安装文件逐项一致。工坊清单额外包含 6,784 字节的 Loader 运行日志，GitHub 附件不含该日志。正式源码、资源和构建输入与 H8 快照一致。以远端 v0.1.7 注释标签、Release 和附件摘要为交付凭据。
- H9.3 暂缓。统一 Loader 自行加载 Content DLL 与[工坊规则第三条](https://megacrit.com/sts2-mod-rules/)冲突。后续先验证单程序集在 Stable 和 Beta 下的加载与模型注册。
- H9.4 暂缓。程序集文件读取及分析缓存存在第五条未来合规风险。后续评估已加载模型信息和 ModStorage，当前不迁移。详见 PIT-038。

## H10 · v0.1.8 多重附魔（唯一队列续）
H10-1 原生选卡、集合差分、收据及恢复已实施，H10-2 双端构建及隔离回归进行中，H10-3 本地包验收待完成。H9 合规事项仍暂缓。

- H10-2 双版 ExportRelease 已构建，独立回归各 225 项通过。当前包 7ef3c927abe1313eef506001f9f817d9bb193d864ae3bddb62432bb727404a3d。Stable v18multi 的打击为 9 伤 3 格，v18multicapture→v18multiresume 实际火堆抽到锋利 1，跨进程 7 伤 3 格。v18mp 原观察器以旧参数反射收据，不能计为通过，改用 v18mpb。Beta v18multi 混入符文开场，战斗等待超时，改用最小组合补测。证据根 artifacts/shared-sessions。

- H10-2 Stable 无附魔扩展、只启用第三方、只启用多重、两者同时启用均取得实机证据（v18bare、v18single、v18multicapture、v18multipig），Pig 打击追加 Bulwark 并复制和恢复成功。新增原生可叠加夹具，v18-regression-Stable/Beta 各 229 项通过。继续 Beta 和双端。

- 纠正 H10-2：首包不可交付。v18multipig 复制与恢复一致但应用隔离，v18mpc 也拒绝。v18mpd 确认额外槽位把输入 0 转为 1（壁垒应为 5）。原始单人报告仅凭已停用和复制成功的判定不充分。追加路径已增加输入保护，改用正参数复核。v18mpb 两版双端关闭第三方时火堆、先古和恢复均通过。v18mxmultimat 两版与 v18mxmulti265 Stable 正数混合组合通过。

- H10-3 最终候选包 artifacts/EnchantmentTable-v0.1.8-local-r2（1271e872a55bcf4f2e37af005b26f3c0c529e5a4fe1d2f67fdb7e9918c2cd363），两端构建和独立回归各 229 项通过。r2mpc-* 双端伶俐 3 追加蛇 2 通过，确认后机会关闭、同名卡不变，继续验证恢复及单人。r2multipig-* 目录为打包哈希保护拦下的错误路径，未执行游戏，以 r2bmultipig-* 为准。

### H10 恢复点 · v0.1.8 本地测试包已交付，等待用户确认

H10-1 已实施，H10-2 已完成针对性验收，H10-3 已完成本地打包。只使用 artifacts/EnchantmentTable-v0.1.8-local-r2/EnchantmentTable-v0.1.8-local-r2.zip（1,832,460 字节，SHA-256 1271e872a55bcf4f2e37af005b26f3c0c529e5a4fe1d2f67fdb7e9918c2cd363），同目录有安装文件夹和 SHA256SUMS.txt。无 r2 后缀的首包仅为问题对照，不用于游玩。
- 最终 r2multi 两版实战 9 伤 3 格。r2bmultipig 两版机会 Complete，伶俐 3 与蛇 2 复制及磁盘恢复通过。r2mpc 两版双端正式确认、收据、同名卡、重试保护、跨进程 ResumeCheckpoint 均通过，双端恢复集合及摘要一致。组合数量及结论见 DEV_NOTES 的 H10。宿主已恢复并确认锁可独占。未做 199 项全量、混版联机或独立同名分实例实机验收。未提交或发布。后续由用户确认，统一 Loader 第三条冲突和文件系统第五条风险仍未解决。

### H11 唯一任务队列 · 2026-12-25 参考资源更新

- H11-1 已实施。选型、来源提交、历史保留及清理见 REFERENCE_MODS.md H11。仍用 H10 r2，未重新打包。工坊合规第三、五条待处理。
- H11-2 已执行。artifacts/shared-sessions/refs18Core-{Stable,Beta} 与 refs18Extra-{Stable,Beta} 的 admission-report.json 按完整 ID 对照。两版均登记 199 普通及 1 内部载荷，ID 无增删，两版类型相同。Stable 技术准入 199，Beta 就绪普通 96、准入 95。两份 CSV 最后三列为本轮记录，旧 Excel 及历史效果结论不作为新版本实测。
- H11-3 已通过代表回归。refs18Libraries 两版、refs19Draw-Beta；refs18Multi 两版 admission-report.json 伶俐 3 追加锋利 3，20→11、格挡 +3，同名伶俐拒绝。refs21Effect 两版 player-flow.jsonl 鱼丸角色打击、控制前置及偏好、正式候选确认、复制，蛇 2 手牌 +2 且格挡 +3。refs18Pig 有磁盘恢复对照。宿主已恢复、锁可独占。未重跑联机与全生命周期。
- H11-4 存在阻碍。refs19Extra-Beta 不加载附魔台仍报 CardFactoryMerchantMoreEnchantPatchCardType.Postfix 目标不存在，103 项未就绪，等作者更新后仅重跑 Extra。refs19Previous-Beta 与 refs19Current-Beta 同机 6→5，YUWANCARD-ARTHROPOD_KILLER 由原生固定 2 变成参数证据不足，不能以推测值 1 放行。下一步获授权后对照 SelfHelpBookPatch 的类型传参与 115 发行程序集，定位参数关联缺口。未更改正式代码。
- 恢复入口：在 artifacts/phase3 用 ./Run-Refs.ps1 -Suite Beta -ProfileName Current -SessionLabel refsNextCurrent -IsolateSpecialFolders；仅在发生变化后重测。Draw GitHub 跨渠道核对待完整附件。等待发布决定。


### H12 唯一任务队列 · v0.1.8 r3 发布准备

- H12-1 已实施。ModelAnalyzer.NativeRoutes.cs 验证同一原生适用性条件的两种分支布局，EvidenceCache.cs 扫描版本 25。旧 0.114 和新版 0.115 发行 DLL 的作者入口均传入 2。H11 与 r3 的缓存及准入结果仅 Beta 节肢杀手变化。离线对照见 artifacts/phase3/r3compare/results.jsonl，三组新旧发行 DLL 共 88 个模型的规则一致。
- H12-2 已实施。ExportRelease 两版独立 Release 回归各 229 项。artifacts/EnchantmentTable-v0.1.8-local-r3 内 ZIP SHA-256 为 4acb681db0af3d963c94d4fcbfecedaea20a88acfa28d22c3412a36f84011ad5。沿用 r2 的 PCK，两个 Content 重新构建。原 r2 包及记录保留。
- H12-3 已执行。artifacts/shared-sessions/r3core、r3combined、r3multi、r3off、r3pig 和 r3extra 为中间构建验收。Beta 合并来源 96 项就绪普通附魔全准入，Standalone 103 项未初始化。双版原版叠加 9 伤 3 格，关闭第三方后原版仍可叠加，未装多重附魔时原生拒绝。
- H12-4 已实施。Beta 双端握手超时，等待双方大厅就绪仍复现。BaseLib 3.4.10 客户端补丁指向主机构造器，已将原 3.4.9 专用保护改为按实际补丁判断。初版 r3 在 artifacts/phase3/r3-before-receiver，已重建并进入后续实例校验。恢复入口在 artifacts/phase3 执行 Run-R3Mp.ps1 -Suite Beta -ProfileName eco-pig-more-beta -IsolateSpecialFolders -ExpectedThirdParty ENCHANTMENT.YUWANCARD-ARTHROPOD_KILLER -ExpectedInput 2 -ExpectedEffective 2 -Scenario Enchant，成功后传入本次 checkpoint.save 执行 ResumeCheckpoint。工坊合规第三、五条仍待处理。
- H12-5 已通过针对性验收。Stable 双端 6da6f87f 记录 EnchantLib 对输入 2 分拆为两个独立的 1，原有单实例校验拒绝。已修改 AttachedEnchantments、ThirdPartyCandidate、EnchantApplicationReceipt，核对全部新增实例及总量。接收修复版在 artifacts/phase3/r3-before-stack，首轮拆分修复在 artifacts/phase3/r3-stack-first。重新构建并通过两版独立回归，最终 ZIP 双端验收通过。
- H12-6 已通过最终包回归。最终 ZIP 1832835 字节，完整文件清单见同目录 SHA256SUMS.txt。r3delivery-{Stable,Beta} 登记 200，Stable 准入 199，Beta 就绪普通 96 项全部准入。r3deliverymulti 两版 9 伤 3 格，r3deliveryoffMulti 两版关闭第三方池后原版可追加，r3deliveryoffPlain 两版原生拒绝。双端确认和恢复见 DEV_NOTES H12。四次双端会话与八次单人会话均核对解压文件哈希。宿主已恢复，锁可独占。
- H12-7 待发布决定。保留 r2，使用 H12 的最终 r3。More EnchantStandalone 的 Beta 初始化问题等待上游修复。工坊第三、五条风险继续保留。只完成代表场景，未覆盖所有第三方冲突组合。后续复测入口为 artifacts/phase3/Run-R3.ps1 和 Run-R3Mp.ps1。


### H13 唯一任务队列 · v0.1.8 GitHub 正式发布

- H13-1 发布基线为 H12 最终 r3。GitHub 正式版本 [v0.1.8](https://github.com/Rewwwww/MCEnchantingTable/releases/tag/v0.1.8) 使用注释标签关联本次源码提交，附件 EnchantmentTable-v0.1.8.zip 共 1,832,835 字节，SHA-256 `4acb681db0af3d963c94d4fcbfecedaea20a88acfa28d22c3412a36f84011ad5`。三个程序集与构建输出一致，已按匹配的 PDB 核对 Loader 8 个源文件及两版各 74 个 Content 源文件。以远端标签、Release 和附件摘要核验交付。
- H13-2 待实施。按工坊第三条整改 Loader。
- H13-3 待实施。按第五条调整文件系统访问和分析器数据来源。
- H13-4 待实施。第三方开发者主动普通兼容接口。
- H13-5 待实施。第三方开发者主动等级兼容接口。
