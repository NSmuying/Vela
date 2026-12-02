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

## 更新镜像（国内加速）

GitHub 的 release 下载在国内经常超时。Vela 支持把更新包转由你自己的服务器转发：

```bash
# 在服务器上（与 Vela 服务端同一台机器即可）
sudo bash /opt/vela/install-mirror.sh 8080
```

装完开放云安全组 **TCP 8080**。**发布版客户端会自动走镜像**——镜像地址在构建时注入，不进仓库：

- CI：仓库 Settings → Secrets and variables → Actions → **Variables** 新增 `VELA_MIRROR = http://你的服务器:8080`
- 本地打包：`$env:VELA_MIRROR='http://你的服务器:8080'; powershell -File tools\package.ps1`

客户端行为：检查更新与下载按 **自有镜像 → 国内公共加速（`ghfast.top` / `gh-proxy.com` / `ghproxy.net`）→ 官方 GitHub**
依次尝试，每个源单独超时，一个卡住就换下一个；全部是直连 HTTP(S)，**不受系统代理/梯子影响**。
也可以在客户端「关于 → 更新源」里填镜像（有「测试」按钮可当场验证连通性），等价于在 `vela.prefs` 里写：

```
mirror=http://别的镜像:8080
```

之后「检查更新」和下载都会走镜像，速度取决于你服务器的出网带宽；镜像只转发 Vela 自己的
release 文件（白名单校验），SHA-256 仍按官方清单比对，被篡改会被客户端拒绝。

镜像自检：`python3 /opt/vela/mirror.py --selftest`；健康检查：`curl http://127.0.0.1:8080/health`。

### 每次发版后把发布物喂给镜像

服务器不一定能直连 GitHub（国内常见），所以镜像优先读本地发布目录
`/opt/vela-mirror/local/`。每次发布后在本机跑一次：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\mirror-push.ps1 `
    -Host root@你的服务器 -PublicUrl http://你的服务器:8080 -Run
```

它会算好 SHA-256、生成 `update.json`，并把 `update.json` 与 `Vela.exe` scp 到服务器。
没喂过也能工作——此时镜像退化为「代理 GitHub」，服务器访问不了 GitHub 就会 502。

## 服务器迁移与升级（旧版 → 新版）

已经装过旧版时，按下面顺序替换：先停旧服，再装新服。全程保留组配置，参与者不用改客户端参数。

```bash
# 1) 停掉旧服务（并把开机自启一起关掉，避免重启后又起来）
systemctl stop vela
systemctl disable vela

# 2) 记下旧配置（组名与密码），后面要沿用；顺手备份
cp /opt/vela/groups.conf ~/groups.conf.bak
cat ~/groups.conf.bak

# 3) 删掉旧程序目录（配置已在备份里，日志不需要可一起删）
rm -rf /opt/vela

# 4) 删除旧的 systemd 单元，防止指向已被删掉的文件
rm -f /etc/systemd/system/vela.service
systemctl daemon-reload
systemctl reset-failed 2>/dev/null || true
```

装新版（用最新源码包，两个包内含的管理脚本才一致）：

```bash
# 5) 下载并解压新版服务端
cd /home
rm -f vela-main.tar.gz; rm -rf Vela-main
curl -fL -o vela-main.tar.gz https://github.com/NSmuying/Vela/archive/refs/heads/main.tar.gz
tar xzf vela-main.tar.gz
cd Vela-main/server

# 6) 安装（端口沿用 9528，组名密码按备份填；会自动装依赖、写 systemd、放通防火墙）
bash deploy.sh --port 9528 --group "mygroup:你的组密码"

# 7) 把其它组加回来（有几组加几次）
python3 /opt/vela/manage-groups.py add "group2:第二组密码"
python3 /opt/vela/manage-groups.py list
systemctl restart vela
```

验收四条（全绿才算成功）：

```bash
systemctl is-active vela                      # active
ss -lunp | grep 9528                          # python3 在监听 *:9528
tail -n 20 /opt/vela/vela.log                 # groups loaded: … / listening on 0.0.0.0:9528/udp
python3 /opt/vela/vela_server.py --check --conf /opt/vela/groups.conf
```

