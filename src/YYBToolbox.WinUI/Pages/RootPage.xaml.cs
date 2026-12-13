using System.IO;
using ICSharpCode.SharpZipLib.Zip;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;
using YYBToolbox.WinUI.Models;
using YYBToolbox.WinUI.Services;

namespace YYBToolbox.WinUI.Pages;

public sealed partial class RootPage : UserControl
{
    private List<ModuleInfo> _modules = new();
    private ModuleInfo? Selected => ModuleList.SelectedItem as ModuleInfo;

    private sealed record BundledApk(string Entry, string Name, long Size);
    private sealed record ExtractedApk(string Local, string Name, long Size);

    public RootPage()
    {
        InitializeComponent();
        Loaded += async (s, e) => await RefreshAsync();
    }

    // ------------------------------------------------------------ 状态 / 列表
    private async void OnRefreshClicked(object sender, RoutedEventArgs e) => await RefreshAsync();

    private async Task RefreshAsync()
    {
        var adb = AppState.Current.Adb;
        if (!adb.Ready || adb.State() != "device")
        {
            AppState.Current.SetStatus("引擎未连接，无法检测 Root 状态");
            return;
        }

        AppState.Current.SetStatus("正在检测 Root / Magisk 状态…");
        try
        {
            var res = await Task.Run(() =>
            {
                var r = new Dictionary<string, string>();
                bool root;
                try { root = adb.Shell("id", root: true, timeout: 20).Contains("uid=0"); }
                catch { root = false; }
                r["root"] = root ? "1" : "";

                if (root)
                {
                    try { r["magisk"] = adb.Shell("magisk -v", root: true, timeout: 20).Trim(); } catch { }
                    try
                    {
                        var ls = adb.Shell("ls /data/adb/modules", root: true, timeout: 20);
                        r["modules"] = ls.Split('\n').Count(x => x.Trim().Length > 0).ToString();
                    }
                    catch { }
                    try
                    {
                        var z = adb.Shell("ls -d /data/adb/modules/zygisk_lsposed /data/adb/modules/zygisksu 2>/dev/null", root: true, timeout: 20);
                        r["zygisk"] = z.Contains("lsposed") ? "LSPosed 已装" : z.Contains("zygisksu") ? "Zygisk 已装" : "";
                    }
                    catch { }
                }

                try { r["selinux"] = adb.Shell("getenforce", timeout: 10).Trim(); } catch { }

                List<ModuleInfo> mods;
                try { mods = adb.ListModules(); } catch { mods = new List<ModuleInfo>(); }
                return (r, mods);
            });

            SuStatus.Text = res.r.GetValueOrDefault("root") == "1" ? "已 Root" : "未 Root";
            MagiskStatus.Text = string.IsNullOrEmpty(res.r.GetValueOrDefault("magisk")) ? "—" : res.r["magisk"];
            ZygiskStatus.Text = string.IsNullOrEmpty(res.r.GetValueOrDefault("zygisk")) ? "—" : res.r["zygisk"];
            SelinuxStatus.Text = string.IsNullOrEmpty(res.r.GetValueOrDefault("selinux")) ? "—" : res.r["selinux"];
            ModulesStatus.Text = res.r.GetValueOrDefault("modules") ?? "0";

            _modules = res.mods;
            ModuleList.ItemsSource = _modules;
            AppState.Current.SetStatus($"检测完成，共 {_modules.Count} 个模块");
        }
        catch (Exception ex)
        {
            AppState.Current.SetStatus($"检测失败：{ex.Message}");
        }
    }

    // ------------------------------------------------------------ 模块启停 / 删除
    private async void OnEnableModuleClicked(object sender, RoutedEventArgs e) => await ToggleSelected(true);

    private async void OnDisableModuleClicked(object sender, RoutedEventArgs e) => await ToggleSelected(false);

    private async Task ToggleSelected(bool enable)
    {
        if (Selected is not { } m) { await DialogHelper.InfoAsync(XamlRoot, "提示", "请先选择要操作的模块"); return; }
        await RunRootAction(enable ? "启用" : "禁用", () =>
        {
            if (enable) AppState.Current.Adb.EnableModule(m);
            else AppState.Current.Adb.DisableModule(m);
        });
        await RefreshAsync();
    }

