# 代码结构与测试

拾光是一个用 C# 和 WPF 编写的 Windows 桌面程序。界面由代码创建，多个文件中的 `partial class Viewer` 共同组成主窗口。构建脚本直接编译目录下的 C# 文件，无需解决方案文件或 NuGet 还原。

## 从导入到导出

| 模块 | 文件 | 维护时要注意什么 |
| --- | --- | --- |
| 启动与浏览 | [App.cs](../src/App.cs)、[Library.cs](../src/Library.cs) | 主窗口先显示，再异步扫描。作品库保存关联路径、个人标记和筛选方案，扫描得到的作品行不随库保存。 |
| 读取与匹配 | [Data.cs](../src/Data.cs)、[Thumbs.cs](../src/Thumbs.cs) | 直接读取工作簿中的 XML，按文本 ID 关联媒体。索引和缩略图可重建。 |
| 筛选与统计 | [Metrics.cs](../src/Metrics.cs)、[Analysis.cs](../src/Analysis.cs)、[Stats.cs](../src/Stats.cs) | 数值筛选与统计共用区间解析。每个统计行保留相关作品，交叉表另存各单元格的作品集合，供反查使用。 |
| 界面与主题 | [Theme.cs](../src/Theme.cs)、[Overview.cs](../src/Overview.cs)、[Visuals.cs](../src/Visuals.cs)、[Table.cs](../src/Table.cs) | 深浅主题共用控件样式。图表、明细表和导出范围应保持一致。 |
| 对比与复盘 | [Compare.cs](../src/Compare.cs)、[Workspace.cs](../src/Workspace.cs) | 对比使用各期独立作品集合，收藏和进度按作品标识共享。 |
| 工作簿输出 | [Export.cs](../src/Export.cs) | 写入统计、关联明细和说明三页。保留文本 ID，避免覆盖已有文件。 |
| 跨设备迁移 | [Transfer.cs](../src/Transfer.cs)、[TransferUI.cs](../src/TransferUI.cs) | `.sgpack` 是带版本清单的 ZIP，使用相对路径和 SHA-256 文件校验。隔离恢复、拒绝路径越界和重复条目，验证源表后保存作品库，导入前保留独立备份。 |
| 品牌和首次启动 | [Brand.cs](../src/Brand.cs)、[Assets](../src/Assets) | 图标作为 EXE 资源内嵌，构建时同时写入 Windows 图标；关于窗口和空库页共用品牌图形。 |

产品版本权威来源为 `Viewer.ProductVersion`，当前为 3.2.0；窗口、程序集版本和迁移包产品版本复用此常量。迁移协议版本独立维护，当前为 1。

修改统计维度时，请一并检查 [使用指南](usage.md) 中的统计规则、表头、图表提示、反查范围和导出列。可用 [README](../README.md) 中的模拟数据复现问题。

## 构建

在 Windows x64、.NET Framework 4.8 和 PowerShell 7 环境中，从项目根目录执行命令。默认输出为根目录的 `拾光.exe`。要保留当前程序，可指定另一个文件名或已有目录下的完整路径。

```powershell
pwsh -NoProfile -File .\build.ps1 -Output .\拾光-调试.exe
```

正式构建只编译 `src/*.cs`，入口为 `Viewer.Main`。测试构建额外编译 `tests/*.cs`，入口为 `ReviewRunner.Main`。脚本使用 .NET Framework 自带的 64 位 C# 编译器，添加新代码时请用本项目的脚本确认语法兼容性。

## 运行测试

```powershell
pwsh -NoProfile -File .\build.ps1 -Test
```

脚本在系统临时目录新建独立文件夹，每个阶段运行一个测试进程。默认测试无需个人作品库。WPF 窗口和截图测试需要 Windows 桌面环境。任一阶段失败或超过 180 秒，脚本会以非零状态退出。

| 阶段 | 覆盖范围 |
| --- | --- |
| [fixtures](../tests/Fixtures.cs) | 生成两份各 200 行的工作簿、图片、视频占位文件和元数据。 |
| [smoke](../tests/Smoke.cs) | 首次空库、后台读取、索引复用、筛选方案、复盘、两榜和多期比较、万条记录的矩阵计数。 |
| [browse](../tests/BrowseChecks.cs) | 作品匹配、翻图、搜索、收藏、笔记保存和缺少素材的情况。 |
| [analysis](../tests/Validation.cs) | 图表、明细、反查、话题组合、导出、深浅主题和窗口布局。 |
| [warm](../tests/BrowseChecks.cs) | 缩略图预生成及逐张回读，输出缓存查询耗时。 |
| [review](../tests/ReviewChecks.cs) | 作品库恢复、保存冲突、196 种交叉组合、576 种时段设置、表格布局和导出内容等 23 项检查。 |
| [transfer](../tests/TransferChecks.cs) | 源路径失效后的跨目录恢复、共享源表去重、媒体及元数据、个人记录和方案、空库、取消清理、损坏校验、重复条目、路径越界、未来协议及导出失败保护。 |
| [brand](../tests/BrandChecks.cs) | 无外置资源时的品牌图标加载、透明角和空库恢复入口。 |

### 保留模拟数据和截图

```powershell
pwsh -NoProfile -File .\build.ps1 -Test -KeepTestFiles
```

临时目录见命令最后一行。各阶段的输出和错误分别保存在 `.log` 和 `.err` 文件中。README 使用模拟测试生成的 `v2-overview.png` 和 `v2-heatmap-light.png`，分别对应 `docs/images/overview.png` 和 `docs/images/matrix.png`。如需更新截图，先核对画面只含模拟数据。模拟视频只检查类型识别，实际播放需要另行手测。

### 可选的本地榜单复核

```powershell
pwsh -NoProfile -File .\build.ps1 -Test -UseLocalLibrary
```

此模式只运行 `review`。它从根目录的 `作品库.json` 读取榜单名称、路径、工作表和类目，在临时目录重建关联，不复制收藏和笔记。需要原始工作簿及素材目录可访问。部分检查取决于数据内容，例如话题数量不足时会跳过云图切换检查。

本地复核期间，临时目录可能含真实路径、缩略图、导出明细和错误日志。默认结束时清理。排查问题时若选择保留文件，请勿直接上传临时目录。

## 提交前检查

1. 运行正式构建和默认测试。修改视频、文件选择或系统交互时，另用本地样本手动验证。
2. 查看 `git status --short --untracked-files=all` 和 `git diff --cached --stat`，确认待提交文件没有个人素材、缓存、导出、备份或本机路径。
3. 根目录采用允许列表。新增根目录文件时，同步检查 [忽略规则](../.gitignore)。新功能和问题复现尽量使用可生成的模拟数据。
