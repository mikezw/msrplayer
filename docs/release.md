# 发布与自动更新文档

本项目使用 Velopack 1.2.0 打包 Windows x64 / ARM64 应用。GitHub Release 是公开下载页和默认更新源，阿里云 OSS 仅保存备用更新清单与全量更新包。

## 1. 发布流程

推送 `v*` tag 或手动选择 tag 运行 GitHub Actions 后：

1. 恢复解决方案依赖并运行测试。
2. 分别发布 `win-x64` 和 `win-arm64`。
3. 使用 `vpk pack --delta None` 生成 Setup.exe、MSI、便携版、全量更新包和 Velopack 清单。
4. 创建 GitHub Release：
   - 上传全部安装包、便携版、SHA256、全量更新包和 Velopack 清单；
   - 正文使用 GitHub 根据 `.github/release.yml` 自动生成 changelog；
   - 下载资产由 GitHub Release 页面自动展示，不再在正文中重复写入下载链接；
   - 不上传 `assets.*.json`、`github-release-notes.md` 或 OSS 清单。
5. GitHub 发布成功后调用 `MsrPlayer.ReleaseTool --updates-only`：
   - 使用 `AlibabaCloud.OSS.V2` 上传 OSS 更新资产；
   - 校验上传文件大小；
   - 合并远端 Velopack 清单；
   - 仅保留全量更新包；
   - 保留最新两个版本；
   - 删除更旧版本。
6. OSS 是备用源，上传失败不会阻塞已完成的 GitHub Release，但 CI 会将该步骤标记为失败并记录日志。

不再生成增量更新包，也不再执行 `vpk download`。客户端可从任意旧版本直接下载最新全量包并升级。

## 2. 分发职责

| 内容 | GitHub Release | OSS |
|---|---|---|
| Setup.exe / MSI | 上传 | 不上传 |
| 便携版 / SHA256 | 上传 | 不上传 |
| 全量更新 nupkg | 上传 | 上传 |
| `releases.win.json` | 上传 | 上传 |
| `releases.win-arm64.json` | 上传 | 上传 |
| `RELEASES` / `RELEASES-*` | 上传 | 不上传 |
| 下载页链接 | GitHub | 不发布 |

GitHub Release 页面不会出现 OSS 下载地址。

## 3. OSS 目录

默认前缀为 `msrplayer`：

```text
msrplayer/
└── updates/
    ├── releases.win.json
    ├── releases.win-arm64.json
    ├── MsrPlayer-1.2.2-full.nupkg
    ├── MsrPlayer-1.2.3-full.nupkg
    ├── MsrPlayer-1.2.2-win-arm64-full.nupkg
    └── MsrPlayer-1.2.3-win-arm64-full.nupkg
```

两个架构的清单和更新包都放在同一个 `updates/` 目录，因为 `SimpleWebSource` 只会向客户端基础地址追加 `releases.{channel}.json`。客户端备用更新基础地址为：

```text
https://<bucket>.oss-<region>.aliyuncs.com/<prefix>/updates
```

`SimpleWebSource` 会根据安装时记录的 channel 请求：

```text
/msrplayer/updates/releases.win.json
/msrplayer/updates/releases.win-arm64.json
```

## 4. GitHub 配置

在仓库 Settings → Secrets and variables → Actions 中配置。

### Variables

| 名称 | 示例 | 说明 |
|---|---|---|
| `OSS_ENDPOINT` | `oss-<region>.aliyuncs.com` | OSS Endpoint，可带 `https://` |
| `OSS_BUCKET` | `<bucket-name>` | 公共读 Bucket 名称 |
| `OSS_REGION` | `<region-id>` | Bucket 地域；可从 Endpoint 推断 |
| `OSS_PREFIX` | `<object-prefix>` | OSS 对象前缀，默认 `msrplayer` |
| `OSS_UPDATE_FEED_BASE_URL` | `https://<bucket>.oss-<region>.aliyuncs.com` | 可选，自定义 CDN 或 OSS 根地址；CI 会追加 `/<prefix>/updates` |

具体 Bucket、地域、域名和前缀只在 GitHub Variables 或本地环境中配置，不写入仓库文档。CI 生成的客户端备用更新地址格式为：

```text
https://<bucket>.oss-<region>.aliyuncs.com/<prefix>/updates
```

### Secrets

| 名称 | 说明 |
|---|---|
| `OSS_ACCESS_KEY_ID` | 具有该 Bucket 上传、列举、删除权限的 RAM 用户 AccessKey ID |
| `OSS_ACCESS_KEY_SECRET` | 对应 AccessKey Secret |

AccessKey 只通过环境变量传入发布工具，不写入仓库，不放入命令行参数，不打印到日志。

