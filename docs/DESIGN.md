# MC附魔台 — 设计文档

本文记录仍然有效的玩法目标与边界，不充当完成清单。当前实现/验证状态见 `PROJECT_STATUS.md`，技术经验见 `DEV_NOTES.md`。

## 1. 项目定位

为《杀戮尖塔2》加入 Minecraft 风格的卡牌附魔系统：玩家通过战斗收集书本，在火堆或先古之民处为具体卡牌选择原版附魔。Mod 负责资源进度、候选生成、等级和 UI；最终附魔必须复用原版 `EnchantmentModel` 与 `CardCmd.Enchant`。

设计原则：

- 不重写原版附魔效果、保存或网络协议。
- 书本提高候选等级与选择空间，而不是直接提高卡牌属性。
- 候选对同一 encounter、玩家和具体卡牌确定，不能靠取消、换牌、SL 或 UI 重开 reroll。
- Gameplay 配置在新局冻结并随奇异的书保存；已附魔卡牌保留自身保存的 Amount。
- 单人和多人必须具有同一玩法语义。

## 2. 奇异的书

每名玩家新 Run 获得一个 `StrangeBook`。它保存：

- `BookCount`：累计书本数，不截断。
- `NormalCombatProgress`：当前幕普通战进度。
- Rest/Ancient 最近已用 encounter key。
- 当前 Run 需要的书本规则和 Gameplay Config 快照。

遗物 counter 显示 `BookCount`；Act 2/3 可显示进度 Overlay。重复添加必须避免，Save/Continue 后实例状态恢复。

## 3. 书本获取规则

默认：

| 类型 | Act 1 | Act 2 | Act 3 |
| --- | --- | --- | --- |
| 普通战 | 每 1 场 +1 | 每 2 场 +1 | 每 3 场 +1 |
| 精英 | +1 | +1 | +1 |
| Boss | +2 | +2 | +2 |

- 精英/Boss 不推进 `NormalCombatProgress`。
- 只统计自然地图战斗；Event 子战斗默认排除。
- Act 2/3 幕末有余数时补发一次普通战奖励并清零。
- 奖励通过 `BookReward` 进入原版奖励列表并由玩家领取，不直接静默加数。
- 数量、阈值和余数补偿可配置；多人以 Host 活动快照为准。

标准、每日挑战、极速、恐惧与自定义模式默认开启。Beta 的自定义局在基础模式或自定义开关任一开启时启用。Stable 独立 Custom 使用自定义开关。新局禁用时不发奇异的书，也不提供 MC 附魔入口。极速每场自然普通战、精英、Boss 默认分别发 1、2、2 本，不累计普通战进度或余数。恐惧沿用普通配置，每个 Boss 独立发书，只有地图最终 Boss 结算余数。

## 4. 附魔等级与书本区间

MC 等级是候选稀有度/展示等级，不等于原版 Amount。支持 I、II、III、IV；每个附魔可独立启用等级并映射 Amount。

默认候选：

| 书本 | 槽位与等级概率 |
| --- | --- |
| 0–4 | S1: I 100% |
| 5–9 | S1: I 100%; S2: I 50% / II 50% |
| 10–14 | S1: I 100%; S2: II 70% / III 30%; S3: II 60% / III 40% |
| 15+ | S1: I 30% / II 70%; S2: II 50% / III 50%; S3: III 70% / IV 30% |

所有区间、概率、启用等级和 Amount 从 Unified Settings v2 读取，不硬编码在 UI。

## 5. 候选生成

流程：

1. 选择一张具体卡牌。
2. 读取当前 Host/单人 ActiveSessionConfig 和 BookCount。
3. 为可见槽位确定 MC 等级。
4. 候选必须同时通过原版 `CanEnchant` 与 MC 安全兼容规则。
5. 按 base weight 和同名降权抽取纯数据候选。
6. 写入当前 EnchantSession 的具体卡牌缓存并展示。

规则：

- 相同 `(EnchantmentId, MCLevel)` 不重复。
- 同一附魔不同等级允许同时出现。
- 同名首次倍率 1.0，第二次 0.5，第三次及以后 0.1。
- 全部规则可配置但必须经过校验。
- 候选数据只含 ID、Level、Amount 和可重建的展示 key/path，不保存 UI 节点、Texture 或 mutable model。

## 6. 卡牌身份与确定性

缓存按牌组中的具体实例区分，不能使用卡牌名称或 ModelId。两张 Strike 可以得到不同候选；同一张 Strike 在同一机会中始终恢复自己的候选。

候选由 encounter、玩家、Run 和卡牌实例身份稳定派生/缓存。以下操作不能改变已生成结果：换牌、移除再放入、选牌 Screen 往返、暂停、设置、取消后重开、立即 SL。新 encounter 才允许产生新结果。

不得用 `System.Random`、时间、Guid 或重新设 Run RNG seed 达成确定性。

