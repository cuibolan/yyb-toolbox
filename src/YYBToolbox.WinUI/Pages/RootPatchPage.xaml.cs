using System.Diagnostics;
using System.IO;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;
using YYBToolbox.WinUI.Services;

namespace YYBToolbox.WinUI.Pages;

public sealed partial class RootPatchPage : UserControl
{
    public RootPatchPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        WorkDirBox.Text = Path.Combine(ConfigService.AppDirectory, "work", "rootpatch");
        RefreshToolStatus();
        DetectImage();
    }

    private void Log(string text) =>
        DispatcherQueue.TryEnqueue(() =>
        {
            LogBox.Text += text.TrimEnd() + "\n";
            LogBox.SelectionStart = LogBox.Text.Length;
        });

    private void RefreshToolStatus()
    {
        DdStatus.Text = RootPatchService.HasBundledDd ? "已内置" : "未找到";
        var qemu = RootPatchService.FindQemuImg();
        QemuStatus.Text = string.IsNullOrEmpty(qemu) ? "未安装" : "已安装";
        InstallerStatus.Text = RootPatchService.HasBundledQemuInstaller ? "已内置" : "未内置";
    }

    private void DetectImage()
    {
        var dirs = RootPatchService.FindEngineImageDirs();
        if (dirs.Count > 0)
        {
            ImageBox.Text = Path.Combine(dirs[0], "system.vhd");
            AppState.Current.SetStatus($"已检测到引擎镜像：{dirs[0]}");
        }
        else
        {
            AppState.Current.SetStatus("未自动检测到 system.vhd，可手动浏览选择");
        }
    }

    private void OnDetectClicked(object sender, RoutedEventArgs e) => DetectImage();

    private async void OnBrowseImageClicked(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker { CommitButtonText = "选择镜像" };
        picker.FileTypeFilter.Add(".vhd");
        picker.FileTypeFilter.Add(".img");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, AppState.Current.WindowHandle);
        var file = await picker.PickSingleFileAsync();
        if (file != null) ImageBox.Text = file.Path;
    }

    private async void OnExtractClicked(object sender, RoutedEventArgs e)
    {
        var image = ImageBox.Text.Trim();
        var workDir = WorkDirBox.Text.Trim();
        if (string.IsNullOrEmpty(image) || !File.Exists(image))
        {
            await DialogHelper.InfoAsync(XamlRoot, "提示", "请先选择存在的 system.vhd / system.img 文件。");
            return;
        }
        if (string.IsNullOrWhiteSpace(workDir))
        {
            await DialogHelper.InfoAsync(XamlRoot, "提示", "请填写工作目录。");
            return;
        }

        AppState.Current.SetStatus("正在提取 boot 分区…");
        try
        {
            await Task.Run(() => RootPatchService.PrepareExtract(image, workDir, Log));
            AppState.Current.SetStatus("boot.img 提取完成，可在 Magisk 中修补");
            await DialogHelper.InfoAsync(XamlRoot, "提取完成",
                $"已导出 boot.img：\n{RootPatchService.ExtractedBoot(workDir)}\n\n请在引擎 Magisk 中「选择并修补一个文件」修补它。");
        }
        catch (Exception ex)
        {
            AppState.Current.SetStatus($"提取失败：{ex.Message}");
            await DialogHelper.InfoAsync(XamlRoot, "提取失败", ex.Message);
        }
        RefreshToolStatus();
    }

    private async void OnWriteBackClicked(object sender, RoutedEventArgs e)
    {
        var workDir = WorkDirBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(workDir))
        {
            await DialogHelper.InfoAsync(XamlRoot, "提示", "请填写工作目录。");
            return;
        }

        var picker = new FileOpenPicker { CommitButtonText = "选择 Magisk 修补包" };
        picker.FileTypeFilter.Add(".img");
        picker.FileTypeFilter.Add(".apk");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, AppState.Current.WindowHandle);
        var patched = await picker.PickSingleFileAsync();
        if (patched == null) return;

        AppState.Current.SetStatus("正在写回镜像并生成新 VHD…");
        try
        {
            await Task.Run(() => RootPatchService.WriteBack(patched.Path, workDir, Log));
            AppState.Current.SetStatus("新 system.vhd 已生成");
            await DialogHelper.InfoAsync(XamlRoot, "写回完成",
                $"生成的新镜像：\n{RootPatchService.FinalVhd(workDir)}\n\n关闭引擎后用它替换原 system.vhd，再启动引擎。");
        }
        catch (Exception ex)
        {
            AppState.Current.SetStatus($"写回失败：{ex.Message}");
            await DialogHelper.InfoAsync(XamlRoot, "写回失败", ex.Message);
        }
        RefreshToolStatus();
    }

    private void OnInstallQemuClicked(object sender, RoutedEventArgs e)
    {
        if (!RootPatchService.HasBundledQemuInstaller)
        {
            _ = DialogHelper.InfoAsync(XamlRoot, "未内置安装器", "安装器不在 tools\\root 目录，请先安装 QEMU。");
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo { FileName = RootPatchService.BundledQemuInstaller, UseShellExecute = true });
            AppState.Current.SetStatus("已启动 QEMU 安装器，安装完成后回到本页重试");
        }
        catch (Exception ex)
        {
            _ = DialogHelper.InfoAsync(XamlRoot, "启动失败", ex.Message);
        }
    }

    private void OnOpenWorkDirClicked(object sender, RoutedEventArgs e)
    {
        var dir = WorkDirBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(dir)) return;
        Directory.CreateDirectory(dir);
        try { Process.Start("explorer.exe", dir); } catch { }
    }
}
