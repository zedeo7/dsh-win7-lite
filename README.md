# DSH Win7 Lite

> 极简 DSH 客户端，专为 Windows 7 设计；轻量、低依赖、便携优先。
>
> Minimal DSH client for Windows 7. Lightweight, low-dependency, portable-first.

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![Release](https://img.shields.io/badge/release-v0.3.0-green.svg)](https://github.com/zedeo7/dsh-win7-lite/releases/tag/v0.3.0)

DSH Win7 Lite 是一个社区实验项目，不是 DeepSeek 官方发布。它让 Windows 7 通过一个原生 WinForms 小客户端使用运行在现代主机上的 DeepSeek Harness（DSH）。

当前版本 `v0.3.0` 在 v0.2.0 图形界面的基础上，新增了**签名地址公告与自动检测**：Pinggy 免费地址变化后，客户端会自动发现新地址、填入左侧“服务器 URL”、测试连接并保存，不需要手动查找和粘贴。

![DSH Win7 Lite v0.3.0 界面预览](docs/preview.png)

> 预览由真实 WinForms 控件离屏渲染。图中的示例地址和令牌不是有效凭据。

## v0.3.0 更新重点

- **自动发现新地址：** 客户端验证 RSA-SHA256 签名公告后，自动填入 Pinggy 新地址；已有令牌时会自动测试连接，成功后自动保存。
- **自动触发时机：** 启动约 7 秒后首次检测，之后每 3 分钟检查；收到 HTTP 502、网络/TLS 错误时立即检测；也可点击左侧“检测新地址”。
- **安全验证：** 检查公告 schema、有效期、Pinggy HTTPS 域名白名单和内置公钥签名。无效、过期或被篡改的公告会被拒绝，不会自动填入。
- **主机端自动重连：** [`host/Pinggy-Watch.ps1`](host/Pinggy-Watch.ps1) 监视 Pinggy SSH 会话，断线后自动重连、提取新 URL，用 DPAPI 保护的私钥签名并推送到 `relay` 分支。
- **公告只含地址：** 签名公告不包含访问令牌；客户端仅在地址公告验证通过后，才用已有令牌测试连接。
- **保留手动兜底：** 自动检测不可用时，仍可手动粘贴地址并点击“测试连接”。之前的双栏界面、错误气泡、草稿保留和 DPAPI 本地令牌存储全部保留。

## 它在做什么

```text
Win7 客户端 ──> 签名地址公告（GitHub relay 分支）──> 验证签名和有效期
     │                                                     │
     │                     自动填入新 URL、自动测试并保存 ◄──┘
     │
     └── HTTPS ──> Pinggy 隧道 ──> 127.0.0.1:8766（bridge.py）──> DSH 官方 SDK
```

- **控制信息**只包括当前 Pinggy 地址和签名，不包含访问令牌。
- **聊天内容**继续通过 HTTPS 隧道传输，使用 `Authorization: Bearer` 访问桥接器。
- **签名私钥**只保存在主机上，以 Windows DPAPI 的 `CurrentUser` 范围加密。

Win7 端不嵌入浏览器、WebView2 或旧版 IE 控件，也不安装 DSH 本体、Node.js、Python。桥接器和公告监视程序运行在已登录 DSH Desktop 的主机上。

> **协议范围：** 这是自研的“原生客户端 + Host 桥接器”实现，下层调用 DSH 官方 SDK JSON-RPC；Win7 与桥接器之间使用本项目自定义的 HTTP/SSE 协议。它不是 DSH Web WebSocket 协议的直接实现，也不是完整 DSH Desktop 的替代品。

## 文件

| 文件 | 作用 |
| --- | --- |
| [DshNativeClient.exe](DshNativeClient.exe) | 已编译的 WinForms 客户端（anycpu） |
| [src/ChatForm.cs](src/ChatForm.cs) | 主窗口、自动检测定时器、错误恢复和会话 |
| [src/Controls.cs](src/Controls.cs) | 圆角按钮、卡片、聊天气泡和状态点 |
| [src/Discovery.cs](src/Discovery.cs) | 签名地址公告下载、RSA 验证和自动填入数据 |
| [src/Protocol.cs](src/Protocol.cs) | 配置存储、HTTPS/SSE 客户端、健康检查和错误映射 |
| [src/Program.cs](src/Program.cs) | 入口、`--check`、`--discover`、`--selftest` 和 `--preview` |
| [bridge.py](bridge.py) | Host 端桥接器，只依赖 Python 标准库 |
| [host/Pinggy-Watch.ps1](host/Pinggy-Watch.ps1) | 主机端 Pinggy 监视、重连、签名和公告发布 |
| [host/README.md](host/README.md) | 主机端监视程序与签名密钥说明 |
| [build.ps1](build.ps1) | 使用 Windows 自带的 csc.exe 重新编译客户端 |
| [docs/preview.png](docs/preview.png) | v0.3.0 界面预览 |
| [CHANGELOG.md](CHANGELOG.md) | 版本变更与验证记录 |
| [LICENSE](LICENSE) | MIT License |

## 环境要求

- **客户端：** Windows 7 SP1 或更高版本，安装 **.NET Framework 4.8**。Win7 还需要能支持 TLS 1.2 的系统更新。
- **主机：** 已安装并登录 DSH Desktop；Python 3.9 或更高版本可用。
- **自动发现：** 客户端能够通过 HTTPS 访问 GitHub 的 `relay` 公告，或用户自行提供签名的公告地址。
- **主机监视程序：** Windows PowerShell 5.1、OpenSSH 客户端、Git 凭据管理器，以及可推送仓库的 GitHub 凭据。
- **SDK profile：** 首次由桥接器启动时会生成 `%USERPROFILE%\.dsh\profiles\sdk`。

客户端不需要安装程序，但需要系统已有的 .NET Framework 4.8。

## 启动桥接器

在主机上，从本仓库目录执行：

```powershell
python bridge.py --host 127.0.0.1 --port 8766 --cwd C:\你的\工作区
```

不传 `--token` 时，桥接器会在 `%LOCALAPPDATA%\DshNativeBridge\token` 生成或读取随机令牌；首次生成时会打印令牌，后续可从该文件读取。

也可以用 `--token` 或 `--token-file` 明确指定。其他可选参数：

- `--provider`、`--model`、`--reasoning-effort`：传给 SDK 的模型路由和推理档位。
- `--host`：默认只绑定 `127.0.0.1`。不要把桥接器直接绑定到公网网卡。
- `--verbose`：输出更多运行时诊断信息。
- `DSH_NATIVE_APP` / `TWINRELAY_DSH_HOME`：指定 DSH Desktop 安装目录。

桥接器会先握手一个 `dsh --profile sdk` 子进程。

## 自动检测与自动更新

### 客户端如何自动填入

客户端默认读取本仓库 `relay` 分支的签名公告。公告示例结构：

```json
{
  "schema": 1,
  "url": "https://xxxx.run.pinggy-free.link",
  "issuedAt": "2026-12-30T08:50:03Z",
  "expiresAt": "2026-12-30T10:05:03Z",
  "signature": "Base64 RSA-SHA256 signature"
}
```

验证规则：

1. 只接受受支持的公告 schema。
2. 只接受 `https://*.run.pinggy-free.link` 或 `https://*.free.pinggy.net`。
3. 检查签发时间和过期时间。
4. 使用客户端内置公钥验证 `schema + URL + issuedAt + expiresAt` 的 RSA-SHA256 签名。
5. 验证失败时显示“地址公告签名无效”或“已过期”，并拒绝自动填入。

成功检测到与当前不同的地址后：

- 服务器 URL 会自动填入左侧输入框。
- 如果访问令牌已填写，客户端自动调用 `/v1/health` 测试新地址。
- 测试成功后自动把新 URL 和令牌保存到 `%APPDATA%\DshNativeClient\config.json`。
- 如果令牌尚未填写，会保留新 URL 并提示填写令牌。
- 失败时草稿仍会保留；用户可点击“发送”重试，客户端不会自动重发失败消息。

后台定时检测只在当前地址为空或是受信任的 Pinggy 地址时进行；如果用户手动配置了其他服务器，自动检测不会覆盖它。点击“检测新地址”会立即执行一次手动检测。

### 主机端自动重连与签名

主机上运行：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\host\Pinggy-Watch.ps1
```

该脚本会：

- 启动并监视 Pinggy 免费 HTTPS SSH 隧道；
- SSH 断开或到期后自动重连；
- 从输出中提取新的 `*.run.pinggy-free.link` 地址；
- 使用 DPAPI 保护的 RSA 私钥签名公告；
- 推送到仓库的 `relay` 分支；
- 在公告到期前自动续签。

详细的主机端配置、密钥管理和手动 `-OnceUrl` 发布方式见 [host/README.md](host/README.md)。监视程序不是 Windows 服务，也不会自动开机启动；主机需要保持开机并让该进程继续运行。

### 这个版本默认信任谁

预编译客户端内置的是本仓库维护者的公告公钥，默认公告地址也是本仓库的 `relay` 分支。因此：

- 使用预编译 EXE 时，它自动跟随的是本仓库维护者发布的地址。
- 如果 fork 并自行托管桥接器，需要生成自己的 RSA 密钥对、替换 `src/Discovery.cs` 中的公钥和默认公告 URL、重新编译，并使用自己的 `relay` 分支。
- 只想手动使用自己的 Pinggy 地址时，可直接粘贴 URL；公告验证失败不会影响手动模式。

### 手动兜底

如果 GitHub 不可达、公告过期或主机监视程序未运行：

1. 从主机获取当前 Pinggy HTTPS 地址。
2. 粘贴到左侧“服务器 URL”，令牌通常保持不变。
3. 点击“测试连接”，显示“已连接”后再发送消息。

只有本机回环地址允许使用 `http://`，公网地址会被强制要求 `https://`。

## 启动客户端

双击 [DshNativeClient.exe](DshNativeClient.exe)，或从命令行预填：

```powershell
.\DshNativeClient.exe --server https://你的隧道地址 --token "你的桥接令牌"
```

即使不填服务器地址，只要填写令牌，启动后自动检测也会尝试填入公告中的当前地址。配置写入 `%APPDATA%\DshNativeClient\config.json`，令牌使用 Windows DPAPI 的 `CurrentUser` 范围加密。

界面提供：

- Pinggy HTTPS 连接卡片、状态点、测试连接、自动检测与帮助链接；
- 启动后自动检测新地址、502 时立即检测、自动测试并保存；
- 圆角聊天气泡、复制对话、右键复制单条消息和新会话；
- HTTP 502/401/409/503、TLS、超时和连接中断的中文错误说明；
- 请求失败时恢复草稿，避免重新输入。

## 构建

客户端可用 .NET Framework 4.x 自带的 C# 5 编译器重新构建：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

脚本会自动查找 64 位或 32 位的 .NET Framework 4.x 编译器，编译 `src` 下的全部 C# 文件（包括 `Discovery.cs`），并在仓库根目录生成 [DshNativeClient.exe](DshNativeClient.exe)。输出为 anycpu，可供 32 位或 64 位 Windows 7 使用。

## 命令行诊断

```powershell
# 验证并显示签名公告中的当前地址
.\DshNativeClient.exe --discover

# 使用自定义公告地址（测试时可用本机 HTTP；正式用途必须 https）
.\DshNativeClient.exe --discover --discovery-url https://example.com/relay.json

# 检查桥接器健康
.\DshNativeClient.exe --server http://127.0.0.1:8766 --token "你的桥接令牌" --check

# 真实对话自测
$out = Join-Path (Get-Location) 'selftest-output.txt'
.\DshNativeClient.exe --server http://127.0.0.1:8766 --token "你的桥接令牌" --selftest $out --message "Reply with exactly: WIN32_OK"
Get-Content $out
```

## v0.3.0 已验证

- **自动检测通过：** 客户端 `--discover` 读取 `relay` 分支的签名公告并返回当前地址。
- **篡改拒绝通过：** 将公告 URL 改成另一个合法 Pinggy 域名但保留旧签名，客户端退出失败并拒绝填入；非 Pinggy 地址也会被拒绝。
- **主机重连验证通过：** 两次人为终止监视程序所持有的 Pinggy SSH 会话，监视程序都自动重连并发布不同的新地址，客户端立即发现新 URL。
- **真实 WinForms 自动填入通过：** 服务器字段为空的窗口启动约 11 秒后，字段自动变为当前公告地址，连接状态自动显示“已连接”。
- **从失效地址恢复通过：** 用过期 Pinggy 地址启动窗口后，客户端自动检测并替换成新地址，约 6.5 秒恢复“已连接”。
- **真实对话自测通过：** `--selftest` 收到 `assistant: WIN32_AUTO_OK`、`idle` 和 `done`，退出码为 `0`。
- **公网健康检查通过：** 用自动发现的新地址请求 `/v1/health` 返回 HTTP `200`。
- **界面预览：** 真实 WinForms 控件离屏渲染正常，新增“检测新地址”和“如何自动更新？”链接显示完整。

**仍待验证：**

- v0.3.0 尚未在真实 Windows 7 机器上逐项点击验收。
- v0.1.0 曾在真实 Windows 7 上启动并发起 HTTPS 请求，当时遇到 Pinggy 免费隧道地址轮换导致的 502。
- 主机端自动重连测试是在 Windows 11 上通过人为终止 SSH 进程模拟的，不代表所有网络故障都已被覆盖。

## 当前限制

- **自动检测依赖公告源：** 如果客户端无法访问 GitHub/公告、签名验证失败或公告过期，自动填入会失败；手动粘贴仍然可用。
- **不自动重发消息：** 地址自动更新和连接测试成功之后，失败的原消息会留在输入框中，需要用户点击发送。
- **主机监视程序不自动开机启动：** 需要主机保持运行，或自行把它注册为服务/计划任务。
- **免费隧道限制：** Pinggy 免费匿名隧道有约 60 分钟时限、共享带宽和可靠性限制；自动重连只保证重新建立入口，不保证不掉线。
- **不是直连 DSH WebSocket：** 仍是官方 SDK JSON-RPC + 自定义 SSE 桥接。
- **不是逐 token 流式输出：** 在完整的 `assistant/message` 事件到达时显示文字。
- **功能范围有限：** 没有历史会话列表、文件上传、图片、Markdown 富文本渲染、工具审批、权限切换或终端视图。
- **审批未实现：** SDK 默认的 workspace-write / ask 策略下，需要批准的工具动作可能被拒绝。
- **隧道服务商可见流量：** TLS 在隧道服务商处终止，不是端到端私有 VPN。
- **关闭客户端不会取消回合；** 重新打开后不恢复旧 UI 对话历史。
- **Win7 完整验收仍待进行。**

## 安全提示

- 访问令牌和服务器 URL 共同构成对桥接器的访问能力，请勿分享。
- 公告只包含 URL、时间和签名；访问令牌不会发布到 GitHub。
- 地址公告使用 RSA-SHA256 签名并受有效期和域名白名单约束，防止伪造地址诱导客户端把令牌发给攻击者。
- 私钥以 DPAPI 保护，只存在于主机当前用户配置目录，不进入仓库或发布包。
- 不要在不可信网络上直接暴露桥接器的 HTTP 端口；如需更强隐私，使用私有 VPN、Tailscale/WireGuard，或自有域名加 Cloudflare Access。
- 只运行来自本仓库源码构建或官方 Release 校验一致的可执行文件。

## 后续路线

1. 在真实 Win7 上完成 v0.3.0 验收；
2. 支持工具审批、取消和逐 token 流式输出；
3. 引入真正的 DSH WebSocket 会话协议和历史会话；
4. 增加自动重连进度提示、可配置的公告源和更稳定的隧道选项；
5. 如只需完整稳定地使用 DSH，继续考虑 Win7 上的现代 Chromium + dsh-pocket 入口。

## License

[MIT](LICENSE)
