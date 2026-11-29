## 安卓引擎工具箱 WinUI 版 1.4.0（正式版）

基于 C# / WinUI 3 对原 Python tkinter 工具箱的全量重写，本 Release 提供 x64 自包含安装包。

### 安装
- 下载 `YYBToolbox_Setup_1.4.0.exe`，按向导安装即可；应用已自包含 Windows App SDK 运行时，无需单独安装 WinApp Runtime。
- 操作安卓引擎时仍需可用的 `adb.exe`（自动探测 PATH / 常见 platform-tools 路径，也可在「系统设置」里手动指定）。
- 本版本内置离线 Root 修补所需的 `dd.exe` 与 QEMU 安装器（`tools\root\`）；首次做镜像修补时，QEMU 安装器会按需运行安装 qemu-img。

### 1.4.0 更新内容
- 新增「镜像 Root 修补」页面：自动检测引擎 `system.vhd`（Androws\Image\<版本>），把 VHD 转成 RAW 后用 dd 按固定扇区（bs=512，skip=137216，count=81920）抽出 boot.img；在引擎 Magisk 里「选择并修补一个文件」修补后，再由工具把修补包 dd 写回（seek=137216，conv=notrunc）并转回新的 `system.vhd`。
- 内置 rawwrite dd（Windows 64 位，GPLv2）与 QEMU 10.1.0 官方 NSIS 安装器；页面可一键运行安装器，安装完成后自动探测已安装的 `qemu-img.exe`。
- 页面内置分步 Root 教程、镜像 / 工作目录选择、自动检测、操作日志与状态提示；修补前请先备份原镜像，流程中间必须人工用 Magisk 修补 boot。
- 沿用 1.3.4.3 的实测修复：应用打不开、「当前 Activity」报错、签名伪装误报与 LSPosed 配置库精确校验等。

### 已包含功能
- 首页设备信息（型号、Android/SDK、ABI、分辨率/DPI、存储、内存、电池、运行时间、SELinux、Root/Magisk、序列号）
- 应用管理：第三方 / 系统 / 全部列表、按包名过滤；启动、停止、清除数据、禁用 / 启用、卸载、导出 APK、安装 APK、权限管理
- 文件浏览：目录 / 文件 / 链接识别、Root 浏览、上级 / 前往 / 刷新、拉取、推送、删除
- 终端命令执行、日志抓取（级别 / Tag 过滤）、截图预览与保存、录屏
- 诊断、检查更新、MicroG 检测与一键安装、Root / Magisk 状态检测与模块管理、离线镜像 Root 修补

### 已知未移植（待办）
- 终端页 root 模式开关、个别高级系统设置项；其余核心功能已对齐 Python 版。

> 状态：1.4.0 正式版。源码见 `win-ui` 分支根目录。
