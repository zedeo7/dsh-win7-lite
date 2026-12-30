# DSH Win7 Lite

> 极简 DSH 客户端，专为 Windows 7 设计；轻量、低依赖、便携优先。
>
> Minimal DSH client for Windows 7. Lightweight, low-dependency, portable-first.

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![Release](https://img.shields.io/badge/release-v0.1.0-green.svg)](https://github.com/zedeo7/dsh-win7-lite/releases/tag/v0.1.0)

DSH Win7 Lite 是一个社区实验项目，不是 DeepSeek 官方发布。它让 Windows 7 通过一个原生 WinForms 小客户端使用运行在现代主机上的 DeepSeek Harness（DSH）。

当前版本 `v0.1.0` 是**可运行的最小验证版（PoC）**：已验证最小聊天链路，但尚未在真实 Windows 7 上验收，也没有覆盖完整 DSH 桌面端功能。

## 它在做什么

```text
Windows 7 / WinForms 原生客户端
  DshNativeClient.exe（.NET Framework 4.8，C# 5）
        │  HTTP POST /v1/chat + Bearer token
        │  text/event-stream：session / status / activity / assistant / error / done
        ▼
现代 Windows 主机
  bridge.py（Python 3.9+ 标准库）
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
| [DshNativeClient.exe](DshNativeClient.exe) | 已编译的 WinForms 客户端（约 18 KB，anycpu） |
| [DshNativeClient.cs](DshNativeClient.cs) | 客户端源码，使用 C# 5 语法和 .NET Framework 类库 |
| [bridge.py](bridge.py) | Host 端桥接器，只依赖 Python 标准库 |
| [build.ps1](build.ps1) | 使用 Windows 自带的 csc.exe 重新编译客户端 |
| [CHANGELOG.md](CHANGELOG.md) | 版本变更与验证记录 |
| [LICENSE](LICENSE) | MIT License |

## 环境要求

- **主机：** 已安装并登录 DSH Desktop；Python 3.9 或更高版本可用。
- **客户端：** Windows 7 SP1 或更高版本，安装 **.NET Framework 4.8**。Win7 还需要能支持 TLS 1.2 的系统更新；仅本机 HTTP 回环测试时不需要 TLS。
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
- `--host`：默认只绑定 `127.0.0.1`。除非有可信 VPN、TLS 反向代理或其他隔离，否则不要直接绑定 `0.0.0.0`。
- `--verbose`：输出更多运行时诊断信息。
- `DSH_NATIVE_APP` / `TWINRELAY_DSH_HOME`：指定 DSH Desktop 安装目录，用于非默认安装路径。

桥接器会先握手一个 `dsh --profile sdk` 子进程。运行日志直接输出到启动它的终端。

## 启动客户端

双击 [DshNativeClient.exe](DshNativeClient.exe)，或从命令行预填连接信息：

```powershell
.\DshNativeClient.exe --server http://127.0.0.1:8766 --token "你的桥接令牌"
```

客户端界面提供：

- 服务器地址、访问令牌输入框和“保存配置”按钮；
- 当前会话编号和“新会话”按钮；
- 对话显示区、输入区、“发送”按钮；
- `Ctrl+Enter` 发送；状态栏显示处理中、步骤/工具活动和就绪/错误状态。

点击“保存配置”或发送消息时，配置会写入 `%APPDATA%\DshNativeClient\config.json`；令牌使用 Windows DPAPI 的 `CurrentUser` 范围加密。保存失败不会阻止当次聊天。

## 构建

客户端可用 .NET Framework 4.x 自带的 C# 5 编译器重新构建：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

脚本位于仓库根目录，会生成同目录下的 `DshNativeClient.exe`。默认使用 64 位 .NET Framework 的 `csc.exe`；输出为 anycpu，可供 32 位或 64 位 Windows 7 使用。

## 验证

桥接器运行后，可以用客户端内置的无界面自测：

```powershell
$out = Join-Path (Get-Location) 'selftest-output.txt'
.\DshNativeClient.exe --server http://127.0.0.1:8766 --token "你的桥接令牌" --selftest $out --message "Reply with exactly: WIN32_OK"
Get-Content $out
```

`v0.1.0` 在 Windows 11 主机上实际跑通的一次结果：

```text
session: {"sessionId":"09101f5f-f524-4f47-ab19-5ac64bd74675"}
status: {"status":"running"}
activity: {"type":"step/start"}
assistant: {"text":"WIN32_OK","seq":16}
activity: {"type":"step/end"}
activity: {"type":"turn/end"}
status: {"status":"idle"}
done: {"sessionId":"09101f5f-f524-4f47-ab19-5ac64bd74675"}
```

这次验证确认了“WinForms 客户端的网络/SSE 解析代码 → 桥接器 → 官方 SDK → 模型 → SSE 回传”的真实端到端链路，客户端退出码为 `0`。

**尚未验证：**

- 未在真实 Windows 7 机器或虚拟机上运行；
- 图形界面已编译，但没有完成可视化启动和点击交互验收。

因此请把它当作可运行的 POC，而不是已经完成兼容性和交互验收的成品。

## 当前限制

- **不是直连 DSH WebSocket：** 没有实现 DSH Web 的事件复用协议，接入的是官方 SDK 的 stdio JSON-RPC，再经桥接器转成 SSE。
- **不是逐 token 流式输出：** 桥接器在 SDK 发出完整的 `assistant/message` 事件时推送文字；步骤、工具调用、会话运行/空闲状态会更新。
- **单请求并发：** 同一桥接器一次只允许一个聊天请求，第二个请求会得到 HTTP 409。
- **功能范围很小：** 只有聊天文字、新会话和连接配置；没有会话列表/历史恢复、文件上传、图片、Markdown 富文本渲染、工具审批交互、权限切换、命令/技能面板或终端视图。
- **审批未实现：** SDK 默认可能处于 workspace-write / ask 策略；遇到需要用户批准的工具动作时，本 POC 没有审批 UI，请求可能被拒绝或结束。需要完整代理能力时，应优先使用 DSH Desktop 或官方 Web 入口。
- **没有内置 TLS、登录拦截或限流：** 桥接器只校验 Bearer 令牌，不是为公网直接暴露设计的。远程使用请走可信 VPN，或在前面加 TLS 反向代理并限制网络入口。
- **不自动重启 SDK 进程：** 进程退出后需要重启桥接器；错误会通过 SSE 报告，但不会自动恢复。
- **关闭客户端窗口不会取消回合：** 桥接器仍可能继续处理到空闲；再次连接后，本 POC 不向 UI 恢复会话历史。
- **Windows 7 尚未实测：** .NET Framework 4.8、WinForms 和 C# 5 理论上支持 Win7 SP1，但 TLS、字体、DPI 和具体补丁状态仍需在目标机验证。

## 安全提示

桥接器访问令牌等同于对 DSH SDK 工作区的控制权限。不要提交令牌、不要把桥接器直接暴露在不可信网络，也不要使用来历不明的预编译可执行文件。发布包中的 `DshNativeClient.exe` 对应的源码和构建脚本均在本仓库。

## 后续路线

1. 在真实 Windows 7 SP1 + .NET Framework 4.8 上实测并记录补丁要求；
2. 支持工具审批、取消和逐 token 流式输出；
3. 实现 DSH WebSocket 事件协议和历史会话，逐步替换自定义 SSE 桥接；
4. 如果主要目标是完整、稳定地使用全部 DSH 功能，继续使用 Win7 上的现代 Chromium（如 Supermium）访问 DSH 入口仍是更完整的方案。

## License

[MIT](LICENSE)
