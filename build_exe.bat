@echo off
chcp 65001 >nul
cd /d "%~dp0"

REM 请使用带完整 Tk/tcl 的 CPython（python.org 官方安装包）；精简版 / embeddable 运行时缺 _tkinter，打出的 exe 会报 No module named 'tkinter'。
py -m pip install --disable-pip-version-check pyinstaller
if errorlevel 1 (
    echo Failed to install pyinstaller
    pause
    exit /b 1
)

py -m PyInstaller --noconfirm --clean --onefile --noconsole ^
  --name YYBToolbox --icon app.ico --add-data "app.ico;." ^
  --version-file version_info.txt yyb_toolbox.py
if errorlevel 1 (
    echo Build failed
    pause
    exit /b 1
)

echo.
echo Build complete: dist\YYBToolbox.exe
echo 发布时把 tools\root\（dd.exe、qemu-w64-setup.exe）放到 exe 同级的 tools\root\ 下随包分发。
pause
