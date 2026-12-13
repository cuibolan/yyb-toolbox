using Microsoft.UI.Xaml;

namespace YYBToolbox.WinUI.Services;

/// <summary>
/// 主题切换：把配置里的 dark / light / system 映射为 WinUI ElementTheme，
/// 应用到窗口根元素；页面里引用的 ThemeResource 画刷会随根元素 ActualTheme 自动刷新。
/// </summary>
public static class ThemeManager
{
    private static FrameworkElement? _root;

    public static void RegisterRoot(FrameworkElement root) => _root = root;

    public static ElementTheme ToElementTheme(string? theme) => theme switch
    {
        "light" => ElementTheme.Light,
        "system" => ElementTheme.Default,
        _ => ElementTheme.Dark,
    };

    public static void Apply(string? theme)
    {
        if (_root is not null)
            _root.RequestedTheme = ToElementTheme(theme);
    }
}
