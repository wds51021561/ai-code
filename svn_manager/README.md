# SvnManager · 多仓库 SVN 桌面客户端

独立于 IDE 的 SVN 管理工具：IDEA 只用 Git，SVN 交给它。支持同时管理多个 SVN 工作副本，且不会触碰 `.git`。

## 功能

| 功能 | 说明 |
| --- | --- |
| 多仓库工作区 | 左侧仓库树，显示版本、待提交数、冲突数；支持全部刷新 |
| 状态查看 | `svn status` 本地快速刷新；可选 `-u` 检查服务器 |
| 软件级过滤 | 按文件名/路径关键字、扩展名过滤状态列表；文件夹与 `.gitignore` 文件固定不显示；只影响界面显示，提交/还原等操作仅作用于可见项 |
| 视图切换 | 文件状态支持列表视图与文件树视图；列表分为「已追踪文件 / 未追踪文件」两块，树视图分为两个对应根节点；单链目录自动压缩为一行，目录三态勾选，勾选目录即勾选其下全部文件 |
| 框选批量勾选 | 列表中拖动框选多行后，点击任一已框选行的勾选框即可批量勾选/取消这些文件 |
| 双击比较差异 | 在文件列表或文件树中双击文件，调用 TortoiseSVN 打开该文件的差异比较；未纳入版本控制的文件会提示无法比较 |
| .gitignore 过滤 | 自动读取仓库根目录下的 `.gitignore`，与全局/项目规则合并后隐藏匹配文件；由过滤栏总开关控制 |
| 自定义过滤规则 | 全局 / 项目两级过滤规则 + 排除规则，语法与 `.gitignore` 一致；合并顺序：全局 → 项目 → `.gitignore` → 全局排除 → 项目排除；排除规则可重新显示被忽略目录下的文件 |
| 更新 | `svn update --accept postpone`，冲突不中断批量更新 |
| 提交 | 逐文件勾选、提交说明历史/模板、`-r HEAD:1` 日志 |
| 清理 | `svn cleanup`，解决 working copy locked |
| 还原 | `svn revert`（二次确认） |
| 冲突处理 | 冲突汇总，一键调起 TortoiseMerge 三方合并，完成后 `svn resolve --accept working` |
| 提交日志 | 列表 + 变更路径，双击查看版本差异（TortoiseProc） |
| 纳入版本控制 | 对勾选的未纳入文件批量执行 `svn add` |
| 认证 | 首次失败弹窗，Windows DPAPI 加密保存在本机 |
| 安全 | 所有命令 `--non-interactive`，密码在日志中打码，绝不操作 `.git` |
| 界面 | .NET 10 内置 Fluent 主题（浅色 / 夜间深色可切换）+ 卡片式布局；不引入第三方 UI 库，状态列表/文件树保持虚拟化 |
| 夜间模式 | 状态栏「夜间模式」一键切换深色主题，设置中保存偏好，重启后保持 |

## 环境要求

- Windows 10/11
- .NET 10 桌面运行时（自包含发布则不需要）
- TortoiseSVN（提供 `svn.exe`，冲突合并需要 `TortoiseMerge.exe`）

## 构建与运行

```powershell
dotnet build svn_manager/svn_manager.slnx
dotnet run --project svn_manager/src/SvnManager.App
```

## 测试

```powershell
dotnet test svn_manager/tests/SvnManager.Tests
```

测试包含真实 `svn` 集成用例（使用 `svnadmin create` + `file://` 临时仓库），覆盖中文文件名、批量 targets、提交/日志/状态往返。

## 发布单文件 exe

```powershell
dotnet publish svn_manager/src/SvnManager.App/SvnManager.App.csproj `
  -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -o svn_manager/dist
```

产物：`svn_manager/dist/SvnManager.App.exe`（默认数据目录 `%APPDATA%\SvnManager`）。

## 首次使用

1. 点击「+ 添加」，选择 SVN 工作副本根目录（包含 `.svn` 的目录）。
2. 如服务器需要认证，弹窗输入账号密码（DPAPI 加密保存）。
3. 选中仓库 → 「刷新」查看状态 → 勾选文件 → 填写说明 → 「提交选中文件」。

## 过滤规则

状态过滤栏中的「规则…」打开独立对话框，分为全局规则和当前项目规则，每一级都包含两个编辑区：

- **过滤规则**：命中后从「已追踪文件 / 未追踪文件」列表隐藏。
- **排除规则**：命中后强制显示，优先级最高，可重新显示被 `.gitignore` 或被过滤规则隐藏的文件，包括被忽略目录下的文件。

也可以勾选状态列表中的文件，点击底部「加入过滤规则」，弹窗选择加入全局规则或当前项目规则；工具会自动生成锚定到工作副本根目录的规则并立即刷新。

规则语法与 `.gitignore` 一致：一行一条，`#` 开头为注释，支持 `*`、`?`、`**`、`[]`、`/` 锚定和目录规则。合并顺序固定为：

