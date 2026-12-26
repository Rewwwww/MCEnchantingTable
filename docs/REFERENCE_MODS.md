# Reference Mods

本文记录 `D:\AAAPKBC\Files\Mods\StS2\References` 的只读证据。参考 Mod 只用于学习架构和生命周期，不是当前游戏 API 的权威定义，也不能直接复制反编译代码。

> 当前选用版本见文末 H11，以下为历史快照。目录状态审计：2026-11-25。相对路径以工作目录 `D:\AAAPKBC\Files\Mods\StS2` 为起点。目录内容会随作者更新；使用前必须重新检查 manifest、源码和目标游戏版本。

## 1. 证据规则

优先级：当前目标游戏反编译源码 → 项目实际 BaseLib → 参考 Mod 当前源码/程序集 → 历史调查。PCK 未解包时不能声称检查过场景树或本地化。带私有框架的实现只参考思想。

## 2. 当前目录清单

正式参考仓库及兼容状态统一见第 12 节。CampfireTrade 仅保留历史调查记录。

## 3. YuWanCard

可参考：多游戏版本 Content 选择、大型内容分层、自定义模型注册、`[SavedProperty]`、网络动作、Ancient/Event 状态与 Popup 生命周期。

不直接采用：`YuWanCard.Core.*` 私有基础设施、用反射替代已有 BaseLib/原版 API、把 EventOption 替换当成独立侧边按钮方案。

新版迁移时可对比它的宿主识别和版本程序集组织，但不能据此跳过本项目 Loader 的实机验证。

## 4. CampfireTrade（历史参考，当前缺失）

历史调查曾确认它通过 `RestSiteOption.Generate(Player)` Postfix 追加唯一 Option，用 `PlayerChoiceSynchronizer` 区分本地选择与远端等待，并复用原版选牌 Screen。这些结论曾用于 Rest 入口的最小模式。

当前 References 中没有对应文件，任何新版 API 决策不得只引用这段历史；需要补回当前包或改用游戏源码/其他参考。

## 5. HextechRunes

可参考：多候选 Screen、本地 chooser/远端 waiter、稳定数据恢复候选、Custom Reward 保存恢复、大量 `[SavedProperty]` 和多人 net-id 诊断、选牌型 Rest 选项。

不直接采用：自有配置/保存/RNG 算法、大规模反射缓存注入，或替换当前已经工作的 BaseLib Reward/Screen 架构。

## 6. DrawAndGuessMod

可参考：Patch `NEventLayout.SetEvent` 后向 `NAncientEventLayout` 挂独立按钮；`IScreenContext`、`NModalContainer`、焦点/Escape；网络 UI 会话；多语言资源组织。

AncientEnchantOption 只采用了“独立 side action、不进入 EventOption”的思想。定位、显示时机、状态和多人 ownership 仍以当前游戏源码和本项目控制器为准；每帧轮询、Neow 业务及 RitsuLib 状态框架不适用。

## 7. BaseLib

- 当前项目通过 NuGet 锁定 3.4.5，缓存路径是 `C:\Users\REW\.nuget\packages\alchyr.sts2.baselib\3.4.5`。
- References 已从 v3.4.8（6fc4adb72556f2f30a57e540dbe7722ce0827aa8）快进至正式标签 v3.4.9。保留 v3.4.5、v3.4.8 标签供历史对照。
- 本轮只读核对的本机 Workshop BaseLib manifest 为 v3.4.9（Workshop item `3737335127`）；它是实机运行依赖，仍不改变项目编译时锁定 3.4.5 的事实。
- 该源码 csproj 引用 `../BaseLibCompatibilityHelper/BaseLibCompatibilityHelper.csproj`，但当前 `References/` 没有这个目录；本地参考源码不是完整独立构建环境。
- 升级前必须比较 CustomReward、CustomMessage、SavedProperty、SimpleModConfig 和类型扫描；“能编译”不等于兼容。
- 本地观察到的新多人 Patch/兼容辅助仍需与完整依赖及目标程序集共同核对。

## 8. 功能参考索引

| 问题 | 首选证据 | 次级参考 |
| --- | --- | --- |
| Loader 双版本选择 | 当前游戏程序集 + 本项目 Loader | YuWanCard |
| Rest 本地选择/远端等待 | 原版 Rest/PlayerChoiceSynchronizer | HextechRunes；CampfireTrade 历史 |
| Ancient 独立按钮 | 当前 `NAncientEventLayout` | DrawAndGuessMod |
| 多候选 Screen | 当前项目 UI/原版 Control | HextechRunes |
| Reward 保存恢复 | BaseLib + 原版 Reward | HextechRunes |
| 设置与注册 | 项目实际 BaseLib | BaseLib 新源码作升级审计 |
| Missing Mod | 原版/BaseLib Required Mods | 现有参考不能解决 Mod 完全缺失 |

## 9. 已失效的旧假设

- “YuWanCard、CampfireTrade、HextechRunes 均为 binary-only”不再成立。
- `_Source` 不是当前统一目录结构。
- DrawAndGuessMod 0.9.0 / RitsuLib 0.5.12 已过时。
- “当前 Beta=0.111、BaseLib=3.4.5”只描述旧项目基线，不代表当前游戏环境。
- CampfireTrade 详细类型是历史快照，当前不可复核。

## 10. 维护规则

