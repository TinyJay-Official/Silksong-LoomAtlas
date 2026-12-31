# 织途地图 0.9.15.2 离线安装（GitHub 版）

本版带完整图库、任务说明和离线检测。无需预装旧版。手动启动安装器会先自检，用户再选择安装或更新。命令行仍按下面的安装流程运行。保留存档、轨迹、用户设置和已有的地图模式。

本说明供获得玩家本机操作授权的豆包、其他桌面助手和手动安装者使用。仅在玩家明确要求本机操作时执行。游戏文件和诊断记录仅在本机处理。没有本地文件和命令执行权限时，请让玩家解压后双击「安装织途.exe」。

如果用户仅说「帮我安装这个 Mod」，请按本说明在本机检查并安装。游戏内首次打开默认为全图模式，F1 的「地图范围」可切换。更新时保留玩家现有的地图模式，不要编辑或删除设置文件，也不要将作者的配置复制给玩家。

## 安装顺序

1. 先确认玩家平时从 Steam 或本地游戏目录直接启动。如果通过 r2modman、Thunderstore 配置或其他外置加载器启动，停在只读检查，先确认使用的配置。本包只处理游戏目录直装。保留安全设置，不要求管理员权限。不要关闭玩家的游戏。
2. 完整解压外层 ZIP 到独立的短路径，进入 LoomAtlas-0.9.15.2-Windows-x64 文件夹。请不要解压 data 内的三个子包。工作目录应能同时看到本文件、「安装织途.exe」和 data 文件夹。目录中包含 Windows x64 .NET Framework 4.7.2 安装工具，离线前置，已生成的地图、任务和图库索引。无需联网、Python、重新生成索引或安装其他地图插件。
3. 在解压目录用 Windows PowerShell 执行只读检查。用管道读出一行 JSON。程序只在没有传入参数时显示图形界面。请等命令结束，判断 ok 和 status。

```powershell
$tool = (Resolve-Path -LiteralPath '.\安装织途.exe').Path
$ErrorActionPreference = 'Stop'
$OutputEncoding = [Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
$targetArgs = @()
$pre = & $tool --check @targetArgs --json | ConvertFrom-Json
$pre | Format-List
if ($pre.version -ne '0.9.15.2') { throw '版本不匹配，请核对解压目录。' }
```

4. 返回 SELECT_GAME 时请玩家选择平时玩的那份游戏，或使用玩家已明确指定的目录。用实际目录代替示例，再检查一次。不能擅自挑选第一个副本。本版不会在 JSON 中返回游戏绝对路径。请保留同一个 PowerShell 会话中的 $targetArgs。自动定位成功时沿用空参数，不执行下一段。

```powershell
$dir = Read-Host '输入已确认的游戏根目录'
if (-not (Test-Path -LiteralPath (Join-Path $dir 'Hollow Knight Silksong.exe') -PathType Leaf)) { throw '未找到游戏程序。' }
$targetArgs = @('--game', $dir)
$pre = & $tool --check @targetArgs --json | ConvertFrom-Json
if ($pre.version -ne '0.9.15.2') { throw '安装器版本不匹配。' }
```

5. 检查为 ADD_LOADER、ADD_MOD、UPGRADE 或 REPAIR 才执行下面安装。若已经 VERIFIED 则跳过写入，直接验收。纯净安装会补齐 BepInEx 5.4.23.2 和 F1 设置管理器 18.3，已有可识别版本则复用。脚本退出后仍可通过备份回退。所有备份都在游戏外。不要另外复制整个 BepInEx 目录。

   若结果含 managerWarning，仍按 ok 和 status 判断地图安装结果。遇到多个管理器、无法识别的同名文件或两者并存，程序只跳过可选的 F1 组件。照常安装并验证地图，将 managerWarning 中的相对位置和说明转告玩家即可。无需玩家先处理或删除任何 DLL，不要重装前置。文件验收成功不能证明 F1 已能运行。

```powershell
if ($pre.ok -and $pre.status -in @('ADD_LOADER','ADD_MOD','UPGRADE','REPAIR')) {
    $r = & $tool --install @targetArgs --json | ConvertFrom-Json
    $r | Format-List
    if (-not $r.ok) { throw $r.message }
}
```

6. 安装或复用后单独验收。预期版本 0.9.15.2，状态 VERIFIED。scenes 统计安装的 4,173 张图，photoLinks 包括 4,300 条索引记录。14 条因房间不符而停用，4,286 条有效。illustratedPoints 只统计有预览的 2,237 个编号。另有 86 项暂时无法展示实景。

