using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.System;
using YYBToolbox.WinUI.Services;

namespace YYBToolbox.WinUI.Pages;

public sealed partial class DiagPage : UserControl
{
    public DiagPage()
    {
        InitializeComponent();
    }

    private async void OnRunClicked(object sender, RoutedEventArgs e)
    {
        var adb = AppState.Current.Adb;
        var lines = new List<string> { "=== 诊断结果 ===" };
        AppState.Current.SetStatus("正在运行诊断…");

        await Task.Run(() =>
        {
            lines.Add($"adb 路径：{(adb.Ready ? adb.Exe : "未找到")}");
            try
            {
                var devices = adb.Devices();
                lines.Add($"已识别设备：{devices.Count}");
                foreach (var d in devices)
                    lines.Add($"  - {string.Join(" / ", d.Select(kv => $"{kv.Key}={kv.Value}"))}");
            }
            catch (Exception ex) { lines.Add($"设备列表读取失败：{ex.Message}"); }

            try { lines.Add($"当前序列号：{adb.Serial}，状态：{adb.State()}"); }
            catch (Exception ex) { lines.Add($"状态读取失败：{ex.Message}"); }

            try { lines.Add($"SELinux：{adb.Shell("getenforce", timeout: 15).Trim()}"); }
            catch (Exception ex) { lines.Add($"SELinux 读取失败：{ex.Message}"); }

            try
            {
                var su = adb.Shell("which su", timeout: 15).Trim();
                lines.Add(string.IsNullOrEmpty(su) ? "Root：未检测到 su" : $"Root：su -> {su}");
            }
            catch (Exception ex) { lines.Add($"Root 检测失败：{ex.Message}"); }
        });

        DiagBox.Text = string.Join("\n", lines);
        AppState.Current.SetStatus("诊断完成");
    }

    private async void OnUpdateClicked(object sender, RoutedEventArgs e)
    {
        AppState.Current.SetStatus("正在检查更新…");
        try
        {
            var rel = await GithubReleaseService.FetchReleaseAsync(AppState.ReleasesApi, "self_release.json", null);
            var latest = rel.Tag.TrimStart('v', 'V').Trim();
            if (GithubReleaseService.CompareVersions(rel.Tag, AppState.Version) <= 0)
            {
                AppState.Current.SetStatus($"已是最新版 v{AppState.Version}");
                await DialogHelper.InfoAsync(XamlRoot, "检查更新", $"当前已是最新版（v{AppState.Version}）。");
                return;
            }

            var body = rel.Body.Trim();
            if (body.Length > 600) body = body[..600] + "…";
            var url = string.IsNullOrEmpty(rel.HtmlUrl) ? AppState.ReleasesPage : rel.HtmlUrl;
            var msg = $"发现新版本 v{latest}（当前 v{AppState.Version}）\n\n";
            if (body.Length > 0) msg += body + "\n\n";
            msg += "是否打开发布页下载新版？";

            AppState.Current.SetStatus($"有新版本：v{latest}");
            var open = await DialogHelper.ConfirmAsync(XamlRoot, "发现新版本", msg);
            if (open && Uri.TryCreate(url, UriKind.Absolute, out var uri))
                await Launcher.LaunchUriAsync(uri);
        }
        catch (Exception ex)
        {
            AppState.Current.SetStatus($"检查更新失败：{ex.Message}");
            await DialogHelper.InfoAsync(XamlRoot, "检查更新失败", $"无法连接 GitHub：\n{ex.Message}\n\n可稍后手动重试。");
        }
    }
}