## 7. 安全兼容层

原版 `CanEnchant` 是必要条件但不足以覆盖随机附魔。`MCEnchantCompatibility` 只约束 MC 候选，不改变原版事件行为。

当前通用重点：

- INKY 只允许具备合法敌方目标流程的卡。
- NIMBLE 只允许实际产生 Block 的卡。
- SOULS_POWER 要求本地 Exhaust 语义。
- SPIRAL 仅允许受控的基础 Strike/Defend 规则，避免重放风险。
- X/星号费用、随机费用和特殊目标卡按元数据规则限制。

新增游戏/第三方卡牌需先源码分类再定向测试，不全局 Patch 原版 `CanEnchant`，也不优先维护大量 Card ID 黑名单。

## 8. 交互流程

### 通用

入口 → EnchantScreen → 选卡 → 生成/恢复候选 → 选择候选 → 确认 → 最终合法性与机会复核 → `CardCmd.Enchant` → 消费机会 → 成功反馈 → 返回原界面。

- 未选候选时确认不可用。
- 取消只关闭 UI，不消费机会；同 encounter 再开保持候选。
- 失败不播放成功音效/VFX，不回血，不消费机会。
- UI 不自己刷新卡牌贴图；等待原版模型更新。

### 火堆

- 有合法卡：彩色入口，可进入。
- 无合法卡：灰色入口，保留原版风格 hover，点击无效果，显示红色本地化提示。
- 成功后消费本火堆机会并独立恢复最大生命（默认 10%）。
- 不调用 Rest/HealOption/Sleep，不触发休息烟雾、声音、Regal Pillow 或普通休息结算。

### Ancient

- 每名玩家每个 Ancient encounter 一次机会。
- Available 彩色；NoValidCard/AlreadyUsed 灰色，仍可 hover 但点击无效果且无错误文字。
- 独立按钮不替换原版对话或三个 EventOption。
- 入场运动/淡入只负责视觉，不能锁定输入或破坏 hover tween。
- 成功后的按钮保留原位并变灰。

## 9. 保存与 SL 语义

附魔结果和机会消费是同一次运行时提交，但 Mod 不在确认后强制保存 Run。

- 成功后当前内存：卡牌已附魔、机会已消费、按钮变灰。
- 立即 SL：两者都回到进入房间前。
- 正常推进并触发原版保存：两者都保存，Continue 后恢复。

Encounter key 不包含不稳定的 `TotalFloor`：

- Rest：`ActIndex:column:row`
- Ancient：`ActIndex:column:row:ancient.Id`

## 10. 多人

- 个人选牌 UI 只在 local chooser 客户端显示，其他 Peer 等待，不广播打开 Screen。
- Host 提供权威 ActiveSessionConfig；Client LocalCurrent 不参与活动 Run 的 Gameplay 计算。
- 候选和提交结果包含 player/card identity、Enchantment ID、MCLevel、Amount。
- 每个 Peer 对对应卡牌应用相同 Amount；战斗只读取卡牌实例保存值。
- `SerializableEnchantment.Amount` 使用对称 16-bit 网络补丁；ProtocolVersion 2 不改变 Mod identity。
- 机会、回血和卡牌 ownership 必须归属发起玩家。

## 11. UI 与文本

- EnchantScreen 使用书本背景、左侧卡槽、右侧候选槽和原版风格底部提示。
- 空槽不响应 hover；候选槽有 normal/hover/selected 状态。
- 描述走原版可解析文本组件/关键词链，不显示原始颜色标签。
- 所有玩家可见文本支持 zhs/eng；不得在 C# 硬编码中文动作词。
- 数值用原版数字高亮；升级等动作按原版黄色；MC 核心“附魔”使用已确定的紫色关键词规则。
- 设置 UI 规范见 `UNIFIED_SETTINGS_V2.md`。

## 12. 当前范围与未来方向

### 当前已进入实现范围

- StrangeBook、BookReward、书本进度。
- Rest/Ancient 入口与完整单附魔流程。
- 原版 22 附魔候选、安全规则、等级/Amount 配置。
- 双版本 Loader、设置、保存、SL 和多人基础。

### 已设计但未实现

- 第三方卡牌/附魔的注册与兼容协议。
- 铁砧、多附魔及冲突/覆盖规则。
- Minecraft 主题问号事件。


### 明确不做

- 重写原版附魔效果或手改 CardModel 属性。
- 通过 UI reroll 或强制 Save 改变原版房间 SL 语义。
- 为每个游戏版本复制整套业务代码。

## 13. 历史决策说明

旧文档曾以 Phase 2/3 的早期状态描述“Ancient 只写 key”“Rest 只回血”“仅 I–III”“5–10/11–14 区间”和“问号事件属于 v1.0”。这些均已被后续实现或范围决策取代，不再代表当前设计。历史提交仍可用于追溯，但新工作以本文和 `PROJECT_STATUS.md` 为准。
