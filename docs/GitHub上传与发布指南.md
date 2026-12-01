# GitHub 上传与发布指南

> 这份文档把你从"本地一堆文件"带到"别人能下载、能自动更新"的状态。
> 全流程约 20 分钟，一次配好，以后每次发版只需要打一个 tag。

---

## 一、发布前先改三处占位符

Vela 源码里预留了仓库地址，**必须改成你自己的**，否则「检查更新」「项目主页」按钮会指错地方。

打开 `client\Vela.Brand.cs`，把这三行改成你的仓库：

```csharp
public const string RepoUrl     = "https://github.com/YOURNAME/vela";          // 项目主页
public const string ReleasesUrl = "https://github.com/YOURNAME/vela/releases";  // 下载页
public const string UpdateUrl   = "https://raw.githubusercontent.com/YOURNAME/vela/main/update.json"; // 自动更新
```

> 把 `YOURNAME` 换成你的 GitHub 用户名，`vela` 换成你的仓库名。
> 想用国内镜像也行，只要有能直接访问的 HTTPS 地址。

改完重新编译：

```powershell
cd client
powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1
```

---

## 二、仓库结构（照这个放就行）

```
vela/                          ← 仓库根目录
├── README.md                  ← 项目首页（已写好，按需改）
├── LICENSE                    ← MIT
├── CHANGELOG.md               ← 版本记录
├── .gitignore                 ← 排除编译产物
├── update.json                ← 自动更新的版本清单（重要！）
├── .github/
│   └── workflows/
│       └── release.yml        ← 打 tag 自动构建 + 发 Release
├── docs/
│   ├── 客户端使用说明.md
│   ├── 服务端部署说明.md
│   ├── 安全与杀软误报说明.md
│   ├── GitHub上传与发布指南.md
│   └── screenshots/           ← 界面截图（README 里引用）
├── client/
│   ├── Vela.Brand.cs
│   ├── Vela.Core.cs
│   ├── Vela.UI.cs
│   ├── Vela.Update.cs
│   ├── app.manifest
│   ├── build.ps1
│   ├── tools/
│   │   ├── 安装虚拟网卡.bat
│   │   └── 安装虚拟网卡.ps1
│   └── test/
│       ├── interop2.cs
│       ├── link_selftest.cs
│       ├── ui_smoke.cs
│       └── ui_shot.cs
├── server/
│   ├── vela_server.py
│   ├── selftest.py
│   ├── deploy.sh
│   ├── install-windows.ps1
│   └── groups.conf.example
└── tools/
    ├── package.ps1            ← 本地打包（生成两个 zip + SHA256）
    └── update.json.example
```

---

## 三、第一次上传

### 0. 先建一个空仓库（不建就会报 Repository not found）

脚本不会替你创建仓库。没建就推，会看到：

```
remote: Repository not found.
fatal: repository 'https://github.com/你的用户名/vela.git/' not found
```

建仓库步骤（30 秒）：

1. 打开 <https://github.com/new>
2. **Repository name** 填 `vela`
3. 选 **Public**（选 Private 别人就下载不到 Releases）
4. 下面三个勾**全部不要勾**：`Add a README file`、`Add .gitignore`、`Choose a license`
5. 点绿色 **Create repository**

> 勾了就有一份初始提交，本地推送会被拒（non-fast-forward）。
> 勾错了也不要紧：仓库 Settings → 最底部 Delete this repository，删掉重建空仓库。

### 1. 最省事的方式：一条命令

在 `D:\agentplay\p2p\Vela` 下打开 PowerShell：

```powershell
powershell -ExecutionPolicy Bypass -File tools\publish.ps1
```

它会自动：读取版本 → **检查仓库是否存在** → 打包 → 提交 → 打 tag → 弹 GitHub 登录 → 推送 → 触发 Actions 构建发布。

| 参数 | 用途 |
|---|---|
| `-SkipPackage` | 跳过打包，只提交推送 |
| `-Force` | 本地已有同名 tag 时强制重建（上次推到一半失败会用到） |
| `-Repo "user/repo"` | 临时指定仓库地址 |

上次推到一半失败、留下 tag `v1.0.0` 的话，重跑会提示并退出，加 `-Force` 即可：

```powershell
powershell -ExecutionPolicy Bypass -File tools\publish.ps1 -Force
```

### 2. 或者手动三条命令（已经建好空仓库的情况）

在 `D:\agentplay\p2p\Vela` 目录下打开 PowerShell（仓库已经 init 过），只需要：

```powershell
git remote set-url origin https://github.com/你的用户名/vela.git
git push -u origin main
git push origin v1.0.0
```

> 第一次推送会要求登录。推荐装 **GitHub CLI**（`winget install GitHub.cli`）后执行 `gh auth login`，
> 或者用 **Personal Access Token** 当密码（GitHub 已不支持账号密码）。

### 3. 确认没有把不该传的东西传上去

```powershell
git status
git ls-files | Select-String -Pattern "\.exe$|\.zip$|\.log$|\.cfg$"
```

**应该什么都不输出**。如果输出了，说明 `.gitignore` 没生效，把产物删掉重新提交（二进制产物应该挂在 Release 上，不进仓库）。

---

## 四、版本号规则

用 `主版本.次版本.修订号`（语义化版本）：

| 改动类型 | 例子 | 版本号怎么变 |
|---|---|---|
| 修 bug、改文案 | 修了个断线重连的问题 | `2.1.0` → `2.1.1` |
| 加功能、改界面 | 加了成员列表排序 | `2.1.1` → `2.2.0` |
| 协议不兼容、大改 | 换了加密方案 | `2.2.0` → `3.0.0` |

