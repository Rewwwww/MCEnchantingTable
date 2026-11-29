# MCEnchantingTable Agent Guide

本文件是新开发会话的入口。Codex 工作目录通常是 `D:\AAAPKBC\Files\Mods\StS2`，Git 根目录是其下的 `MCEnchantingTable`；开始工作前必须用 `git rev-parse --show-toplevel` 复核，不要把父目录当作仓库。

## 阅读顺序

1. `docs/PROJECT_STATUS.md`：当前代码、验证状态、阻塞项与下一步。
2. `docs/DESIGN.md`：玩法目标、规则与明确不做的范围。
3. `docs/DEV_NOTES.md`：工程结构、构建方式、保存/多人/RNG 等踩坑。
4. `docs/UNIFIED_SETTINGS_V2.md`：配置 schema、默认值、迁移及设置 UI。
5. `docs/REFERENCE_MODS.md`：只读参考 Mod 的可用证据与限制。

若文档冲突：实际代码代表“已实现状态”；`PROJECT_STATUS.md` 代表最近审计结论；`DESIGN.md` 代表预期行为。不要把设计目标误报为已实现，也不要仅因代码尚未实现就擅自改变设计。

## 项目结构

- `Loader/`：无游戏 API 静态引用的入口、宿主识别、变体加载和类型关联。
- `MCEnchantingTableCode/`：Stable/Beta 共用的 Content 源码；版本差异收敛在 Compatibility/Patch 层。
- `MCEnchantingTable.csproj`：Loader 与最终发布编排。
- `MCEnchantingTable.Content.csproj`：分别编译 Stable、Beta Content。
- `MCEnchantingTable/`：PCK 资源、图片、音频和 `eng`/`zhs` 本地化。
- `config/MCEnchantingConfig.json`：默认 Gameplay Config 的唯一资源真源。
- `docs/`：设计、状态、工程记录和参考调查。

以上相对路径均以 Git 根目录 `MCEnchantingTable/` 为起点。业务源码子目录职责：`Ancient/`、`RestSite/` 管入口和机会；`Enchanting/` 管候选、Session、应用和安全规则；`Models/`、`Rewards/`、`Rules/` 管遗物、奖励和发书；`Networking/`、`Patches/` 管同步与注入；`Config/` 管统一设置；`UI/` 管 Godot 界面；`Assets/` 集中资源路径；`Compatibility/` 收敛版本差异。

## 开发资源

根目录：`D:\AAAPKBC\Files\Mods\StS2`

- 当前已安装游戏资源：`Game_Resources/`
- v0.1.5 已适配并发布的基线：`StS2_Decompiled_Stable_v0.107`、`StS2_Decompiled_Beta_v0.111`
- 当前工作树构建目标：`StS2_Decompiled_Stable_v0.111.1`、`StS2_Decompiled_Beta_v0.114`
- 仅供静态源码审计的 Beta 中间快照（没有适配、构建、实机测试或发布）：`StS2_Decompiled_Beta_v0.113.1`
- 参考 Mod：`References/`
- 当前唯一游戏安装：`D:\AAAPKBC\Apps\Steam\steamapps\common\Slay the Spire 2`。2026-11-25 审计时 `release_info.json` 为 v0.114.0、commit `a7b9a9c0`，Steam appmanifest 为 `BetaKey=public-beta`。
- 当前没有独立 Stable/Beta 双安装；Steam 分支复用同一目录。Stable v0.111.1 只能以保留的反编译/程序集快照审计，不能把当前安装当 Stable 实机环境。
- 当前 Workshop 实机包：`D:\AAAPKBC\Apps\Steam\steamapps\workshop\content\2868840\3789781705`。

当前 csproj 默认引用 Stable v0.111.1 / Beta v0.114 快照，构建已通过，实机回归和发布待完成。

详细程序集、输出和部署路径只在 `docs/DEV_NOTES.md` 维护；参考 Mod 的实际清单只在 `docs/REFERENCE_MODS.md` 维护。

## 开发规范

- Loader 架构已冻结；只有明确证据表明 Loader 有问题时才修改。
- 一个发布包必须同时包含 Loader、Stable Content、Beta Content 和共享 PCK。
- Stable/Beta 业务逻辑共用；差异只放在兼容层或条件编译处。
- 使用原版 `CardCmd.Enchant`、`EnchantmentModel`、保存和网络链，不重写原版附魔。
- Gameplay RNG 必须确定且可同步；UI/音效随机不得推进 Run RNG。
- 玩家可见文本必须走 Localization；颜色走原版关键词高亮机制。
- 新增设置前检查术语与同义键复用，嵌套栏目沿用统一缩进。修改后检查双语、层级和控件对齐，详见 docs/UNIFIED_SETTINGS_V2.md。
- 资源路径集中在 Assets 管理，不在业务代码散写 `res://`。
- 不直接修改 canonical model；候选只保存纯数据，不缓存 UI、纹理或 mutable model。
- 保持立即 SL 与正常保存语义：附魔结果和机会消费拥有相同持久化生命周期。
- 多人中只给本地 chooser 打开个人 UI，Host 负责权威 Gameplay Config 和结果验证。
- 不自动 commit、push、tag 或发布 Workshop。

## 修改与验证

- 编辑文件使用小范围、可审查的修改；保护用户已有工作树内容。
- 常规构建：`dotnet build .\MCEnchantingTable.csproj`
- 发布构建：`dotnet publish .\MCEnchantingTable.csproj -c ExportRelease`
- 文档任务至少运行 `git diff --check`，并确认修改范围。
- 编译成功不等于实机兼容；Stable/Beta、单人/多人、Save/Continue/SL 要分别记录“已验证”或“待验证”。

## 新会话初始化检查

新会话在提出方案或编辑前必须：

1. `Set-Location D:\AAAPKBC\Files\Mods\StS2\MCEnchantingTable`，检查 `git rev-parse --show-toplevel`、分支、status、最近提交和现有 diff；不得覆盖当前六份未提交文档。
2. 按本文给出的顺序完整阅读六份文档，并把 `PROJECT_STATUS` 中“已实现/已验证/待确认”分开。
3. 读取两个 csproj、`Sts2PathDiscovery.props`、manifest 和变体 manifest，确认实际引用和本文的构建目标一致。
4. 读取当前游戏 `release_info.json` 和 Steam appmanifest；不要根据安装目录名猜分支。
5. 枚举 `Game_Resources/` 和 `References/`，确认目标版本和依赖快照仍存在。
6. 若任务涉及构建，先验证所选版本 Debug bin 的 `sts2.dll`、Harmony、GodotSharp；若涉及实机，先确认真正加载的是开发 `mods/` 还是 Workshop 目录。
7. 只在证据支持时继续新版兼容修复；不得自动 build/publish/commit/push/tag。

## 当前关键警告

- 当前 Loader 按 release_info 精确匹配 v0.111.1 与 v0.114.0。实机验证同包双变体选择后再评估发布。
- 本地 NuGet 基线仍是 BaseLib 3.4.5；References 中的 BaseLib 源码已更新到 3.4.8，尚未完成采用与回归。
- 第三方卡牌/附魔兼容层、铁砧、多附魔和问号事件尚未实现。
- 任何不确定结论都应标为“待确认”，并附实际文件或反编译源码证据。
- 仓库根目录的 `on README.md MCEnchantingTable.Content.csproj` 是已跟踪的旧 diff 文本，不是 csproj、README 或构建脚本；未经专项清理任务不要使用或删除。