    private async void OnDeleteModuleClicked(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } m) return;
        if (!await DialogHelper.ConfirmAsync(XamlRoot, "删除模块",
                $"确定删除模块 {m.Name}（{m.Id}）？\n建议先禁用并重启引擎，确认无问题后再删除。")) return;
        await RunRootAction("删除", () => AppState.Current.Adb.DeleteModule(m));
        await RefreshAsync();
    }

    // ------------------------------------------------------------ 刷入模块 / 自带 APK
    private async void OnInstallModuleClicked(object sender, RoutedEventArgs e)
    {
        var adb = AppState.Current.Adb;
        if (!adb.Ready || adb.State() != "device") { AppState.Current.SetStatus("引擎未连接"); return; }

        var picker = new FileOpenPicker { CommitButtonText = "选择模块" };
        picker.FileTypeFilter.Add(".zip");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, AppState.Current.WindowHandle);
        var file = await picker.PickSingleFileAsync();
        if (file == null) return;

        List<ExtractedApk>? extracted = null;
        var bundled = ListBundledApks(file.Path);
        if (bundled.Count > 0)
        {
            var names = string.Join("、", bundled.Take(5).Select(r => $"{r.Name}（{r.Size / 1048576:0.0} MB）"));
            var tip = bundled.Any(r => r.Name.Contains("manager", StringComparison.OrdinalIgnoreCase))
                ? "\n\n检测到 manager.apk：LSPosed / Vector 的管理器就放在模块 zip 里，只刷模块不装它就没有界面管理模块。"
                : "";
            var installBundled = await DialogHelper.ConfirmAsync(XamlRoot, "模块内自带 APK",
                $"这个模块 zip 里还包含：\n{names}{tip}\n\n刷入模块后顺便安装这些 APK 吗？");
            if (installBundled)
            {
                try { extracted = ExtractApks(file.Path, bundled); }
                catch (Exception ex) { await DialogHelper.InfoAsync(XamlRoot, "解压失败", ex.Message); extracted = null; }
            }
        }

        AppState.Current.SetStatus("正在安装 Magisk 模块…");
        try
        {
            var summary = await Task.Run(() => InstallModuleAsync(adb, file.Path, extracted));
            await DialogHelper.InfoAsync(XamlRoot, "Magisk 模块", summary);
        }
        catch (Exception ex)
        {
            AppState.Current.SetStatus($"模块安装失败：{ex.Message}");
            await DialogHelper.InfoAsync(XamlRoot, "安装失败", ex.Message);
        }
        await RefreshAsync();
    }

    private async void OnInstallBundledApkClicked(object sender, RoutedEventArgs e)
    {
        var adb = AppState.Current.Adb;
        if (!adb.Ready || adb.State() != "device") { AppState.Current.SetStatus("引擎未连接"); return; }

        var picker = new FileOpenPicker { CommitButtonText = "选择文件" };
        picker.FileTypeFilter.Add(".zip");
        picker.FileTypeFilter.Add(".apk");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, AppState.Current.WindowHandle);
        var file = await picker.PickSingleFileAsync();
        if (file == null) return;

        List<ExtractedApk> apks;
        if (file.Path.EndsWith(".apk", StringComparison.OrdinalIgnoreCase))
        {
            apks = new List<ExtractedApk> { new(file.Path, Path.GetFileName(file.Path), new FileInfo(file.Path).Length) };
        }
        else
        {
            var bundled = ListBundledApks(file.Path);
            if (bundled.Count == 0)
            {
                await DialogHelper.InfoAsync(XamlRoot, "没有 APK", "这个 zip 里没有找到 APK（例如 LSPosed 的 manager.apk）。");
                return;
            }
            try { apks = ExtractApks(file.Path, bundled); }
            catch (Exception ex) { await DialogHelper.InfoAsync(XamlRoot, "解压失败", ex.Message); return; }
        }

        AppState.Current.SetStatus("正在安装模块自带 APK…");
        try
        {
            var lines = await Task.Run(() => InstallApksOnDevice(adb, apks));
            await DialogHelper.InfoAsync(XamlRoot, "安装结果",
                string.Join("\n", lines) + "\n\nLSPosed 管理器装好后，重启引擎即可打开。");
        }
        catch (Exception ex)
        {
            AppState.Current.SetStatus($"安装失败：{ex.Message}");
        }
    }

    private string InstallModuleAsync(AdbClient adb, string zipPath, List<ExtractedApk>? apks)
    {
        var remote = "/data/local/tmp/" + Path.GetFileName(zipPath);
        adb.PushFile(zipPath, remote, timeout: 300);
        var outText = adb.Shell($"magisk --install-module {remote}", root: true, timeout: 300);

        var msg = $"模块安装输出：\n{outText.Trim()}";
        if (apks is { Count: > 0 })
        {
            var lines = InstallApksOnDevice(adb, apks);
            msg += "\n\n自带 APK 安装结果：\n" + string.Join("\n", lines);
            msg += "\n\n重启引擎后生效。LSPosed 激活后可在管理器里勾选模块作用域。";
        }
        else
        {
            msg += "\n\n重启引擎后生效。";
        }
        return msg;
    }

    private static List<string> InstallApksOnDevice(AdbClient adb, List<ExtractedApk> apks)
    {
        var lines = new List<string>();
        foreach (var apk in apks)
        {
            var rpath = "/data/local/tmp/" + apk.Name;
            adb.PushFile(apk.Local, rpath, timeout: 300);
            string res;
            try { res = adb.InstallApk(rpath, timeout: 600); }
            catch (Exception e) { res = e.Message; }
            lines.Add($"· {apk.Name}：{(res.Contains("Success") ? "成功" : res.Trim()[..Math.Min(120, res.Trim().Length)])}");
        }
        return lines;
    }

    private static List<BundledApk> ListBundledApks(string zipPath)
    {
        var rows = new List<BundledApk>();
        // SharpZipLib 支持 Deflate64 / BZIP2 / LZMA / Zstandard 等压缩方法，
        // 避免内置 ZipArchive 遇到非 Store/Deflate 条目就报“unsupported compression method”。
        using var archive = new ZipFile(zipPath);
        foreach (ZipEntry entry in archive)
        {
            if (!entry.IsFile) continue;
            if (!entry.Name.EndsWith(".apk", StringComparison.OrdinalIgnoreCase)) continue;
            if (Path.GetFileName(entry.Name).Contains("daemon", StringComparison.OrdinalIgnoreCase)) continue;
            if (entry.Size >= 0 && entry.Size < 10000) continue;
            rows.Add(new BundledApk(entry.Name, Path.GetFileName(entry.Name), entry.Size));
        }
        rows.Sort((a, b) =>
            (a.Name.Contains("manager", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .CompareTo(b.Name.Contains("manager", StringComparison.OrdinalIgnoreCase) ? 0 : 1));
        return rows;
    }

    private static List<ExtractedApk> ExtractApks(string zipPath, List<BundledApk> rows)
    {
        var dir = Path.Combine(ConfigService.CacheDir, "module_apk");
        Directory.CreateDirectory(dir);
        var outList = new List<ExtractedApk>();
        using var archive = new ZipFile(zipPath);
        foreach (var r in rows)
        {
            var entry = archive.GetEntry(r.Entry) ?? throw new Exception($"zip 条目不存在：{r.Entry}");
            var dest = Path.Combine(dir, r.Name);
            using var src = archive.GetInputStream(entry);
            using var fs = File.Create(dest);
            src.CopyTo(fs);
            outList.Add(new ExtractedApk(dest, r.Name, r.Size));
        }
        return outList;
    }

    // ------------------------------------------------------------ 其他 root 工具
    private async void OnOpenMagiskClicked(object sender, RoutedEventArgs e)
    {
        try { await Task.Run(() => AppState.Current.Adb.StartPackage("com.topjohnwu.magisk")); }
        catch (Exception ex) { AppState.Current.SetStatus($"打开 Magisk 失败：{ex.Message}"); }
    }

    private async void OnRemountClicked(object sender, RoutedEventArgs e)
    {
        try
        {
            var outText = await Task.Run(() =>
            {
                AppState.Current.Adb.RemountRw();
                return AppState.Current.Adb.Shell("mount | grep -E ' /system | /vendor '", root: true, timeout: 20);
            });
            await DialogHelper.InfoAsync(XamlRoot, "挂载结果", outText.Trim());
        }
        catch (Exception ex) { await DialogHelper.InfoAsync(XamlRoot, "挂载失败", ex.Message); }
    }

    private async void OnSelinuxClicked(object sender, RoutedEventArgs e)
    {
        try
        {
            var outText = await Task.Run(() =>
                AppState.Current.Adb.Shell("getenforce; getprop ro.boot.selinux; ls -Z /system/bin/sh", root: true, timeout: 20));
            await DialogHelper.InfoAsync(XamlRoot, "SELinux", outText.Trim());
        }
        catch (Exception ex) { await DialogHelper.InfoAsync(XamlRoot, "SELinux", ex.Message); }
    }

    private async void OnGrantSuClicked(object sender, RoutedEventArgs e)
    {
        if (!await DialogHelper.ConfirmAsync(XamlRoot, "Root 授权",
                "将对常见系统目录与命令授予 su 访问（root 已可用时无需重复）。\n继续？")) return;
        try
        {
            var outText = await Task.Run(() =>
            {
                var lines = new List<string>();
                foreach (var c in new[] { "id", "magisk --sqlite \"select * from policies\"", "settings put global adb_enabled 1" })
                {
                    try { lines.Add($"$ {c}\n{AppState.Current.Adb.Shell(c, root: true, timeout: 30)}"); }
                    catch (Exception ex) { lines.Add($"$ {c}\n{ex.Message}"); }
                }
                return string.Join("\n\n", lines);
            });
            await DialogHelper.InfoAsync(XamlRoot, "Root 检查", outText[..Math.Min(2000, outText.Length)]);
        }
        catch (Exception ex) { await DialogHelper.InfoAsync(XamlRoot, "失败", ex.Message); }
    }

    private async void OnClearFlagsClicked(object sender, RoutedEventArgs e)
    {
        await RunRootAction("清理模块标记", () => AppState.Current.Adb.ClearRemoveFlags());
        await RefreshAsync();
    }

    private async Task RunRootAction(string label, Action action)
    {
        try
        {
            AppState.Current.SetStatus($"{label}中…");
            await Task.Run(action);
            AppState.Current.SetStatus($"{label}完成（重启引擎后生效）");
        }
        catch (Exception ex)
        {
            AppState.Current.SetStatus($"{label}失败：{ex.Message}");
            await DialogHelper.InfoAsync(XamlRoot, $"{label}失败", ex.Message);
        }
    }
}