## 5. 客户端更新源

客户端始终优先检查 GitHub Release：

```text
GitHub Source → 成功且找到发布：使用 GitHub 清单和下载地址
GitHub Source → 请求失败或没有发布：回退 OSS SimpleWebSource
```

如果 GitHub 清单存在，但某个更新包下载失败，客户端会删除未完成的本地文件，再从 OSS 下载**同版本、同类型**的更新包。Velopack 随后按清单中的 SHA1/SHA256 和大小校验下载内容。

OSS 基础地址在构建时通过 MSBuild 属性注入：

```powershell
dotnet publish MsrPlayer/MsrPlayer.csproj `
  -p:UpdateFeedBaseUrl=https://<bucket>.oss-<region>.aliyuncs.com/<prefix>/updates
```

该值写入程序集元数据。CI 使用 `OSS_UPDATE_FEED_BASE_URL` 和 `OSS_PREFIX` 自动生成完整地址。未配置时，客户端只使用 GitHub Release，方便本地开发。

已安装旧客户端仍然只从 GitHub 检查更新。新版本发布后，旧客户端可以先从 GitHub 升级到支持 OSS 回退的版本，无需手动重装。

## 6. 本地手动发布

先设置环境变量：

```powershell
$env:OSS_ACCESS_KEY_ID = "<ram-access-key-id>"
$env:OSS_ACCESS_KEY_SECRET = "<ram-access-key-secret>"
```

仅上传备用更新资产：

```powershell
dotnet run --project MsrPlayer.ReleaseTool/MsrPlayer.ReleaseTool.csproj -- `
  --endpoint oss-<region>.aliyuncs.com `
  --bucket <bucket-name> `
  --region <region-id> `
  --prefix <object-prefix> `
  --artifact-dir Releases `
  --version 0.1.0 `
  --keep 2 `
  --updates-only
```

`--updates-only` 不会上传安装包，也不会清理 OSS 上遗留的旧 `downloads/` 目录。

### 列出 OSS 对象

只列出指定前缀下的对象，不上传、不删除：

```powershell
dotnet run --project MsrPlayer.ReleaseTool/MsrPlayer.ReleaseTool.csproj -- `
  --endpoint oss-<region>.aliyuncs.com `
  --bucket <bucket-name> `
  --region <region-id> `
  --prefix <object-prefix> `
  --list
```

### 核对上传结果

将本地 `Releases` 中的当前版本更新资产与 OSS 对象逐一比对：

```powershell
dotnet run --project MsrPlayer.ReleaseTool/MsrPlayer.ReleaseTool.csproj -- `
  --endpoint oss-<region>.aliyuncs.com `
  --bucket <bucket-name> `
  --region <region-id> `
  --prefix <object-prefix> `
  --artifact-dir Releases `
  --version 0.1.0 `
  --updates-only `
  --verify
```

输出 `success: true` 表示所有更新对象都存在且大小一致；Velopack 清单按合并后的内容验证。

### Release Notes 生成

GitHub Actions 调用 `repos/{owner}/{repo}/releases/generate-notes`，根据当前 tag 与前一个 tag 之间的提交生成正文，并应用 `.github/release.yml` 中的分类和排除规则。生成的文件只用于 `gh release create/edit --notes-file`，不会作为 Release 资产上传。

正文只包含版本 changelog；安装包、便携版和校验文件由 GitHub Release 页面在下方自动展示，不再重复生成下载路径。

`--list` 与 `--verify` 互斥；`--updates-only` 可以与 `--verify` 组合，只核对更新资产。RAM 用户需要 `oss:ListObjects` 权限；发布工具不会修改 Bucket 或对象 ACL，公共读权限需在 OSS 控制台配置。

## 7. 保留策略

- x64 与 ARM64 分别保留最新两个版本。
- 更新包按 Velopack 清单中的版本号保留。
- 发布顺序为：上传并校验全部新文件 → 合并并上传清单 → 删除过期更新包。
- 不允许发布比远端当前版本更旧的版本。
- 重复发布同一版本会覆盖同一组对象，不会增加版本数量。
- `--updates-only` 不处理安装包目录。

## 8. 安全说明

当前采用公共读 OSS。任何获得更新文件 URL 的人都可以下载并可能产生外网流量费用。

建议：

- OSS 只保存更新清单和全量更新包，不保存安装包；
- 不上传凭据、私有配置或用户数据；
- 使用只具备目标前缀读写权限的 RAM 用户；
- 定期检查 OSS 流量和账单；
- 如后续需要防恶意刷流量，再增加 CDN、签名 URL 或 WAF。

OSS 地址编码在客户端中只能减少公开暴露面，不能阻止用户提取该地址。