1. 更新后先记录 manifest/commit/目标版本。
2. 参考目录只读，反编译输出放临时目录。
3. DLL/API 与 PCK/资源证据分开陈述。
4. 记录采用的思想和明确未复制的框架。
5. 当前项目进度只写 `PROJECT_STATUS.md`，不要在此重复。
6. `References/` 中目录存在只证明本地有一份快照，不证明其适配当前 Stable/Beta；版本结论必须来自各自 manifest/csproj。

## 11. 前置库源码快照（2026-11-30）

| 本地目录 | 官方远端 | 默认分支与当前 HEAD | 最新 GitHub 正式发行版 | 调查用途 |
| --- | --- | --- | --- | --- |
| References/BaseLib | https://github.com/Alchyr/BaseLib-StS2.git | master @ ded1337ad1f43acbc37331a438cfff9f6408a0a8 | v3.4.9，与 HEAD 一致 | 模型标识、附魔注册、网络与设置 |
| References/JmcModLib | https://github.com/JMC-Mods/SlayTheSpire2_JmcModLib.git | master @ e3629c4b729aaa25a01911df7fbe21b27b8d865a | v1.10.0 @ 3724ca8499c316752c7a54d48b0ee5294982bfe6；HEAD 多一个徽章统计提交 | StS2 内容与兼容入口 |
| References/RitsuLib | https://github.com/BAKAOLC/STS2-RitsuLib.git | main @ d1e06656c4f94b5286c34b84de37036724584f7d | v0.6.16，与 main 一致 | 标准模型自动注册、附加状态及网络生命周期 |

RitsuLib 的 v0.6.13 指向 34be4dc94533eb66ddede21dba275e8a92eb9a5f，可用 git show v0.6.13 核对 DrawAndGuessMod 的实际参考基线。origin/dev @ fb707e2a 是开发分支。BaseLib v3.4.8 到 v3.4.9 包含新版宿主兼容调整、设置列表搜索、极速／恐惧角色列表滚动和可选 Helper DLL 引用。参考代码的游戏适用范围需结合具体 tag、manifest 和目标版本验证。

均为独立完整 Git 仓库。更新前核对 origin、默认分支和工作树，执行 git fetch origin --tags，再在无分叉时 git merge --ff-only origin/默认分支。对照历史版本优先使用 git show 或 git diff。参考库不加入 MCEnchantingTable 编译范围。项目 NuGet 与 manifest 最低 BaseLib 均继续使用 3.4.5。游戏安装的依赖版本以本机安装 manifest 为准。

## 12. 第三方参考仓库及兼容矩阵（2026-11-30）

下表状态按 Stable v0.111.1 / Beta v0.114.0 排列。A 表示正式发行有明确目标版本证据，B 表示仅确认源码适配，C 表示仅确认相邻或旧版，D 表示证据不足，E 表示有明确不兼容证据。A 也不代表本项目做过实机回归。预发行“未见”仅指本次查询的最近记录。标签与 GitHub Release 分开记录。

| 本地目录（References 下） | origin | 分支与 HEAD | 正式发行 | 最近预发行 | Stable/Beta | 许可证 | 证据、依赖及用途 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| BaseLib | https://github.com/Alchyr/BaseLib-StS2.git | master @ ded1337ad1f43acbc37331a438cfff9f6408a0a8 | v3.4.9 | 未复核 | D/D | MIT | 兼容代码、模型注册；Helper 见 manifest，MC 仍用 3.4.5 |
| JmcModLib | https://github.com/JMC-Mods/SlayTheSpire2_JmcModLib.git | master @ e3629c4b729aaa25a01911df7fbe21b27b8d865a | v1.10.0 | 未复核 | D/D | LGPL-3.0-only | manifest 下限 0.107.1，注册和持久化 |
| RitsuLib | https://github.com/BAKAOLC/STS2-RitsuLib.git | main @ d1e06656c4f94b5286c34b84de37036724584f7d | v0.6.16 | 未复核 | D/B | MIT | cbb0af3f 指向 0.114 源码支持；自动注册及状态 |
| YuWanCard | https://github.com/YuWan886/Sts2-YuWanCard.git | main @ 26cac1b6b00445b33e3e486cc904b576f9ed4614 | v0.5.13 | 未见 | B/C | MIT | 79bbcb0 适配 0.111.1，未被现有标签覆盖；发行说明涉及 0.113；角色和卡牌 |
| DrawAndGuessMod | https://github.com/QingTian-222/Sts2Mod_DrawAndGuessMod.git | main @ 5c8d35eae4a3e7c4e1a8ee64e1d82fe788bd76ae | v0.10.1 | 未见 | E/A | MIT | manifest 最低 0.114.0；发行说明明确 0.114；RitsuLib 0.6.16 |
| HextechRunes | https://github.com/s1f102500012/HextechRunes.git | main @ dd79723b1fed43ca8ed7c12a8c0e29c9182068ce | 未见 GitHub Release；有 0.10.3 标签 | 未见 | C/B | MIT | 构建 0.111.0、0.113.0、0.114.0；ef7c2e49；UniversalSpiral 和锻造 |
| MoreEnchantStandalone | https://github.com/Miooowo/STS2-MoreEnchantStandalone.git | main @ 655cad7a9e7ada1929b44c51786dca3edae59cdf | v0.12.2 | v0.12.3.1 | D/D | GPL v3 文本 | manifest 无框架依赖；独立附魔、Amount 与奖励链 |
| EnchantedOfferings | https://github.com/themagickoala/sts2-enchanted-offerings.git | main @ a6234bc0c62e17cf869ee3075ac773f499b09df8 | v0.0.7 | 未见 | C/C | 未核实 | 51a2401 明确针对 0.110.1；BaseLib 3.1.2；EnchantmentPool |
| STS2CustomMods | https://github.com/spencerqfox/sts2-custom-mods.git | main @ 5a39417f7c234d54bf0c622d7fa403fbf7dfd6c5 | AllModsv2 | 未见 | D/D | MIT | 合集发行标签，HeavyEnchantment manifest 0.0.2、无依赖 |
| MultiEnchantmentMod | https://github.com/1939323749/MultiEnchantmentMod.git | master @ 3f88aae803a8aaf3943b96fd7574e5682139ffdc | v2.5.4 | 未见 | C/C | 未核实 | f111df5 明确针对 0.111.0；manifest 无依赖；多附魔 API 长期研究 |
| SpireCraft | https://github.com/Fe1tHat/sts2-spirecraft-mod.git | main @ 03be47b916880144d65a92d380e04581b9531a22 | 未见 GitHub Release；有 v1.1.0 标签 | 未见 | D/D | MIT | 附魔书、储物界面和铁砧长期研究；依赖待核实 |

