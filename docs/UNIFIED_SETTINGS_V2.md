# Unified Settings v2

本文只描述统一 Gameplay Config、设置 UI、迁移与多人边界。总体状态见 `PROJECT_STATUS.md`。

## 1. 架构

- Stable/Beta 共用 `GameplayConfig`、校验、持久化和 UI；版本差异只位于 Compatibility/Patch。
- `config/MCEnchantingConfig.json` 是默认配置唯一资源真源，并导出为 `res://config/MCEnchantingConfig.json`。
- `DefaultSettingsFactory.CreateDefaultConfig()` 供 Reset、迁移和无效字段回退。
- BaseLib `SimpleModConfig` 只保存统一 `GameplayJson`，不是另一套玩法配置。

## 2. Schema

```text
schemaVersion: 2
bookGain
  act1/2/3NormalCombatsPerReward
  normalCombat/elite/bossBookRewardAmount
  remainderCompensation
candidateGeneration
  bookCountBands[]
    minBookCount, maxBookCount
    slots[].levelWeights { I, II, III, IV }
  repeatWeights { firstOccurrence, secondOccurrence, thirdAndLaterOccurrence }
enchantments[22]
  id, baseWeight, iconPath
  levels { I, II, III, IV } -> enabled, amount
campfire { enabled, healPercent }
ancient { enabled, healPercent }
```

首次同名权重固定 1.0，不在 UI 提供调节。相同 `(EnchantmentId, MCLevel)` 禁止重复；同附魔不同等级允许共存并应用重复降权。

## 3. 默认区间

| 书本 | 槽位与概率 |
| --- | --- |
| 0–4 | S1: I 100% |
| 5–9 | S1: I 100%; S2: I 50% / II 50% |
| 10–14 | S1: I 100%; S2: II 70% / III 30%; S3: II 60% / III 40% |
| 15+ | S1: I 30% / II 70%; S2: II 50% / III 50%; S3: III 70% / IV 30% |

重复权重：首次 1.0、第二次 0.5、第三次及以后 0.1。Campfire 默认启用/回血 10%，Ancient 默认启用/回血 0%。GOOPY 仅 I/Amount 1；SPIRAL 仅 III/Amount 1；SHARP 默认 1/3/5/7。完整 22 项以 JSON 为准。

## 4. UsesAmount

UI 仅对 `ADROIT`、`GOOPY`、`MOMENTUM`、`NIMBLE`、`SHARP`、`SOWN`、`SWIFT`、`VIGOROUS` 显示自然语言“数值 / Value”。其他附魔只显示等级开关，不暴露内部 Amount 术语或源码说明。

## 5. 校验与迁移

- 数量 0–20；普通战阈值 1–20；Amount 1–999；回血 0–100%。
- 权重为有限非负值；槽位 1–3；区间从 0 连续至无上限。
- 无效标量单独回退；拓扑无效只恢复区间；全零槽恢复默认概率。
- 允许禁用单个附魔或整个候选池。
- v1 `availableLevels` 迁移为 enabled，保留 `amountByLevel`；不重写已有卡牌 Amount。

## 6. 设置 UI 当前实现

`GameplaySettings.SetupConfigUI` 通过 `UnifiedSettingsUi` 构造：

- 原生风格纵向 ScrollContainer、统一边距/行高/折叠区。
- 书本掉落规则为一级折叠栏目，普通模式和极速模式是同级、可独立折叠的子栏目。普通模式集中各幕间隔、三类战斗奖励数量和幕末余数补偿，极速模式仅包含三类战斗奖励数量。附魔入口、候选槽规则、重复权重和各附魔配置保留各自栏目。
- 数值行是 `Label + Slider (ExpandFill) + Spacer + 可编辑 NumberInput (固定宽度)`。
- Slider/输入框双向同步并 clamp；checkbox 有原生尺寸与整行点击热区。
- 每个书本区间和附魔独立折叠，避免大矩阵与 Dictionary 直接绑定。
- 末尾仅保留居中的“恢复默认设置 / Restore Defaults”按钮。
- 文本全部来自 zhs/eng `settings_ui.json`。

