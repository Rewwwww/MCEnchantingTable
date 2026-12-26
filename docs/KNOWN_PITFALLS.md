# 历史踩坑与经验教训

按编号检索。编号一经分配即保留。状态区分**已解决、已确认未解决、待验证风险、已放弃路线、设计约束**。标注的版本或阶段是可追溯的最早证据，原始发现时间不明时另注明。测试结论限对应宿主、发行包和样本。本地 `artifacts/` 为 Git 忽略的复现证据，跨机器以提交、源码及已跟踪测试为准。过程与环境细节见 [DEV_NOTES.md](DEV_NOTES.md)。

## 玩法与附魔兼容 · 7 条

### PIT-001 墨影缺少有效敌方目标
**模块／阶段／状态**　原版附魔组合 · 最早可追溯至 v0.1.0-alpha · 已解决，原始卡死日志及首修时间未找到。
**现象与原因**　历史记录指出，无有效目标的技能可应用墨影，实际出牌却可能卡住。Stable/Beta 的 `ENCHANTMENT.INKY` 在非全体敌人分支读取 `CardPlay.Target`，原生适用性本身不足以保证该目标存在。
**处理与约束**　MC 额外要求 `AnyEnemy` 或 `AllEnemies`，同样适用于第三方卡。来源选择前必须保留该检查。应用成功不能代替出牌验证。
**回归与证据**　`2afe30f`、`e2e2bfe`、[组合规则](../MCEnchantingTableCode/Enchanting/Compatibility/EnchantmentCompatibilityRules.cs)。[独立测试](../tests/ThirdPartyEnchantments/Program.cs.test)覆盖打击通过、防御拒绝及其他合法附魔；本地 `artifacts/shared-sessions/phase5-source-Stable-mixed-combat/admission-cold.json` 记录原版与猪打击各施加 1 层虚弱。全体目标分支及 Beta 实际出牌待补。

### PIT-002 把附加成功当成战斗兼容
**模块／阶段／状态**　卡牌组合 · 初版安全层至 v0.1.7 · 设计约束，特殊组合待验证。
**触发与约束**　目标、类型、格挡、关键词、费用和运行状态可在出牌或重算时才显现。保留原生 `CanEnchant` 和 MC 额外规则，例如 Nimble 的格挡条件、Slither 与 Slumbering Essence 的能量 X 费限制。第三方模型已准入仍须检查当前卡、参数及槽位。证据不足的 Star-X、自定义费用、变量和重放先做代表性对照，避免按身份排除。
**回归与证据**　[组合规则](../MCEnchantingTableCode/Enchanting/Compatibility/EnchantmentCompatibilityRules.cs)、[第三方卡牌检查](../MCEnchantingTableCode/Enchanting/ThirdParty/ThirdPartyCandidate.cs)。第五阶段出牌样本仅覆盖墨影、Adroit、Poisoned 的已测组合；特殊机制矩阵待补。

### PIT-003 同类叠加、复制及变形的边界
**模块／阶段／状态**　卡牌生命周期 · v0.1.6 至 v0.1.7 · 设计约束，生命周期回归部分完成。
**触发与约束**　原版 `CardCmd.Enchant` 同类叠加会增加已有实例 Amount，异类附魔被拒绝；同类仍须通过 `IsStackable` 和原生适用性。v0.1.6 沿用原生路径，第三方池拒绝已有附魔的卡。复制、重放和升级需各自验证实际行为，变形遵循原版替换语义。没有证据支持强制继承或开放私有多附魔接口。
**回归与证据**　`e2e2bfe` 的 EnchantController、[设计](DESIGN.md)、[开发记录第 10 节及隔离宿主记录](DEV_NOTES.md)。已有卡牌复制、JSON 恢复和代表性重放；自然升级、移除、变形以及可叠加第三方实例的完整回归待补。