八份新增源码为完整克隆，三个前置库沿用既有仓库。当前均为干净工作树。操作前根目录仅有三个前置库，旧 YuWanCard、DrawAndGuessMod、HextechRunes 和 HextechRunes_Source 均未找到，本轮未执行移动或删除。上文涉及旧包、旧源码路径及版本的调查结论按历史证据使用。

优先实机候选：Stable 先验证 YuWanCard 的 0.111.1 源码快照及其可追溯构建；Beta 先用 DrawAndGuessMod v0.10.1 与 RitsuLib v0.6.16。HextechRunes 0.114.0 目标有明确构建和 API 迁移证据，取得匹配发行包后再纳入测试。其余 C/D 项先作静态参考；MultiEnchantmentMod 与 SpireCraft 另作长期机制样本。Amount 调查优先对照 EnchantedOfferings 的 EnchantmentPool、MoreEnchantStandalone 的奖励应用入口、HeavyEnchantment 的无框架模型 ID 接入及 HextechRunes 的 UniversalSpiral。

尚未将 Workshop 分发包逐一与 GitHub tag 或提交做哈希对应，也未运行任何第三方 Mod。部分 GitHub API 重复查询返回 403 rate limit exceeded，前置库正式版本沿用上一轮成功核对的结果。许可未核实的源码仅用于阅读。游戏目标以 Loader 和 Content 工程为准。
## 13. 已编译发行包样本（2026-11-30）

发行附件和本机 Workshop 副本单独存放于 References/ReleasedPackages，按项目、版本／发行标签及来源分目录，保留包内变体布局。INVENTORY.json 逐 DLL 记录来源链接、发行标签及可解析的提交、包内 manifest 版本、ProductVersion、最低游戏版本、具体变体、依赖、用途和 SHA-256。标签提交与 DLL 内嵌提交可以不同。测试候选表示有目标版本证据，仍需实机验证。

| 项目 | 收录来源及版本 | 目标与用途 |
| --- | --- | --- |
| YuWanCard | GitHub v0.5.13、Workshop v0.5.12 | GitHub 包含 0.111.1、0.113.1；优先用于 Stable 角色及附魔测试。Workshop 旧变体 0.107.1、0.111.0 用于离线。两份变体清单中的 SHA-256 均已复核。 |
| DrawAndGuessMod | GitHub 和 Workshop 0.10.1 | 发行目标 0.114.0，RitsuLib 最低 0.6.16。Beta 卡牌候选；包内推理库不是附魔分析样本。 |
| HextechRunes | Workshop 0.10.3 | 含 0.111.0、0.113.0、0.114.0；优先离线分析 0.114.0 Content，并作为 Beta 实机候选。 |
| MoreEnchantStandalone | GitHub 正式标签 v0.12.2、预发行 v0.12.3.1；另保留本地导出 | v0.12.2 ZIP 内 manifest 为 0.12.1，保留原样；确切目标待确认，仅作离线。Workshop 3747575739 是另一款 MoreEnchantments，未混入。 |
| EnchantedOfferings | GitHub v0.0.7 及仓库 dist | 0.110.1 发行源码证据，BaseLib 最低 3.1.2；用于离线参数提取。 |
| HeavyEnchantment | GitHub AllModsv2 内的 HeavyEnchantment.zip 及 Workshop 0.0.2 | manifest 无强制依赖，确切游戏版本未证实；优先验证泛型固定 Amount。 |
| MultiEnchantmentMod | GitHub v2.5.4、Workshop v2.6.5 | v2.5.4 对应 0.111.0。v2.6.5 附 EnchantLib 1.1.1，0.111.0 为下限，未确认精确目标；仅用于静态研究。 |
| SpireCraft | 未取得 | v1.1.0 附件页无编译包，本机 Workshop 未发现；仓库 libs 只有游戏和 Harmony 依赖 DLL。若取得官方编译包，置于 References/ReleasedPackages/SpireCraft/<版本>/<来源>。 |

GitHub API 遇到 403 限流，改用官方 expanded_assets 页下载明确的附件。STS2CustomMods 合集的其他 ZIP 单独保留在 _OtherAssets，未解压或纳入样本索引。未下载 GitHub 自动生成的源码压缩包。

