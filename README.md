# 织途 · LoomAtlas

**《空洞骑士：丝之歌》中文互动地图**　·　小洁随笔

还差一块面具碎片？按 **M** 打开地图，隐藏已完成的点位，再对照实景图找路。卡在「育巢盛宴」时，按 **Q** 就能查看还缺多少材料、该带哪些工具。

**[下载 Windows 一键安装包](https://github.com/TinyJay-Official/Silksong-LoomAtlas/releases/download/v0.9.15.1/LoomAtlas-0.9.15.1-Windows-x64.zip)**　·　[版本说明及校验文件](https://github.com/TinyJay-Official/Silksong-LoomAtlas/releases/latest)　·　[完整使用说明](USAGE.txt)

📺 **[去 B 站看视频](https://www.bilibili.com/video/BV1AR2MzhEzC)**　如果「织途」帮你少走了弯路，欢迎关注 **小洁随笔**，顺手给视频来个**一键三连**（点赞、投币、收藏）。谢谢支持！

> 适用 Windows x64、Steam 直装版，游戏修订号 33502。下方截图含区域与任务剧透。[跳到安装步骤](#三步安装)

![织途地图缩放至钟心镇周边，左侧列出长椅、面具碎片与丝线轴的收集进度](docs/screenshots/atlas.png)

<table>
  <tr>
    <td width="50%" valign="top">
      <a href="docs/screenshots/quests.png"><img src="docs/screenshots/quests.png" alt="育巢盛宴任务面板按材料显示已收集数量、缺口和推荐工具" width="100%"></a><br>
      <strong>任务追踪</strong> · 看还差多少材料，该用哪种工具。
    </td>
    <td width="50%" valign="top">
      <a href="docs/screenshots/guide.png"><img src="docs/screenshots/guide.png" alt="长针的地图位置和实景图，右侧附带获取提示" width="100%"></a><br>
      <strong>实景攻略</strong> · 点开长针的获取地点，对照实景找入口。
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <a href="docs/screenshots/route.png"><img src="docs/screenshots/route.png" alt="角色奔跑时，青色光点在游戏场景中指示前进方向" width="100%"></a><br>
      <strong>场景引路</strong> · 跟着青色光点前进，少走岔路。
    </td>
    <td width="50%" valign="top">
      <a href="docs/screenshots/minimap.png"><img src="docs/screenshots/minimap.png" alt="机枢核心长椅旁，右上角小地图显示当前位置和周围通道" width="100%"></a><br>
      <strong>随身小地图</strong> · 按 F10，边跑图边看附近的通道。
    </td>
  </tr>
</table>

<sub>截图取自织途不同开发版本的实机测试，点击可查看大图。界面细节和收集进度会因版本与存档而异。</sub>

## 三步安装

首次安装默认显示全图。想保留探索体验，可在打开地图前按 **F1** 切到探索模式。

1. 退出游戏。在 Releases 下载 **LoomAtlas-0.9.15.1-Windows-x64.zip**，完整解压到独立文件夹。GitHub 自动生成的 Source code 压缩包只供开发者使用。
2. 双击 **安装织途.exe**。程序会先在本机检查安装状态，按提示选择安装或更新。找不到或发现多份时，选择平时使用的 `Hollow Knight Silksong.exe`。
3. 提示安装完成后，从 Steam 启动游戏并进入存档。从长椅起身，等角色能自由移动，再按 **M** 或轻按手柄 **LB** 打开地图。

需要 .NET Framework 4.7.2 或更高版本。安装器会核对游戏版本，在需要时补齐 BepInEx 5.4.23.2 与配置管理器 18.3。无需联网或手动复制组件。使用 r2modman、Thunderstore 独立配置的玩家请勿直接安装到游戏根目录。未验证其他系统和游戏版本。

本版安装 4,173 张自摄实景图。另有 479 张早期补拍仅随包归档。安装和查看实景都不依赖其他地图模组的缓存。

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

## 打不开地图时

若长椅上出现提示，先起身再开图。仍无反应时，退出游戏并重新打开 **安装织途.exe**，选择 **诊断报告**。检查结果会区分文件是否齐全、插件是否加载、开图请求是否被游戏状态拦下。诊断仅在本机运行，可自行复制或保存摘要。

## 修复与卸载

退出游戏后重新运行安装器可修复缺失文件。GitHub 版与网盘版分开构建，同版本提示文件不同且地图工作正常时，无需切换。使用同一目录的 **卸载织途.exe** 卸载，保留玩家数据和共享前置。回退和冲突处理见 [使用说明](USAGE.txt)。

## 隐私与反馈

地图不需要登录。本模组与安装器不上传存档、定位截图或轨迹。游戏目录内的 `BepInEx/config/LoomAtlas` 存放地图资料和玩家本机记录。回退备份保存在 `%LOCALAPPDATA%\LoomAtlas\Backups`。安装器未签名，请从本仓库下载，并对照 Release 中的 SHA-256 文件。

[报告问题](https://github.com/TinyJay-Official/Silksong-LoomAtlas/issues)时请附版本、错误提示和复现步骤。公开截图前遮住文件路径和通知，请勿上传完整日志、个人配置或存档。

## 源码

[构建指引](BUILD.md) · [模组代码](Mod/src) · [安装器代码](Installer) · [第三方组件说明](ThirdParty/Notices.md)

非官方玩家作品，与 Team Cherry 无隶属关系。游戏及商标归原权利人所有。本项目不提供游戏本体。
