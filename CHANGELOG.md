# Changelog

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
