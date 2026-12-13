using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;
using YYBToolbox.WinUI.Services;

namespace YYBToolbox.WinUI.Pages;

public sealed partial class SettingsPage : UserControl
{
    public SettingsPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        AdbPathBox.Text = AppState.Current.Config.AdbPath;
        SerialBox.Text = AppState.Current.Config.Serial;

        var current = AppState.Current.Config.Theme;
        foreach (var it in ThemeBox.Items)
        {
            if (it is ComboBoxItem cbi && cbi.Tag is string t && t == current)
            {
                ThemeBox.SelectedItem = cbi;
                break;
            }
        }
        ThemeBox.SelectedItem ??= ThemeBox.Items.FirstOrDefault();
    }

    private void OnThemeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ThemeBox.SelectedItem is not ComboBoxItem item || item.Tag is not string theme) return;
        if (AppState.Current.Config.Theme == theme) return;
        AppState.Current.Config.Theme = theme;
        AppState.Current.Config.Save();
        ThemeManager.Apply(theme);
    }

    private async void OnBrowseAdbClicked(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker();
        picker.FileTypeFilter.Add(".exe");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, AppState.Current.WindowHandle);
        var file = await picker.PickSingleFileAsync();
        if (file != null) AdbPathBox.Text = file.Path;
    }

    private void OnSaveClicked(object sender, RoutedEventArgs e)
    {
        AppState.Current.Config.AdbPath = AdbPathBox.Text?.Trim() ?? "";
        AppState.Current.Config.Serial = string.IsNullOrWhiteSpace(SerialBox.Text)
            ? AdbClient.DefaultSerial
            : SerialBox.Text.Trim();
        AppState.Current.Config.Save();
        AppState.Current.RefreshAdb();
        AppState.Current.SetStatus("配置已保存，已按新设置重建 adb 连接");
    }

    private void OnResetClicked(object sender, RoutedEventArgs e)
    {
        AdbPathBox.Text = "";
        SerialBox.Text = AdbClient.DefaultSerial;
    }

    // ------------------------------------------------------------ 显示 / 其他设置
    private static string ComboValue(ComboBox box) =>
        (box.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "";

    private async Task RunShellAction(string label, Action<AdbClient> action)
    {
        var adb = AppState.Current.Adb;
        if (!adb.Ready || adb.State() != "device")
        {
            AppState.Current.SetStatus("引擎未连接，先点顶部「连接引擎」");
            return;
        }
        try
        {
            AppState.Current.SetStatus($"{label}中…");
            await Task.Run(() => action(adb));
            AppState.Current.SetStatus($"{label}完成");
        }
        catch (Exception ex)
        {
            AppState.Current.SetStatus($"{label}失败：{ex.Message}");
            await DialogHelper.InfoAsync(XamlRoot, $"{label}失败", ex.Message);
        }
    }

    private void OnApplySizeClicked(object sender, RoutedEventArgs e)
    {
        var val = ComboValue(ResBox);
        _ = RunShellAction("设置分辨率", a => a.SetWmSize(val));
    }

    private void OnResetSizeClicked(object sender, RoutedEventArgs e) =>
        _ = RunShellAction("重置分辨率", a => a.ResetWmSize());

    private void OnApplyDensityClicked(object sender, RoutedEventArgs e)
    {
        var val = ComboValue(DpiBox);
        _ = RunShellAction("设置 DPI", a => a.SetWmDensity(val));
    }

    private void OnResetDensityClicked(object sender, RoutedEventArgs e) =>
        _ = RunShellAction("重置 DPI", a => a.ResetWmDensity());

    private void OnRotationClicked(object sender, RoutedEventArgs e)
    {
        var deg = int.Parse((string)((Button)sender).Tag);
        _ = RunShellAction($"旋转到 {deg}°", a => a.SetRotation(deg));
    }

    private void OnAnimClicked(object sender, RoutedEventArgs e)
    {
        var scale = double.Parse((string)((Button)sender).Tag);
        _ = RunShellAction("设置动画缩放", a => a.SetAnimation(scale));
    }

    private void OnKeepAwakeClicked(object sender, RoutedEventArgs e) =>
        _ = RunShellAction("保持唤醒", a => a.KeepAwake());

    private void OnOpenSettingsClicked(object sender, RoutedEventArgs e) =>
        _ = RunShellAction("打开系统设置", a => a.OpenAndroidSettings());

    private void OnOpenDevOptionsClicked(object sender, RoutedEventArgs e) =>
        _ = RunShellAction("打开开发者选项", a => a.OpenDevOptions());

    private async void OnListUsersClicked(object sender, RoutedEventArgs e)
    {
        var adb = AppState.Current.Adb;
        if (!adb.Ready || adb.State() != "device") { AppState.Current.SetStatus("引擎未连接"); return; }
        try
        {
            var outText = await Task.Run(() => adb.ListUsers());
            await DialogHelper.InfoAsync(XamlRoot, "已安装用户", string.IsNullOrWhiteSpace(outText) ? "（无输出）" : outText.Trim());
        }
        catch (Exception ex) { await DialogHelper.InfoAsync(XamlRoot, "失败", ex.Message); }
    }

    private async void OnCurrentActivityClicked(object sender, RoutedEventArgs e)
    {
        var adb = AppState.Current.Adb;
        if (!adb.Ready || adb.State() != "device") { AppState.Current.SetStatus("引擎未连接"); return; }
        try
        {
            var outText = await Task.Run(() => adb.CurrentActivity());
            await DialogHelper.InfoAsync(XamlRoot, "当前 Activity", string.IsNullOrWhiteSpace(outText) ? "（无输出）" : outText.Trim());
        }
        catch (Exception ex) { await DialogHelper.InfoAsync(XamlRoot, "失败", ex.Message); }
    }

    private async void OnInputTextClicked(object sender, RoutedEventArgs e)
    {
        var adb = AppState.Current.Adb;
        if (!adb.Ready || adb.State() != "device") { AppState.Current.SetStatus("引擎未连接"); return; }

        var input = new TextBox { PlaceholderText = "输入要发送到引擎的文本" };
        var dialog = new ContentDialog
        {
            Title = "输入文本",
            Content = input,
            PrimaryButtonText = "发送",
            CloseButtonText = "取消",
            XamlRoot = XamlRoot,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        var text = input.Text?.Trim() ?? "";
        if (string.IsNullOrEmpty(text)) return;
        await RunShellAction("输入文本", a => a.InputText(text));
    }
}