这些是已实现代码；新版本、不同分辨率/UI scale 的 zhs/eng 实机视觉仍待重新验证。

## 7. 保存与运行时

- BaseLib 配置路径：`user://mod_configs/MCEnchantingTable.cfg`。
- UI 修改写入 LocalCurrent；Reset 使用同一默认工厂。
- 已生成候选和已附魔卡牌不因设置变化改值。
- Enabled=false 阻止新入口并在提交前复核，不强制重建当前房间。
- 配置保存不是 Run Save；附魔确认不主动强制 SaveRun。

## 8. 多人权威边界

- Host 建立 ActiveSessionConfig，并用稳定 JSON/指纹表达。
- 加载中的 Run 可从 `StrangeBook.SessionGameplayConfigJson` 恢复。
- 候选、Amount 验证和书本规则读取活动快照。
- 结果携带卡牌身份、附魔 ID、MCLevel、Amount；远端不从 LocalCurrent 重算。
- 已附魔卡战斗时读取卡牌自身 Amount。
- ProtocolVersion 2 仅诊断；不污染 Gameplay Mod identity。

活动多人 Run 应冻结 Host 权威快照；运行中设置改动不应造成 Host 立即生效而 Client 保持旧值。新版上仍需重新测试热修改和 reconnect。

## 9. 确定性

UI 不调用 Gameplay RNG。EnchantSession 使用 encounter、玩家和具体卡牌身份确定/缓存候选；选择顺序与重复查看不改变结果。音效/VFX 使用独立随机。不同 Stable/Beta 原生 RNG 算法不承诺跨版本同序列。

## 10. 新版发布前测试

1. Stable v0.111.1 / Beta v0.114 分别打开 zhs/eng 设置页；当前仅 Beta v0.114 已安装，Stable 需切分支或隔离安装。
2. 检查折叠、滚动、checkbox、Slider/输入、右侧裁切和 Reset。
3. 保存并重启，加载旧 v1/v2 配置。
4. Host/Client LocalCurrent 不同时仍使用 Host 活动快照。
5. Amount 1/255/256/999 的附魔、战斗、Save/Continue 和重连。
6. 全禁用时入口灰色状态和提示。

历史 harness 和旧双 Content 构建记录不能替代新版实机结果。

v0.114 的 `NSettingsTabManager.Enable/Disable` 为 Hotkey binding 增加了 owner 参数。当前 `UnifiedSettingsUi` 不直接调用这些方法，因此尚未确认功能冲突；但 BaseLib 3.4.5 的设置页接入、输入焦点、滚动和关闭生命周期必须作为升级验证项。

## 模式设置与极速掉落

`modes` 包含 standard、daily、blitz、dread、custom 五个默认开启的开关。`blitzDrops` 包含 monster、elite、boss，默认 1/2/2，范围 0–20。旧 JSON 通过默认模板合并补齐字段，保留原值，两个节点都参与规范化 JSON 和 SHA-256。新局在构建 RunState 后根据快照决定是否添加遗物，保存载入以已有遗物及其快照恢复。Beta 自定义局使用基础模式或自定义开关，Stable 独立 Custom 使用自定义开关。禁用局以缺少 StrangeBook 表达。极速配置读取遗物保存的快照。

## 设置文案与栏目层级规范

| 场景 | 简体中文 | English |
| --- | --- | --- |
| 掉落总栏目 | 书本掉落规则 | Book Drop Rules |
| 通用掉落子栏目 | 普通模式 | Standard Mode |
| 极速掉落子栏目 | 极速模式 | Blitz Mode |
| 各幕普通战间隔 | 每次掉落所需普通战数 | normal combats per book drop |
| 两种规则的普通战数量 | 普通战掉落书数 | Books per normal combat drop |
| 两种规则的精英战数量 | 精英战掉落书数 | Books per elite combat drop |
| 两种规则的 BOSS 战数量 | BOSS战掉落书数 | Books per boss combat drop |
| 普通模式幕末处理 | 幕末余数补偿 | End-of-act remainder compensation |
| 游戏模式 | 极速 / 恐惧 | Blitz / Dread |
| 附魔生成层级 | 附魔生成 / 候选槽位 | Enchantment Generation / Candidate slot |
| 同名候选抽选 | 同名附魔重复权重 / 权重倍率 | Repeated Enchantment Weights / weight multiplier |