仅在验收通过后报告版本、安装位置、是否复用前置和实际结果。有修改时报告安装器返回的脱敏备份位置。已经是完整版本时说明未写入文件。安装器不启动游戏。玩家自己启动后可用 --log 查看本次日志是否包含加载记录。首次使用时告诉玩家先从长椅起身，等角色可以自由行动后短按 M、长按 Tab 约 0.5 秒或轻按手柄 LB 打开地图，按 F1 切换地图范围。只有返回 LOADED 才能说已看到插件加载，文件校验通过不能证明实机功能已测试。

```powershell
if ($pre.ok) {
    $v = & $tool --verify @targetArgs --json | ConvertFrom-Json
    $v | Format-List
    if (-not $v.ok -or $v.status -ne 'VERIFIED') { throw $v.message }
    if ($v.version -ne '0.9.15.2' -or $v.scenes -ne 4173 -or $v.photoLinks -ne 4300 -or
        $v.visibleLinks -ne 4286 -or $v.archivedLinks -ne 14 -or $v.illustratedPoints -ne 2237 -or
        $v.unillustratedPoints -ne 86) { throw '文件或图库不匹配，请保留现场，检查版本和来源。' }
}
```

如果单独执行以下诊断、回退或卸载，请先按第 3、4 步初始化工具和目录参数。

## 只读排查

玩家反馈安装成功却无法开图时，请先确认角色已经起身并能自由移动，再核对实际启动目录。上次进过存档后，可在游戏已退出时运行下面的本地检查。

```powershell
$diagnosis = & $tool --diagnose @targetArgs --json | ConvertFrom-Json
$diagnosis.heading
$diagnosis.message
```

DIAGNOSED 表示检测已完成。是否安装成功看 fileCheck，是否初始化完成看 diagnostic.log 和 diagnostic.events。ready 表示读到初始化完成标记。map_opened 表示有过成功开图记录。bench_blocked 表示曾在长椅休息时尝试开图，请提示先起身重试，无需因此重装。stale、missing 或 unreadable 时不能判断游戏最近一次加载是否成功。F1 是可选组件，配置管理器重复不等于地图损坏。安装器仅在前置确认属于本包且其他文件匹配时补齐缺失项，停用或自定义的配置需先由玩家核对。

所有命令行操作均离线。完整命令输出可能包含本机路径，仅供本地排查。需要留存时，玩家可打开「安装织途.exe」中的「诊断报告」，核对中文摘要后自行复制或保存 .txt 文本。

## 提示和保护

| 返回 | 操作 |
| --- | --- |
| GAME_RUNNING | 让玩家正常保存退出后重试。不强制结束游戏。 |
| OLD_MAP | 提示玩家 legacyMaps 列出的旧插件。仅在玩家明确允许备份并停用这几项后，才可在检查、安装命令中追加 --disable-old-map。 |
| OTHER_MAP | 显示 otherMaps 名单，提示可能存在热键冲突。仅在玩家确认保留后才可追加 --keep-other，验收时同样指定。 |
| CHECK_LOADER、DUPLICATE_MOD、MANAGED_PROFILE、LINK、UNKNOWN_MOD | 先核实冲突，保留原文件。不要强制覆盖、移除或重装前置。 |
| VERSION_MISMATCH、NEWER_VERSION | 保留现有安装。本包按本机版本 33502 的游戏程序集和地图资源生成，不能跨版本套用。 |
| INCOMPLETE_PACKAGE、INDEX_ERROR、BAD_COPY | 重新检查 ZIP 完整性并解压到新目录，不得跳过校验。 |
| NO_SPACE、NO_ACCESS、READ_ONLY、LONG_PATH、CHANGED | 说明实际原因并停下。不要修改安全策略或清理玩家文件。 |
| FAILED_REVERTED | 更新失败且本次改动已恢复。不要报告安装成功。 |
| RECOVERY_REQUIRED | 保留本机备份和相应安装器。游戏退出且玩家同意恢复后，用同版安装包执行 --rollback。 |

## 回退与卸载

只有玩家要求回退或卸载时才执行相应操作。保留 data 和本机备份。回退会恢复最近一次实际变动，重复运行返回 VERIFIED 不会新建备份。卸载移除匹配本版的织途文件，保留共享前置、个人设置、轨迹和存档。若旧地图由这份安装器暂时停用，卸载时会尝试恢复。文件被用户改动时会停止，避免误覆盖。

```powershell
# 仅恢复上一次改动
& $tool --rollback @targetArgs --json | ConvertFrom-Json
```

```powershell
# 仅在决定卸载时运行
& '.\卸载织途.exe' --uninstall @targetArgs --json | ConvertFrom-Json
```

完整包检查可单独执行 `& $tool --audit --json | ConvertFrom-Json`。预期 PACKAGE_OK，checkedFiles 为 4674，historicalPictures 为 479。只安装新版实景图，479 张早期补拍图留在资料包中。不安装、不下载原地图 Mod 的图片，也不要删除玩家已有的缓存。缺少独立预览的 86 个编号列在根目录的缺图说明.tsv。
