## 安卓引擎工具箱 WinUI 版 1.3.4.3（Alpha 预览）

基于 C# / WinUI 3 对原 Python tkinter 工具箱的全量重写，本 Release 提供 x64 自包含安装包。

### 安装
- 下载 `YYBToolbox_Setup_1.3.4.3.exe`，按向导安装即可；应用已自包含 Windows App SDK 运行时，无需单独安装 WinApp Runtime。
- 运行时仍需可用的 `adb.exe`（自动探测 PATH / 常见 platform-tools 路径，也可在「系统设置」里手动指定）。

### 1.3.4.3 更新内容
- 修复部分应用打不开：`resolve-activity` 输出带 `priority=...` 前缀时，旧逻辑把整行当组件名导致 `am start` 报 Bad component name；现在只取最后一个含 `/` 的组件 token，启动回退补成三级（精确组件 → 隐式 `am start -a MAIN -c LAUNCHER` → monkey 兜底）。
- 修复「当前 Activity」弹窗报错：兼容 `topResumedActivity=` 与 `ResumedActivity:` 两种字段名，命令末尾 `|| true` 容错，不再因 grep 无匹配退出码 1 误判失败，并从输出正则提取可读的 `包名/Activity`。
- 签名伪装状态改为精确校验：除 `FAKE_PACKAGE_SIGNATURE` 授权行外，Root 可用时会拉取 LSPosed 配置库（含 WAL/SHM）只读核对 FakeGApps 模块是否启用、是否作用到系统框架；库不可读（无 Root / 非该方案）时才回退到「两个包都在装」的启发式提示，避免把已生效的伪装误报成未授权。
- 修复 root 下二进制文件兜底拉取命令误带 `shell` 参数导致拉取失败的问题。

### 1.3.4.2 更新内容
- 修复 Magisk 模块列表读取为空：root shell 命令行拼接时内层双引号未转义，模块扫描脚本被拆断；现在可正常列出模块名称、版本、状态与描述。
- 修复 MicroG 页「组件状态」两行标签与版本号叠字（状态卡片 Grid 缺少行定义）。

### 已包含功能
- 首页设备信息（型号、Android/SDK、ABI、分辨率/DPI、存储、内存、电池、运行时间、SELinux、Root/Magisk、序列号）
- 应用管理：第三方 / 系统 / 全部列表、按包名过滤；启动、停止、清除数据、禁用 / 启用、卸载、导出 APK、安装 APK、权限管理
- 文件浏览：目录 / 文件 / 链接识别、Root 浏览、上级 / 前往 / 刷新、拉取、推送、删除
- 终端命令执行、日志抓取（级别 / Tag 过滤）、截图预览与保存、录屏
- 诊断、检查更新、MicroG 检测与一键安装、Root / Magisk 状态检测与模块管理

### 已知未移植（待办）
- 终端页 root 模式开关、个别高级系统设置项；其余核心功能已对齐 Python 版。

> 状态：Alpha 预览，仍在随实测反馈修补。源码见 `win-ui` 分支根目录。
