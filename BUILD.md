# 从源码构建

## 编译插件

准备 Windows x64、.NET Framework 4.7.2 或以上、PowerShell 7，以及装有 BepInEx 5.4.23.2 的《空洞骑士：丝之歌》Steam 游戏副本。使用独立测试目录。构建只读引用游戏程序集。

```powershell
$game = Read-Host '游戏根目录'
.\Mod\Build.ps1 -GameRoot $game
```

生成 `Mod/LoomAtlas.dll`。光标纹理由 Bake.cs 本地生成。运行时地图、点位、任务及图文索引位于 Data 目录，local-guide.json 在打包时压缩为 local-guide.gz。游戏贴图和图标由本机游戏加载。

## 制作完整安装包

使用 Python 3.11 标准库。把下列六个文件按表中名称放入单独的输入文件夹，无需解压。构建脚本校验 SHA-256，并要求游戏版本匹配已验证的修订号 33502。如上游重新生成了压缩包，先核实来源及差异。

| 文件 | 来源 |
| --- | --- |
| bep.zip | [BepInEx Windows x64 5.4.23.2](https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.2/BepInEx_win_x64_5.4.23.2.zip) |
| manager.zip | [Configuration Manager 18.3 BepInEx 5](https://github.com/BepInEx/BepInEx.ConfigurationManager/releases/download/v18.3/BepInEx.ConfigurationManager.BepInEx5_v18.3.zip) |
| manager-src.zip | [Configuration Manager 对应源码](https://codeload.github.com/BepInEx/BepInEx.ConfigurationManager/zip/refs/tags/v18.3) |
| doorstop-src.zip | [UnityDoorstop 4.3.0 对应源码](https://codeload.github.com/NeighTools/UnityDoorstop/zip/refs/tags/v4.3.0) |
| Scenery.zip | [0.9.15.1 安装包](https://github.com/TinyJay-Official/Silksong-LoomAtlas/releases/download/v0.9.15.1/LoomAtlas-0.9.15.1-Windows-x64.zip) 内的 data/Scenery.zip |
| Archive.zip | 同一份 GitHub 安装包内的 data/Archive.zip，仅含 479 张早期补拍 |

```powershell
$inputs = Read-Host '打包输入目录'
py -3.11 .\build_release.py --game $game --inputs $inputs --out .\Build
```

请使用 GitHub Release 内的图库子包。其他渠道的图片即使内容相同，ZIP 元数据也可能不同。

脚本重编译插件和安装器，生成安装清单与校验常量，运行离线自检。生成的 ZIP 和 SHA-256 文件位于 Build 目录。构建时间与编译器环境会影响二进制哈希。

## 验收

将成品完整解压。以下命令只读，不启动游戏。安装器命令行支持 `--game` 指定测试游戏目录。测试安装、修复、卸载和回滚时请仅使用隔离副本。

```powershell
$kit = Read-Host '安装器所在目录'
$test = Read-Host '隔离测试游戏目录'
& "$kit\安装织途.exe" --audit --json
& "$kit\安装织途.exe" --check --game $test --json
& "$kit\安装织途.exe" --diagnose --game $test --json
```

默认打包时会重新编译插件。若需保留已经实测的同版二进制文件，可将其放在 `Mod/LoomAtlas.dll` 并向打包命令追加 `--tested-plugin-sha256 <实测文件的 SHA-256>`。校验值不匹配时会停止打包。其余输入和成品仍执行相同检查。

在已安装本版且没有个人图片的测试副本上执行 `.\Tests\Check-Gallery.ps1 -GameRoot $test`，校验图片路径、预览数量与分阶段指引。

完整包自检应返回 PACKAGE_OK，核对 4,674 个文件，其中 479 张早期补拍仅归档。诊断只读，不写入游戏目录或上传日志。测试时请勿在公开反馈中贴出完整的本机日志。