**要改的位置（三处必须一致）**：

1. `client\Vela.Brand.cs` → `Version = "2.1.1"`
2. `server\vela_server.py` → `VERSION = "2.1.1"`
3. `update.json` → `"version": "2.1.1"`
4. 顺便在 `CHANGELOG.md` 顶部加一条

> 客户端的「检查更新」就是拿 `update.json` 里的版本号和自己的 `Brand.Version` 比大小。

---

## 五、发一个版本（以后每次都这样）

### 方式 A：自动（推荐）

```powershell
# 1. 改好版本号，提交
git add .
git commit -m "release: v2.1.1"
git push

# 2. 打 tag 并推送 —— 这一步会触发 GitHub Actions 自动构建、打包、发 Release
git tag v2.1.1
git push origin v2.1.1
```

Actions 会做这些事（见 `.github/workflows/release.yml`）：

1. 在 Windows runner 上用 `csc.exe` 编译 `Vela.exe`（从源码，可复现）
2. 打包 `Vela-win64.zip`（客户端）和 `Vela-server.zip`（服务端）
3. 计算 SHA256 生成 `SHA256SUMS.txt`
4. 创建 GitHub Release，把三个文件作为附件上传，正文用 tag 说明

### 方式 B：手动

```powershell
# 打两个包 + 生成 SHA256
powershell -NoProfile -ExecutionPolicy Bypass -File tools\package.ps1 -Version 2.1.1

# 产物在 dist\ 下：
#   dist\Vela-win64.zip
#   dist\Vela-server.zip
#   dist\SHA256SUMS.txt
#   dist\update.json
```

然后到 GitHub → Releases → **Draft a new release** → 选 tag `v2.1.1` → 把 `dist` 里三个文件拖进附件 → Publish。

### 最后一步：让自动更新生效

把新的 `dist\update.json` 提交到仓库根目录（覆盖旧的）：

```json
{
  "version": "2.1.1",
  "url": "https://github.com/YOURNAME/vela/releases/download/v2.1.1/Vela.exe",
  "sha256": "把 Vela.exe 的 SHA256 填这里",
  "notes": "修复断线重连；成员列表支持排序"
}
```

```powershell
git add update.json
git commit -m "update: 2.1.1"
git push
```

> 用户点客户端右上角「检查更新」→ 读到 `update.json` → 发现 2.1.1 > 2.1.0
> → 下载新 exe → **校验 SHA256**（不一致就删掉并报错）→ 替换自身并重启。
> 所以 `url` 必须指向**单个 exe 文件**（GitHub Release 的资产直链），不是 zip。

---

## 六、`update.json` 字段说明

| 字段 | 必填 | 说明 |
|---|---|---|
| `version` | ✅ | 新版本号，和 `Brand.Version` 格式一致（`x.y.z`） |
| `url` | ✅ | **Vela.exe 的直链**（不是 zip、不是页面） |
| `sha256` | ✅ | 该 exe 的 SHA256（大写十六进制） |
| `notes` | ⬜ | 更新说明，界面上会显示一行 |

注意：
- 客户端用正则从 JSON 里取值，**字段顺序无所谓，但值里不要带引号**
- 文件必须能被匿名 HTTPS GET（`raw.githubusercontent.com` 可以）
- 国内访问 `raw.githubusercontent.com` 可能被墙 → 可以换成自己服务器上的地址，或 `ghproxy` 镜像

---

## 七、README 怎么写才有人看

已经写好的 `README.md` 包含：一句话定位、截图、特性列表、快速开始、架构说明、自测。
建议补充/替换的：

1. **顶部放截图**（`docs/screenshots/home.png` 已经生成好了，直接引用）
2. 下载按钮指向 `releases/latest`
3. 加一个 "Status" 徽章（可选）：

```markdown
![release](https://img.shields.io/github/v/release/YOURNAME/vela)
![license](https://img.shields.io/github/license/YOURNAME/vela)
```

4. 在仓库 Settings → **Topics** 里加 `p2p` `vpn` `lan` `gaming` `udp` `csharp` `windows`

---

## 八、常见坑

| 现象 | 原因 | 解决 |
|---|---|---|
| Actions 里 `csc` 找不到 | runner 是 Server 版路径不同 | workflow 里已做多路径探测；也可改用 `windows-latest` |
| Release 附件是 0 字节 | 打包时文件被占用 | 先关掉 Vela.exe 再打包 |
| 客户端点更新没反应 | `UpdateUrl` 还是 `YOURNAME` | 改 `Vela.Brand.cs` 重新编译发版 |
| 更新后版本号没变 | 忘了改 `Brand.Version` | 三处版本号必须一起改 |
| 杀软把 release 的 exe 删了 | 见《安全与杀软误报说明》 | 附 SHA256SUMS，README 里说明 |
| 仓库太大推不上去 | 把 `dist/`、`.exe` 提交了 | `git rm --cached` 后加进 `.gitignore` |

---

## 九、加分项（有时间再做）

- **Discussions** 开启，作为用户问答区
- **Issue 模板**：让用户按"客户端版本 / 服务端系统 / 自检报告"三件套反馈
- **CI 跑测试**：把 `python server\selftest.py` 和 `link_selftest.exe` 加进 Actions，每次 push 自动跑
- **自动生成 CHANGELOG**：用 `git-cliff` 或 `conventional commits`
- **代码签名**：买证书后 `signtool sign /fd sha256 /tr http://timestamp.digicert.com /td sha256 Vela.exe`

