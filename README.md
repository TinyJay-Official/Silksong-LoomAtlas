# 织途 · LoomAtlas

《空洞骑士：丝之歌》中文互动地图模组。打开地图就能查找收集品、核对任务进度、查看取景图，并在全图与探索模式之间切换。由小洁随笔发布。

**[下载 Windows 一键安装包](https://github.com/TinyJay-Official/Silksong-LoomAtlas/releases/latest/download/LoomAtlas-0.9.14.9-Windows-x64.zip)**　·　[版本说明及校验文件](https://github.com/TinyJay-Official/Silksong-LoomAtlas/releases/latest)　·　[完整使用说明](USAGE.txt)

> 适用 Windows x64、Steam 直装版、游戏修订号 33502。首次安装默认显示全图，含探索剧透。想保留探索体验，可在进入地图前按 F1 切到探索模式。

## 三步安装

1. 退出游戏。在 Releases 下载 **LoomAtlas-0.9.14.9-Windows-x64.zip**，完整解压到独立文件夹。GitHub 自动生成的 Source code 压缩包只供开发者使用。
2. 双击 **安装织途.exe**。只有一份符合条件的游戏时自动安装。找不到或发现多份时，选择平时使用的 `Hollow Knight Silksong.exe`。
3. 提示安装完成后，从 Steam 启动游戏并进入存档。按 **M** 或轻按手柄 **LB** 打开地图。

需要 .NET Framework 4.7.2 或更高版本。安装器会核对游戏版本，在需要时补齐 BepInEx 5.4.23.2 与配置管理器 18.3。无需联网或手动复制组件。使用 r2modman、Thunderstore 独立配置的玩家请勿直接安装到游戏根目录。未验证其他系统和游戏版本。

## 地图操作

| 功能 | 键盘 | 手柄 |
| --- | --- | --- |
| 打开或关闭地图 | M | 轻按 LB |
| 在地图中查找地点 | F | 十字键上 |
| 查看任务和材料进度 | Q | 十字键右 |
| 历史轨迹、隐藏已完成点 | P、H | 通过地图界面操作 |
| 配置、小地图 | F1、F10 | 通过键盘操作 |

- **探索与收集**　按类别筛选点位，区分手动标记和游戏判定。传送默认关闭，启用后仍受游戏状态限制。
- **任务追踪**　查看阶段、交付地点与材料进度。育巢盛宴、遗孤盛宴可按材料查看推荐工具及获取地点。
- **实景定位**　2,237 个点位支持实景预览。角色和道具会随存档进度变化，另有 86 项没有独立预览。导航至目标房间后按 F9 可在本机保存个人定位截图。

## 修复与卸载

退出游戏后重新运行安装器可修复缺失文件。使用同一目录的 **卸载织途.exe** 卸载，保留玩家数据和共享前置。回退和冲突处理见 [使用说明](USAGE.txt)。

## 隐私与反馈

地图不需要登录。本模组与安装器不上传存档、定位截图或轨迹。游戏目录内的 `BepInEx/config/LoomAtlas` 存放地图资料和玩家本机记录。回退备份保存在 `%LOCALAPPDATA%\LoomAtlas\Backups`。安装器未签名，请从本仓库下载，并对照 Release 中的 SHA-256 文件。

[报告问题](https://github.com/TinyJay-Official/Silksong-LoomAtlas/issues)时请附版本、错误提示和复现步骤。公开截图前遮住文件路径和通知，请勿上传完整日志、个人配置或存档。

## 源码

[构建指引](BUILD.md) · [模组代码](Mod/src) · [安装器代码](Installer) · [第三方组件说明](ThirdParty/Notices.md)

非官方玩家作品，与 Team Cherry 无隶属关系。游戏及商标归原权利人所有。本项目不提供游戏本体。
