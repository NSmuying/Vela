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
