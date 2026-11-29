using System.IO;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;
using YYBToolbox.WinUI.Models;
using YYBToolbox.WinUI.Services;

namespace YYBToolbox.WinUI.Pages;

public sealed partial class MicrogPage : UserControl
{
    private const string MicrogApi = "https://api.github.com/repos/microg/GmsCore/releases/latest";
    private const string GsfApi = "https://api.github.com/repos/microg/android_packages_apps_GsfProxy/releases/latest";
    private const string FakegappsApi = "https://api.github.com/repos/whew-inc/FakeGApps/releases/latest";

    private sealed record InstallOptions(bool Uninstall, bool Grant, bool Fakegapps, bool Force);

    public MicrogPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        var cfg = AppState.Current.Config;
        UninstallCheck.IsChecked = cfg.MicrogUninstallConflict;
        GrantCheck.IsChecked = cfg.MicrogGrant;
        FakeCheck.IsChecked = cfg.MicrogFakegapps;
        _ = RefreshAsync();
    }

    private void Log(string text)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            LogBox.Text += text.TrimEnd() + "\n";
            LogBox.SelectionStart = LogBox.Text.Length;
        });
    }

    private void SetProgress(double p) =>
        DispatcherQueue.TryEnqueue(() => MicrogBar.Value = double.IsNaN(p) ? 0 : p);

    // ------------------------------------------------------------ 状态检测
    private async void OnRefreshClicked(object sender, RoutedEventArgs e) => await RefreshAsync();

    private async Task RefreshAsync()
    {
        var adb = AppState.Current.Adb;
        if (!adb.Ready || adb.State() != "device")
        {
            AppState.Current.SetStatus("引擎未连接，无法检查 MicroG 包");
            return;
        }

        AppState.Current.SetStatus("正在检查 MicroG 相关包…");
        Dictionary<string, string> res;
        bool permGranted;
        LsposedModuleStatus? lsp;
        try
        {
            res = await Task.Run(() =>
            {
                var d = new Dictionary<string, string>();
                foreach (var (key, pkg) in new[]
                {
                    ("gms", "com.google.android.gms"),
                    ("vending", "com.android.vending"),
                    ("gsf", "com.google.android.gsf"),
                    ("fakegapps", "inc.whew.android.fakegapps"),
                    ("lsposed", "org.lsposed.manager"),
                })
                {
                    d[key] = adb.PackageVersionName(pkg);
                }
                return d;
            });
            permGranted = await Task.Run(() => adb.SpoofGranted());
            lsp = await Task.Run(() =>
                LsposedStatusService.Check(adb, "inc.whew.android.fakegapps"));
        }
        catch (Exception ex)
        {
            AppState.Current.SetStatus($"检查失败：{ex.Message}");
            return;
        }

        var fakeVer = res.GetValueOrDefault("fakegapps");
        var lspVer = res.GetValueOrDefault("lsposed");
        SetLabel(GmsStatus, res.GetValueOrDefault("gms"), permGranted && !string.IsNullOrEmpty(res.GetValueOrDefault("gms")));
        SetLabel(VendingStatus, res.GetValueOrDefault("vending"));
        SetLabel(GsfStatus, res.GetValueOrDefault("gsf"));
        SetLabel(FakeStatus, fakeVer);
        SetLabel(LsposedStatus, lspVer);
        // 签名伪装口径：优先 dumpsys 权限授权；其次读取 LSPosed 配置库精确判定模块是否启用、
        // 是否作用到系统框架；库不可读（无 root / 非该方案）时才回退到“两个包都在装”的启发式。
        SpoofStatus.Text = DescribeSpoof(permGranted, fakeVer, lspVer, lsp);
        AppState.Current.SetStatus("MicroG 状态检测完成");
    }

    private static string DescribeSpoof(bool permGranted, string? fakeVer, string? lspVer, LsposedModuleStatus? lsp)
    {
        if (permGranted) return "已授权";
        fakeVer ??= "";
        lspVer ??= "";

        if (lsp != null)
        {
            if (!lsp.Found)
                return string.IsNullOrEmpty(fakeVer) || string.IsNullOrEmpty(lspVer)
                    ? "未授权" : "FakeGApps 已安装（LSPosed 未登记）";
            if (!lsp.Enabled) return "FakeGApps 模块已禁用";
            if (!lsp.ScopedSystem) return "模块已启用 · 未作用到系统框架";
            return "FakeGApps 已启用 · 系统框架";
        }

        // 启发式兜底：权限行读不到、LSPosed 库也无法解析时，仅按两个包都在装提示。
        return !string.IsNullOrEmpty(fakeVer) && !string.IsNullOrEmpty(lspVer)
            ? "FakeGApps 已安装（状态未确认）"
            : "未授权";
    }

    private static void SetLabel(TextBlock label, string? ver, bool extra = false)
    {
        ver ??= "";
        label.Text = string.IsNullOrEmpty(ver) ? "未安装" : $"已安装 {ver}" + (extra ? " · 签名伪装正常" : "");
    }

    // ------------------------------------------------------------ 一键安装
    private async void OnInstallClicked(object sender, RoutedEventArgs e)
    {
        var adb = AppState.Current.Adb;
        if (!adb.Ready || adb.State() != "device")
        {
            AppState.Current.SetStatus("引擎未连接，无法安装 MicroG");
            return;
        }

        if (!await DialogHelper.ConfirmAsync(XamlRoot, "一键安装 MicroG",
                "将执行：\n1. 检查已有 GMS（签名冲突时备份并卸载）\n2. 下载最新 microG Services / Companion / GsfProxy\n" +
                "3. 安装以上 APK 并自动授权\n4. 加入电池优化白名单\n5. 检查 / 安装签名伪装组件\n\n" +
                "安装 microG 会替换引擎内的 Google 服务，可能影响依赖官方 GMS 的应用，是否继续？"))
            return;

        var opts = new InstallOptions(
            Uninstall: UninstallCheck.IsChecked == true,
            Grant: GrantCheck.IsChecked == true,
            Fakegapps: FakeCheck.IsChecked == true,
            Force: ForceCheck.IsChecked == true);

        AppState.Current.Config.MicrogUninstallConflict = opts.Uninstall;
        AppState.Current.Config.MicrogGrant = opts.Grant;
        AppState.Current.Config.MicrogFakegapps = opts.Fakegapps;
        AppState.Current.Config.Save();

        LogBox.Text = "";
        MicrogBar.Value = 0;
        try
        {
            var tag = await Task.Run(() => InstallMicrogAsync(adb, opts));
            AppState.Current.SetStatus($"MicroG 安装完成（{tag}）");
            await DialogHelper.InfoAsync(XamlRoot, "MicroG", $"安装完成（{tag}）。\n建议重启引擎后打开 MicroG 设置运行自检。");
        }
        catch (Exception ex)
        {
            Log($"失败：{ex.Message}");
            AppState.Current.SetStatus($"MicroG 安装失败：{ex.Message}");
            await DialogHelper.InfoAsync(XamlRoot, "MicroG 安装失败", ex.Message);
        }
        await RefreshAsync();
    }

    private string InstallMicrogAsync(AdbClient adb, InstallOptions opts)
    {
        Log($"[{DateTime.Now:HH:mm:ss}] 开始安装 MicroG");
        var existing = adb.PackageVersionName("com.google.android.gms");
        var isMicrog = existing.StartsWith("0.3.");
        Log($"现有 GMS：{(string.IsNullOrEmpty(existing) ? "无" : existing)}{(isMicrog ? "（已是 microG）" : "")}");

        var release = GithubReleaseService.FetchReleaseAsync(MicrogApi, "microg_release.json", Log).GetAwaiter().GetResult();
        var tag = release.Tag;
        var latest = tag.TrimStart('v');
        Log($"最新 microG 版本：{tag}");

        var skipInstall = isMicrog && existing == latest && !opts.Force;
        if (!skipInstall)
        {
            var gmsAsset = GithubReleaseService.PickAsset(release, "com.google.android.gms", ".asc", ".sha256");
            var vendAsset = GithubReleaseService.PickAsset(release, "com.android.vending", ".asc", ".sha256");
            if (gmsAsset == null || vendAsset == null) throw new AdbError("未找到 microG APK 资源");

            var gmsApk = Path.Combine(ConfigService.CacheDir, gmsAsset.Name);
            var vendApk = Path.Combine(ConfigService.CacheDir, vendAsset.Name);
            Download(gmsAsset, gmsApk, opts.Force, "microG Services");
            Download(vendAsset, vendApk, opts.Force, "microG Companion");

            if (!string.IsNullOrEmpty(existing) && !isMicrog)
            {
                if (!opts.Uninstall)
                    throw new AdbError("检测到不是 microG 的 GMS，请勾选「签名冲突时自动卸载」或手动卸载后重试");
                Log("备份现有 GMS 到 cache/backup_gms.apk …");
                try
                {
                    var remote = adb.PackagePath("com.google.android.gms");
                    if (!string.IsNullOrEmpty(remote))
                        adb.PullFile(remote, Path.Combine(ConfigService.CacheDir, "backup_gms.apk"), rootMode: true, timeout: 300);
                }
                catch (Exception e) { Log($"备份失败（继续）：{e.Message}"); }

                Log("卸载现有 com.google.android.gms …");
                try { adb.Uninstall("com.google.android.gms"); }
                catch { adb.Shell("pm uninstall --user 0 com.google.android.gms", root: true, timeout: 120); }
            }

            InstallWithConflictRetry(adb, gmsApk, "microG Services", "com.google.android.gms", 900);
            InstallWithConflictRetry(adb, vendApk, "microG Companion", "com.android.vending", 900);
        }
        else
        {
            Log("当前已是该版本，跳过下载与安装（仅执行权限与伪装检查）");
        }

        // GsfProxy
        try
        {
            var gsfVer = adb.PackageVersionName("com.google.android.gsf");
            var gsfRel = GithubReleaseService.FetchReleaseAsync(GsfApi, "gsfproxy_release.json", Log).GetAwaiter().GetResult();
            var gsfTag = gsfRel.Tag;
            var gsfAsset = GithubReleaseService.PickAsset(gsfRel, "GsfProxy", ".asc", ".sha256");
            if (gsfAsset == null) throw new AdbError("未找到 GsfProxy APK 资源");
            var curGsf = gsfVer.TrimStart('v');
            var latestGsf = gsfTag.TrimStart('v');
            if (!string.IsNullOrEmpty(curGsf) && curGsf == latestGsf && !opts.Force)
            {
                Log($"GsfProxy 已是最新：{gsfVer}");
            }
            else
            {
                Log($"GsfProxy：{(string.IsNullOrEmpty(gsfVer) ? "未安装" : gsfVer)} → {gsfTag}，开始安装");
                var apk = Path.Combine(ConfigService.CacheDir, "GsfProxy.apk");
                Download(gsfAsset, apk, opts.Force, "GsfProxy");
                InstallWithConflictRetry(adb, apk, "GsfProxy", "com.google.android.gsf", 300);
            }
        }
        catch (Exception e) { Log($"GsfProxy 处理失败：{e.Message}"); }

        // 授权 / 白名单
        if (opts.Grant)
        {
            Log("授予运行时权限 …");
            var gmsPerms = new[]
            {
                "ACCESS_FINE_LOCATION", "ACCESS_COARSE_LOCATION", "ACCESS_BACKGROUND_LOCATION",
                "READ_CONTACTS", "WRITE_CONTACTS", "GET_ACCOUNTS", "READ_CALENDAR", "WRITE_CALENDAR",
                "READ_PHONE_STATE", "READ_SMS", "RECEIVE_SMS", "BODY_SENSORS",
                "ACTIVITY_RECOGNITION", "POST_NOTIFICATIONS", "RECORD_AUDIO", "CAMERA",
                "READ_EXTERNAL_STORAGE", "WRITE_EXTERNAL_STORAGE",
            };
            foreach (var perm in gmsPerms)
            {
                try { adb.GrantPermission("com.google.android.gms", "android.permission." + perm); } catch { }
            }
            foreach (var perm in new[] { "POST_NOTIFICATIONS", "READ_PHONE_STATE", "GET_ACCOUNTS" })
            {
                try { adb.GrantPermission("com.android.vending", "android.permission." + perm); } catch { }
            }
            adb.AddBatteryWhitelist("com.google.android.gms", "com.android.vending");
            Log("权限与电池白名单已处理");
        }

        // 签名伪装
        var fact = adb.PackageVersionName("inc.whew.android.fakegapps");
        var hasFake = !string.IsNullOrEmpty(fact);
        Log("签名伪装 FakeGApps：" + (hasFake ? "已安装" : "未安装"));
        if (!hasFake && opts.Fakegapps)
        {
            try
            {
                var rel = GithubReleaseService.FetchReleaseAsync(FakegappsApi, "fakegapps_release.json", Log).GetAwaiter().GetResult();
                var asset = GithubReleaseService.PickAsset(rel, "app-release", ".asc", ".sha256");
                if (asset == null) throw new AdbError("未找到 FakeGApps APK");
                var apk = Path.Combine(ConfigService.CacheDir, "FakeGApps.apk");
                Download(asset, apk, opts.Force, "FakeGApps");
                var outText = adb.InstallApk(apk, downgrade: false, grant: false, timeout: 300);
                Log("  " + outText.Trim());
            }
            catch (Exception e) { Log($"FakeGApps 安装失败：{e.Message}"); }
        }

        Log("完成。若伪装未生效，请在 LSPosed 中启用 FakeGApps 并作用到系统框架，然后重启引擎。");
        return tag;
    }

    private void Download(ReleaseAsset asset, string dest, bool force, string label)
    {
        if (File.Exists(dest) && !force)
        {
            Log($"使用缓存：{Path.GetFileName(dest)}（{new FileInfo(dest).Length / 1048576:0.0} MB）");
            return;
        }
        var fi = GithubReleaseService.DownloadAsync(asset, dest, force,
            (l, p) => SetProgress(p), label).GetAwaiter().GetResult();
        Log($"下载完成：{fi.Name}（{fi.Length / 1048576:0.0} MB）");
    }

    private void InstallWithConflictRetry(AdbClient adb, string apk, string label, string pkg, int timeout)
    {
        Log($"安装 {label} …");
        var outText = adb.InstallApk(apk, timeout: timeout);
        Log("  " + Trim(outText.Replace("\n", " "), 160));
        if (!outText.Contains("Success") && outText.Contains("INSTALL_FAILED_UPDATE_INCOMPATIBLE"))
        {
            Log("签名冲突，卸载旧包后重试 …");
            adb.Uninstall(pkg);
            outText = adb.InstallApk(apk, timeout: timeout);
            Log("  " + Trim(outText.Replace("\n", " "), 160));
        }
    }

    private static string Trim(string s, int n) => s.Length <= n ? s : s[..n];

    // ------------------------------------------------------------ 本地 APK / 跳转
    private async void OnLocalClicked(object sender, RoutedEventArgs e)
    {
        var adb = AppState.Current.Adb;
        if (!adb.Ready || adb.State() != "device") { AppState.Current.SetStatus("引擎未连接"); return; }

        var picker = new FileOpenPicker { CommitButtonText = "选择" };
        picker.FileTypeFilter.Add(".apk");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, AppState.Current.WindowHandle);
        var files = await picker.PickMultipleFilesAsync();
        if (files == null || files.Count == 0) return;

        foreach (var file in files)
        {
            AppState.Current.SetStatus($"正在安装 {file.Name}…");
            try
            {
                var outText = await Task.Run(() => adb.InstallApk(file.Path, timeout: 600));
                Log($"{file.Name}: {Trim(outText.Replace("\n", " "), 160)}");
            }
            catch (Exception ex)
            {
                Log($"{file.Name}: {ex.Message}");
            }
        }
        await RefreshAsync();
    }

    private void OnOpenSettingsClicked(object sender, RoutedEventArgs e) =>
        RunOpen("MicroG 设置", "com.google.android.gms", "org.microg.gms.ui.SettingsActivity");

    private void OnOpenLsposedClicked(object sender, RoutedEventArgs e) =>
        RunOpen("LSPosed", "org.lsposed.manager", null);

    private async void RunOpen(string label, string pkg, string? activity)
    {
        try
        {
            await Task.Run(() => AppState.Current.Adb.StartPackage(pkg, activity));
            AppState.Current.SetStatus($"已尝试打开 {label}");
        }
        catch (Exception ex)
        {
            AppState.Current.SetStatus($"打开 {label} 失败：{ex.Message}");
        }
    }
}
