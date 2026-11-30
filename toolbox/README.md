# Toolbox

本地优先的开发者工具箱。顶部标签页用于承载不同工具，当前实现：**接口请求（API Client）** 与 **AI 助手（网页 AI 聚合）**。

## 功能

- GET / POST / PUT / PATCH / DELETE / HEAD / OPTIONS
- 服务前缀：在请求方式后选择「服务」变量作为基础地址，下拉只汇总所有环境中标记为服务的变量，发送时按当前环境取值
- 服务变量：环境变量可标记为「服务」，只出现在请求路径前缀的下拉中
- Query、Headers 表格编辑，URL 查询参数自动拆分
- Body：none / JSON / Text / form-urlencoded / form-data（文本字段）
- Auth：Bearer / Basic / API Key（Header 或 Query）
- 环境变量与全局变量，`{{变量名}}` 插值，敏感值遮罩
- 请求头模板：配置页维护多组可复用请求头，请求页可绑定多个模板，发送时按当前环境解析变量
- 请求历史、收藏、请求草稿自动保存
- 响应状态、耗时、大小、Headers、JSON 高亮、原始响应
- 请求详情：实际 URL、最终请求头、请求体、插件执行日志
- 请求扩展：HMAC-SHA256 签名、AES-256-GCM 加解密
- 超时、HTTPS 证书校验、HTTP 代理
- AI 助手：内嵌 ChatGPT、Claude、DeepSeek、Kimi、豆包等网页 AI，站点独立登录态
- 支持自定义站点、启用 / 停用、在系统浏览器打开、清除登录数据
- 每个站点使用独立 `persist:` 分区，应用重启后登录态保留；最多同时保留 3 个页面实例
- 深色 / 浅色主题
- 工作区导入 / 导出

> AI 站点页面由各服务商提供。部分站点可能限制嵌入式登录（例如使用 Google 账号登录 Gemini），此时请使用页签工具栏的「在浏览器打开」。应用不会读取或修改站点的登录凭据。

## 技术栈

| 层 | 选型 |
| --- | --- |
| 桌面壳 | Electron + electron-vite + electron-builder |
| 前端 | React 19 + TypeScript + Vite |
| 样式 | Tailwind CSS 4 + lucide-react |
| 编辑器 | CodeMirror 6 |
| 状态 | Zustand |
| 校验 | Zod |
| 请求引擎 | Node `undici`（主进程发送，无 CORS 限制） |
| 内嵌网页 | Electron `<webview>` + 每站点独立 `persist:` 分区 |
| 存储 | SQLite（程序同级 `data/toolbox.db`，开发模式为项目根目录 `data/toolbox.db`） |
| 测试 | Vitest |

## 开发

要求：Node.js >= 22.12。

```bash
npm install
npm run dev        # 开发模式
npm test           # 单元测试
npm run typecheck  # 类型检查
npm run build      # 构建 renderer + main + preload
npm run package    # 打包 Windows NSIS 安装包
```

> 安装包未配置代码签名证书，Windows SmartScreen 可能提示未知发布者。

> 如果 Electron 二进制下载失败，可设置镜像后重新安装：
>
> ```powershell
> $env:ELECTRON_MIRROR="https://npmmirror.com/mirrors/electron/"
> node node_modules/electron/install.js
> ```
>
> 如果打包时 electron-builder 依赖下载失败，可设置：
>
> ```powershell
> $env:ELECTRON_BUILDER_BINARIES_MIRROR="https://npmmirror.com/mirrors/electron-builder-binaries/"
> ```

## 目录结构

```text
toolbox/
├─ data/                   # 运行时生成的数据库（自动创建，不纳入版本控制）
├─ resources/              # 应用图标等资源
├─ electron.vite.config.ts
├─ shared/                 # 前后端共享类型、默认值、Zod Schema、插件元数据
├─ src/
│  ├─ main/                # Electron 主进程
│  │  ├─ index.ts          # 窗口、IPC、生命周期
│  │  ├─ storage.ts        # 数据库生命周期、导入导出
│  │  ├─ workspace-db.ts   # SQLite 工作区读写
│  │  ├─ ai/               # AI webview 安全配置、会话、IPC
│  │  └─ request/
│  │     ├─ pipeline.ts    # 变量解析 → 认证 → 插件 → 发送 → 响应处理
│  │     ├─ plugins.ts     # HMAC / AES 插件实现
│  │     └─ headers.ts
│  ├─ preload/             # contextBridge 白名单 API
│  └─ renderer/src/
│     ├─ tools/
│     │  ├─ registry.ts    # 工具注册表，自动生成顶部标签页
│     │  ├─ api-client/    # 接口请求工具
│     │  └─ ai-hub/        # 网页 AI 聚合工具
│     ├─ components/       # 通用 UI
│     ├─ store/            # Zustand 状态
│     └─ lib/
└─ out/                    # 构建产物
```

## 扩展工具

在 `src/renderer/src/tools/` 下新建工具目录，然后在 `src/renderer/src/tools/registry.ts` 注册：

```ts
{
  id: 'json-formatter',
  title: 'JSON 工具',
  description: '格式化与对比 JSON',
  icon: Braces,
  component: lazy(() => import('./json-formatter'))
}
```

顶部标签页会自动生成，不需要修改应用壳。

## 扩展请求插件

插件接口位于 `src/main/request/plugins.ts`：

```ts
export interface RequestPlugin {
  id: string
  beforeSend?: (context: RequestPluginContext, config: Record<string, unknown>) => void
  afterResponse?: (context: ResponsePluginContext, config: Record<string, unknown>) => string
}
```

添加步骤：

1. 在 `shared/plugins.ts` 中添加插件元数据、配置模板和配置说明（渲染层自动生成配置界面）。
2. 在 `src/main/request/plugins.ts` 中实现 `beforeSend` / `afterResponse`。
3. 将实现注册到 `PLUGIN_IMPLEMENTATIONS`。

执行顺序：

```text
变量解析 → 认证 → 插件 beforeSend（按列表顺序）→ 发送
     → 响应体读取 → 插件 afterResponse（逆序）→ 返回渲染层
```

插件配置值同样支持 `{{变量}}`，并在主进程执行前解析。

## 环境变量

- 全局变量始终生效。
- 当前环境变量覆盖全局同名变量。
- 支持 URL、Params、Headers、Body、Auth、插件配置。
- 值为空或未启用的变量会被忽略。
- 敏感变量在界面中遮罩显示；工作区导出文件包含真实值，请妥善保管。

## 数据与安全

- 所有工作区数据保存在 SQLite 数据库 `data/toolbox.db`（WAL 模式，规范化多表结构）：打包运行时位于可执行文件同级的 `data` 目录，开发模式下位于项目根目录的 `data` 目录。首次启动时若新位置没有数据库，会自动从旧的 Electron `userData/toolbox.db` 复制一份，原文件保留不删除。工作区导入 / 导出仍使用 JSON 文件。
- 请求由主进程发送，仅允许 `http://` / `https://`。
- 响应体最多读取 15 MB，超出部分会标记截断。
- 渲染进程启用 `contextIsolation`、`sandbox`，关闭 `nodeIntegration`，并通过 CSP 限制资源。
- 外部链接使用系统浏览器打开，禁止在应用内导航。
