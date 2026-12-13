using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace YYBToolbox.WinUI.Services;

public static class DialogHelper
{
    public static async Task<bool> ConfirmAsync(XamlRoot? root, string title, string message)
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = CreateScrollable(message),
            PrimaryButtonText = "确定",
            CloseButtonText = "取消",
            XamlRoot = root,
        };
        var result = await dialog.ShowAsync();
        return result == ContentDialogResult.Primary;
    }

    public static async Task InfoAsync(XamlRoot? root, string title, string message)
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = CreateScrollable(message),
            CloseButtonText = "确定",
            XamlRoot = root,
        };
        await dialog.ShowAsync();
    }

    // 长日志 / 命令输出可能超过对话框高度：用只读、可换行、限高可滚动的文本框承载，
    // 避免底部内容被裁切；文本仍可选中复制。
    private static UIElement CreateScrollable(string message)
    {
        var text = new TextBlock
        {
            Text = message,
            TextWrapping = TextWrapping.Wrap,
            FontFamily = new FontFamily("Consolas"),
        };
        return new ScrollViewer
        {
            MaxHeight = 420,
            Content = text,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };
    }
}
