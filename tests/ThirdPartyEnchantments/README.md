# 第三方附魔证据库独立测试

此控制台测试链接正式证据库的 C# 文件，并使用所选宿主的 sts2、Harmony 和 GodotSharp 引用。配置工厂和日志是测试替身，注册读取使用真实 ModelDb 和测试来源映射。发行 DLL 通过 PE 元数据读取，无需加载第三方代码。

从 StS2 工作区根目录分别执行以下命令。GameBin 及末尾清单路径使用绝对路径。

```powershell
$project = (Resolve-Path 'MCEnchantingTable/tests/ThirdPartyEnchantments/ThirdPartyEnchantments.csproj').Path
$packages = (Resolve-Path 'References/ReleasedPackages').Path
$stable = (Resolve-Path 'Game_Resources/StS2_Decompiled_Stable_v0.111.1/.godot/mono/temp/bin/Debug').Path
$beta = (Resolve-Path 'Game_Resources/StS2_Decompiled_Beta_v0.115/.godot/mono/temp/bin/Debug').Path
dotnet run --project $project -c Release "-p:GameBin=$stable" -p:HostVariant=Stable -- $packages
dotnet run --project $project -c Release "-p:GameBin=$beta" -p:HostVariant=Beta -- $packages
```

测试覆盖发行 DLL 哈希、默认规则、固定和范围参数、预算、目录来源、顺序及缓存损坏。宿主注册测试使用合成关联，实机启动和多人不在此测试范围内。

第二阶段增加合成模型的准入、预览和标准 CardCmd.Enchant 测试。校验冻结输入 0 与生效 4、验证记录与卡牌范围、既有附魔及 CanEnchant 拒绝、异常和实际生效值不匹配。真实第三方游戏内验证另用隔离 Probe。

第三阶段增加未知合成模型自动准入、来源状态及程序集身份、原生规则置信度、稳定目录摘要、槽位掩码、模型去重、RNG 保护与 100,000 组概率模拟。

### 8B 原生零输入及预览回归入口

独立回归新增源程序集共享获取API的0→0规则、Fortress构造降级、Bite动态变量构造阻断和纯费用投影正反例。最新共134项；仍只证明开发契约，不替代实机完整效果验收。可选第二个命令行参数输出扫描证据JSON，便于增量核对，未提供时不生成额外报告。

## 核心图形宿主批次

在项目根目录顺序执行现有 `artifacts/phase3/Run-CoreAcceptance.ps1 -Suite Stable -Graphical -BatchLimit 20`，然后YuWan、Beta；两版共享宿主锁。每模型结果原子写入 `artifacts/shared-sessions/core-accept-<Suite>/admission-report.json`，同构建已通过应用自动跳过，失败可续跑。`-LegalityOnly`执行原生不适用／已附魔卡负向，`-DisplayOnly`只复核原生图标、名称和动态说明，不重复应用。展示修复后的case保存applicationEpoch及displayEvidenceRevalidated，明确复用原应用证据。

本批87为真实模型图形宿主自动化候选／确认，不等同87场战斗；8个窗口代表人工查看、历史效果、Run恢复及双端分别记录。不要把独立项目138断言等同真实游戏验收。

References更新后：固定历史元数据断言明确使用 `artifacts/shared-mod-archive/reference-baseline/INVENTORY.json` 中的0.4.14／0.10.3 fixture，当前正式0.4.15另有哈希及事件分类断言。该目录由本次验证前归档生成，不是新包运行来源；当前宿主只使用shared-mod-profiles中的选定正式包。独立回归最终各143项，不能与真实候选／战斗计数相加。
