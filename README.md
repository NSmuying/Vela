# Vela · 维拉

<p align="center">
  <b>让异地的设备，像在同一张内网里。</b><br/>
  联机对战 · 共享文件 · 远程访问内网服务 · 连 NAS / 开发机
</p>

<p align="center">
  <a href="https://github.com/NSmuying/vela/releases/latest"><img alt="release" src="https://img.shields.io/github/v/release/NSmuying/vela?color=5E8AFF&label=release"></a>
  <a href="LICENSE"><img alt="license" src="https://img.shields.io/badge/license-MIT-green"></a>
  <img alt="platform" src="https://img.shields.io/badge/client-Windows%2010%2F11-5E8AFF">
  <img alt="server" src="https://img.shields.io/badge/server-Windows%20%7C%20Linux-9E6CFF">
</p>

> 自带服务端的虚拟局域网工具：把异地的电脑、NAS、开发机接进同一个内网。
> 客户端只有一个 exe，服务端一条命令，数据只经过**你自己的服务器**。
> 支持 Windows / Linux（Ubuntu、Debian、CentOS、Rocky、统信、麒麟），可部署在阿里云、腾讯云、华为云等任何能开 UDP 端口的机器上。

![首页](docs/screenshots/home.png)

<p align="center">
  <img src="docs/screenshots/connect.png" width="48%" alt="连接" />
  <img src="docs/screenshots/transfer.png" width="48%" alt="文件传输" />
</p>

## 特性

| | |
|---|---|
| 🔌 **单文件客户端** | 一个 `Vela.exe`，无需 .NET 运行时之外的依赖（Win10/11 自带），绿色免安装 |
| ✅ **真连接校验** | 连上后必须收到 ≥3 次服务器回声才显示「已连接」——不会出现"显示连上但 ping 不通"的假连接 |
| 🔒 **端到端加密** | 密钥由「组名+密码」在本地派生，**从不上网**；每条包 HMAC 全覆盖，防篡改、防重放 |
| 🛡 **抗抓包攻击** | 三段式挑战应答 + cookie 绑 IP + 每 IP 限速，服务器不解密业务数据 |
| 🌐 **任意云可部署** | 阿里云 / 腾讯云 / 华为云 / 甲骨文 / 自家 NAS，只要有一台能开 UDP 端口的机器 |
| 🖥 **双系统服务端** | Linux 一条 `bash deploy.sh`，Windows 一个 `install-windows.ps1`，都带开机自启 |
| 🔍 **双端自检** | 客户端「诊断」页逐项体检；服务端 `--check` / `--selftest`（18 项协议自测） |
| 📜 **双端日志** | 客户端日志页可过滤/保存；服务端 `journalctl` + 可选本机日志网页（含 `/stats`） |
| 🔄 **自动更新** | 客户端内置更新器，校验 SHA256 后自替换重启 |
| 📤 **组内互传文件** | 拖进去就发：多文件排队、整个文件夹打包、断点续传、限速开关；SHA-256 校验，坏包自动丢弃 |
| 🩺 **一键上报** | 「日志」「关于」页一键把日志打包成报告，一键发到作者邮箱（也可自己复制粘贴） |
| 🎨 **不像命令行工具** | 深色卡片式界面、状态栏、成员列表、步骤进度、悬停反馈，第一次用也看得懂 |

## 快速开始

### 1. 下载

