# Changelog

## [v0.2.0] - 2026-12-30

面向 Pinggy 等临时 HTTPS 公网隧道的图形界面升级。

### 新增

- 重新设计 WinForms 界面：双栏布局、圆角聊天气泡、连接状态点、空状态引导和更清晰的消息输入区。
- 独立的 Pinggy HTTPS 连接卡片：服务器 URL、测试连接、状态、延迟、模型和令牌显示切换。
- 友好的网络错误映射：HTTP 502/401/409/503、TLS 错误、超时和连接中断均有中文说明。
- 失败时自动保留输入草稿，更新 Pinggy 地址后可以重试。
- 公网地址强制 HTTPS，只有本机回环地址允许 HTTP。
- 复制整段对话、右键复制单条气泡、新会话和连接测试。
- 命令行 `--check` 健康检查入口。
- 离屏界面预览 `--preview` 和 [docs/preview.png](docs/preview.png)。
- 多文件源码结构 `src/Controls.cs`、`src/ChatForm.cs`、`src/Protocol.cs`、`src/Program.cs`。

### 变更

- 客户端版本升级为 `v0.2.0`；桥接器协议仍为 `0.1.0`，继续使用既有 `/v1/health` 和 `/v1/chat`。
- 构建脚本支持 64 位或 32 位 .NET Framework 4.x 编译器，并强制以 UTF-8 编码读取源码。
- 加入 `/v1/...` 路径和 URL 格式检查，避免误填接口地址。

### 已验证

- Windows 11 主机上，`--check` 通过本机桥接器返回 `model=deepseek-flash`、`bridge=0.1.0`。
- 通过当前 Pinggy HTTPS 隧道执行 `--check` 健康检查成功。
- 错误令牌的 `--check` 返回中文 401 提示。
- `--selftest` 经本机桥接器收到 `assistant: WIN32_UI_OK`、`idle` 和 `done`，退出码为 `0`。
- 界面预览由真实 WinForms 控件离屏渲染，中文、标题栏和底部提示显示正常。

### 已知限制

- v0.1.0 已在真实 Windows 7 上启动并发起 HTTPS 请求，但当时 Pinggy 免费隧道地址轮换造成 HTTP 502；v0.2.0 尚待真实 Win7 上的逐项点击验收。
- 图形界面自动化未覆盖所有按钮点击状态。
- 仍不是 DSH Web WebSocket 直连协议；不是逐 token 流式输出；未实现工具审批、历史会话、上传等完整桌面功能。
- 不自动续期或发现新的 Pinggy 地址；免费隧道存在时限、带宽和可靠性限制。

## [v0.1.0] - 2026-12-30

首个公开的最小验证版。

### 新增

- .NET Framework 4.8 / C# 5 WinForms 原生客户端 `DshNativeClient.exe`。
- Host 端 `bridge.py`，通过官方 DSH SDK JSON-RPC 驱动独立会话。
- 基于 HTTP/SSE 的最小聊天协议，支持会话、运行状态、步骤活动、助手文本和错误事件。
- 配置保存与 Windows DPAPI `CurrentUser` 令牌加密。
- 内置 `--selftest` 端到端自测入口。
- MIT License 和完整运行说明。

### 已验证

在 Windows 11 主机上跑通：客户端网络/SSE 解析 → 桥接器 → 官方 SDK 子进程 → 模型 → SSE 回传。自测退出码为 `0`，收到 `assistant: WIN32_OK`，并正常收到 `idle` 与 `done`。

### 已知限制

- 尚未在真实 Windows 7 环境中实测。
- 图形界面尚未完成可视化操作验收。
- 当前协议为自定义 HTTP/SSE 桥接，不是 DSH Web WebSocket 直连协议。
- 不是逐 token 流式输出；未实现工具审批、历史会话、上传等完整桌面功能。
- 桥接器无内置 TLS、限流或公网防护。

[v0.1.0]: https://github.com/zedeo7/dsh-win7-lite/releases/tag/v0.1.0
[v0.2.0]: https://github.com/zedeo7/dsh-win7-lite/releases/tag/v0.2.0
