# Windows 试玩包：itch.io 发布与更新（2026-12-01，方案 A）

## 玩家这边

- 推荐用 **itch 桌面客户端**安装：每次发新版，客户端会自动下载增量更新（只下变化的文件）。
- 也可以在网页上下载 zip。旧版删掉、解压新版即可，**进度不会丢**。
- 主菜单左下角显示版本号；如果有更新的版本，版本号上方会出现红色的「有更新 v… · 前往下载」，点击后打开下载页。
- 进度保存位置（与游戏文件夹分开，更新不会碰）：
  - 进度 / 区域存档点：`%USERPROFILE%\AppData\LocalLow\NullSpace\NULL SPACE\`（`progress.json`、`checkpoint.json`）
  - 设置与改键：注册表 `HKCU\Software\NullSpace\NULL SPACE`
  - `progress.json.bak` 是上一次存档的副本。主存档损坏时自动读取它，损坏的文件另存为 `progress.json.corrupt`。

## 开发这边

一次性准备（需要用户操作）：

1. 注册 itch.io 账号，新建项目：Kind = Downloadable。访问权限二选一：Restricted + 下载密钥，或 Public 但不加入搜索。
2. 安装 butler，然后运行 `butler login`（在浏览器里授权）。
3. 编辑 `Assets/_Project/Resources/ReleaseChannel.json`：`itchTarget` 填 `"<用户名>/<项目 slug>"`，`pageUrl` 填项目页地址。`windowsChannel` 保持 `windows`。

发版：

```bash
Tools/publish_itch.sh            # 构建 Release Windows x64 → butler push <target>:windows --userversion <版本>
Tools/publish_itch.sh --dry-run  # 只构建并打印 push 命令
Tools/publish_itch.sh --skip-build
```

- 版本号由 `BuildScript` 在构建时自动生成：`yyyy.MM.dd.HHmm-<commit>[-dirty]`（UTC 时间）。生成的版本号写入 `Builds/Windows/version.txt`。构建结束后 `ProjectSettings` 里的 `bundleVersion` 会恢复原值，不会出现改动。用 `-buildVersion <v>` 可以手动指定版本号。
- 游戏内的更新检查在 `Core/UpdateCheck`：只请求 `itch.io/api/1/x/wharf/latest`（URL 里只有 target 和 channel，不带任何玩家信息），超时 8 秒，失败时不提示。以下情况不运行：Editor、batchmode、`-autoplay` / `-tour` / `-record` / `-noupdatecheck`、`itchTarget` 为空。日志前缀是 `[Update]`。
- 项目页如果是 Restricted，wharf 接口可能拿不到版本号，这时游戏内提示不会出现；itch 客户端自己的更新不受影响。
- 关卡改动后，旧的区域存档点会因为布局哈希不同自动作废，玩家回到该关的「继续」位置。不要修改关卡 id（存档里存的就是 id）；如果确实要改，需要先给 `GameProgress` 加一张迁移表。