> `--check` 在服务运行时提示「端口已被占用（服务可能正在运行，属正常）」是预期结果。

要连更新镜像时再执行（可选）：

```bash
bash /opt/vela/install-mirror.sh 8080
# 云控制台安全组放行 TCP 8080，然后浏览器打开 http://服务器公网IP:8080/health 应返回 {"ok":true,...}
```

## 部署与使用

两条独立的线：**服务端**只在一台机器上部署一次，**客户端**每个参与者各装一份。两边互不依赖安装顺序，但客户端必须能连到服务端。

---

### A. 服务端（组织者操作，约三分钟）

#### A1. 准备

| 项目 | 说明 |
|---|---|
| 一台机器 | 任意云主机（阿里云 / 腾讯云 / 华为云 / 甲骨文）或自建服务器，有公网 IP |
| 一个端口 | 默认 `9528`，走 **UDP**，需要在防火墙与云安全组同时放通 |
| 组名 + 密码 | 自己定，**区分大小写**，密码建议 8 位以上；所有参与者必须与之一致 |

#### A2. 放通端口（最容易漏的一步）

云控制台 → 安全组 → 入方向 → 手动添加：

| 云厂商 | 路径 | 规则 |
|---|---|---|
| 阿里云 ECS | 实例 → 安全组 → 配置规则 → 入方向 → 手动添加 | 协议 `自定义 UDP`，端口 `9528/9528`，授权对象 `0.0.0.0/0` |
| 腾讯云 CVM | 实例 → 安全组 → 修改规则 → 入站规则 → 添加规则 | 协议 `UDP`，端口 `9528`，来源 `0.0.0.0/0` |
| 华为云 ECS | 实例 → 安全组 → 入方向规则 → 添加规则 | 协议 `UDP`，端口 `9528`，源地址 `0.0.0.0/0` |

> 必须选 **UDP**。只放 TCP 的典型表现是客户端一直停在「正在连接」。

#### A3. 安装服务端（三种方式任选）

**方式 1：Linux 一条命令（推荐，不用手动传文件）**

```bash
curl -fsSL https://raw.githubusercontent.com/NSmuying/Vela/main/server/get-server.sh | \
  sudo bash -s -- /opt/vela 9528 "组名:密码"
```

依次完成：下载最新包 → 校验 SHA-256 → 解压到 `/opt/vela` → 调用 `deploy.sh` 安装为系统服务。

**方式 2：Linux 手动上传**

```bash
# 上传 Vela-server.zip 到服务器后
unzip Vela-server.zip -d vela-server
cd vela-server
sudo bash deploy.sh --port 9528 --group "组名:密码"
```

脚本自动识别 apt / yum 与 firewalld / ufw，装到 `/opt/vela`，注册 systemd 服务 `vela`，日志在 `/opt/vela/vela.log`。

**方式 3：Windows Server**

```powershell
Expand-Archive Vela-server.zip -DestinationPath C:\vela-server
cd C:\vela-server
powershell -ExecutionPolicy Bypass -File .\install-windows.ps1 -Port 9528 -Group "组名:密码"
```

注册计划任务 `VelaServer`（开机自启），并自动添加防火墙入站规则。

#### A4. 验收（三项都要通过）

```bash
systemctl status vela           # 期望：Active: active (running)
ss -lunp | grep 9528            # 期望：0.0.0.0:9528，状态 UNCONN
tail -n 20 /opt/vela/vela.log   # 期望：groups loaded（列出你的组名）、listening on 0.0.0.0:9528/udp
```

Windows 对应：

```powershell
Get-Service VelaServer                                  # Running
Get-NetUDPEndpoint -LocalPort 9528 | Select LocalAddress,LocalPort
Get-Content C:\Vela\vela.log -Tail 20
```

三项都通过，服务端就算装好了。

任何一项不通过，用自检定位（服务在跑时端口检测会显示「已被占用」，属正常）：

```bash
sudo python3 /opt/vela/vela_server.py --check --conf /opt/vela/groups.conf
```

#### A5. 把这两行发给参与者

```
服务器：你的公网IP:9528
组名：组名        密码：密码
```

#### A6. 启动、停止与日常运维

