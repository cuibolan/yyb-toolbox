; 安卓引擎工具箱 WinUI 版 —— Online（精简）安装包脚本
; 与离线包共用同一 AppId，可互相升级覆盖；区别仅在于不内置 dd.exe / QEMU 安装器，
; 这些工具在首次执行镜像修补时从 Release（tools）按需下载到本地用户目录。
; 编译：ISCC.exe YYBToolbox_Online.iss
; 产物：dist\YYBToolbox_Setup_1.4.0_Online.exe

#define MyAppName "安卓引擎工具箱"
#define MyAppVersion "1.4.0"
#define MyAppPublisher "YYB Toolbox"
#define MyAppExeName "YYBToolbox.WinUI.exe"
#define PublishDir "..\src\YYBToolbox.WinUI\bin\Release\net9.0-windows10.0.19041.0\win-x64\publish"

[Setup]
AppId={{066087B0-0A1C-4F6A-AE2E-20ECFF7C465A}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\YYBToolbox
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
OutputDir=dist
OutputBaseFilename=YYBToolbox_Setup_{#MyAppVersion}_Online
Compression=lzma2/ultra64
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
WizardStyle=modern
SetupIconFile="..\src\YYBToolbox.WinUI\app.ico"
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}

[Languages]
Name: "chinesesimp"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"

[Tasks]
Name: "desktopicon"; Description: "创建桌面快捷方式"; GroupDescription: "附加图标："

[Files]
; 自包含发布目录整体打包；排除运行期生成的配置/日志/截图/缓存/platform-tools，
; 并排除内置 tools\root（dd.exe、qemu-w64-setup.exe）——online 包改为首次使用按需下载。
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: recursesubdirs createallsubdirs; \
    Excludes: "config.json,startup.log,screenshots\*,cache\*,tools\platform-tools\*,tools\root\*"

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\卸载 {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: "desktopicon"

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "立即启动 {#MyAppName}"; Flags: nowait postinstall skipifsilent