### PIT-004 原生输入 Amount 与生效值不同
**模块／阶段／状态**　第三方参数 · v0.1.7 自主默认参数研究 · 已解决（可确定值）；额外初始化另审。
**现象与原因**　More Enchantments 部分模型在 `OnEnchant` 中把输入 0 初始化为正值。描述碰巧一致也可能掩盖 Amount 差异。把所有输入统一为 1，或用生效值替换原生输入，会绕过模型自己的契约。
**处理与回归**　候选分开保存输入及预计生效值，独立展示实例投影生效值，实际应用仍使用原生输入并核对结果。独立测试覆盖默认规则和展示；宿主验证 12 个模型的输入 0 对照，范围限记录场景。
**证据**　[ThirdPartyCandidate](../MCEnchantingTableCode/Enchanting/ThirdParty/ThirdPartyCandidate.cs)、[独立测试](../tests/ThirdPartyEnchantments/Program.cs.test)、[自主默认参数记录](DEV_NOTES.md#模型自主默认参数v017-研究)。

### PIT-005 唯一第三方来源被概率误拦
**模块／阶段／状态**　候选来源 · v0.1.7 第五阶段 · 已解决（隔离路径）。
**原因与处理**　先掷第三方概率再检查原版池，会让仅第三方合法的槽位无谓留空。先检查两池合法性，两池都有才掷来源概率。唯一来源跳过来源 RNG。第三方基础概率为零和禁用仍生效。唯一第三方成功也增加 K；100% 衰减只阻断后续双来源竞争。
**回归与证据**　[生成器](../MCEnchantingTableCode/Enchanting/EnchantCandidateGenerator.cs)、[池](../MCEnchantingTableCode/Enchanting/ThirdParty/ThirdPartyPool.cs)、[独立测试](../tests/ThirdPartyEnchantments/Program.cs.test)和本地 `artifacts/shared-sessions/phase5-source-*/admission-cold.json` 覆盖单来源、衰减、去重与无第三方 RNG 对照。

### PIT-006 选牌资格比实际生成宽或窄
**模块／阶段／状态**　火堆、先古之民、选牌 · v0.1.7 第五阶段 · 已解决规则不一致，非空保证不在现有设计内。
**原因与处理**　旧入口仅查原版池，漏掉仅第三方可用的卡；只查原生适用性也会忽略等级、权重和 Amount。共用会话资格查询，检查当前档位和池配置。查询不耗 RNG。随机等级均未命中、范围参数展示失败或状态变化仍可能留空，空结果缓存且不消费机会。
**回归与证据**　[会话](../MCEnchantingTableCode/Enchanting/EnchantSession.cs)、[选牌](../MCEnchantingTableCode/UI/Enchant/EnchantScreen.cs)及双宿主第五阶段资格报告。自然入口与图形验收待补。

### PIT-027 克隆已附加但缺少火堆功能入口

**模块／阶段／状态**　原版附魔、火堆 · 最早可追溯修复为 `2afe30f`（v0.1.0-alpha）· 共用补丁已实现，双宿主专项接口回归通过。原始复现日志及修复前独立提交未找到。

**现象与原因**　早期由 MC 获得克隆 `ENCHANTMENT.CLONE` 后可成功附加，但在遗物负责注册入口的原版机制下，无遗物便没有按钮。Stable v0.111.1 的 `PaelsGrowth`（`RELIC.PAELS_GROWTH`，官方简体中文“佩尔的增生组织”，历史线索称“佩尔肉”）负责拾取附魔和为持有者加入 `CloneRestSiteOption`，生成入口本身不检查是否仍有克隆卡。Beta v0.114.0 保留遗物拾取时的附魔逻辑，入口已由卡上的 `Clone.TryModifyRestSiteOptions` 为本卡持有者添加并按选项类型去重。

**处理与约束**　MC 在原版 `RestSiteOption.Generate` 后检查玩家牌组。若存在 `Clone` 且列表没有 `OptionId == "CLONE"`，补入原版选项。Stable 补齐无遗物时的入口，Beta 通常沿用原版已生成的入口。两个 Content 共用该补丁。判断与卡牌来源、克隆取得方式及是否持有奇异的书无关。点击沿用原版复制和火堆选项消费链，不授予遗物，也不走 MC 附魔机会提交。

**经验**　换获取途径前，区分原获取限制与附魔生效需要的外部条件。即使应用、展示、复制和保存通过，也要检查遗物、角色机制、事件状态、全局钩子和额外 UI 是否承担后续功能。优先最小补齐缺失入口，保留原版收益和消费边界。第三方附魔同样按必要调用契约验证，无需完整解析其内部实现。

**第五阶段／完整回归清单**　双宿主探针调用了原版选项生成及同步器选择，实际复制一张牌并完成原版火堆选择。图形鼠标交互和多人仍单独验收。

| 场景 | 预期与状态 |
|---|---|
| 无遗物、无克隆牌 | 两宿主均无入口。双宿主接口探针已覆盖；自然操作及相关 UI 待验。 |
| 无遗物、有 MC 克隆牌 | Stable 由 MC 补入；Beta 原版由牌上附魔加入。各一个入口。双宿主接口探针已覆盖；自然操作及相关 UI 待验。 |
| 有遗物，按原版流程取得克隆 | 各一个入口。移除最后一张克隆牌后，Stable 保留遗物入口，Beta 不再由牌提供入口。双宿主接口探针已覆盖；自然操作及相关 UI 待验。 |
| 有遗物、另有 MC 克隆牌 | 各一个入口。用多张牌及重复生成验证 MC 不重复追加，核对共存时按钮顺序和联机 ownership。双宿主接口探针已覆盖；自然操作及相关 UI 待验。 |
| 实际点击、机会和卡牌来源 | 原版按当前所有带克隆的牌复制，原版与第三方卡采用同一条件。核对实际副本、原版火堆选择消费及没有额外扣除 MC 附魔机会或授予遗物。Stable 与 Beta 分别执行。双宿主接口探针已覆盖；自然操作及相关 UI 待验。 |

**回归产物**　`artifacts/shared-sessions/phase5-closure-*/admission-cold.json` 的 cloneAudit 含入口数量、实际复制与消费证据。Stable 使用猪打击，Beta 使用原版打击。

**证据**　`2afe30f` 已含补丁，`46a37ed` 调整 MC 自身入口适配，`e2e2bfe` 增加的奇异的书条件只约束 MC 附魔按钮。[当前补丁](../MCEnchantingTableCode/Patches/EnchantRestSiteOptionPatch.cs)、[双 Content 工程](../MCEnchantingTable.Content.csproj)、[DEV_NOTES 的 Beta 迁移记录](DEV_NOTES.md)。两宿主反编译快照的 `PaelsGrowth.cs`、`Clone.cs`、`RestSiteOption.cs`、`CloneRestSiteOption.cs` 与 `RestSiteSynchronizer.cs` 支持上述源码判断。

## 第三方兼容技术路线 · 6 条

### PIT-007 把未解析的战斗逻辑当作准入失败
**模块／阶段／状态**　自动分析 · v0.1.7 第三阶段 · 已解决已知过度拒绝；诊断继续保留。
**原因与处理**　全模型扫描把普通战斗钩子的未知调用与关键生命周期缺口混为一谈。改用宿主签名识别普通战斗入口，构造、附加、展示、复制、恢复或适用性若实际调用到仍追踪。按真实契约排查，避免为提高 2/88 的早期比例删除必要保护。最终记录 64/88，限三个样本来源。
**回归与证据**　[开发记录第三阶段](DEV_NOTES.md)、[独立测试](../tests/ThirdPartyEnchantments/Program.cs.test)的 battle-only 与 preview reachable 夹具，本地 `artifacts/phase3/final-stage3-audit.csv`。

### PIT-008 YuWanCard 早期 0/1 对照不能代表原生参数
**模块／阶段／状态**　原生参数取证 · v0.1.7 隔离研究至第三阶段 · 已解决取证误用。
**现象与处理**　早期使用 0/1 检查行为差异，不能用其中的 1 推定作者全部入口。当前受测包的标准应用调用链证明 ArthropodKiller、SweepingBlade、Venomous、Bite、Snake 输入 2，Loyal 输入 1。Bite 的参数有证据仍不等于准入，见 PIT-009。
**回归与证据**　[开发记录第三阶段最终调用契约](DEV_NOTES.md)、[独立测试的 YuWanCard 原生输入断言](../tests/ThirdPartyEnchantments/Program.cs.test)。换发行包后重新核对哈希和入口证据。

### PIT-009 Bite 克隆继续引用原附魔实例
**模块／阶段／状态**　动态变量绑定 · 已知第三方原生显示缺陷；当前通用准入，不作严重运行缺陷硬阻断。
**现象与原因**　原生输入 2 的初始展示、应用、复制及恢复都显示 14；改复制品 Amount 不变，改原实例 Amount 则复制品变化。独立恢复实例可随自身 Amount 更新。实测表明复制后的变量仍引用原实例。
**约束与回归**　保留差分测试，不用相同数值的复制前后对照判定正确。不引入逐词条私有反射重绑。来源见 [第三阶段收尾记录](DEV_NOTES.md)及本地 `artifacts/shared-sessions/final-Stable/admission-cold.json` 的绑定结果。

**当前处理**　历史8B曾将此缺陷保留为硬阻断。最新用户指令已明确：仅显示且无严重运行后果证据时降为诊断。get_CanonicalVars不再独立充当必要运行根，实际初始化／保存路径独立检查保持。Bite现正常默认开启；独立测试改为验证显示诊断不否决可靠原生输入2。当前正式窗口显示图标及14层中毒，确认、Run恢复及代表性ENet双端通过；不修私有字段，不改中毒计算。

### PIT-010 Lightweight 纯 Amount 展示不足
**模块／阶段／状态**　预览 · 8B已技术准入；8C完整卡面预览尚未解决。
**原因与处理边界**　模型标准初始化还会改卡牌费用。只展示附魔生效 Amount 无法证明费用预览与实际卡一致。历史曾因此暂缓；8B已解除准入与预览精度绑定，当前不得据此重新暂缓。完整卡面费用预览仍待解决。需要单独检查候选展示、真实应用、出牌费用与恢复。
**证据**　[开发记录的 12 模型与后续准入说明](DEV_NOTES.md)，本地 `artifacts/phase3/final-stage3-audit.csv`。缺少可防回退的费用预览自动化用例。

### PIT-011 SavedProperty 和卡牌副本都不是隔离保证
**模块／阶段／状态**　状态与预览 · v0.1.7 第三阶段 · 已放弃在副本直接运行完整预览应用；复杂状态仍待验证。
**起因与处理**　把所有额外保存字段都拒绝会误拦普通标量字段；仅凭标记放行又无法证明初始化或复制正确。`CardCmd.Enchant` 会修改卡牌、重算升级并可能写入持有者 Run 历史，卡牌副本可能仍共享 Run 和 Harmony 环境。使用独立展示实例；标量状态确认赋值入口后，用非默认值验证复制和 JSON 恢复。
**回归与证据**　[开发记录第三阶段最终调用契约](DEV_NOTES.md)、[独立测试](../tests/ThirdPartyEnchantments/Program.cs.test)的标量和未验证状态断言，本地 `artifacts/shared-sessions/contract-*/admission-cold.json`。跨补丁组合与完整 Run 恢复仍待测。

**8C实际边界**　原生NEnchantPreview内部CardScope.CloneCard会登记Run；安全部分卡面改用不登记的原生副本并清空Owner，避开未知克隆／初始化。Lightweight原生完整预演在独立宿主为0费，不等于真实进程可以任意调用ModifyCard。普通卡副本仍不能隔离静态单例和异步副作用。正式部分原生卡面、重复预览和Gameplay RNG对照见DEV_NOTES最新8C记录。

### PIT-012 试图通用复刻第三方获取流程
**模块／阶段／状态**　IL／反射取证 · v0.1.7 离线原型 · 已放弃作为正式通用途径。
**现象与原因**　找到池表、未绑定模型的范围、委托或应用入口，只说明部分证据。执行未知入口还可能触发奖励、概率、费用或外部状态。正式路线采用有限原生参数提取、模型自主默认及有证据的固定效果路径。保留参数歧义和分析超限诊断，不为未知参数使用统一 0/1。
**回归与证据**　[离线原型及正式证据目录记录](DEV_NOTES.md)、[独立测试](../tests/ThirdPartyEnchantments/Program.cs.test)的参数、缓存与预算用例。额外复杂入口不因单次应用成功获得准入。

## 界面与配置 · 4 条

### PIT-013 火堆多选项溢出
**模块／阶段／状态**　火堆布局 · v0.1.6 · 已缓解，极端数量仍可能溢出。
**原因与处理**　按钮共享单行 HBox。调整间距后统一等比缩放，保留顺序、引用、原父节点及焦点链。视觉配置独立，下限仍可能不足。没有实现换行、滚动或分页。
**回归与证据**　`e2e2bfe`、[AdaptiveRestSiteLayout](../MCEnchantingTableCode/UI/Compatibility/AdaptiveRestSiteLayout.cs)、[布局记录](DEV_NOTES.md#火堆单行布局兼容第一阶段)。大量选项、视口变化、hover、焦点和多人索引的视觉回归待补。

### PIT-014 固定模板吞掉第三方动态配置键
**模块／阶段／状态**　设置持久化 · v0.1.7 第四阶段 · 设计约束，有自动化保护。
**触发与处理**　来源和模型键动态变化，套固定 GameplayJson 模板会丢失模板外覆盖。用独立 ThirdPartyJson 和稳定键保存，逐字段回退；当前未安装的有效覆盖仍保留，重装可复用。恢复默认才清除覆盖。该风险由合并机制和回归夹具证实，未找到此前玩家配置实际丢失记录。
**证据**　[ThirdPartyPreferences](../MCEnchantingTableCode/Config/ThirdPartyPreferences.cs)、[设置规范](UNIFIED_SETTINGS_V2.md#第三方附魔本地偏好)、[独立测试](../tests/ThirdPartyEnchantments/Program.cs.test)覆盖缺席键往返、非法掩码、稀疏默认与快照。

### PIT-015 密集布局及手工上色
**模块／阶段／状态**　设置与本地化 · 早期设置至 v0.1.6 · 已放弃密集表格与小 SpinBox 路线。
**处理与约束**　采用原生折叠纵向布局，按层统一缩进，给右侧控件留空间。中英复用同义键并遵循原版术语、换行和关键词色。硬编码、删除标签或 Label Modulate 会绕开原生富文本语义。
**回归与证据**　`46a37ed`、`e2e2bfe`、[设置布局规范](UNIFIED_SETTINGS_V2.md#设置文案与栏目层级规范)和[开发记录第 13–16 节](DEV_NOTES.md)。原始最早裁切截图缺失；双语、多缩放、焦点与 Reset 的视觉回归待补。

### PIT-016 控件树通过不能证明图形可用
**模块／阶段／状态**　界面验收 · v0.1.7 第四、五阶段 · 待验证风险。
**触发与约束**　无图形探针能读控件状态、文本和确认回调，不能证实卡图、裁切、点击命中、动画或实际选牌。测试用本地化覆盖也不能证明正式 PCK 已正确打包。
**回归与证据**　[开发记录第四、五阶段](DEV_NOTES.md)，本地 `artifacts/shared-sessions/ui-*`、`phase5-source-*`。补真实窗口的设置、选牌和附魔前后截图与交互记录。

## 多人及存档 · 9 条

### PIT-031 附魔界面卸载不能取消已发出的权威确认
**模块／阶段／状态**　7B 图形界面及原版火堆结果 · 已复现并修复。界面在等待 Host 回执期间离树时，原先会以取消结束等待，后续成功路径还可能尝试等待空 SceneTree，导致原版选择结果与已经应用的附魔不一致。确认期间保留原事务任务，收到 Host 结果后完成原版选择；界面仍在树中时才操作节点。Beta 隔离夹具的主菜单切换触发了该路径，记录见开发记录。

### PIT-030 Godot 延迟调用需使用无返回值委托
**模块／阶段／状态**　7B 收包派发 · 已复现并修复。表达式 lambda 直接返回 `TaskHelper.RunSafely` 的 Task，Godot 尝试把 Task 转换为 Variant 并报告异常，业务任务仍可能已经执行。延迟派发改用无返回值的语句块，同时检查期间未切换 Run。初次证据为 Stable `7a-Stable-948defc3026a470a94a2cd552b737f46`，后续验证须同时查看应用结果与引擎日志。

### PIT-028 本机 UDP 权限与 BaseLib 大厅接收器是两道独立检查
**模块／阶段／状态**　隔离联机／7A · 已确认环境差异和运行依赖缺陷。
**现象与处理**　默认执行环境的 IPv4 `127.0.0.1` 和 IPv6 `::1` 可发送但接收超时。授权运行后双向收发正常。同一隔离游戏目录可经原版 ENet 和 JoinFlow 同时运行两个独立身份及用户目录。BaseLib 3.4.5–3.4.7 源码仅在 Run 初始化装接收器，3.4.8–3.4.9 的 Client 构造补丁错指 Host。3.4.9 实际 DLL 与日志均证实缺口。
**回归与约束**　先做最小 UDP 对照，再看原版握手、实际加载版本及业务消息。探针补注册属于定位证据。正式复测使用 MC 兼容补丁、真实收包及正式接收流程。更新前置库时重跑双版大厅测试。详见 [开发记录](DEV_NOTES.md)、[接收兼容补丁](../MCEnchantingTableCode/Networking/BaseLibLobbyReceiverPatch.cs)。

### PIT-029 ENet 收包回调内断开会导致轮询反复报错
**模块／阶段／状态**　原版 ENet／7A · 已复现并修复调用时序。
**现象与处理**　规则失配时在消息接收回调直接断开，原版 `ENetHost.Update` 继续对已关闭的连接执行 `Service`，重复生成错误，导致拒绝与后续恢复卡住。先同步锁住该大厅的预检与开局，再在回调退出后执行原版断开，并确认大厅仍是原实例。
**回归与证据**　[预检实现](../MCEnchantingTableCode/Networking/LobbyRulePreflight.cs)。先保留真实失配及坏载荷的拒绝日志，再用本机双进程验证拒绝后轮询退出和新大厅启动。隔离启动器对结果缺失期间的日志文件设上限，避免异常刷屏占用磁盘。

### PIT-017 同步回调使所有 Peer 打开个人界面
**模块／阶段／状态**　多人 UI · v0.1.3 前后 · 已解决代码路径，新宿主联机回归待补。
**原因与处理**　原版同步 Option callback 可在所有 Peer 执行。明确分开 local chooser 和 remote waiter，仅同步结果，禁止用远端提交失败代替界面隔离。
**证据**　`b7f05ac` 的 RestSiteEnchantMultiplayer、EnchantRestSiteOption 及 Ancient 控制器差异；[开发记录第 11、16 节](DEV_NOTES.md)。双端火堆、先古之民、取消和重进待测。

### PIT-018 网络 Amount 位宽与握手身份
**模块／阶段／状态**　多人协议 · v0.1.4–v0.1.5 · 已修实现，完整双端边界值回归待补。
**原因与处理**　旧宿主网络位宽不足以支持 999，采用对称 16 bit 编解码。曾把 `-protocol2` 拼入 Gameplay Mod identity，引发 Stable 握手 ModMismatch，已移除。诊断版本只用于日志，依赖原版 manifest 版本校验。
**证据**　`c0f295a` 新增 [Amount 协议补丁](../MCEnchantingTableCode/Networking/EnchantmentAmountProtocolPatch.cs)，`39bbe51` 移除旧身份注入；[开发记录第 11 节](DEV_NOTES.md)。双端 255、256、999 与不同版本拒绝尚需回归。

### PIT-019 本地设置不能重算活动 Run 或远端结果

**v16 回归**　启用单模型开关隔离候选时，真实 Host 已应用禁用列表，但 JSON 默认忽略内部 `EnabledModels` 属性，导致 Client 重建出不同的目录，原有拒绝机制正确阻止开局。用 `JsonInclude` 纳入已有规则载荷，增加单模型禁用的序列化往返断言。Stable 回环已复测受限目录开局、实际候选和应用回执。以后新增有效配置需用非默认值走真实传输，并验证摘要和实际候选同时一致。
**模块／阶段／状态**　配置和重连 · v0.1.3 起 · 设计约束；第三方 Host 活动目录尚未正式接入。
**处理与约束**　Host 活动快照、指纹和保存状态与本机设置分离。结果携带 Amount，远端按权威结果处理。第三方偏好快照在当前仅用于隔离单人测试。缺 Mod 的 Run 也不能依赖未加载的 Mod 自行恢复，Safe Uninstall 尚未实现。
**回归与证据**　`b7f05ac` 的 GameplayConfigLoadedRunPatch 与结果消息、[设置规范第 8 节](UNIFIED_SETTINGS_V2.md#8-多人权威边界)。补 Host/Client 设置不同、热改、早到 Client、重连、缺来源或旧 Run 恢复。

**待验证风险（7C／7D）**　Cooling、Crescendo、DarkOffering、DebtCollector、DoomClock、EndlessMaw、GeneEcho、Memory、Poised、Rehearsal、Rooted、SealedBlade、SilverTongue、Spiral、SteadyBreath、Tumbler 的既有发行 DLL 证据显示，战斗路径经过 SyncCombatEnchantments 并查询遗物。尚未确认功能缺陷。先确定每个代表模型应持续的状态范围，再分别验证无 Enchanter’s Table 时的战斗效果、战斗实例到永久牌组的状态、战后及下一场战斗、保存继续及多人同步。正常的单场状态重置不得记为缺陷。证据见本地 `artifacts/phase3/function-integrity-audit.csv`。

8A 的渐强实测已隔离配套遗物：两组首战前两次均为 6／9 伤害，无遗物时下一战首击 6，永久牌组序列化未变化；有 Enchanter’s Table 时下一战首击 12，永久牌组在首战期间即变化。先核对遗物是否有意改变成长范围，再认定缺陷。勿将这一组结果推广至其它 15 个模型。原始证据为 artifacts/shared-sessions 下 8a-crescendo-no-table-Stable 与 8a-crescendo-with-table-Stable 的 effect-results.json。

### PIT-020 候选实例身份与存档时点

7C 核对到原版暂停菜单退回的是最后一次检查点。MC 仅在可明确恢复的附魔房间写检查点，不能把一个已选择原版选项的火堆重新进成全新房间。恢复按原版火堆钩子决定是否保留机会，并过滤已消费选项。候选牌序校验失败应关闭机会，不因缓存失配重抽。运行证据见开发记录的 7C 小节。

多人同一火堆可保存多名玩家的机会。恢复时逐玩家判定，单条记录查询会在同房多记录时抛异常。7D 已在两版真实读档大厅恢复双玩家开放机会，验证普通和空候选、一次提交与回血。见 [7D 进房结项](DEV_NOTES.md#7d-开放机会及进房结项)。

先古之民的原版进场回血同样属于房间进入副作用。7C 在读取未结束的古神检查点时检测到重复回血。恢复时仅跳过已执行的进场回血方法，事件仍生成原有选项。回归应使用受伤角色比较保存前、恢复后和确认后三个 HP 值。
**模块／阶段／状态**　候选缓存及 SL · 早期开发，最迟见 v0.1.6 文档 · 已解决已知做法，端到端回归待补。
**原因与处理**　旧 encounter key 含 TotalFloor，跨 SL 不稳定。强制 SaveRun 会改变立即 SL 语义。按稳定 encounter、玩家和具体牌实例缓存，避免用名称或 ModelId 混淆同名卡。机会与附魔留在同一保存生命周期。牌组索引跨端仍须防拓扑变化。
**证据**　[EnchantSession](../MCEnchantingTableCode/Enchanting/EnchantSession.cs)、[设计第 6、9 节](DESIGN.md)、[开发记录第 8、9、16 节](DEV_NOTES.md)。隔离探针已测重复展示与同名索引；立即 SL、正常保存、换牌后的跨端定位待补。未找到旧实现首次删除的独立提交。

### PIT-021 附魔成功后机会提交失败
**模块／阶段／状态**　应用事务 · v0.1.6 文档及 v0.1.7 故障注入 · 已确认非原子路径，完整处理待定。
**现象与处理**　预检可通过，应用成功后提交仍可能失败，卡已改变且无通用回滚。隔离第三方路径发现不确定应用时停止会话，避免重复提交。该措施不能证明自然火堆或先古之民拥有完整事务语义。
**回归与证据**　[EnchantController](../MCEnchantingTableCode/Enchanting/EnchantController.cs)、[项目状态](PROJECT_STATUS.md#玩法兼容风险)、[第三阶段故障注入记录](DEV_NOTES.md)。已自动模拟预检拒绝及应用后提交失败。待验证真实机会、生命值和保存恢复的共同结果。

## 版本、依赖与工程管理 · 5 条

### PIT-022 单 DLL 与宿主版本猜测
**模块／阶段／状态**　Loader／双变体 · v0.1.0 后至 v0.1.6 · 已放弃单 DLL 路线。
**原因与处理**　游戏 API 和 RNG 构造跨版本变化。自 `245db84` 采用 Loader 与独立 Stable/Beta Content，`e2e2bfe` 更新目标；按实际宿主版本选择变体。反编译快照、Steam 安装、目标宿主及已发布基线分开。Beta v0.113.1 只是中间静态审计证据。
**证据与回归**　[VariantLoader](../Loader/VariantLoader.cs)、[RngCompat](../MCEnchantingTableCode/Compatibility/RngCompat.cs)、[迁移记录](DEV_NOTES.md)。双构建、实际宿主启动及已知版本选择有记录；换宿主必须重跑，单包 Loader/PCK/模型加载不可只看构建。

### PIT-023 发行包、依赖与系统用户隔离不能靠版本名推定
**模块／阶段／状态**　参考资源／隔离 · v0.1.6–v0.1.7 · 已确认过加载阻塞，部分仍待验证。
**现象与约束**　MoreEnchantStandalone v0.12.2 在所测 Stable 缺目标 Hook。v0.12.3.1 调用 Windows Known Folder，进程 APPDATA 不足以隔离真实用户。DrawAndGuessMod 的 Beta 交叉测试未找到匹配的 RitsuLib ≥ 0.6.16 DLL。核对具体发行包、依赖、目标宿主和 SHA-256，再确认完整初始化。编译 BaseLib、参考源码和宿主运行依赖的版本应分列。
**证据与回归**　[参考矩阵](REFERENCE_MODS.md)、[宿主与 Windows 隔离记录](DEV_NOTES.md)。已有宿主路径预检；缺依赖或隔离未证实的组合不得作为战斗通过记录。

### PIT-024 隔离宿主与临时 Mod 副本积累
**模块／阶段／状态**　存储与测试运维 · v0.1.7 第三阶段 · 已解决已知重复策略。
**现象与处理**　历史盘点有 13 份完整隔离安装，保留 Stable、Beta 各一份；同版本重复文件逐项核对 SHA-256，主 PCK 也应核对。之后增长来自成功会话仍留的 Mod 副本、历史研究副本与过期构建输出。共享锁覆盖组装、切换、测试、恢复、回收。正常回收临时 Mod，保留哈希和可恢复来源；异常保留现场及恢复记录。写入前检查空间与游戏本体特征。
**证据与回归**　[AGENTS.md](../AGENTS.md)、[存储记录](DEV_NOTES.md#v017-第三阶段收尾与隔离测试存储)，本地 `artifacts/Shared-IsolatedHost.ps1`、`artifacts/phase3/storage-cleanup-result.json` 和 `artifacts/shared-sessions/storage-exception/`。JSON 的 628,817,920 字节释放量仅对应后续临时产物清理，不能用作完整游戏去重统计。保留正常、异常恢复及历史清单重建回归。

### PIT-025 对照测试被前一场景污染
**模块／阶段／状态**　战斗验证 · v0.1.7 自主默认参数研究及第五阶段 · 已解决已测场景，通用隔离仍是约束。
**现象与处理**　共用战斗令回合状态污染 Amount 对照。第五阶段的第一轮中，前组击杀了敌人，后组的零伤害和零中毒不能说明不兼容。改用同种子独立战斗或重建等价活体目标、记录前后差量并加超时。
**证据与回归**　[开发记录自主默认参数和第五阶段](DEV_NOTES.md)。本地 `phase5-Stable-mixed-combat/admission-cold.json` 保留首轮诊断，`phase5-source-Stable-mixed-combat/admission-cold.json` 记录修正场景的虚弱、格挡及中毒。新增战斗探针须先证明基线、目标有效和隔离条件。

### PIT-026 构建、打包、部署与发布证据混用
**模块／阶段／状态**　发行管理 · v0.1.0 构建历史至 v0.1.6 · 设计约束；具体旧失败原因证据不足。
**触发与约束**　构建产物、PCK、测试目录和 Steam 正式安装生命周期不同。默认发布目标可复制到 Mods，应检查目标路径及部署开关。保留单包 Loader、双 Content、共享 PCK 和 manifest 一致性，检查输出与导出日志、排除缓存和源码。正式发布、Git 标签、运行时兼容各自核实。
**证据与回归**　`ee01db8`、`245db84`、`e2e2bfe` 的工程及版本差异，[工程文件](../MCEnchantingTable.csproj)、[导出预设](../export_presets.cfg)、[开发记录第 4、15 节](DEV_NOTES.md)。缺少足以归因旧 headless 导出异常或旧测试包未生效的原始记录。完整包检查、覆盖路径和实际运行验证仍按发布轮执行。

### PIT-012 初始牌组入战Hook与返回复制卡的观测

当前Stable v0.111.1的Player.PopulateCombatState克隆永久牌组后DrawPile.AddInternal，不触发CardPileCmd的新卡AfterCardEnteredCombat。MoreEnchantments0.4.14的BloodlineMemory恢复费用和PhantomCopy生成副本依赖该Hook，作者Apply与MC均可复现开局未生效；不要在MC代发第三方生命周期。Comet返回CreateDetachedCardCopy产生的新实例；只检查被移走的原实例会错误报告未返回。用新生成卡集合、手牌位置、费用及附魔状态验收。详见DEV_NOTES的K06完成记录。

### PIT-013 参考包更新与证据身份

More0.4.15通过BeforeCombatStart／BeforeHandDraw修复开局效果。MC不得因新宿主事件名称不在旧集合中而把普通效果路径作为关键初始化证明；从实际宿主事件确认根节点，初始化调用边仍检查。版本绑定收据不随版本号迁移，新MVID需独立契约。YuWan同一0.5.13分发包的Stable内容仍0.5.12+26cac1b，Beta为0.5.13+0e535ca，必须按变体记录。源码构建失败不直接等于正式包运行失败。旧测试fixture可归档但不得作为新包实机结果；新测试会话标签区分版本。

### PIT-032 原生短消息附加数据在共存环境可能丢失
**模块／状态**　大厅规则同步 · P0/P1代表双端已修复。
**原因与处理**　MC原先在LobbyBeginRunMessage短Serialize/Deserialize方法追加规则；共存环境可能先触发JIT内联，出现Host写入钩子不执行而Client仍读附加数据越界。不要以捕获异常放行或按具体库名称排序补丁。当前将开局确认放在已有可靠LobbyRuleMessage中，先提案摘要、再同attempt的begin:digest往返，全部确认且参与者/ready未变才发原版开局，保留Host身份、拒绝、取消和重复保护。Offer协议2，不修改原生消息尾。closed generic bus补丁曾产生InvalidProgramException，已撤销。
**证据**　7a-Stable-d4e69bb48f2d47fbb08ba3e7a2724518为原错误；7a-Stable-3119d42e4f2742f88cbe2965b555f95f为Spiky3双端正式确认通过；2b77f136677349cfadf9c6497d0409b9为Invalid拒绝；f1d340baf0624409b32c390253734f63为基础组合开局通过。并非联机战斗全量验收。

**PIT-011补充（P0/P1）**　Guilt的SavedProperty int setter在backing-field赋值后刷新动态说明，原始“setter必须只有赋值+ret”误拒绝。原生与MC两条路径的counter2独立复制、完整Run磁盘重载及战后counter3通过，风险C（所测范围）。允许原生标量setter尾部；外部获取状态初始化的fixture仍拒绝，不能据此放开所有非标保存状态。缓存revision21，独立测试各152 PASS。

**PIT-012补充（P0/P1）**　只读完整纯参数函数和同一选中模型的克隆/标准转发，可以关联作者已存在的固定或ShowAmount条件范围；不执行奖励/RNG推测参数。异步方法含switch并不意味着局部参数片段不可用，必须检查真实switch目标与异常入口，而不是忽略跳入或全方法一概拒绝。多入口冲突和未知getter仍保留证据缺口。

**PIT-025补充（P0/P1）**　Run探针需要shouldSave=true；手动清敌后用原生CheckWinCondition推进战后事件。抽牌计数扣除从Draw取出被测卡本身；Beta已有StrangeBook也要设定用例本数。回合测试沿用MarkFtueAsComplete，未完成战斗教程会暂停回合推进，即使手工AutoPlay仍能执行。失败场景与修正结果分开保存，不误报为第三方存档／抽牌／回合缺陷。

### PIT-033 原生宿主验收夹具的启动、牌堆与队列前置
**模块／状态**　P2自动化夹具，非产品专用适配。
两端创建NRun前先等待原生主菜单就绪，否则Startup随后替换场景。GenerateRooms每端一次，避免Host旧检查点与战斗准备叠加推进UpFront RNG；保留原生校验和。测试书本用原生RelicCmd.Obtain同步遗物栏，避免silent Add导致UI索引不一致。普通费用验收走GameActionQueueSynchronizer.RequestEnqueue及原生PlayCardAction，重复同模型用例使用不同encounterKey。图形节点非空不代表无遮挡截图，必须检查首次启动原生声明等覆盖层。失败与修正证据并存，不能将夹具问题归为MC或第三方业务缺陷。

**PIT-032补充（P2收据）**　不要把DynamicVar.EnchantedValue当同步权威状态。本地卡牌渲染/VFX更新该缓存，远端同卡可能未渲染；Vigorous Amount4出现Host缓存10/Client缓存6，序列化字节、BaseValue6、HP68均相同，却被旧收据误判。仅去掉显示缓存比较，保留原生序列化、模型/Amount、基础变量、费用、关键词及HP；不要执行第三方回调来凑齐UI缓存。只读双端诊断及正负回归见P2记录。


### PIT-034 完整原生适用接口不能被MC类型前置覆盖
**原因与处理**　旧CheckStandardCard限制Attack/Skill/Power、排除Unplayable并额外调用CanEnchantCardType，导致合法诅咒/状态/特殊目标在完整CanEnchant之前被拒绝。完整接口可覆盖类型辅助接口。现选卡并集、候选、冻结解析和最终应用复核使用同一原生检查；异常只拒绝组合，不能使其他模型失去该卡。DarkCandle/Haunting真实AscendersBane候选及一次确认、各600原生拒绝目标与已有附魔负向通过；合成状态/第三方目标和抛异常模型并集由独立回归覆盖。测试夹具也不能只收集普通三类牌；首轮旧模板误报NoLegalTarget，修正全注册目标后通过。保存结构证明降为诊断，预览关键词不参与应用成功判断；仍保留真实身份/参数/绑定/Amount保护。


### PIT-035：原生恢复全局回调与缓冲设置消息不能由候选开关隔离
EO0.0.7在LoadRun生成地图时再次执行起始牌组附魔；无MC补丁原生对照及再加载均改变永久附魔。作者客户端设置消息ShouldBuffer=true，单纯写配置false不能证明地图生成前有效。受控双端作者初始化关闭后MC恢复通过，只作原因定位。当前精确来源MVID使用数据风险元信息，在MC管理多人存档实体化前拒绝继续；不绕过摘要、不改作者字段、不把关闭MC候选当上游回调开关。未来来源MVID不自动继承旧阻断。


**PIT-033补充（E生态验收）**　正常玩家入口必须显式GameMode.Standard，default为None，不发书不等于角色不兼容。Beta实际长战斗会打开shuffle_ftue并暂停动作队列；场景应声明经验玩家教程前置，不能只跳过combat_rules。图形恢复提示前先正常关闭EarlyAccess声明；NModalContainer不叠加第二弹窗，遮挡/拒绝显示不能算产品UI通过。真实NGame.StartNewMultiplayerRun包含双方资源加载及上游初始选项，不沿用纯握手夹具50秒结果期限；使用阶段文件判断具体未完成位置。

**PIT-035补充（E生态验收，现行）**　Standard单人清洁牌组、无MC获取，在EO原生完整LoadRun后新增永久附魔；作者ModifyStarter=false对照不变。因没有通用原生接口可靠读取第三方有效开关，MC不反射其私有配置。保护收窄到来源精确MVID的第一幕，并补齐MC管理单人保存，后续幕数放行。正常单人继续按钮预检显示来源限制并保留有效文件，不误称存档损坏；FromSerializable仍为最终保护，普通历史无MC管理数据的存档不由本保护接管。

**PIT-035 F阶段修正（现行）**　用户校准最小干涉边界：第三方原生地图回调再次随机附魔不足以拒绝整局加载。已撤销EO来源级SP/MP首幕禁令，原作者起始牌附魔选项是明确机制，但重复恢复是否有意不能仅凭代码断言。保留通用未确认事务、版本目录及已抽候选牌组摘要校验；缓存无法绑定只关闭该次机会、防重抽，不修改作者牌组。F管理单人完整恢复保留37补丁成功，原生新增Inky/Goopy且本局规则恢复；不冒称EO多人所有配置分支已验证。
**PIT-033 F补充**　Probe.csproj/Probe.7A.csproj同AssemblyName不可共用obj，增量构建会将另一个探针复制为目标输出；F首轮pack file初始化失败源于此。独立BaseIntermediateOutputPath及实际入口日志核对后才可记通过。生产接入证据必须不调用CreateIsolatedRun/EnableIsolated/大厅测试启用钩子。
**PIT-036 G 目录对照与恢复**　必须按来源和完整身份求交集。缺少涡旋的组合可能恰好多出一个内部载荷。注册总数和普通分母不能互代。无 Amount 读取不能证明有可用的独立初始化载荷。选卡取消分支不等于参数有分支，缓存类型信息也不等于更改玩家资源。复测时区分本地默认关闭和真正失去准入。

**PIT-037 G 联机和存档**　先核验保存时的摘要，再与当前契约求交集。不可拿新目录摘要校验旧目录，也不可把坏摘要当作目录变化跳过。客户端收到的索引与物理槽是两种信息，不能单端过滤后用新索引提交。协议3收据比较真实 Amount，原生卡牌字段仍16位。历史协议2用例只能作为历史记录。单人宽值牌组不得走16位摘要。版本17实际旧档重载入口及本轮测试会话见开发记录。

## 发布与分发

**PIT-038 · v0.1.7 工坊合规与上传目录**　[官方规则](https://megacrit.com/sts2-mod-rules/)第三条禁止自行加载随包 DLL。当前 VariantLoader 仍使用 LoadFromAssemblyPath。第五条未来收紧后，直接读取其他程序集文件和自行管理分析缓存存在风险。Stable v0.111.1 缺少 extra_dlls 和 ModStorage，Beta v0.115.0 已提供。单程序集改造与存储迁移暂缓，尚未确认工坊审核结果。后续上传应使用干净安装目录，排除运行时产生的 loader.log。

### v0.1.8 附加槽位与模型默认值

EnchantLib 的额外槽位会将非正数转换为 1。v18mpd 记录表明原生 CardCmd 收到 0，预期 5 的壁垒附加后变为 1。应用后的卡牌可复制和读档，不能据此证明确认成功，须同时检查机会为 Complete、日志无结果不符、双端收据一致。附魔台不改写原始输入，不对已有附魔且走该库的卡提供非正输入的组合；首次应用保持原规则。混合输入的无效抽取不可重抽。不要让测试观察器用旧的参数个数反射收据。
