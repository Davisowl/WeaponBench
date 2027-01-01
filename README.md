# WeaponBench · 腐烂国度2 武器工作台

**v2.2.9** · State of Decay 2 (38.2) · 单人游戏 · UE4SS Lua 后端 + .NET WinForms 界面

> 非官方模组，与 Undead Labs / Xbox Game Studios 无关。使用前请自行备份存档。

**站点入口（GitHub Pages）**：https://davisowl.github.io/WeaponBench/

## 从这里开始

| 内容 | 链接 |
|---|---|
| 模组主页、功能与截图 | [打开网站](https://davisowl.github.io/WeaponBench/) |
| 构建说明（编译、安装、pak 重打包、自动测试、Page 部署） | [构建说明](https://davisowl.github.io/WeaponBench/build.html) |
| 完整源码浏览器（逐文件、行号、复制与原件下载） | [完整源码](https://davisowl.github.io/WeaponBench/source.html) |
| 版本记录 | [版本记录](https://davisowl.github.io/WeaponBench/changelog.html) |
| 下载运行包 | [WeaponBench_v2.2.9_sod2_38.2_web.zip](https://davisowl.github.io/WeaponBench/downloads/WeaponBench_v2.2.9_sod2_38.2_web.zip) |
| 下载洁净源码包（不含 EXE/DLL） | [WeaponBench_v2.2.9_clean_source_web.zip](https://davisowl.github.io/WeaponBench/downloads/WeaponBench_v2.2.9_clean_source_web.zip) |
| 单独下载皮肤资源包 | [999-WeaponBenchSkins_P.pak](https://davisowl.github.io/WeaponBench/downloads/999-WeaponBenchSkins_P.pak) |
| 校验值 | [SHA256 清单](https://davisowl.github.io/WeaponBench/downloads/SHASUMS256.txt) |

网站上的两个 `_web` 安装/源码包已把 `使用说明.md` 中两条本机路径与用户名替换为占位符；程序、Lua/C# 源码、脚本和 pak 的内容与原始发布包逐字节相同。因此 `_web` 包的哈希与未脱敏原始包不同，以上方站内清单为准。

## v2.2.9 修复

- **一个社区的皮肤不再影响其他社区**：v2.2.8 只有一份全局 `ui_skin_items.txt`，而且读档/跟踪时会把记录按当前社区的武器位置重写。v2.2.9 以运行时 `DaytonSaveGame.GameId` 识别当前社区，每个社区写入独立的 `ui_skin_items_<GameId>.txt`，切换社区只读取自己的文件。
- **旧版全局记录默认隔离**：`ui_skin_items.txt` / `ui_skins.txt` 不再自动套用到任何社区。若要保留旧皮肤，请只在原本添加皮肤的那个社区中创建 `ui_claim_legacy_skins.txt` 并进入一次；记录会导入该社区文件并自动删除标记。
- **卡顿修复**：隐藏界面时停止周期扫描社区仓库和重写状态；状态内容相同时零写入；皮肤跟踪降到 1 秒周期并一次性建立“型号+改装”索引；鼠标底层钩子只在工作台可见时安装。
- **实测对比（同一存档 45 条绑定）**：v2.2.8 主循环 tick 平均约 12.2–12.6ms、周期峰值 78–81ms；v2.2.9 隐藏游玩平均约 1.1–1.4ms、稳定峰值 11–12ms，隐藏时 `ui_state.txt` 零写入，界面进程约 0.4% 单核。
- **社区隔离实测**：“自由之地”的 `Rifle_M14DMR_C` 为 `snow`（Diffuse=`rifle_arctic_warfare_a`）；在“彷徨者”中单独设为 `forest`（Diffuse=`camo_03_p`）后，两个社区各自文件独立，切回自由之地仍为 `snow`。

已安装版本通过最终 AutoTest **PASS 45/45**（`v229_final_clean_run1`，`-SkipLaunch`，58.2s，当前主武器 M14DMR、皮肤 snow）。UI 测试未点击确认，`UE4SS.log` 中无 `confirm begin/confirmed`。

## 安装

1. 解压运行包，把 `WeaponBench` 文件夹放到
   `<游戏目录>\StateOfDecay2\Binaries\Win64\ue4ss\Mods\WeaponBench`。
2. 在 `ue4ss\Mods\mods.txt` 中加入 `WeaponBench : 1`。
3. 把 `Paks\999-WeaponBenchSkins_P.pak` 复制到
   `%LOCALAPPDATA%\StateOfDecay2\Saved\Paks\`。
4. 进入存档后按 **Alt + F** 打开工作台，**Esc** 关闭。

从 v2.2.8 升级时必须同时替换 `Scripts\main.lua` 与 `WeaponBenchOverlay.exe`。运行后会按社区生成 `ui_skin_items_<GameId>.txt`，界面打开状态记录在 `ui_view.txt`。

**不要**把 companion pak 放进游戏本体 `Content\Paks`；旧版 `004-WeaponBenchSkins_P.pak` 应删除。该 pak 是纯数据资源包，会覆盖 `camo_04_a`、`camo_03_p`、`camo_01_p`、`camo_06_a`、`rifle_arctic_warfare_a` 五个原版贴图槽位——除枪械外，使用这些槽位的角色服装与 Arctic Warfare 原生外观也会改变；删除 pak 即恢复原版贴图。草地 `camo_02_p` 与 SCAR-H FDE 不受影响。缺少 pak 时界面和配件功能仍可用，但五张自制皮肤会显示为原版贴图。

## 从源码构建

洁净源码包使用 **Windows 自带的 .NET Framework 4.x `csc.exe`** 编译，不需要 Visual Studio、Node 或 Python。解压后进入 `WeaponBench` 目录：

```bat
build_overlay.cmd
```

脚本会编译 `src\WeaponBenchOverlay.cs` 与 `src\WeaponBenchArmoryUI.cs`，生成 `WeaponBenchOverlay.exe`。完整步骤、环境要求、可选贴图管线、pak 重打包和 AutoTest 运行方式见网站的[构建说明](https://davisowl.github.io/WeaponBench/build.html)。

本仓库的源码目录是 [`source/files/`](source/files/)（从洁净源码包展平后的同一套文件）。若直接在本仓库操作，进入该目录运行 `build_overlay.cmd` 即可。

## 仓库结构

```text
index.html                 模组主页（静态网站入口）
source.html                完整源码浏览器
build.html                 详细构建、安装与测试说明
changelog.html             版本记录
assets/                    实机证据与皮肤缩略图
downloads/                 运行包、洁净源码包、独立 pak、SHA256 清单
source/files/              完整的 Lua/C#/脚本/文档与贴图工具源码
```

网站是纯静态页面：没有外部脚本、字体 CDN、分析或跟踪。GitHub Pages 从 `main` 分支根目录直接发布，根目录的 `.nojekyll` 禁用 Jekyll 后处理，确保原样提供源码与二进制下载。

## 自动测试

安全自动测试只操作界面、页签、分类、分页与“待应用”项，不会点击“确认修改”，不会换枪或提交扣费。运行前保持游戏前台：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\AutoTest.ps1 ^
  -ModDir . -OutputDir .\test-output\manual -SkipLaunch -NoPause
```

测试会检查游戏前台、鼠标锁定、Alt+F 通断、语言切换、分类与分页、恢复默认按钮、无 `confirm begin/confirmed` 日志，以及 companion pak 位于 `Saved\Paks`。检查项数会随当前武器的原配/已改装状态变化；关键是 `result=PASS`。

## 许可与致谢

- 本仓库未附正式开源许可证；公开可见不等于授权再分发或商用。如需授予他人修改/再分发权，请先添加 `LICENSE`。
- 运行依赖 [UE4SS](https://github.com/UE4SS-RE/RE-UE4SS)；贴图管线使用 Unreal Engine 的 `texconv` 与社区工具 `repak`，均不在本仓库内再分发。
- State of Decay 2 及相关名称、素材归其各自权利人所有。