书本掉落设置用“掉落”，原版奖励领取场景保留“奖励”。同义标签应共享本地化键，各配置继续绑定独立字段。概率与权重倍率是不同概念。双语应表达同一含义，并复用原版模式及附魔命名。补充说明使用浅色、可换行文本。

统一由 UnifiedSettingsUi.Section 嵌套 BaseLib 栏目。每层左边距取 SectionIndent（20 个布局单位），一级 0、二级 20、三级 40，更深层按同样规则递增。缩进包含箭头、标题、点击区域和内容，右侧不额外加边距。候选槽位和附魔等级沿用现有标题或普通设置行，不新增折叠级别。保持分隔线与设置行对齐，滑块与数字框及开关保留右侧空间。新增或调整栏目后检查双语键、文字换行、焦点、展开动画及不同 UI 缩放下的控件对齐。

### 本地视觉设置

火堆选项自适应布局默认开启，由 RestSiteVisualSettings 单独读写 user://mod_configs/MCEnchantingTable.Visual.cfg。设置页确认恢复默认后同步重置该独立配置。每次进入火堆取一次本地值，当前房间不会切换。视觉字段不进入 GameplayJson、活动快照、指纹、存档或网络。删除该模块后旧视觉文件可以留存，无需迁移。

### 第三方附魔本地偏好

第四阶段在同一个 BaseLib 设置页添加第三方附魔栏目。全局开关默认开启，每本书概率增量 4%（0–100%，步长 1），增长书数上限 15（0–999，步长 1），同组衰减 50%（0–100%，步长 1）。现行实现的来源、附魔和三个实际候选位置默认允许。管理入口使用真实注册目录计数，来源下的附魔列表和详情按需展开。状态区分当前偏好停用、无候选位置、证据不足及标准适用性规则明确拒绝。

BaseLib 同一个配置文件增加隐藏字符串 ThirdPartyJson。它独立于 GameplayJson 的固定模板合并和活动配置指纹。来源键使用稳定 Mod ID，模型键用长度前缀的 Mod ID 加完整 ModelId。启用和槽位状态分别储存，默认项不写覆盖。读取逐字段回退，保留当前未安装的有效覆盖。全局恢复默认同时清除这些偏好。详情仅格式化不依赖动态参数的本地化说明，避免执行第三方附魔方法。

隔离单人会话可通过 EnableIsolatedThirdPartyFromLocal 取得当前偏好的一次性快照。普通 Run 保持既有路径。第五阶段再将偏好转换为 Host 活动目录和冻结配置，并处理多人及旧 Run 恢复。

第六阶段的隔离新局会冻结玩法规则及活动目录。本地偏好仍独立保存，编辑不覆盖已冻结的规则。正式多人中应用 Host 活动目录需下一阶段实现，客户端本地偏好不能作为已有 Host Run 的恢复来源。

### 单附魔默认策略（v17）

沿用全局—来源 Mod—单附魔三级设置。完整兼容的模型默认开启，技术兼容但缺少收益性配套资源的模型默认关闭，可在其详情下提示限制。未获得技术准入的模型仍不可操作。

单附魔持久化应保留显式开启和显式关闭，两者都与未设置的「跟随默认」区分。即使显式选择恰好等于当前模型默认值，也保留其语义。上级开关只影响有效候选资格，下级默认及显式值按原样保存。恢复默认清除显式覆盖，并按各模型自身的默认状态恢复。

Host 在开局解析并冻结有效状态，Client 使用权威状态重建活动目录并校验摘要。默认策略规则版本、有效启用状态及活动目录应能一致校验。本地偏好、提示文案和视觉状态保持独立。实现和验收依据见 [DESIGN.md](DESIGN.md#第三方附魔的技术准入与默认启用)。

v17 使用缺失键、`true` 和 `false` 表达跟随默认、显式开启、显式关闭。Host 提案标记状态已解析，仅传稀疏禁用项。活动摘要同时保留实际入池模型的范围和契约。暂未随包启用真实模型的收益性配套策略。