到 [Releases](https://github.com/YOURNAME/vela/releases/latest) 下载：

- **`Vela-win64.zip`** —— 客户端（给每个人）
- **`Vela-server.zip`** —— 服务端（只给组织者，放在你的云服务器上）

### 2. 装服务端（组织者，三分钟）

```bash
# 上传 Vela-server.zip 并解压后
cd server
sudo bash deploy.sh --port 9528 --group "Rolinn:换成你的长密码"
```

看到 `Active: active (running)` 就成功了。**别忘了在云控制台的安全组放行 UDP 9528。**

完整步骤（含三大云的安全组截图级说明、Windows 部署、手动部署）见
👉 [docs/服务端部署说明.md](docs/服务端部署说明.md)

### 3. 装客户端（每个人）

1. 解压 `Vela-win64.zip`
2. 有虚拟网卡就直接开 `Vela.exe`；没有就双击 `tools\安装虚拟网卡.bat`（**已装过会自动跳过，不会重复装**）
3. 打开 `Vela.exe` → 「连接」页填四项：
   - 服务器：`你的服务器IP:9528`
   - 组名 / 密码：和服务端 `groups.conf` 一致
   - 我的虚拟 IP：`192.168.12.2`（每人不同，`.3` `.4` …）
4. 点「连接」→ 看到绿色 **已连接** + **服务器回声测试 3/3** → 成功

详细步骤（含"怎么算装好了"和排错对照表）见
👉 [docs/客户端使用说明.md](docs/客户端使用说明.md)

### 4. 用起来

连上之后，你就和队友处在一个内网里了：

- **联机对战**：游戏里选「局域网」，房间列表里就能看见对方
- **传文件**：打开「传输」页，选好收件人，把文件/文件夹拖到左边即发（支持断点续传与限速）
- **访问内网服务**：直接访问对方的 `虚拟IP:端口`（NAS 后台、开发机 SSH、家里路由器……）

看不到对方的房间或服务？先看「诊断」页的自检结果，再对照 [客户端说明的排错表](docs/客户端使用说明.md)。

## 传文件有多快？（请一定读这一段）

Vela **不做任何限速**，但实际速度由三方共同决定：

| 决定因素 | 说明 |
|---|---|
| ① 你的上行带宽 | 家宽常见 20–50 Mbps，往往是最先撞到的那堵墙 |
| ② 对方的下载带宽 | 对方宽带的下行能力 |
| ③ **是否走了服务器中转** | 走中转时，上限就是**服务器的出网带宽** —— 云主机常见 1–5 Mbps |

- 双方能点对点直连（至少一方有可用公网映射）时，速度上限 ≈ `min(你的上行, 对方下行)`，可以很快。
- 双方都在运营商 CGNAT 后面时必须走服务器中转，此时**服务器带宽就是硬上限**。想让中转更快，就把服务器带宽（或按流量计费的带宽峰值）调大。
- 「传输」页每条记录都会标明走的是直连还是中转，以及实时速度和平均速度，方便你判断瓶颈在哪一段。

## 它是怎么工作的

```
       ┌──────────── 你的云服务器（Vela server，只中转）────────────┐
       │  1. 认证：HELLO → CHALLENGE → AUTH（挑战应答，cookie 绑 IP） │
       │  2. 介绍：把同组成员的 公网IP:端口 推给对方（MEMBERS）        │
       │  3. 中转：收到发给某成员的包，按 MAC 转发（不解密）           │
       └───────▲──────────────────────────────────────▲─────────────┘
               │ UDP                                        │ UDP
        ┌──────┴──────┐                            ┌────────┴──────┐
        │ 你的 Vela   │  加密的点对点/UDP 数据流    │ 队友的 Vela   │
        │ + TAP 网卡  │◄──────────────────────────►│ + TAP 网卡    │
        └─────────────┘                            └───────────────┘
               │                                          │
        192.168.12.2                               192.168.12.3
```

- **认证**：`master = SHA256("vela|v2|" + 组名 + "|" + 密码)`，证明用 HMAC 现算，密钥不上网
- **加密**：`密文 = 明文 XOR HMAC-SHA256(kEnc, IV||块号)`，`tag = HMAC-SHA256(kMac, 完整包头||IV||密文)[:16]`
- **抗重放**：每个成员一个 64 位滑动窗口
- **连接判定**：`ECHO` 往返 ≥3 次成功才置为「已连接」

协议细节见 [client/Vela.Core.cs](client/Vela.Core.cs) 顶部注释与 [server/vela_server.py](server/vela_server.py)。

## 自测（不连真服务器也能验证）

```powershell
# 服务端：环境自检 5 项 / 协议自测 18 项 / 端到端 23 项
python server\vela_server.py --check
python server\vela_server.py --selftest
python server\selftest.py

# 客户端：界面冒烟 + 生产链路握手 + 跨语言互操作 11 项
powershell -NoProfile -ExecutionPolicy Bypass -File client\build.ps1
.\client\ui_smoke.exe
.\client\link_selftest.exe 127.0.0.1:9610 testgrp pass123
.\client\interop2.exe 127.0.0.1:9600
```

当前状态：`--check 5/5` · `--selftest 18/18` · `selftest.py 23/23` · `interop 11/11` · `link 10/10` · 界面冒烟 PASS。

## 遇到问题

1. 先看客户端「诊断」页的自检结果 —— 它会告诉你是哪一步断了
2. 打开「日志」页，点**上报日志**：生成报告并填好收件人（或复制粘贴发给我们）
3. 也可以在 [Issues](https://github.com/NSmuying/vela/issues) 里提问，附上报告文件

> 反馈邮箱：**208193959@qq.com**

## 文件结构

```
Vela/
├── client/            客户端（C# 5 + WinForms，csc 直编，无外部依赖）
│   ├── Vela.Brand.cs    产品名/版本/仓库地址（发布前要改）
│   ├── Vela.Core.cs     协议、加密、TAP 网卡、连接状态机
│   ├── Vela.UI.cs       界面（自绘深色主题）
│   ├── Vela.Update.cs   自动更新（校验 SHA256）
│   ├── Vela.Transfer.cs 组内文件互传（分块 + SHA-256 校验）
│   ├── tools/           虚拟网卡安装助手（会检测，避免重复安装）
│   └── test/            冒烟、握手、互操作、截图
├── server/            服务端（Python 3 标准库，无第三方依赖）
├── docs/              使用说明、部署说明、安全说明、发布指南、截图
├── tools/package.ps1  一键打客户端包 + 服务端包 + SHA256 + update.json
└── .github/workflows/release.yml   打 tag 自动构建发布
```

## 安全

未签名程序可能被杀软误报，原理与自证方法见 👉 [docs/安全与杀软误报说明.md](docs/安全与杀软误报说明.md)。
每个 release 都附 `SHA256SUMS.txt`，下载后可本地校验。

已知限制（如实说明）：
- 密码强度直接决定加密强度（密钥由密码派生）——请用 12 位以上密码
- 服务器可见通信元数据（谁和谁在通信），但看不到内容
- UDP 不隐藏 IP
- 与 n2n / ZeroTier / 加速器共用同一块 TAP 网卡时会冲突，用前先退出它们

## 致谢

TAP-Windows 驱动来自 OpenVPN 社区（[tap-windows](https://github.com/OpenVPN/tap-windows6)，GPLv2）。

## 开源声明

- 本项目以 **MIT** 许可开源，**全部代码公开可审**：客户端 `client/`、服务端 `server/` 都在这个仓库里，Release 里的 exe 就是由 `.github/workflows/release.yml` 从这些源码直接构建的。
- **不收集任何信息**：没有账号体系、没有遥测、没有内置统计、不会在后台连接任何第三方服务器；客户端只会连接你自己填写的服务器地址。
- **日志只在本地**：日志留在你的电脑上，只有你主动点「上报日志」时才会生成报告文件并由你决定是否发送。
- 请**在合法范围内使用**，不要用它访问未授权的网络或规避网络管理。
- 问题与建议：[Issues](https://github.com/NSmuying/vela/issues) 或 208193959@qq.com

## 许可

[MIT](LICENSE) © Vela contributors