```
全局过滤规则 → 项目过滤规则 → 项目根目录 .gitignore → 全局排除规则 → 项目排除规则
```

存储位置：

- 全局规则：`%APPDATA%\SvnManager\filter-rules.json`
- 项目规则：`%APPDATA%\SvnManager\repositories.json` 中对应仓库的 `filter` 节点
- `.gitignore`：只读取工作副本根目录，不修改

过滤只影响界面显示；提交、还原、删除等操作仍只作用于当前可见且已勾选的项。

## 与 IDEA / Git 混用的去冲突配置（重要）

同一目录同时存在 `.git` 和 `.svn` 时，IDEA 会同时识别两套 VCS，这是历史冲突的根源。彻底解决：

1. **IDEA 只保留 Git**：`Settings → Version Control → Directory Mappings` 删除 SVN 映射（或修改 `.idea/vcs.xml`，只保留 `<mapping directory="$PROJECT_DIR$" vcs="Git" />`）。
2. **Git 忽略 SVN 元数据**：在 git 仓库根 `.gitignore` 追加 `.svn/`。
3. 之后所有 SVN 操作只在本工具中进行，IDEA 内只做 Git 操作。

## 常见问题

**工作副本被锁定（E155004）**
→ 点击「清理」。仍失败时关闭 IDE 中占用文件的进程后重试。

**认证反复失败**
→ 检查账号是否对该仓库有权限；密码错误时删除 `%APPDATA%\SvnManager\credentials.dat` 后重新添加仓库。

**中文文件名 / targets 编码**
→ svn.exe 在 Windows 上按系统 ANSI 代码页读取 `--targets` 文件；工具已自动适配（少量文件直接命令行传参，大量文件用 ANSI 编码 targets 文件）。

**日志为空**
→ 工作副本根目录常停留在较低基线版本；工具已固定使用 `-r HEAD:1` 查询。

## 目录结构

```
svn_manager/
  src/SvnManager.App/
    Models/      数据模型（仓库、状态、日志、错误）
    Services/    SvnCli 进程封装、XML 解析、命令构建、配置/凭据存储、Tortoise 集成
    Themes/      基于 .NET 10 Fluent 的应用级样式（卡片、按钮、紧凑控件）
    ViewModels/  MVVM（CommunityToolkit.Mvvm）
    Views/       主窗口与对话框
  tests/SvnManager.Tests/
    SvnCommandBuilderTests  参数构建
    SvnXmlParserTests       XML 解析
    StatusFilterTests       软件级过滤
    StatusTreeNodeViewModelTests  文件树分组与勾选联动
    GitIgnoreMatcherTests   .gitignore 规则匹配
    FilterRuleMatcherTests  全局/项目规则合并、排除规则优先级
    FilterRulePatternTests  从勾选项生成过滤规则
    SvnIntegrationTests     真实 svn 往返
```

## 设计约束

- 只调用 `svn.exe` / `svnversion.exe` / `TortoiseMerge.exe` / `TortoiseProc.exe`，不实现 SVN 协议。
- 读取一律使用 `--xml`，不解析本地化的人类可读输出。
- 不自动 `svn add` 未勾选文件，不删除未勾选文件，所有破坏性操作二次确认。
- 界面主题基于 .NET 10 自带 Fluent，不引入 WPF-UI 等第三方 UI 库；对 Fluent 控件的显式样式必须 `BasedOn` 主题样式，否则会回退到旧版 Aero2 模板。
- 主题默认浅色（`App.xaml` 的 `ThemeMode="Light"`），夜间模式在运行时通过 `Application.ThemeMode` 切换（`Services/ThemeManager.cs`）；自定义颜色必须使用 `DynamicResource` 主题画刷，硬编码颜色在深色主题下会出现对比度问题。
- 状态列表与文件树保持行虚拟化；行模板内不使用阴影、模糊或逐行动画，避免大数据量下滚动性能下降。