发行包的实际 SHA-256 和版本身份见 ReleasedPackages/INVENTORY.json。扩展离线结果见本地 artifacts/research/amount/release-evidence.json（项目 Git 忽略目录）；按内容哈希去重的 16 份样本已扫描。发行样本目标与源码 HEAD 仍分别记录。

## Boninall 的 More Enchantments（Workshop 3747575739）

与 MoreEnchantStandalone 为独立项目。官方 Workshop 声明 v0.4.14 分别为游戏 0.111 和 0.113 提供构建。未找到可确认的公开源码仓库、源码许可证或独立官方压缩包。已从本地 Workshop 缓存只读归档 Stable 样本至 ReleasedPackages/MoreEnchantments/0.4.14/workshop-3747575739-stable，纳入 INVENTORY.json。manifest 为 0.4.14，最低游戏 0.111.0，无显式前置 Mod。DLL 引用 sts2 0.1.0.0、Harmony 2.4.2.0、GodotSharp 4.5.1.0、.NET 9。DLL SHA-256 为 6EB42F38F966BB7E648FD952CF02BFE668A6A0A91D52793D36DBA4DEBB3A6287。未取得或验证 Beta 0.113 包及 Beta v0.114.0 运行。

Stable v0.111.1 隔离实测为 391 个 Harmony 安装计数、0 跳过，注册 81 个唯一附魔模型，逐类型与静态清单一致。67 个命中效果路径 Amount 读取，14 个未观察到，24 个含 SavedProperty，68 个带 OnEnchant 信号。后两项与读取分类重叠。标准 CardCmd 调用提取器返回零条，但原附魔台和商人明确把 decimal.Zero 交给 MoreEnchantStack.Apply，另有 65 个模型的 OnEnchant 在 Amount <= 0 时写入固定默认值。测试目录 artifacts/research/amount/host/boninall 保留模型、默认值和 IL 证据。

四个经审查模型在空附魔卡牌以 CardCmd.Enchant 应用，0/1 均通过说明、战斗结算、作用域复制、卡牌 JSON 与 Run JSON 恢复。附魔后真实战斗分别验证 CursedMight（15 格挡、1 虚弱）、Fortress（5 格挡、1 Blur）、Planned（回抽牌堆顶且费用 1 降至 0）、ReboundToDrawTop（回抽牌堆顶）。已有 Sharp 时 ReboundToDrawTop.CanEnchant 返回 true，CardCmd.Enchant 仍拒绝第二种附魔。该 Mod 为额外附魔使用独立 MoreEnchantStack，并装有回放次数、原版预览、序列化、恢复和复制补丁。测试不授予多附魔卡、融合、献祭、继承或多人准入。

## 发布前参考更新（2026-12-10，覆盖历史现行版本描述）

11个源码仓库从各自origin获取引用，初轮本地代理失败后经工具审批成功；RitsuLib仅dev-build移动标签冲突，稳定标签已取得，不强推。官方发行清单见references-official-releases.json。源码／正式包／实际变体分别核对，不用源码产物替代发行包。

|参考项目|原源码 → 选定源码|原发行 → 当前获取发行|来源／构建与限制|
|---|---|---|---|
|More Enchantments|未公开核实 → 仍未找到|0.4.14 → 0.4.15|官方Workshop3747575739；Stable及Beta实际加载与候选通过；官方页面／作者公开渠道及GitHub名称搜索未找到可验证源码，不冒充反编译为源码|
|YuWanCard|26cac1b → 0e535ca（Beta包来源；Stable仍26cac1b）|旧0.5.13／0.5.12 → 当前Workshop0.5.13多变体|官方YuWan886/Sts2-YuWanCard与Workshop3747566068；Stable内容ProductVersion为0.5.12+26cac1b，外层0.5.13，Beta为0.5.13+0e535ca；不是版本文件造假或同一提交。单源码工作树选0e535ca，Stable提交保留Git历史。编译尝试存在私有／变体API差异，未把失败写成正式包运行失败|
|HextechRunes|dd79723b（0.10.3后）→ 0.10.4标签8a14323b|0.10.3 → 0.10.4|官方s1f102500012/HextechRunes，Workshop3747501308；包含0.111／0.113／0.114变体且manifest哈希可核对；源码Stable/Beta各3 nullable警告、0错误，不部署；Beta实际候选通过|
|BaseLib|3.4.9 → 3.4.9，无新稳定标签|当前3.4.9 → 重新取得官方3.4.9附件及CompatibilityHelper|官方Alchyr/BaseLib-StS2；MC编译依赖3.4.5不变，隔离运行3.4.9；源码LangVersion14超出当前SDK支持，未改作者业务|
|RitsuLib|0.6.16 → 0.6.18@8fa4483c|旧参考不足 → 0.6.18官方variant-pack|官方BAKAOLC/STS2-RitsuLib；源码为分模块多API变体，简单Stable编译未满足对应API构建条件；官方包已隔离Stable加载验证|
|JmcModLib|1.10.0后e3629c4 → 1.10.2@bc30ab4|1.10.0 → 官方1.10.2 ZIP|官方JMC-Mods/SlayTheSpire2_JmcModLib；当前SDK默认语言版本不支持上游null条件赋值，preview重试单列日志；官方1.10.2已隔离Stable加载|
|DrawAndGuessMod|0.10.1 → 不变|0.10.1 → 不变（官方最新仍同版）|官方QingTian-222/Sts2Mod_DrawAndGuessMod；发布明确目标0.114，不能把Stable编译失败当成Beta不兼容；Beta编译重试记录单列，不强装Stable|
|MoreEnchantStandalone|0.12.2后655cad7 → 0.12.3.1标签ba837e0|已有0.12.3.1 → 不变|官方Miooowo/STS2-MoreEnchantStandalone；源码对应正式标签；Stable源码有旧CombatManager私有接口构建缺口。现有较旧可用包尚未被目标宿主验证替换，因此不提前删除|
|EnchantedOfferings|0.0.7 → 不变|0.0.7 → 不变|官方themagickoala/sts2-enchanted-offerings；最新公开发行仍0.110.1时代版本，未强称当前目标兼容；源码编译目标通过，不运行AfterBuild打包部署|
|MultiEnchantmentMod|2.5.4 → 不变|2.5.4及Workshop2.6.5 → 暂保留|官方1939323749/MultiEnchantmentMod；GitHub最新2.5.4，Workshop2.6.5来源／源码差异未解决且构建要求编辑器，未安全验证替换，故暂不清旧|
|SpireCraft|1.1.0 → 不变|无官方编译包 → 仍未取得|官方Fe1tHat/sts2-spirecraft-mod，Release API无可下载正式附件；不以本地构建冒充官方包；源码Compile目标通过（Godot生成器上下文警告），无游戏运行签核|
|STS2CustomMods合集／HeavyEnchantment|AllModsv2后5a39417 → 不变|AllModsv2／Heavy0.0.2 → 官方当前无新增|官方spencerqfox/sts2-custom-mods；保留合集源码与既有正式ZIP，未把合集其他Mod当新增盲测样本；Heavy0.0.2另归档当前Workshop副本，尚无目标运行替换签核|

