# Vela

**自建服务器的虚拟局域网与组内文件传输工具**

[![release](https://img.shields.io/github/v/release/NSmuying/Vela?style=flat-square)](https://github.com/NSmuying/Vela/releases)
[![license](https://img.shields.io/github/license/NSmuying/Vela?style=flat-square)](LICENSE)
[![platform](https://img.shields.io/badge/platform-Windows%20%7C%20Linux-4c6ef5?style=flat-square)](#系统要求)

Vela 通过在终端之间建立加密隧道，将位于不同网络环境的设备纳入同一虚拟局域网，并在此基础上提供组内文件传输能力。服务端由使用者自行部署于自有云主机或内网服务器，不经过任何第三方节点。

典型用途：局域网联机、跨地域文件交换、内网服务访问、远程调试与协助。

![首页](docs/screenshots/home.png)

<p align="center">
  <img src="docs/screenshots/connect.png" width="48%" alt="连接" />
  <img src="docs/screenshots/transfer.png" width="48%" alt="文件传输" />
</p>

## 功能概览

| 能力 | 说明 |
|---|---|
| 单文件客户端 | 仅一个 `Vela.exe`，无需安装 .NET 运行时，绿色部署 |
| 连接校验 | 建立会话后须通过服务端回声测试，未通过不得进入「已连接」状态 |
| 认证与加密 | 以「组名 + 密码」本地派生密钥，密钥不上传；报文完整性由 HMAC 覆盖 |
| 抗重放与限速 | 64 位滑动窗口拒绝重放报文；按来源 IP 令牌桶限速 |
| 部署自由度高 | 支持阿里云、腾讯云、华为云及自建主机，仅需放通一个 UDP 端口 |
| 服务端跨平台 | Linux 提供 `deploy.sh`，Windows 提供 `install-windows.ps1`，均支持开机自启 |
| 双向自检 | 客户端「诊断」页逐项检查；服务端提供 `--check` 与 `--selftest` |
| 双向日志 | 客户端日志页支持级别与关键字过滤；服务端输出至日志文件，可选本机日志页 |
| 文件传输 | 多文件队列、文件夹打包、断点续传、限速、SHA-256 校验 |
| 自动更新与回退 | 校验 SHA-256 后自替换并重启；更新弹窗支持「稍后提醒 / 本版本不再提醒」；每次更新自动留存旧版本，可在「历史版本」中一键回退 |

## 系统要求

| 组件 | 要求 |
|---|---|
| 客户端 | Windows 10 / 11（x64 或 x86）；需管理员权限以配置虚拟网卡 |
| 服务端 | Python 3.6 及以上；Linux（Ubuntu、Debian、CentOS、Rocky、统信、麒麟）或 Windows 10 / Server 2016 及以上 |
| 网络 | 服务端需一个可放通的 UDP 端口（默认 9528）；客户端可访问该端口 |

## 用命令直接下载

不想手动找链接的话，两种包都有对应的命令。

**Windows（客户端或服务端）**

```powershell
# 下载客户端包到当前目录的 Vela-client 并解压
powershell -ExecutionPolicy Bypass -File tools\download.ps1 -Part client -Unzip

# 下载服务端包到 D:\vela-server 并解压
powershell -ExecutionPolicy Bypass -File tools\download.ps1 -Part server -Dest D:\vela-server -Unzip

# 指定版本；或从镜像源下载
powershell -ExecutionPolicy Bypass -File tools\download.ps1 -Part client -Version v1.2.0
powershell -ExecutionPolicy Bypass -File tools\download.ps1 -Part client -BaseUrl https://你的镜像域名/vela
```

脚本会校验 `SHA256SUMS.txt` 里的哈希，不匹配就删除文件并报错。

**Linux 服务端（一条命令，无需先上传）**

```bash
curl -fsSL https://raw.githubusercontent.com/NSmuying/Vela/main/server/get-server.sh | \
  sudo bash -s -- /opt/vela 9528 "组名:密码"
```

它会下载最新的 `Vela-server.zip`、校验哈希、解压到 `/opt/vela`，然后用你给的端口和组名直接调 `deploy.sh` 完成安装。

**纯 curl 下载**（不校验，自己核对 SHA-256）

```bash
curl -fL -O https://github.com/NSmuying/Vela/releases/latest/download/Vela-server.zip
curl -fL -O https://github.com/NSmuying/Vela/releases/latest/download/Vela-win64.zip
```

## 快速开始

### 一、下载

访问 [Releases](https://github.com/NSmuying/Vela/releases/latest) 获取以下文件：

| 文件 | 用途 | 分发对象 |
|---|---|---|
| `Vela-win64.zip` | 客户端 | 每名使用者 |
| `Vela-server.zip` | 服务端 | 仅部署管理员 |

### 二、部署服务端（管理员，约三分钟）

```bash
# 上传 Vela-server.zip 并解压后
cd server
sudo bash deploy.sh --port 9528 --group "myteam:设置一个足够长的密码"
```

输出 `Active: active (running)` 即部署成功。随后须在云控制台安全组中放通 UDP 9528 入方向。

完整步骤（含三大云安全组配置、Windows 部署、手动部署、验收标准）见
[docs/服务端部署说明.md](docs/服务端部署说明.md)。

### 三、安装客户端（每名使用者）

1. 解压 `Vela-win64.zip`。
2. 若系统已存在 TAP-Windows 虚拟网卡，直接运行 `Vela.exe`；否则执行 `tools\安装虚拟网卡.bat`（脚本会检测，已安装则跳过，不会重复安装）。
3. 在「连接」页填写四项参数：

   | 参数 | 取值 |
   |---|---|
   | 服务器 | `服务器公网IP:9528` |
   | 组名 | 与服务端 `groups.conf` 一致 |
   | 密码 | 与服务端 `groups.conf` 一致 |
   | 我的虚拟 IP | `192.168.12.2` 起，每人不同 |

4. 点击「连接」，状态显示绿色「已连接」且回声测试通过，即为成功。

详细步骤（含安装完成判定、故障对照表）见
[docs/客户端使用说明.md](docs/客户端使用说明.md)。

### 四、使用

连接成功后，设备间可互访虚拟 IP。局域网联机、文件共享、远程访问等操作与同一物理网络内一致。

若游戏或应用未显示房间，请先在「诊断」页执行自检，并对照
[客户端说明的故障处理章节](docs/客户端使用说明.md#9-故障处理)。

## 工作原理

```
        ┌──────────── 服务端（Vela server，仅中转）────────────┐
        │  1. 认证：HELLO → CHALLENGE → AUTH（挑战应答，cookie 绑定 IP）│
        │  2. 名册：向组内成员推送对端公网地址与虚拟 IP（MEMBERS）      │
        │  3. 转发：按目的 MAC 转发报文，服务端不解密业务数据           │
        └───────▲──────────────────────────────────────▲─────────────┘
                │ UDP                                        │ UDP
        ┌──────┴──────┐                            ┌────────┴──────┐
        │ 客户端 A    │  加密点对点 / UDP 数据流    │ 客户端 B      │
        │ + TAP 网卡  │◄──────────────────────────►│ + TAP 网卡    │
        └─────────────┘                            └───────────────┘
```

- 认证阶段不建立服务端状态，未通过认证的来源无法触发资源分配。
- 业务报文端到端加密，服务端仅充当中转，无法读取应用数据。
- 直连优先；直连不可用时自动切换为服务端中转，界面中明确标识当前链路类型。

## 自测

以下命令在项目根目录执行，用于验证构建与协议正确性。

```bash
# 服务端环境自检、协议自检、协议联调
python server/vela_server.py --version
python server/vela_server.py --check
python server/vela_server.py --selftest
python server/selftest.py
```

```powershell
# 客户端编译与生产链路自测（无需管理员权限）
powershell -NoProfile -ExecutionPolicy Bypass -File client\build.ps1
$env:VELA_SKIP_TAP = '1'
.\client\link_selftest.exe 127.0.0.1:9610 组名 密码
```

当前版本自测结果：环境自检 5/5、协议自检 18/18、协议联调 23/23、生产链路 10/10、文件传输 11/11。

## 目录结构

```
Vela/
├─ client/                 客户端（C# 5，单文件编译）
│  ├─ Vela.Brand.cs        品牌与版本常量
│  ├─ Vela.Core.cs         协议、加密、虚拟网卡、连接状态机
│  ├─ Vela.Transfer.cs     文件传输与报告生成
│  ├─ Vela.Update.cs       自动更新
│  ├─ Vela.UI.cs           界面
│  ├─ driver/              TAP-Windows 安装包
│  ├─ tools/               虚拟网卡安装助手
│  └─ test/                自测程序
├─ server/                 服务端（Python 标准库）
│  ├─ vela_server.py       服务端主程序
│  ├─ selftest.py          协议联调测试
│  ├─ deploy.sh            Linux 一键部署
│  └─ install-windows.ps1  Windows 部署
├─ docs/                   文档
├─ tools/                  打包与发布脚本
└─ .github/workflows/      持续集成与发布流水线
```

## 安全模型

1. 组密钥由「组名 + 密码」经 SHA-256 派生，仅存在于客户端内存，不通过网络传输。
2. 接入须通过三段式挑战应答：服务端下发随机数与绑定来源 IP 的 cookie，客户端以组密钥计算 HMAC 证明。
3. 业务报文使用计数器模式密钥流加密，并以 HMAC 覆盖完整报文头，篡改任一字段即被丢弃。
4. 每个会话维护 64 位重放窗口，重复序列号一律丢弃。
5. 未通过认证的来源不占用服务端状态，并按 IP 限速，降低放大与洪水攻击风险。
6. 服务端不持有明文密钥，无法解密业务数据。

已知限制：本工具提供的是受密码保护的私有网络，不替代企业级零信任方案；密码强度直接决定组的安全性，请使用足够长的随机密码。

## 文档

| 文档 | 适用对象 |
|---|---|
| [客户端使用说明](docs/客户端使用说明.md) | 使用者 |
| [服务端部署说明](docs/服务端部署说明.md) | 部署管理员 |
| [测试验收清单](docs/测试验收清单.md) | 部署者、协助测试的人 |
| [安全与杀软误报说明](docs/安全与杀软误报说明.md) | 使用者、安全审查 |
| [GitHub 上传与发布指南](docs/GitHub上传与发布指南.md) | 维护者 |

## 许可与反馈

本项目以 MIT 许可证发布，允许商用与二次开发，详见 [LICENSE](LICENSE)。

- 问题反馈：<https://github.com/NSmuying/Vela/issues>
- 联系邮箱：208193959@qq.com

请遵守所在地法律法规及目标网络的使用条款，不得用于未授权的访问或突破网络限制。
