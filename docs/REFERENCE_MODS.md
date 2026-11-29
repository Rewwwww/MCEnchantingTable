# Reference Mods

本文记录 `D:\AAAPKBC\Files\Mods\StS2\References` 的只读证据。参考 Mod 只用于学习架构和生命周期，不是当前游戏 API 的权威定义，也不能直接复制反编译代码。

> 当前目录状态审计：2026-11-25。相对路径以工作目录 `D:\AAAPKBC\Files\Mods\StS2` 为起点。目录内容会随作者更新；使用前必须重新检查 manifest、源码和目标游戏版本。

## 1. 证据规则

优先级：当前目标游戏反编译源码 → 项目实际 BaseLib → 参考 Mod 当前源码/程序集 → 历史调查。PCK 未解包时不能声称检查过场景树或本地化。带私有框架的实现只参考思想。

## 2. 当前目录清单

| 名称 | 当前可确认状态 | 适合参考 | 限制 |
| --- | --- | --- | --- |
| BaseLib | `References/BaseLib/`；manifest v3.4.8；`master` @ `6fc4adb` | 设置、模型/消息注册、兼容 Patch | 不是项目实际依赖；缺少 sibling `BaseLibCompatibilityHelper` |
| YuWanCard | `References/YuWanCard/`；manifest v0.5.12, min 0.107.1 | 多版本 Loader、复杂注册、保存与多人 | 私有框架庞大；源码就在主目录，无独立 `_Source` |
| CampfireTrade | `References/CampfireTrade/` 不存在 | 历史上参考 Rest 选项和选牌 | 当前不能复核版本、程序集或 API |
| HextechRunes | `References/HextechRunes/` v0.9.1；`References/HextechRunes_Source/` | 多候选 Screen、Reward 保存、多人选择 | 版本较旧；binary 有 0.107.1/0.110.0/0.111.0 变体 |
| DrawAndGuessMod | `References/DrawAndGuessMod/` v0.10.0, min 0.113.0, RitsuLib >=0.6.13 | Ancient 独立按钮、Modal Screen、多人 UI | 使用 RitsuLib；源码就在主目录，无独立 `_Source` |

无法从现存文件确认的信息标为未知，不沿用旧文档中假定的目录结构。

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
- References 源码/manifest 明确为 3.4.8，Git 为 `master` @ `6fc4adb72556f2f30a57e540dbe7722ce0827aa8`（tag/describe `v3.4.8`），是升级审计对象，不是已采用依赖或可直接复制的 DLL。
- 当前 Workshop 安装中的 BaseLib 也是 v3.4.8（Workshop item `3737335127`）；它是实机运行依赖，仍不改变项目编译时锁定 3.4.5 的事实。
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
