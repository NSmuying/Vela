# GitHub 上传与发布指南

适用版本：Vela 1.0.0
适用对象：项目维护者

---

## 1. 发布前需修改的占位符

`client/Vela.Brand.cs` 中以下三处需替换为实际仓库地址：

```csharp
public const string RepoUrl     = "https://github.com/NSmuying/Vela";
public const string ReleasesUrl = "https://github.com/NSmuying/Vela/releases";
public const string UpdateUrl   = "https://github.com/NSmuying/Vela/releases/latest/download/update.json";
```

注意：仓库名区分大小写在页面上有差异，但 Git 与 GitHub 的访问不区分，大小写不一致不影响克隆与下载。

---

## 2. 仓库结构

```
Vela/
├─ client/                 客户端源码、构建脚本、驱动包、测试
├─ server/                 服务端源码、部署脚本
├─ docs/                   文档与界面截图
├─ tools/                  package.ps1（打包）、publish.ps1（发布）
├─ .github/workflows/      release.yml（标签触发自动构建）
├─ README.md
├─ CHANGELOG.md
├─ LICENSE                 MIT
├─ .gitignore
└─ update.json             更新清单（仓库根目录，供旧版客户端读取）
```

不应提交的内容：`dist/`、`*.exe`、`*.zip`、`*.log`、`vela-client.cfg`、`groups.conf`。上述规则已写入 `.gitignore`，其中驱动安装包通过例外规则保留。

---

## 3. 首次上传

### 3.1 创建空仓库（必须）

发布脚本只能向已存在的仓库推送，不负责创建仓库。未创建即推送会得到：

```
remote: Repository not found.
fatal: repository 'https://github.com/用户名/vela.git/' not found
```

创建步骤：

1. 打开 <https://github.com/new>；
2. Repository name 填写 `Vela`；
3. 选择 Public（选择 Private 将导致他人无法下载 Releases）；
4. 以下三项均保持关闭：`Add a README file`、`Add .gitignore`、`Choose a license`；
5. 点击 Create repository。

若已勾选上述任一项，仓库会包含一次初始提交，本地推送将被拒绝（non-fast-forward）。处理方式：仓库 Settings → 底部 Delete this repository，删除后重新创建空仓库。

### 3.2 一键发布

在项目根目录执行：

```powershell
powershell -ExecutionPolicy Bypass -File tools\publish.ps1
```

脚本依次执行：读取版本 → 校验客户端与服务端版本一致 → 检查远端仓库是否存在 → 打包 → 提交 → 创建标签 → 推送分支与标签。

| 参数 | 用途 |
|---|---|
| `-SkipPackage` | 跳过打包，仅提交并推送 |
| `-Force` | 本地已存在同名标签时强制重建并强制推送 |
| `-Repo "user/repo"` | 临时指定仓库地址 |

上次推送中途失败会残留本地标签，此时使用：

```powershell
powershell -ExecutionPolicy Bypass -File tools\publish.ps1 -Force
```

### 3.3 手动发布（等效步骤）

```powershell
git remote set-url origin https://github.com/用户名/Vela.git
git push -u origin main
git push origin v1.0.0
```

### 3.4 推送前自检

```powershell
git status
git ls-files | Select-String -Pattern "\.exe$|\.zip$|\.log$|\.cfg$"
```

第二条命令应无输出（驱动包已由 `.gitignore` 例外保留，若出现属正常）。二进制产物应上传至 Release，不进入代码仓库。

---

## 4. 版本号规则

采用语义化版本 `主版本.次版本.修订号`：

| 类型 | 场景 | 示例 |
|---|---|---|
| 修订号 | 修复缺陷，不含功能变更 | 1.0.0 → 1.0.1 |
| 次版本 | 新增功能，向下兼容 | 1.0.1 → 1.1.0 |
| 主版本 | 协议或结构不兼容 | 1.1.0 → 2.0.0 |

版本号需在三处保持一致：