**服务端是常驻后台服务，没有界面**：关掉 SSH、断开终端、关掉自己的电脑都不会让它停止；只有 `systemctl stop vela` 才会停。

| 操作 | 命令 |
|---|---|
| 启动 | `sudo systemctl start vela` |
| 停止（临时） | `sudo systemctl stop vela` |
| 重启（改配置后） | `sudo systemctl restart vela` |
| 查看状态 | `systemctl status vela --no-pager` |
| 开机自启：开 | `sudo systemctl enable vela` |
| 开机自启：关 | `sudo systemctl disable vela` |
| 关闭并取消自启 | `sudo systemctl stop vela && sudo systemctl disable vela` |
| 恢复运行 | `sudo systemctl enable --now vela` |
| 实时日志 | `tail -f /opt/vela/vela.log` |
| 端口检查 | `ss -lunp \| grep 9528` |
| 组列表 | `python3 /opt/vela/manage-groups.py list` |
| 加一个组 | `python3 /opt/vela/manage-groups.py add "组名:密码"` 后 `sudo systemctl restart vela` |
| 改组密码 | `python3 /opt/vela/manage-groups.py set "组名:新密码"` 后重启 |
| 删组 | `python3 /opt/vela/manage-groups.py remove 组名`（该组的人立刻断开） |
| 改端口 | 重跑 `deploy.sh --port 新端口`，并同步改安全组 |
| 卸载服务（保留数据） | `sudo bash deploy.sh --uninstall` |
| 连数据一起删 | `sudo rm -rf /opt/vela`（会删掉组密码与日志，先备份） |

**三档“关闭”的区别**（按需要选一档）：

| 目标 | 命令 | 重启机器后 | 组配置 / 日志 | 恢复方式 |
|---|---|---|---|---|
| 暂停一会儿 | `stop` | 会自动起来 | 保留 | `start` |
| 彻底停用（推荐） | `stop` + `disable` | 不会起来 | 保留 | `enable --now` |
| 卸载干净 | `deploy.sh --uninstall`（再手工 `rm -rf /opt/vela`） | 不会起来 | 会删掉 | 重新安装 |

关闭后确认（四条都应是空 / disabled）：

```bash
systemctl is-enabled vela      # disabled
systemctl is-active  vela      # inactive
pgrep -af vela_server          # 无输出
ss -lunp | grep 9528           # 无输出
```

Windows Server 对应命令：

```powershell
Get-Service VelaServer
Start-Service VelaServer
Stop-Service VelaServer
Set-Service VelaServer -StartupType Disabled   # 取消开机自启
Set-Service VelaServer -StartupType Automatic  # 恢复开机自启
```

---

### B. 客户端（每个参与者操作，约两分钟）

#### B1. 拿到安装包