旧版清理只对已验证替换的More0.4.14、Hex0.10.3、YuWan0.5.12执行，绝对路径限ReleasedPackages，先按文件SHA核对归档再删。必要历史回归fixture与原证据保存于artifacts/shared-mod-archive，References中不再保留这三份旧版本目录。其他重复渠道／不兼容版本尚不能满足先验证后删除，明确保留，不能宣称所有References已经完成去重。INVENTORY.json已更新三项核心新路径与哈希，其他新增依赖包索引仍须合并。

## 发布前第二阶段最终选定及资料清理（2026-12-10）

本节覆盖前文“尚未验证替换／候选0”快照。完整文件、来源URL和SHA仍以References/ReleasedPackages/INVENTORY.json为准，不将本地构建当官方发行。

|项目|保留源码／正式文件|当前结论与剩余|
|---|---|---|
|More Enchantments|官方Workshop0.4.15 Stable/Beta；无核实公开源码|官方说明／作者公开渠道及GitHub检索未找到可验证源码；不要求其必须公开，不把反编译当源码。Bloodline／Phantom旧版缺陷已在0.4.15战斗复核通过，Comet亦通过|
|HextechRunes／YuWanCard|0.10.4源码及Workshop多变体／YuWan0e535ca源码与0.5.13多变体，Stable26cac1b留Git历史|核心运行与准入证据沿用，未重测87战斗|
|BaseLib／RitsuLib／JmcModLib|Base3.4.9源码及正式附件；Ritsu0.6.18源码、官方variant-pack及Workshop；Jmc1.10.2源码和ZIP|Base/Jmc源码受SDK语言版本限制，Ritsu多API构建环境不足；与正式包已加载分开。Ritsu两个分发暂保留：兼容变体资料有参考价值，未把同版本号当逐文件等价|
|DrawAndGuessMod|0.10.1源码及GitHub正式完整包|Beta初始化成功（无附魔模型）；不强装Stable。Workshop重复渠道DLL/PCK哈希相同，去除重复归档；正式包内保留跨平台ONNX依赖。测试暂存仅取Windows／Beta所需以符合体积上限|
|MoreEnchantStandalone|v0.12.3.1@ba837e0源码及官方0.12.3.1包|测试系统目录隔离修复后Loaded；103普通中83技术准入，3图形应用+Terror战斗。旧v0.12.2和unverified-1b474b85已验证替换并归档清理|
|EnchantedOfferings|0.0.7源码及GitHub正式包|8普通均技术准入，3图形应用，Noxious实战；repository-dist与GitHub DLL/PCK相同，去除重复渠道。不能因此宣称8全效果通过|
|MultiEnchantmentMod|GitHub2.5.4@3f88aae公开源码和匹配发行、Workshop2.6.5+EnchantLib1.1.1均保留|不是同版不同封装。2.5.4 MVID f3906361-e957-487c-b6c7-105b86c226a6；2.6.5 MVID68d25af2-dc1e-4467-a413-9dfba311d83b，ProductVersion对应f8daa6c5c629425aec1b76d6e2c0ad0c09bc4a02，已获取公开Git对象无该提交。新增EnchantLib/System.Memory依赖及LegacyApi，类型数485→323（含编译器类型）。官方Workshop说明2.6.0起额外槽位核心迁至EnchantLib。当前宿主研究选2.6.5完整分发，Stable/Beta初始化成功，无新增附魔模型；不等于多附魔保存／联机已验收|
|SpireCraft|官方1.1.0源码，未取得正式编译包|官方Release无可下载附件、本地Workshop无包。源码Compile成功不能替代官方发布，当前不安装不兼容旧包|
|STS2CustomMods／Heavy|合集源码、AllModsv2及Heavy0.0.2 Workshop|Heavy普通1技术准入、正式候选应用及底部实际战斗通过。AllModsv2的Heavy DLL与Workshop字节不同，仍留历史参考；合集其他ZIP不作为新未知测试对象|