| 位置 | 常量 |
|---|---|
| `client/Vela.Brand.cs` | `Version` |
| `client/Vela.Core.cs` | `K.Ver` |
| `server/vela_server.py` | `VERSION` |

`tools/package.ps1` 会校验客户端与服务端版本一致，不一致时给出警告。

---

## 4.5 可选：配置代码签名

签名可以消除用户首次运行时的 SmartScreen 提示。不配置也能正常发布（会跳过签名）。

1. 准备 `.pfx` 证书，执行 `[Convert]::ToBase64String([IO.File]::ReadAllBytes("cert.pfx"))` 得到 Base64 文本；
2. 仓库 `Settings → Secrets and variables → Actions → New repository secret`：
   - `CODESIGN_PFX_BASE64`
   - `CODESIGN_PFX_PASSWORD`
3. 之后推 tag 时流水线自动签名并校验；`Vela.exe` 的属性页会显示发布者名称。

## 4.6 免费签名：SignPath Foundation（开源项目）

Windows 会对未签名的 exe 弹「Windows 已保护你的电脑」。彻底解决只有代码签名。**SignPath Foundation 为开源项目提供免费签名**：证书主体显示为 `SignPath Foundation`（不是你的名字），但它会核验“这个二进制确实由你的仓库构建”。

### 申请前必须满足

| 条件 | 本项目 |
|---|---|
| OSI 认可的开源许可证 | MIT ✅ |
| 公开可访问的源码仓库 | `github.com/NSmuying/Vela` ✅ |
| 构建由 GitHub Actions 完成、可审计 | `.github/workflows/release.yml` ✅ |
| 所有 job 跑在 GitHub 托管 runner 上（不用自建 runner） | `windows-latest` ✅ |
| 产物先上传为 Actions artifact 再提交签名 | 工作流已按此顺序编排 ✅ |

### 第 1 步：提交申请

<https://signpath.org/apply>，准备以下信息：

| 表单项 | 建议值 |
|---|---|
| Project name | `Vela` |
| Repository URL | `https://github.com/NSmuying/Vela` |
| License | MIT License |
| Description | `A self-hosted virtual LAN client for Windows with an optional Python relay server. UDP 9528, encrypted transport, no telemetry.` |
| Build system | GitHub Actions |

审核通常 **2–6 周**，期间照常发版不受影响。

### 第 2 步：获批后在 SignPath 后台配置

