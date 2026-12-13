# 安卓引擎工具箱 · WinUI 3（全 C# 重写版）

这是原「安卓引擎工具箱（YYB Toolbox）」的 **C# / WinUI 3 全量重写版本**，即本仓库 `win-ui`
分支的根目录内容；原 Python 实现保留在 `main` 分支，互不覆盖。

**官网**：<https://yyb-toolbox.pages.dev/>（双端下载入口）

**下载（WinUI 3 重写版）**：

*离线包（内置 dd / QEMU 工具，约 234 MB）*
- GitHub Release：[v1.4.0-winui](https://github.com/cuibolan/yyb-toolbox/releases/tag/v1.4.0-winui)（`YYBToolbox_Setup_1.4.0.exe`）
- 国内镜像（豆包云盘，同一文件）：[YYBToolbox_Setup_1.4.0.exe](https://feishu.doubao.com/drive/file/L4OabBWCpou0x4xilaLcO0OJnEe)

*Online 精简版（约 63 MB，工具首次镜像修补时按需联网下载）*
- GitHub Release：[v1.4.2-winui](https://github.com/cuibolan/yyb-toolbox/releases/tag/v1.4.2-winui)（`YYBToolbox_Setup_1.4.2_Online.exe`）
- 国内镜像（豆包云盘，同一文件）：[YYBToolbox_Setup_1.4.2_Online.exe](https://feishu.doubao.com/drive/file/Ku2mbLXBso5uaxxJCXMcT7KSnsb)

*工具备用下载（Online 包自动下载失败 / 过慢时手动兜底，程序不会自动拉取云盘链接）*
- QEMU 安装器（豆包云盘，与 `tools` Release 同一文件，180,204,136 字节）：[qemu-w64-setup-20250826.exe](https://feishu.doubao.com/drive/file/EwaxbSx3YoDC04xFaFkcKhygnWf)
  - 手动放置：下载后改名为 `qemu-w64-setup.exe`，放到 `%LOCALAPPDATA%\YYBToolbox\tools\root\`，工具箱检测到本地已存在即跳过自动下载；`dd.exe` 暂无云盘镜像，仍从 Release 获取。

> **安全检测（仅限 1.4.0 离线旧包）**：`YYBToolbox_Setup_1.4.0.exe`（1.4.0 离线全量包，旧版本）已于 2026-11-30 通过 360 软件开放平台安全检测（软件 ID 5096787）；该结果仅对该旧离线包有效，**不适用于后续 1.4.1 / 1.4.2 Online 精简包**，新包若被拦截需另行提交复核。
>
> <img src="https://aka.doubaocdn.com/s/h2Uh9UC50e" alt="360 安全检测通过（1.4.0 离线旧包）" width="420">

## 技术栈

- C# / WinUI 3（Windows App SDK 2.7.0），深色中文界面，unpackaged（解包）桌面应用。
- 后端通过 `Process` 调用外部 `adb.exe`；除 WinAppSDK 外仅引入 `Microsoft.Data.Sqlite`（SQLitePCLRaw/e_sqlite3），用于只读解析 LSPosed 配置库以精确判定模块启用与作用域，其余只用 .NET 标准库。
- 自包含（self-contained）发布：Windows App SDK 运行时二进制随输出目录带走，不依赖本机安装的
  Windows App Runtime MSIX 框架包 / DDLM（本机 DDLM 未注册，框架依赖方式会报 `0x80670016`）。
- 目标框架 `net9.0-windows10.0.19041.0`，x64。

## 目录结构

```
仓库根目录/
├─ README.md                     # 本说明
├─ .gitignore
├─ installer/
│  ├─ YYBToolbox.iss             # Inno Setup 安装包脚本
│  └─ dist/                      # 编译产物：YYBToolbox_Setup_1.4.2.exe
└─ src/YYBToolbox.WinUI/
   ├─ YYBToolbox.WinUI.csproj   # 工程文件（自包含、unpackaged、x64）
   ├─ app.manifest
   ├─ App.xaml / App.xaml.cs     # 应用入口、全局异常捕获
   ├─ MainWindow.xaml / .cs      # 导航骨架：顶栏 + 左侧导航 + 内容 Frame + 状态栏
   ├─ Models/Models.cs           # AppInfo / FileEntry / DeviceInfo
   ├─ Services/                  # 后端服务层
   │  ├─ AdbClient.cs           # adb 调用、设备、应用、文件、截图、日志
   │  ├─ DeviceInfoCollector.cs# 设备信息采集（getprop / 存储 / 内存 / 电池 / Root 等）
   │  ├─ ConfigService.cs       # 配置读写（adb 路径、serial 等）
   │  ├─ GithubReleaseService.cs# GitHub Release 解析、asset 挑选与带进度缓存下载
   │  ├─ AppState.cs            # 全局单例状态、连接流程与诊断日志（startup.log）
   │  ├─ LsposedStatusService.cs# 只读解析 LSPosed 配置库，核对模块启用与系统框架作用域
   │  ├─ RootPatchService.cs    # 离线镜像 Root 修补流水线（qemu-img 转格式 + dd 抽/写 boot）
   │  ├─ AdbError.cs
   │  └─ DialogHelper.cs
   └─ Pages/                     # 10 个导航页面
      ├─ HomePage.xaml           # 设备信息面板
      ├─ AppsPage.xaml           # 应用管理
      ├─ FilesPage.xaml          # 文件浏览
      ├─ ShellPage.xaml          # 终端
      ├─ LogcatPage.xaml         # 日志抓取
      ├─ ShotPage.xaml           # 截图 / 录屏 / 保存
      ├─ SettingsPage.xaml       # 连接配置与显示 / 系统设置
      ├─ DiagPage.xaml           # 诊断与检查更新
      ├─ MicrogPage.xaml         # MicroG 检测与一键安装
      ├─ RootPage.xaml           # Root / Magisk 状态检测与模块管理
      └─ RootPatchPage.xaml      # 离线镜像 Root 修补（提取 boot / Magisk 修补 / 写回新 VHD）
```

## 环境要求

- Windows 10 1809（build 17763）及以上，x64；本机为 Windows 10 22H2（19045）。
- 开发机需安装 .NET 9 SDK。
- 运行发布产物时不需要再装 Windows App Runtime（已自包含）；操作安卓引擎时仍需可用的 `adb.exe`
  （自动探测 PATH / 常见 platform-tools 路径，也可在「系统设置」里手动指定）。

## 构建与发布

在 `src\YYBToolbox.WinUI\` 目录下：

```powershell
# 自检构建（调试）
dotnet build -c Debug

# 自包含发布（产物在 bin\Release\net9.0-windows10.0.19041.0\win-x64\publish\）
dotnet publish -c Release -r win-x64
```

发布目录里的 `YYBToolbox.WinUI.exe` 即主程序。自包含会带上整套 WinAppSDK 运行时和多语言卫星
程序集，目录体积较大；如需瘦身可裁剪不用的语言目录。

### 打包成安装包（Inno Setup）

需要本机安装 Inno Setup 7（免费，编译器 `ISCC.exe`，不进入应用 NuGet 依赖）。先按上面自包含发布，
再在 `installer\` 目录下编译：

```powershell
# 1. 先发布 Release 自包含产物
dotnet publish -c Release -r win-x64

# 2. 编译安装包（installer\YYBToolbox.iss）
& "D:\Program Files\Inno Setup 7\ISCC.exe" installer\YYBToolbox.iss
```

产物：`installer\dist\YYBToolbox_Setup_1.4.2.exe`（x64，LZMA2 压缩）。安装包可选安装目录、
创建开始菜单 / 桌面快捷方式、带卸载入口；打包时排除运行期生成的 `config.json`、日志、截图、
缓存和随包下载的 adb 工具目录；内置 `tools\root\` 下的 dd 与 QEMU 安装器随包分发。

## 当前已移植的功能

- **首页**：型号 / 品牌、Android / SDK、ABI、分辨率 / DPI、存储、内存、电池、运行时间、
  SELinux、Root / Magisk、序列号，可手动刷新。
- **应用管理**：第三方 / 系统 / 全部列表、按包名过滤；启动（先 `resolve-activity` 解析启动组件，`am start -n` 优先，monkey 兜底拉起）、停止、清除数据、禁用 / 启用、
  卸载、导出 APK、安装 APK；运行时权限查看、允许 / 撤销。
- **文件**：远程目录浏览（含目录 / 文件 / 链接识别，支持 Root 浏览）、上级目录、前往、拉取选中文件到本地、
  推送本地文件到当前目录、删除选中项。
- **终端**：输入 adb shell 命令并回显结果。
- **日志**：按级别（V/D/I/W/E）与 Tag 过滤；有界缓冲（保留最近 1500 行）定时批量刷新，开始 / 停止抓取、清空；
  再次启动前自动清理上一轮残留的 logcat 进程，避免孤儿进程同时刷屏。
- **截图 / 录屏**：截取当前屏幕、预览、保存为 PNG；15 / 60 秒录屏并拉取 mp4。
- **系统设置**：adb.exe 路径、设备序列号（serial）；分辨率 / DPI 应用与重置、屏幕旋转、动画缩放、保持唤醒、
  打开系统设置与开发者选项、查看已安装用户、当前 Activity、输入文本。
- **诊断**：adb 探测、设备列表、当前状态、SELinux、Root 检测；检查 GitHub 最新 Release 并版本对比，一键打开发布页。
- **MicroG**：检测 GmsCore / Companion / GsfProxy / FakeGApps / LSPosed 与签名伪装授权；签名伪装先看
  `FAKE_PACKAGE_SIGNATURE` 授权行，再 Root 拉取 LSPosed 配置库只读核对模块是否启用、是否作用到系统框架，读不到库时回退到包安装启发式；一键安装 / 修复
  （Release 解析、缓存下载、签名冲突备份卸载、安装后授权与电池白名单、GsfProxy 比对、FakeGApps 安装）、本地 APK 安装、跳转 MicroG 设置 / LSPosed。
- **Root**：su / Magisk / Zygisk / SELinux / 模块数量检测；模块列表、启用 / 禁用 / 删除、刷入模块 zip、
  zip 内 manager.apk 提取安装；打开 Magisk、挂载 /system 读写、SELinux 状态、清理模块 remove 标记。
- **离线镜像 Root 修补**：自动检测引擎 `system.vhd`，用内置 dd 按固定扇区抽出 boot.img，在 Magisk 里
  修补后写回并转回新 VHD；内置 QEMU 安装器可一键安装 qemu-img；页面内置分步教程与操作日志。

## MicroG 说明

MicroG **只提供谷歌服务框架**（GmsCore / GsfProxy / FakeGApps 等），本身不提供应用商店。
若要下载应用，请安装 **Aurora Store** 等第三方开源商店。

## 已知限制

- 日志框基于普通只读文本框渲染，V / D 级高频刷屏时整框重建仍有一定 CPU / 内存开销；目前已用有界队列（最近 1500 行）+ 定时批量刷新把内存压住、不再无限增长。长时间高刷屏下可把级别切到 I / W / E 减少输出；后续可换成支持虚拟化的列表控件进一步优化。

## 尚未移植（待办）

核心功能已对齐 Python 版，剩余少量边角项暂未实现：

1. 终端页 root 模式开关（当前 root 命令可通过 `su -c` 在命令里直接指定）。
2. 个别高级系统设置项（如部分隐藏的开发者选项跳转）。

## 与原工程的关系

| 项 | 原 Python 工程 | 本 WinUI 版本 |
| --- | --- | --- |
| 位置 | `..\应用宝工具箱\` | `应用宝工具箱-WinUI\` |
| 技术 | Python 标准库 + tkinter + adb | C# / WinUI 3 + adb |
| 仓库 | 已发布到 GitHub `cuibolan/yyb-toolbox` | 位于 `win-ui` 分支根目录 |
| 构建 | PyInstaller 打包 exe | `dotnet publish` 自包含发布 |

## 鸣谢

本工具箱对接与推荐的功能均来自以下优秀的开源项目，在此一并致谢：

- [microG GmsCore](https://github.com/microg/GmsCore) — 开源 Google 服务框架替代方案
- [GsfProxy](https://github.com/microg/android_packages_apps_GsfProxy) — microG 的 GSF（Google Services Framework）代理
- [FakeGApps](https://github.com/whew-inc/FakeGApps) — 签名伪装（signature spoofing）Magisk 模块
- [Magisk](https://github.com/topjohnwu/Magisk) — Android Root 与模块框架
- [Zygisk Next](https://github.com/Dr-TSNG/ZygiskNext) — Zygisk 实现底座
- [LSPosed](https://github.com/LSPosed/LSPosed)（[Vector 分支](https://github.com/JingMatrix/LSPosed)）— Xposed 模块框架
- [Aurora Store](https://auroraoss.com/downloads/) — 可匿名访问 Google Play 的开源应用商店
- [F-Droid](https://f-droid.org/) — 开源 Android 应用仓库
- [Android Platform Tools](https://developer.android.com/tools/releases/platform-tools) — 工具箱依赖的 `adb` 命令行工具

开发与打包使用 [.NET 9](https://dotnet.microsoft.com/)、[Windows App SDK](https://github.com/microsoft/WindowsAppSDK) 与 [Inno Setup](https://jrsoftware.org/isinfo.php)。