官方关系依据：[Multi GitHub releases](https://github.com/1939323749/MultiEnchantmentMod/releases)、[Multi Workshop说明](https://steamcommunity.com/sharedfiles/filedetails/?id=3747561525)、[SpireCraft releases](https://github.com/Fe1tHat/sts2-spirecraft-mod/releases)。没有公开对应源码只能记录“未核实”，不能推断作者存在未公开更新的确切内容。

本阶段新清理4目录共26文件：MoreEnchantStandalone/v0.12.2、MoreEnchantStandalone/unverified-1b474b85、EnchantedOfferings/v0.0.7/repository-dist、DrawAndGuessMod/0.10.1/workshop-3769077257。全部先复制到artifacts/shared-mod-archive/reference-replaced-stage2，逐文件SHA相等后删除，INVENTORY移除旧路径。前阶段已清More0.4.14、Hex0.10.3、YuWan0.5.12、Jmc1.10.0，必要回归fixture和历史归档继续保留。Multi、Ritsu不同渠道与合集字节不同文件仍有价值，不任意删除。

## P0／P1当前验收补充（2026-12-11）

本轮源码／官方包选择未改变，不重复References更新调查。MoreEnchantStandalone0.12.3.1现在103/103技术准入，原20输入已自动关联；Guilt原生DirectDeckAdd与MC复制、完整Run重载及战斗对照通过（风险C、限定所测范围）。EnchantedOfferings8/8、Heavy1/1保持，扩展合计112/112。原核心87不变，普通第三方199/199。

EO Wave Stable及Beta恢复后战斗通过；其官方英文仅extraCardText而无description，MC现提供通用原文降级，未冒充精确预览。包含BaseLib3.4.9／Ritsu0.6.18／Jmc1.10.2的现有组合双端Spiky确认与Invalid拒绝通过。MC已移除原生开局消息尾部改写，使用自身可靠消息确认，未修改任何参考Mod源码或发布文件。这些均不等于整个依赖库／所有附魔的功能或多人完整签核。

### P2当前发行包实际边界（2026-12-11）

本轮复用已有官方源码与发行文件，未新增未知Mod或删除参考文件。Standalone 0.12.3.1：Stable扩展逐项结果见现有兼容性表；Beta 0.114在CardFactoryMerchantMoreEnchantPatchCardType的Harmony目标绑定阶段初始化失败，103模型注册不等于来源Ready，MC保持来源保护。此组合不宣称Beta兼容。

同条件原生对照复现：SteadfastExhaust调用旧CardCmd.Exhaust返回签名；Silver/Gold/PrismaticHextech调用旧三参数ObtainRandomRunes；HextechForge调用旧二参数ObtainRandomForges，与官方HextechRunes 0.10.4接口不匹配。前三种Hex战斗无收益，Forge为获取事件无收益，两类分开统计。DemonShieldShareBlock在MC与标准CardCmd.Enchant路径均调用宿主不存在的NControllerManager.get_IsUsingController；客户端异常后另一端等待原生目标选择，保留发布风险，未据此断言存档损坏。没有为上述模型增加业务适配或改变199/199技术准入。

缺少现有参考发行包的联动：Astral、WineFox、Neuvillette、Kafka共12模型；另2模型仅适用于诅咒卡，与MC现有卡牌选择域不同。这14项均为具体条件阻断，不算效果通过或MC筛选缺陷。More Enchantments 0.4.15的Bloodline Memory、Phantom Copy、Comet新版通过结论保持；其旧版失败仅作历史记录。

P2多人保存补充：EO 0.0.7默认ModifyStarter开启，AfterMapGenerated在actIndex=0遍历整个牌组再次TryEnchantInPlace；完整新进程LoadRun会重新生成地图。实测恢复前无附魔的Strike恢复后新增Inky，整副牌Digest变化，MC的7C候选绑定保护拒绝重抽。逐卡原始网络字节对照在7a-Stable-e2e3678d34284263a7911e732d1f7e7b/open.save.before与7a-Stable-ef7566ae7c8e4a7581de0cd2b47ada48/host/restore-diagnostic.json；不是参数不合法或MC附魔模拟问题。此默认组合的未确认候选恢复保留风险，不绕过摘要保护。尚未确认作者原生存档是否有额外手动设置规避，不将推断写成全流程缺陷。


### 原生目标校准与当前风险范围（2026-12-12，覆盖上文P2历史分类）

DarkCandle/Haunting不再作为玩法域禁区：正式代码移除第三方类型和Unplayable前置排除，两者真实AscendersBane候选与确认已通过，实际战斗仍Untested。原14项拆为已解除目标阻断2项、仍缺Astral/WineFox/Neuvillette/Kafka发行依赖12项；技术准入仍199，不把环境条件当技术失败。

Standalone 0.12.3.1：已复现Steadfast旧Exhaust返回签名及DemonShield缺失controller getter，MC与原生同条件均失败。通用默认风险元数据仅对该精确MVID的两模型默认关闭，玩家显式覆盖及槽位规则保持；不是准入白名单或业务补丁。三种临时Hex与Forge的旧联动API签名失配作Degraded/UpstreamIssue，未发放收益不等于基础调用失败，不代发遗物、不禁整个来源。Beta0.114原日志加载MC Beta变体成功，但Standalone商店Harmony目标不存在导致来源初始化失败；103模型在该宿主SourceNotReady，Stable与其他来源不受影响，不再重跑同一初始化失败。

EO 0.0.7风险已用原生对照实证：b96c4cebabeb4b87947d474e8feaa385双端均移除全部36个MC Harmony补丁、remaining=0，以原生空preFinishedRoom正常重入（不使用MC待确认火堆的恢复适配）。恢复后Host永久10张牌中新增Inky、Swift、Tiny，数量及卡牌身份不变。该原生状态保存后，新进程10fa8e39d56f436cbeff890dc879dc26再次加载又给另一玩家新增Wave，证明附魔变化可重复发生。不是MC模拟效果或MC单独引入的牌组差异。

仅关闭MC来源/模型不能阻止EO独立AfterMapGenerated。MC提供精确发行来源的恢复条件提示，不擅自修改作者配置；受影响的是EO起始牌组修改开启的恢复组合，不扩展为其他Mod不兼容。后续证实作者设置消息ShouldBuffer=true：仅配置false不能保证Client在地图生成前使用关闭值。显式双端初始化关闭值的受控夹具1d76151f7802405abc585f330ad0466a恢复通过，但不是用户正常同步修复。当前精确来源MVID的MC管理多人存档在牌组实体化前拒绝继续，要求上游修复版本；技术准入、新局及其他来源不被取消。原生对照与后续MC事务问题分开，不把未处理的数据风险作普通Untested。


### E生态验收采用资料与宿主（2026-12-16）
沿用上述官方包，不重新下载/扩展未知Mod。YuWan Pig与原生PigStrike，以及Hextech Reprogram真实模型已用于角色/跨源卡牌流程；More Enchantments作为独立来源参与真实双端候选和新进程确认。角色资源/遗物/原生选符文由作者执行，MC未补发；测试驱动只选作者实际提供选项。目标卡来源构造夹具与自然获取分列，首轮初始Hex选择未响应为夹具中断，非兼容失败。

Standalone0.12.3.1的商店补丁仍要求CreateForMerchant(Player,IEnumerable<CardModel>,CardType/CardRarity)；Stable0.111.1确有三参，Beta0.114已增加blacklist为四参。MC Loader/Content选型成功与该来源Harmony初始化失败分别记录，当前不把Stable103状态迁移为Beta兼容。其他来源及MC角色入口不依赖其初始化。

EO0.0.7单人Standard清洁牌组原生加载再次附魔，关闭ModifyStarter的原生对照不变。第一幕精确来源MVID的管理单人/多人恢复受保护，第二幕起不被此规则阻断；仅MC模型禁用不阻止上游独立回调，不能作为安全规避。非MC管理旧存档不由MC新规则接管。正常继续按钮显示来源版本限制，原始有效文件保留。

Steam现v0.115.0/public-beta（只读核对），本轮复用隔离Beta0.114及Stable0.111.1，未重建宿主或迁移API。此处所有Beta结论均限定0.114；现有References不是0.115完整签核。

## H11 · 2026-12-25 参考资源选型（取代上文旧版本选择）

Stable 0.111.1 / Beta 0.115.0。仅指本机订阅和可核实的作者发布渠道，不能据此断言服务器没有更晚构建。源码按发布标签或 DLL 提交定位，标签不保证二进制可复现。以下为 References 下实际工作树。

|源码目录及官方来源|标签或实际变体|提交|
|---|---|---|
|[BaseLib](https://github.com/Alchyr/BaseLib-StS2/tree/549bda652283239814fa4c5497bd33a8f5595fdf)|v3.4.10|549bda652283239814fa4c5497bd33a8f5595fdf|
|[DrawAndGuessMod](https://github.com/QingTian-222/Sts2Mod_DrawAndGuessMod/tree/5c8d35eae4a3e7c4e1a8ee64e1d82fe788bd76ae)|v0.10.2|5c8d35eae4a3e7c4e1a8ee64e1d82fe788bd76ae|
|[EnchantedOfferings](https://github.com/themagickoala/sts2-enchanted-offerings/tree/a6234bc0c62e17cf869ee3075ac773f499b09df8)|v0.0.7|a6234bc0c62e17cf869ee3075ac773f499b09df8|
|[HextechRunes](https://github.com/s1f102500012/HextechRunes/tree/c9f7e1eab14b3ba58b6d3078742024a9cf20eef6)|HextechRunes-v0.11.0|c9f7e1eab14b3ba58b6d3078742024a9cf20eef6|
|[JmcModLib](https://github.com/JMC-Mods/SlayTheSpire2_JmcModLib/tree/bc30ab4001e3381020f756b0ce804c4a1207d855)|v1.10.2|bc30ab4001e3381020f756b0ce804c4a1207d855|
|[MoreEnchantStandalone](https://github.com/Miooowo/STS2-MoreEnchantStandalone/tree/ba837e034d73c235da078b4afb11c6ab4d6acfd0)|v0.12.3.1|ba837e034d73c235da078b4afb11c6ab4d6acfd0|
|[MultiEnchantmentMod](https://github.com/1939323749/MultiEnchantmentMod/tree/3f88aae803a8aaf3943b96fd7574e5682139ffdc)|v2.5.4|3f88aae803a8aaf3943b96fd7574e5682139ffdc|
|[RitsuLib](https://github.com/BAKAOLC/STS2-RitsuLib/tree/341af75039d91d79711601870f19a1e6b80ef473)|v0.6.27|341af75039d91d79711601870f19a1e6b80ef473|
|[SpireCraft](https://github.com/Fe1tHat/sts2-spirecraft-mod/tree/03be47b916880144d65a92d380e04581b9531a22)|v1.1.0|03be47b916880144d65a92d380e04581b9531a22|
|[STS2CustomMods](https://github.com/spencerqfox/sts2-custom-mods/tree/ce8042bd9c6a7147b9eb9a427c5a3ed4ba8d941d)|AllModsv2|ce8042bd9c6a7147b9eb9a427c5a3ed4ba8d941d|
|[YuWanCard](https://github.com/YuWan886/Sts2-YuWanCard/tree/07a6b6ed82dd7f9bb6bed7fdd433aecf1b5905f9)|0.115.0 实际变体|07a6b6ed82dd7f9bb6bed7fdd433aecf1b5905f9|

### 正式文件选择与证据

ReleasedPackages/Selected.json 为宿主分配路径，Beta 的 MoreEnchantStandalone 仅限故障对照。INVENTORY.json 记录主程序集及变体，SHA256SUMS.txt 包括全部发行附件、辅助文件及索引。工坊编号可在 https://steamcommunity.com/sharedfiles/filedetails/?id= 后查询。下列 10 份工坊目录与本机订阅逐文件同哈希，实机均从隔离 mods 加载。未更改编译接口 3.4.5 或最低 BaseLib 3.4.9。

|内部 ID|原 → 当前发行|来源及对应关系|实测范围|
|---|---|---|---|
|BaseLib|3.4.9 → 3.4.10|3737335127，GitHub 三文件相同，DLL 291f2606 与标签只差版本项目文件|两版|
|BaseLibCompatibilityHelper|随 3.4.9 → 历史|3.4.10 不再分发独立助手，保留旧附件|未额外安装|
|MoreEnchantments|0.4.15 → 0.4.16|3747575739，Boninall，未核实公开源码|Stable 仍用 0.4.15，0.4.16 最低 0.115，均 80 普通及 1 载荷|
|YuWanCard|0.5.13 → 同号新增变体|3747566068，Stable 0.111.1 为 0.5.12+26cac1b6b00445b33e3e486cc904b576f9ed4614，113/114 为 0e535ca6304392ccee0eec4356c0a9d98150164a，115 见上表，旧 GitHub 1117 不含完整变体|6/6、5/6|
|HextechRunes|0.10.4 → 0.11.0|3747501308，111/114/115，入口 13388c34 与标签只差 latest-version.json|两版 1|
|MoreEnchantStandalone|0.12.3.1 不变|GitHub 预发行，稳定标签 0.12.2，DLL 无提交证明|Stable 103，Beta 初始化失败|
|HeavyEnchantment|0.0.2 不变|3747819002，AllModsv2 附件不同，未证明同源构建|两版 1|
|EnchantedOfferings|0.0.7 不变|GitHub，BaseLib ≥3.1.2，DLL 51a2401c 与标签差工作流、项目文件及 dist|两版 8|
|MultiEnchantmentMod|2.6.5 → 3.0.0|3747561525，需 EnchantLib ≥1.2.0，公开 2.5.4 落后|两版实战|
|EnchantLib|1.1.1 → 1.2.1|3827534573，与上项均为 7fb701f1ce964cce08411fd5b2aab652626699f7，未找到对应公开提交|两版实战|
|STS2-RitsuLib|0.6.18 → 0.6.27|3747602295，31e82606 与标签树相同。GitHub 变体包清单和 DLL 不同，保留两渠道|两版，115 使用 114 接口|
|JmcModLib|1.10.2 不变|3747526103，GitHub 主文件相同，包装差异，DLL 3724ca84 早于标签|两版|
|DrawAndGuessMod|0.10.1 → 0.10.2|3769077257，需 STS2-RitsuLib ≥0.6.22，两个标签同提交，新 DLL 匹配；GitHub 新附件超时，未确认跨渠道一致|最低 115，Beta 初始化及 DINOv2 加载；仅暂存时略过 macOS 库及符号、说明以满足大小限制|
|SpireCraft|1.1.0 源码|未取得可验证正式安装包|未测|
|STS2CustomMods|main 5a39417 → AllModsv2|Heavy 子目录相同，另六个既有附件 DoorRemaker、FogOfWar、FriendTrading、FrozenHand、NeowCustomMode、RandomCharacterCustomMode 仅归档|只测 Heavy|

保留 2.6.5 内置 1.1.1、旧鱼丸差分、旧宿主及不同渠道唯一证据。四个已按压缩包复核的解压副本移除，合计 91 文件 229227512 字节。另丢弃未完成下载 22609722 字节。CampfireTrade 仅有历史记录。旧固定样本与回放不重定向。当前入口 artifacts/phase3/Run-Refs.ps1 和 r2 的 Run-R2、Run-R2Mpb、Run-R2Mpc 使用 Selected.json，早期非 r2 驱动不用作当前验收。
