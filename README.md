# DSH Win7 Lite

> 极简 DSH 客户端，专为 Windows 7 设计；轻量、低依赖、便携优先。
>
> Minimal DSH client for Windows 7. Lightweight, low-dependency, portable-first.

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![Release](https://img.shields.io/badge/release-v0.2.0-green.svg)](https://github.com/zedeo7/dsh-win7-lite/releases/tag/v0.2.0)

DSH Win7 Lite 是一个社区实验项目，不是 DeepSeek 官方发布。它让 Windows 7 通过一个原生 WinForms 小客户端使用运行在现代主机上的 DeepSeek Harness（DSH）。

当前版本 `v0.2.0` 重点升级了图形界面和 **Pinggy 公网 HTTPS 模式**。它仍然是最小聊天链路的 PoC，不是完整的 DSH 桌面端替代品。

![DSH Win7 Lite v0.2.0 界面预览](docs/preview.png)

> 预览由真实 WinForms 控件离屏渲染。图中的示例地址和令牌不是有效凭据。

## v0.2.0 更新重点

- **更友好的原生界面：** 左侧连接区加右侧对话区、圆角聊天气泡、连接状态点、空状态引导和更清晰的输入区。
- **面向 Pinggy 临时隧道：** 单独突出 HTTPS 地址、测试连接和地址更新流程；收到 HTTP 502 时直接提示“Pinggy 地址可能已更新”。
- **失败不丢草稿：** 发送失败或连接中断后，原消息会回到输入框，更新地址后可以直接重试。
- **安全默认值：** 公网地址必须使用 `https://`，只有本机回环地址允许 `http://`；令牌仍用 Windows DPAPI 仅保存在本机。
- **更容易排查：** 新增“显示令牌”、“复制对话”、“右键复制单条消息”和命令行 `--check` 健康检查。
- **更清晰的源码结构：** 拆分为 `src/Controls.cs`、`src/ChatForm.cs`、`src/Protocol.cs`、`src/Program.cs`，构建时强制使用 UTF-8 源码编码。

## 它在做什么

```text
Windows 7 / WinForms 原生客户端
  DshNativeClient.exe（.NET Framework 4.8，C# 5）
        │  HTTPS（Pinggy 等公网隧道时）
        │  HTTP POST /v1/chat + Bearer token
        │  text/event-stream：session / status / activity / assistant / error / done
        ▼
公网 HTTPS 隧道（例如 Pinggy 临时隧道）
        ▼
现代 Windows 主机
  bridge.py（Python 3.9+ 标准库，只监听本机）
        │  stdin/stdout，新行分隔的 JSON-RPC 2.0
        ▼
  DSH Desktop 自带 CLI / 官方 SDK profile（--profile sdk）
        │
        ▼
  DeepSeek 模型
```

Win7 端不嵌入浏览器、WebView2 或旧版 IE 控件，也不安装 DSH 本体、Node.js、Python。桥接器运行在已安装并登录 DSH Desktop 的主机上。

> **协议范围：** 这是自研的“原生客户端 + Host 桥接器”实现，下层调用 DSH 官方 SDK JSON-RPC；Win7 与桥接器之间使用本项目自定义的 HTTP/SSE 协议。它不是 DSH Web WebSocket 协议的直接实现，也不是完整 DSH Desktop 的替代品。

桥接器使用独立的官方 SDK profile 进程，不接管桌面端当前会话；桥接器停止时，它启动的 SDK 子进程也会关闭。

## 文件

| 文件 | 作用 |
| --- | --- |
| [DshNativeClient.exe](DshNativeClient.exe) | 已编译的 WinForms 客户端（约 51 KB，anycpu） |
| [src/ChatForm.cs](src/ChatForm.cs) | 主窗口、Pinggy 连接流程、会话和输入区 |
| [src/Controls.cs](src/Controls.cs) | 圆角按钮、卡片、聊天气泡和状态点等原生控件 |
| [src/Protocol.cs](src/Protocol.cs) | 配置存储、HTTPS/SSE 客户端、健康检查和友好错误映射 |
| [src/Program.cs](src/Program.cs) | 入口、`--check`、`--selftest` 和 `--preview` |
| [bridge.py](bridge.py) | Host 端桥接器，只依赖 Python 标准库 |
| [build.ps1](build.ps1) | 使用 Windows 自带的 csc.exe 重新编译客户端 |
| [docs/preview.png](docs/preview.png) | v0.2.0 界面预览 |
| [CHANGELOG.md](CHANGELOG.md) | 版本变更与验证记录 |
| [LICENSE](LICENSE) | MIT License |

## 环境要求

- **主机：** 已安装并登录 DSH Desktop；Python 3.9 或更高版本可用。
- **客户端：** Windows 7 SP1 或更高版本，安装 **.NET Framework 4.8**。Win7 还需要能支持 TLS 1.2 的系统更新。
- **公网模式：** 主机侧已运行桥接器和一个可信的 HTTPS 隧道（例如 Pinggy），并取得当前有效的公网 HTTPS 地址。
- **SDK profile：** 首次由桥接器启动时会生成 `%USERPROFILE%\.dsh\profiles\sdk`。

客户端不需要安装程序，但需要系统已有的 .NET Framework 4.8，因此“低依赖”不等于单文件自带全部运行时。

## 启动桥接器

在主机上，从本仓库目录执行：

```powershell
python bridge.py --host 127.0.0.1 --port 8766 --cwd C:\你的\工作区
```

不传 `--token` 时，桥接器会在 `%LOCALAPPDATA%\DshNativeBridge\token` 生成或读取随机令牌；首次生成时会打印令牌，后续可从该文件读取。

也可以显式传入口令：

```powershell
python bridge.py --port 8766 --token "请换成一个足够长的随机令牌"
```

或使用令牌文件：

```powershell
python bridge.py --port 8766 --token-file C:\path\to\token.txt
```

可选参数：

- `--provider`、`--model`、`--reasoning-effort`：传给 SDK 的模型路由和推理档位，默认 `deepseek-account`、`deepseek-flash`、`low`。
- `--host`：默认只绑定 `127.0.0.1`。不要把桥接器直接绑定到公网网卡。
- `--verbose`：输出更多运行时诊断信息。
- `DSH_NATIVE_APP` / `TWINRELAY_DSH_HOME`：指定 DSH Desktop 安装目录，用于非默认安装路径。

桥接器会先握手一个 `dsh --profile sdk` 子进程。运行日志直接输出到启动它的终端。

## 通过 Pinggy 使用公网模式

推荐的结构是：

```text
Win7 客户端 ── HTTPS ──> Pinggy 临时隧道 ──> 127.0.0.1:8766（桥接器）──> DSH SDK
```

步骤：

1. 主机上启动桥接器，让它只监听 `127.0.0.1:8766`。
2. 主机上通过可信的 HTTPS 反向隧道（例如 Pinggy）把 `127.0.0.1:8766` 暴露出去，取得当前 HTTPS 地址。
3. 在客户端左侧“服务器 URL”粘贴该 HTTPS 地址。
4. 在“访问令牌”粘贴主机令牌；默认位置是 `%LOCALAPPDATA%\DshNativeBridge\token`。
5. 点击“测试连接”，显示绿色“已连接”后点击“保存配置”。
6. 在下方输入消息，使用“发送”或 `Ctrl+Enter`。

Pinggy 免费匿名隧道属于临时入口：

- 地址大约每 60 分钟到期，也可能在会话中更新；免费层存在带宽限制。
- 免费模式不保证稳定在线；用于重要任务时，请选择更可靠的隧道或私有 VPN。
- **客户端不会自动获取新地址。** 收到 HTTP 502 时，请把新的地址粘贴到左侧，再点“测试连接”；令牌通常保持不变。
- 客户端会自动保留失败的输入草稿。更新地址后可以直接重试，不会要求重新输入整段消息。
- 只有本机回环地址允许使用 `http://`，公网地址会被强制要求 `https://`。

## 启动客户端

双击 [DshNativeClient.exe](DshNativeClient.exe)，或从命令行预填连接信息：

```powershell
.\DshNativeClient.exe --server https://你的隧道地址 --token "你的桥接令牌"
```

界面说明：

- **连接卡片：** 显示 Pinggy HTTPS 模式标记、连接状态点、测试按钮、服务器 URL、访问令牌和提示信息。
- **测试连接：** 在后台执行健康检查，不会卡住界面；成功后显示延迟和模型。
- **新会话：** 清空当前屏幕并开始新的会话 ID。
- **发送：** 流式事件到达时立即显示状态和回答；一次只允许一个请求。
- **错误气泡：** HTTP 502、401、409、503、TLS 错误和连接中断都有对应的中文提示。
- **复制对话 / 右键复制：** 可复制整段对话或单条消息。
- **保存配置：** 配置写入 `%APPDATA%\DshNativeClient\config.json`；令牌使用 Windows DPAPI 的 `CurrentUser` 范围加密。即使不点保存，发送消息或关闭窗口时也会保存。

## 构建

客户端可用 .NET Framework 4.x 自带的 C# 5 编译器重新构建：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

脚本会自动查找 64 位或 32 位的 .NET Framework 4.x 编译器，编译 `src` 下的全部 C# 文件，并在仓库根目录生成 [DshNativeClient.exe](DshNativeClient.exe)。输出为 anycpu，可供 32 位或 64 位 Windows 7 使用。

## 验证

桥接器运行后，可以先做健康检查：

```powershell
.\DshNativeClient.exe --server http://127.0.0.1:8766 --token "你的桥接令牌" --check
```

再做一次真实的聊天链路自测：

```powershell
$out = Join-Path (Get-Location) 'selftest-output.txt'
.\DshNativeClient.exe --server http://127.0.0.1:8766 --token "你的桥接令牌" --selftest $out --message "Reply with exactly: WIN32_OK"
Get-Content $out
```

`v0.2.0` 在 Windows 11 主机上用本机桥接器实际跑通的结果包括：

```text
DSH native health OK  model=deepseek-flash  bridge=0.1.0  latency_ms=21
```

```text
session: {"sessionId":"5bd2d50e-12b3-42d3-aad9-bde0b1a462c3"}
status: {"status":"running"}
activity: {"type":"step/start"}
assistant: {"text":"WIN32_UI_OK","seq":16}
activity: {"type":"step/end"}
activity: {"type":"turn/end"}
status: {"status":"idle"}
done: {"sessionId":"5bd2d50e-12b3-42d3-aad9-bde0b1a462c3"}
```

验证确认了“新版客户端网络/SSE 解析代码 → 桥接器 → 官方 SDK → 模型 → SSE 回传”的最小端到端链路，退出码为 `0`，并验证错误令牌会返回中文的 401 提示。

`v0.2.0` 也已用当前运行的 Pinggy HTTPS 隧道执行 `--check` 并成功返回健康信息。

界面方面，`v0.2.0` 已由真实 WinForms 控件离屏渲染生成预览图。**尚未验证 / 已知边界：**

- `v0.1.0` 已在真实 Windows 7 机器上启动并发起 HTTPS 请求；当时因 Pinggy 免费隧道地址轮换收到过 502。完整聊天在真实 Win7 上的最终验收仍需继续。
- `v0.2.0` 尚未在真实 Win7 上逐项点击验收。
- 图形界面的自动化测试目前覆盖了视觉渲染和网络层，未覆盖所有按钮点击状态。

因此请把它当作可运行、可继续开发的 POC，而不是已经完成全部兼容性和交互验收的成品。

## 当前限制

- **不是直连 DSH WebSocket：** 没有实现 DSH Web 的事件复用协议，接入的是官方 SDK 的 stdio JSON-RPC，再经桥接器转成 SSE。
- **不是逐 token 流式输出：** 桥接器在 SDK 发出完整的 `assistant/message` 事件时推送文字；步骤、工具调用、会话运行/空闲状态会更新。
- **单请求并发：** 同一桥接器一次只允许一个聊天请求，第二个请求会得到 HTTP 409。
- **功能范围很小：** 只有聊天文字、新会话和连接配置；没有会话列表/历史恢复、文件上传、图片、Markdown 富文本渲染、工具审批交互、权限切换、命令/技能面板或终端视图。
- **不自动续期 Pinggy：** 隧道地址的获取和更新由主机侧负责。客户端只提供快速测试、错误说明和草稿保留。
- **审批未实现：** SDK 默认可能处于 workspace-write / ask 策略；遇到需要用户批准的工具动作时，本 POC 没有审批 UI，请求可能被拒绝或结束。需要完整代理能力时，应优先使用 DSH Desktop 或官方 Web 入口。
- **隧道服务商可见流量：** 公网 HTTPS 的 TLS 在隧道服务商处终止，不是端到端私有 VPN。桥接器只校验 Bearer 令牌；不要用它传输高度敏感的内容。
- **不自动重启 SDK 进程：** 进程退出后需要重启桥接器；错误会通过 SSE 报告，但不会自动恢复。
- **关闭客户端窗口不会取消回合：** 桥接器仍可能继续处理到空闲；再次连接后，本 POC 不向 UI 恢复会话历史。
- **Windows 7 完整验收尚未完成：** .NET Framework 4.8、WinForms 和 C# 5 支持 Win7 SP1，但 TLS、字体、DPI 和具体补丁状态仍需在目标机验证。

## 安全提示

桥接器访问令牌等同于对 DSH SDK 工作区的控制权限。请同时保密服务器 URL 和访问令牌，不要提交令牌、不要把桥接器直接暴露在不可信网络，也不要使用来历不明的预编译可执行文件。发布包中的 `DshNativeClient.exe` 对应的全部源码和构建脚本均在本仓库。

需要更强隐私时，应使用私有 VPN、Tailscale/WireGuard 之类的组网，或自有域名加 Cloudflare Named Tunnel / Access；不要在公网直接暴露桥接器的 HTTP 端口。

## 后续路线

1. 在真实 Windows 7 SP1 + .NET Framework 4.8 上完成 v0.2.0 的逐项验收；
2. 支持工具审批、取消和逐 token 流式输出；
3. 实现 DSH WebSocket 事件协议和历史会话，逐步替换自定义 SSE 桥接；
4. 研究更稳定的远程隧道方案和自动续期提示，但仍保留“地址变更后一键测试”的工作流；
5. 如果主要目标是完整、稳定地使用全部 DSH 功能，继续使用 Win7 上的现代 Chromium（如 Supermium）访问 DSH 入口仍是更完整的方案。

## License

[MIT](LICENSE)