`Vela-win64.zip`，由组织者发给你，或从 [Releases](https://github.com/NSmuying/Vela/releases/latest) 下载。也可以用命令：

```powershell
powershell -ExecutionPolicy Bypass -File tools\download.ps1 -Part client -Unzip
```

#### B2. 解除锁定后解压

**方法一（推荐）**：先解压，然后双击包里的 `tools\解除锁定.bat`，它会递归去掉当前目录所有文件的「来自 Internet」标记。

**方法二**：压缩包右键 → 属性 → 勾选 **「解除锁定」** → 确定，再解压。

**方法三**：对单个文件右键 → 属性 → 底部勾选「解除锁定」。

> 不解除锁定会更容易被 SmartScreen 拦截；这不是病毒，原因见 [安全与杀软误报说明](docs/安全与杀软误报说明.md)。
> 若仍提示「Windows 已保护你的电脑」，点「更多信息」→「仍要运行」；彻底消除提示需要代码签名，见该文档第 6 节。

#### B3. 确认虚拟网卡

先双击 `Vela.exe`（弹 UAC 选「是」），看首页「虚拟网卡」卡片：

| 显示 | 含义 | 下一步 |
|---|---|---|
| **已就绪** | 系统已有 TAP-Windows 网卡 | 直接进 B4 |
| **未安装** | 缺少虚拟网卡 | 关掉程序，双击 `tools\安装虚拟网卡.bat`，装完重新打开 |

`安装虚拟网卡.bat` 会先检测，已安装则直接退出，**不会重复安装**。

> **装完驱动必须重启电脑**，TAP 驱动不重启不会真正生效。
> 重启后首页「虚拟网卡」应显示绿色 **已就绪**；如果连接时提示「打开 TAP 设备失败」，见下面 B8。

#### B4. 填写四项参数

左侧「连接」页：

| 字段 | 填什么 |
|---|---|
| 服务器地址 | `你的公网IP:9528` |
| 组名 | 组织者给的组名（区分大小写） |
| 密码 | 组织者给的密码 |
| 我的虚拟 IP | 形如 `10.99.7.2`、`.3`…，**每人必须不同**、前三段一致；也可以写成 `10.99.7.2/24` 指定网段位数（默认 /24） |

> 第一次连接后这四项会自动记住（同目录 `vela.cfg`），下次打开直接点「连接」。
> 服务器多的话，点地址右侧的下拉按钮，可在「服务器列表」里保存多个地址并测速。

#### B5. 连接

点「连接」，四件事同时成立才算成功：

| 位置 | 成功的样子 |
|---|---|
| 「连接过程」 | 5 行依次变绿，最后是「回声往返 3/3」 |
| 状态大字 | 绿色 **已连接** |
| 状态栏 | 出现「服务器延迟 XX 毫秒 · 成员 N 人」，N ≥ 1 |
| 「组内成员」 | 能看到对方的虚拟 IP、方式（直连 / 中转）、延迟 |

任一项不成立：点左侧「诊断」→「开始自检」，它会逐项告诉你卡在哪一步（参数格式、网卡、端口、认证、回声、成员）。

#### B6. 连上之后能做什么

| 动作 | 位置 |
|---|---|
| 访问对方内网服务 / 联机游戏 | 直接用对方的虚拟 IP，如 `10.99.7.3` |
| 传文件 | 「传输」页 → 选收件人 → 拖文件或文件夹进去（支持断点续传、限速） |
| 看日志 | 「日志」页，ERROR 行标红；有问题可点「上报日志」生成报告 |
| 最小化到托盘 | 关闭窗口时选「最小化到托盘」，双击托盘图标恢复 |
| 更新 | 有新版会弹窗（立即更新 / 稍后提醒 / 暂不更新）；关于页可手动检查与回退旧版本 |
| 查文档 | 左侧「帮助」，支持关键字搜索 |

---

#### B7. 一台服务器跑多个组（各用各的网段）

一个服务端可以同时承载多个组，组与组之间**完全隔离**：组内可互 ping、互传文件；不同组之间既看不到对方成员，也 ping 不通，服务端转发时只在本组内查找目的地址。

典型用法：第一批人用 `mygroup` 进 `10.99.7.x`，第二批人用 `group2` 进 `10.99.8.x`，两批人互不干扰。

#### 服务端：加组

```bash
cd /opt/vela
python3 manage-groups.py add "group2:第二个组的长密码"
python3 manage-groups.py list          # 确认现在有哪些组
sudo systemctl restart vela            # 改完必须重启才生效
```

其它命令：

```bash
python3 manage-groups.py set "group2:新密码"     # 改组密码
python3 manage-groups.py remove group2           # 删组（该组的人会立刻断开）
python3 manage-groups.py list --conf /opt/vela/groups.conf
```

也可以直接编辑 `/opt/vela/groups.conf`，每行一个组（`组名=密码`），改完重启服务。

#### 客户端：各自填自己组的网段

| | A 组 | B 组 |
|---|---|---|
| 服务器 | `公网IP:9528` | `公网IP:9528`（同一个） |
| 组名 | `mygroup` | `group2` |
| 密码 | A 组的密码 | B 组的密码 |
| 虚拟 IP | `10.99.7.2`、`.3`… | `10.99.8.2`、`.3`… |

**同一个组内前三段必须一致、末段不能重复**；不同组之间互不影响（两个组用同一段也不会串，但用不同网段更直观、也便于排查）。

#### 网段怎么选

| 建议 | 说明 |
|---|---|
| 用 `192.168.x.x` 或 `10.x.x.x` | 私有地址段，不会和公网真实主机冲突 |
| 每个组一段 `/24` | 例如 A 组 `10.99.7.0/24`、B 组 `10.99.8.0/24`，最多各 253 台 |
| 避开自己家里的网段 | 如果公司/家里本来就用 `10.99.7.x`，把虚拟 IP 写成 `10.99.8.2/24` 换个段即可（每人自己填，位数可省） |
| 不建议用公网地址段 | 例如 `192.157.2.x` 属于公网地址空间，理论上可能和真实主机重叠，个别系统上会出现路由异常 |

#### 确认隔离生效

两个人分别用 A、B 两个组连上后：

1. A 组两人互相 `ping 10.99.7.x` → 通；
2. B 组两人互相 `ping 10.99.8.x` → 通；
3. A 组的人 `ping 10.99.8.x` → **不通**（预期行为，说明隔离生效）；
4. 两边的「组内成员」列表里只看得到自己组的人。

服务端日志可以对照：`+ join group=mygroup …` 与 `+ join group=group2 …` 会分别出现，成员推送也各自独立。

#### 容量与限制

| 项目 | 上限 |
|---|---|
| 单个组同时在线 | 32 人（`MAX_PEERS = 32`） |
| 组数 | 不限制，受内存与带宽约束 |
| 组空闲成员超时 | 60 秒无报文自动移出成员表（`PEER_TTL = 60`），重连即可 |

如果某一批人超过 32 人，把它拆成两个组（例如 `group21` / `group22`），客户端配置完全一样，只是组名不同。

#### B8. 虚拟网卡打开失败（Win32 错误码对照）

连接时「打开虚拟网卡」这一步变红，括号里是 Windows 错误码，对照下表处理：

| 错误码 | 含义 | 处理 |
|---|---|---|
| **31** | 设备无法启动（驱动未加载 / 装了没重启 / 驱动损坏） | **先重启电脑**；仍报错则在设备管理器卸载该设备（勾选「删除驱动程序软件」）→ 重装 `driver\tap-windows-9.21.2.exe` → 再重启 |
| 5 | 拒绝访问（不是管理员） | 右键 `Vela.exe` → 以管理员身份运行 |
| 32 | 设备被其它程序占用 | 退出 EasyN2N / OpenVPN / 游戏加速器 / 其它 VPN 后重试 |
| 2 | 找不到设备 | 网卡未安装或已被卸载，重新安装驱动 |
| 1167 | 设备未连接（网卡被禁用） | 设备管理器里右键 → 启用设备 |

排查命令（管理员 PowerShell）：

```powershell
Get-PnpDevice -Class Net | Where-Object { $_.FriendlyName -like '*TAP*' } |
    Format-Table Status, FriendlyName, InstanceId -Auto
```

- `Status` 显示 `Error` → 驱动问题，按 31 的处理步骤重装；
- 出现多块 TAP（EasyN2N、OpenVPN 各装过一块）→ 只留一块，其余右键禁用。

强制重装驱动（`-Force` 会覆盖，不带参数时检测到已装就跳过）：

```powershell
powershell -ExecutionPolicy Bypass -File .\tools\安装虚拟网卡.ps1 -Force
```

---

### C. 三条最常遇到的坑

| 现象 | 原因 | 处理 |
|---|---|---|
| 一直「正在连接」 | 安全组放的是 TCP，或服务器防火墙没放行 | 改成 UDP 9528，`ss -lunp` 确认在监听 |
| 提示「密码错误」/「组不存在」 | 组名密码不一致 | 与服务端 `groups.conf` 逐字符核对，注意大小写 |
| 连上但看不到对方 | 两人虚拟 IP 填成一样，或组名不同 | 每人改不同的虚拟 IP，重新连接 |

更完整的对照表见 [测试验收清单](docs/测试验收清单.md) 与 [客户端使用说明](docs/客户端使用说明.md)。

## 工作原理

```mermaid
flowchart TB
    C1["客户端 A<br/>+ TAP 虚拟网卡"]
    C2["客户端 B<br/>+ TAP 虚拟网卡"]
    S["服务端 Vela server（仅中转）<br/>① 认证：HELLO → CHALLENGE → AUTH<br/>② 名册：推送组内成员的公网地址与虚拟 IP<br/>③ 转发：按目的 MAC 转发，不解密业务数据"]

    C1 <-->|"加密的 UDP 数据流（直连优先）"| C2
    C1 ---|UDP 9528| S
    C2 ---|UDP 9528| S
```

- 认证阶段不建立服务端状态，未通过认证的来源无法触发资源分配。
- 业务报文端到端加密，服务端仅充当中转，无法读取应用数据。
- 直连优先；直连不可用时自动切换为服务端中转，界面中明确标识当前链路类型。

## 质量自测

每次发布前，流水线都会在干净环境中跑完下列测试；任何一个失败都不会产出 Release。

| 测试 | 项数 | 覆盖内容 |
|---|---|---|
| 服务端环境自检 | 5 | Python 版本、操作系统、配置文件、端口占用、随机源 |
| 服务端协议自检 | 18 | 挑战应答、错误密码、重放、VIP 冲突、畸形包 |
| 服务端协议联调 | 23 | 真实 UDP 收发、组成员推送、隔离、限流 |
| 客户端生产链路 | 10 | 真实 `Link` 类握手、回声、断开 |
| 客户端鲁棒性 | 29 | 报文边界、序号回绕、ETA 溢出、版本比较 |
| 客户端文件传输 | 11 | 完整性校验、断点续传、文件夹打包、限速 |
| 客户端边缘判定 | 10 | 缩放热区、窗口描边 |

最近一次发布结果：全部通过。

## 目录结构

| 路径 | 内容 |
|---|---|
| `client/` | 客户端（C# 5，单文件编译，无第三方依赖） |
| `client/Vela.Brand.cs` | 品牌与版本常量 |
| `client/Vela.Core.cs` | 协议、加密、虚拟网卡、连接状态机 |
| `client/Vela.Transfer.cs` | 文件传输与问题报告生成 |
| `client/Vela.Update.cs` | 自动更新 |
| `client/Vela.UI.cs` | 界面与主题 |
| `client/driver/` | TAP-Windows 安装包 |
| `client/tools/` | 虚拟网卡安装助手、解除锁定脚本 |
| `client/test/` | 自测程序（协议联调、鲁棒性、UI 冒烟） |
| `server/` | 服务端（Python 3 标准库，无第三方依赖） |
| `server/vela_server.py` | 服务端主程序 |
| `server/selftest.py` | 协议联调测试 |
| `server/manage-groups.py` | 组管理（增删改查） |
| `server/deploy.sh` | Linux 一键部署 |
| `server/install-windows.ps1` | Windows 部署 |
| `docs/` | 使用与部署文档 |
| `signing/` | 代码签名的 artifact 配置 |
| `tools/` | 打包、发布、下载脚本 |
| `.github/workflows/` | 持续集成与发布流水线 |

## 安全模型

1. 组密钥由「组名 + 密码」经 SHA-256 派生，仅存在于客户端内存，不通过网络传输。
2. 接入须通过三段式挑战应答：服务端下发随机数与绑定来源 IP 的 cookie，客户端以组密钥计算 HMAC 证明。
3. 业务报文使用计数器模式密钥流加密，并以 HMAC 覆盖完整报文头，篡改任一字段即被丢弃。
4. 每个会话维护 64 位重放窗口，重复序列号一律丢弃。
5. 未通过认证的来源不占用服务端状态，并按 IP 限速，降低放大与洪水攻击风险。
6. 服务端不持有明文密钥，无法解密业务数据。

已知限制：本工具提供的是受密码保护的私有网络，不替代企业级零信任方案；密码强度直接决定组的安全性，请使用足够长的随机密码。

## 代码签名与隐私

- **代码签名**：项目已提交 [SignPath Foundation](https://signpath.org) 的开源免费签名计划；审核通过后，Windows 版本的 `Vela.exe` 会以 `SignPath Foundation` 为主体签名，可消除「未知发布者」提示（SmartScreen 仍需下载量积累声誉）。**当前版本尚未签名**，右键「属性 → 数字签名」为空即表示未签名。
- **隐私**：客户端与服务端都不收集、不上传任何数据，没有遥测与统计。详见 [PRIVACY.md](PRIVACY.md)。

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