1. 登录 <https://app.signpath.io>，organization 已为你建好；
2. **Trusted Build Systems** → 添加预置 `GitHub.com` 并链接到 project（审计校验需要）；
3. 安装 [SignPath GitHub App](https://github.com/apps/signpath) 并授权该仓库；
4. 在 project 内准备：
   - **Artifact Configuration**：直接用仓库里的 `signing/artifact-configuration.xml`（根 `<zip-file>`，内签 `Vela.exe`），或上传包内 exe 作样例自动生成；
   - **Signing Policy**：新建如 `release-signing`，启用 OSS 相关策略（要求 GitHub 托管 runner）；
   - 记下 **organization id**、**project slug**、**signing policy slug**；
5. 用户设置里生成 **API token**（需该 project 的 submitter 权限）。

### 第 3 步：配置四个仓库 Secret

`Settings → Secrets and variables → Actions`：

| Secret | 值 |
|---|---|
| `SIGNPATH_API_TOKEN` | API token |
| `SIGNPATH_ORG_ID` | organization id |
| `SIGNPATH_PROJECT_SLUG` | 例如 `vela` |
| `SIGNPATH_POLICY_SLUG` | 例如 `release-signing` |

工作流无需再改，已有的顺序是：

```
Build → 测试 → upload-artifact（未签名 exe）
                    ↓
     signpath/github-action-submit-signing-request@v3
                    ↓
        下载签名产物 → 覆盖 client/Vela.exe → Package
```

四个 Secret 缺任意一个，这一步整体跳过（不会导致发布失败）。

### 第 4 步：验证

```powershell
Get-AuthenticodeSignature .\Vela.exe | Format-List Status, SignerCertificate
```

期望 `Status: Valid`、`SignerCertificate.Subject` 含 `CN=SignPath Foundation`；工作流日志里也会打印同样的信息。

### 效果说明

- **“未知发布者”UAC 提示**：签名后消失，显示 `SignPath Foundation`；
- **SmartScreen 拦截页**：新证书仍需一段时间的下载量积累声誉，初期可能仍对部分用户弹，但会显示发布者信息，并逐版本减轻；
- 若要更快、且署名自己，只能走付费 EV/OV 证书或 Azure Trusted Signing。

## 4.7 切换签名方式（以后想改成自己署名）

三种签名方式互斥，用一个仓库变量 `SIGN_MODE` 控制，改完不用动工作流：

| `SIGN_MODE` | 效果 | 需要的 Secret |
|---|---|---|
| `none`（或不设，且两个 Secret 都空） | 不签名 | — |
| `signpath` | SignPath Foundation 免费签名，UAC 显示 `SignPath Foundation` | `SIGNPATH_API_TOKEN` / `SIGNPATH_ORG_ID` / `SIGNPATH_PROJECT_SLUG` / `SIGNPATH_POLICY_SLUG` |
| `pfx` | 用你自己的证书签名，UAC 显示证书里的名称 | `CODESIGN_PFX_BASE64` / `CODESIGN_PFX_PASSWORD` |

设置位置：`Settings → Secrets and variables → Actions → Variables` 标签页 → `New repository variable`，名称 `SIGN_MODE`。
不设这个变量时，工作流按「有 SignPath token 就 SignPath、否则有 PFX 就 PFX、都没有就不签」自动判断。

**从 SignPath 换成自己证书（或反过来）要注意三件事**：

1. **已发布的旧版本改不了签名**——签名是编译产物的一部分，重新签名会改变文件哈希，已经发出去的副本不会变。用户看到的版本会“新旧发布者不同”，但我们的自动更新只校验 SHA-256、不校验签名者，所以更新链路不受影响。
2. **SmartScreen 声誉会重新积累**——声誉是按「证书 + 文件」累积的，换证书等于从零开始，切换后头几个版本可能又出现拦截页。
3. **切换是即时生效的**——下一次推 tag 就用新方式签名，不需要改代码；想回退就把 `SIGN_MODE` 改回去、或删掉这个变量。

切到自有证书的具体步骤：

```powershell
# 1. 本地准备 PFX（OV/EV 证书或自建企业证书）
[Convert]::ToBase64String([IO.File]::ReadAllBytes("cert.pfx")) | Set-Clipboard

# 2. 填两个 Secret：CODESIGN_PFX_BASE64（上面那段 Base64）、CODESIGN_PFX_PASSWORD
# 3. 新建仓库变量 SIGN_MODE = pfx
# 4. 推一个 tag，看动作日志里的 "Signed by:" 与 "Status: Valid"
```

## 5. 发布新版本

1. 修改三处版本号；
2. 在 `CHANGELOG.md` 顶部新增对应条目；
3. 执行：

```powershell
powershell -ExecutionPolicy Bypass -File tools\publish.ps1
```

4. 推送标签后，GitHub Actions 自动执行：服务端三项自测 → 编译客户端 → 生产链路自测 → 打包 → 创建 Release。

工作流定义见 `.github/workflows/release.yml`，触发条件为标签匹配 `v*`。

Release 附件应包含：`Vela.exe`、`Vela-win64.zip`、`Vela-server.zip`、`SHA256SUMS.txt`、`update.json`。

---

## 6. update.json 字段说明

该文件由流水线在打 tag 时生成，并作为 Release 资产上传；客户端通过 `releases/latest/download/update.json` 获取。仓库根目录不存放副本，避免与真实构建结果不一致。

```json
{
  "version": "1.0.0",
  "url": "https://github.com/NSmuying/Vela/releases/download/v1.0.0/Vela.exe",
  "sha256": "……",
  "notes": "见 CHANGELOG.md"
}
```

| 字段 | 要求 |
|---|---|
| `version` | 与客户端 `Brand.Version` 一致 |
| `url` | 指向单个 `Vela.exe` 的直链，不能是页面地址或压缩包 |
| `sha256` | 该 exe 的 SHA-256，大写或小写均可 |
| `notes` | 更新说明，客户端仅在确认更新时展示 |

客户端通过 `UpdateUrl` 读取该文件。使用 `releases/latest/download/update.json` 可使地址恒定，无需随版本修改。

---

## 7. 常见问题

| 现象 | 原因 | 处理 |
|---|---|---|
| `Repository not found` | 仓库未创建，或账号/名称错误 | 按 3.1 创建空仓库 |
| `Authentication failed` | 登录窗口被关闭；或使用密码认证 | 重新运行脚本，或在浏览器完成授权；GitHub 已不支持密码，需使用 PAT |
| `non-fast-forward` | 仓库创建时勾选了 README 等 | 删除仓库并重建为空仓库 |
| 标签已存在 | 上次推送中断 | 加 `-Force` 重新推送 |
| Actions 失败 | 见运行日志具体步骤 | 修复后重新打标签推送 |
| Release 缺少文件 | `fail_on_unmatched_files` 触发 | 检查 `package.ps1` 产物路径 |

使用 PAT 推送的方式：

```powershell
git remote set-url origin https://用户名:令牌@github.com/用户名/Vela.git
```

令牌在 <https://github.com/settings/tokens> 生成，勾选 `repo` 权限。

---

## 8. 可选增强

1. 为仓库添加 topics（`virtual-lan`、`p2p`、`file-transfer`、`windows`），提高可检索性；
2. 设置社交预览图（Settings → Social preview），使用 `docs/screenshots/home.png`；
3. 启用 Discussions 作为使用交流区，Issues 仅保留缺陷与需求；
4. 在 README 顶部保留版本、许可证与平台徽章，便于快速判断可用性。

## 9. 仓库卫生：哪些内容不能提交

本仓库是公开的。下面这些内容只留在本机或服务器上，`.gitignore` 已覆盖，**不要用 `git add -f` 强行加入**：

| 文件 | 内容 | 泄露后果 |
|---|---|---|
| `client/vela.cfg` | 客户端记住的服务器地址、组名、密码、虚拟 IP | 相当于公开服务器与密码 |
| `client/servers.txt` | 服务器地址簿（含备注、延迟） | 暴露服务器列表 |
| `groups.conf`（含服务器端 `/opt/vela/groups.conf`） | 所有组名与密码 | 任何人都能连进组网 |
| `*.log` | 公网 IP、组名、成员虚拟 IP、连接时间 | 暴露拓扑与使用规律 |
| `dist/`、`*.zip`、`*.exe`（`client/driver/*.exe` 除外） | 构建产物 | 体积大，应由 Release 分发 |
| `vela.prefs`、`versions/`、`update/` | 本机偏好、历史版本、下载缓存 | 含本机信息 |

提交前自检（三条都应**没有输出**）：

```powershell
git status --short
git ls-files | Select-String -Pattern "vela\.cfg|servers\.txt|groups\.conf$|\.log$"
git grep -n -I -E "47\.108\.224\.61|你的真实组密码"
```

README 与文档里的 `1.2.3.4:9528`、`组名:密码` 都是占位示例，不要写成真实值；截图里也不要出现真实服务器地址与成员 IP。

## 10. 本地自测命令

发布前建议在本机先跑一遍（与流水线同款）：

```bash
python server/vela_server.py --version
python server/vela_server.py --check
python server/vela_server.py --selftest
python server/selftest.py
```

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File client\build.ps1
$env:VELA_SKIP_TAP = '1'
.\client\link_selftest.exe 127.0.0.1:9610 组名 密码
.\client\robust_selftest.exe
.\client\hit_test.exe
```

客户端编译需要 `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`（Windows 自带 .NET Framework 4.x 即有）。

