using System.IO;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using YYBToolbox.WinUI.Pages;
using YYBToolbox.WinUI.Services;

namespace YYBToolbox.WinUI;

public sealed partial class MainWindow : Window
{
    private const uint WM_SETICON = 0x0080;
    private const int ICON_SMALL = 0;
    private const int ICON_BIG = 1;
    private const uint IMAGE_ICON = 1;
    private const uint LR_LOADFROMFILE = 0x0010;
    private const uint LR_DEFAULTSIZE = 0x0040;
    private const uint LR_SHARED = 0x1000;

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadImage(IntPtr hInst, string name, uint type, int cx, int cy, uint fuFlags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    private readonly Dictionary<string, Type> _pages = new()
    {
        ["home"] = typeof(HomePage),
        ["apps"] = typeof(AppsPage),
        ["files"] = typeof(FilesPage),
        ["shell"] = typeof(ShellPage),
        ["logcat"] = typeof(LogcatPage),
        ["shot"] = typeof(ShotPage),
        ["settings"] = typeof(SettingsPage),
        ["diag"] = typeof(DiagPage),
        ["about"] = typeof(AboutPage),
        ["microg"] = typeof(MicrogPage),
        ["root"] = typeof(RootPage),
        ["rootpatch"] = typeof(RootPatchPage),
    };

    public MainWindow()
    {
        InitializeComponent();
        ThemeManager.RegisterRoot(RootGrid);
        ThemeManager.Apply(AppState.Current.Config.Theme);
        AppWindow.Resize(new Windows.Graphics.SizeInt32(1316, 860));
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppState.Current.WindowHandle = WinRT.Interop.WindowNative.GetWindowHandle(this);
        ApplyWindowIcon();
        LoadBrandIcon();
        VersionBadge.Text = $"v{AppState.Version}";
        StatusBar.Text = "就绪";

        AppState.Current.StatusChanged += text =>
            DispatcherQueue.TryEnqueue(() => StatusBar.Text = text);

        AppState.Current.NavigateRequested += tag =>
            DispatcherQueue.TryEnqueue(() => Navigate(tag));

        NavView.Loaded += (s, e) => NavView.SelectedItem = NavView.MenuItems.First();
    }

    // WinUI 3 解包窗口不会自动套用 exe 图标，手动从 app.ico 加载大小图标并设置到 HWND。
    private void ApplyWindowIcon()
    {
        var icoPath = Path.Combine(AppContext.BaseDirectory, "app.ico");
        if (!File.Exists(icoPath)) return;

        var small = LoadImage(IntPtr.Zero, icoPath, IMAGE_ICON, 16, 16, LR_LOADFROMFILE | LR_DEFAULTSIZE | LR_SHARED);
        var big = LoadImage(IntPtr.Zero, icoPath, IMAGE_ICON, 32, 32, LR_LOADFROMFILE | LR_DEFAULTSIZE | LR_SHARED);
        var hwnd = AppState.Current.WindowHandle;
        if (small != IntPtr.Zero) SendMessage(hwnd, WM_SETICON, (IntPtr)ICON_SMALL, small);
        if (big != IntPtr.Zero) SendMessage(hwnd, WM_SETICON, (IntPtr)ICON_BIG, big);
    }

    // 侧栏头部品牌图标：复用随包 app.ico，经流加载避免本地路径 Uri 不被解码。
    private async void LoadBrandIcon()
    {
        try
        {
            var icoPath = Path.Combine(AppContext.BaseDirectory, "app.ico");
            if (!File.Exists(icoPath)) return;
            using var fs = File.OpenRead(icoPath);
            var bmp = new BitmapImage();
            await bmp.SetSourceAsync(fs.AsRandomAccessStream());
            BrandIcon.Source = bmp;
        }
        catch { /* 图标解码失败不影响主流程 */ }
    }

    private void OnBackClicked(object sender, RoutedEventArgs e) =>
        AppState.Current.RequestNavigate("home");

    private void OnNavSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is NavigationViewItem { Tag: string tag })
            Navigate(tag);
    }

    private void Navigate(string tag)
    {
        if (ContentFrame == null || !_pages.TryGetValue(tag, out var type)) return;
        try
        {
            ContentFrame.Content = (UIElement)Activator.CreateInstance(type)!;
        }
        catch (Exception ex)
        {
            AppState.Current.SetStatus($"页面 {tag} 加载失败：{ex.Message}");
        }
    }

    private async void OnConnectClicked(object sender, RoutedEventArgs e)
    {
        ConnectButton.IsEnabled = false;
        ConnState.Text = "正在连接…";
        AppState.Current.SetStatus("正在连接引擎…");
        try
        {
            var serial = await AppState.Current.ConnectAsync();
            AppState.Current.Info = await AppState.Current.CollectInfoAsync();
            ConnState.Text = $"已连接 {serial}";
            AppState.Current.SetStatus($"已连接 {serial}");
            Navigate("home");
        }
        catch (Exception ex)
        {
            ConnState.Text = "连接失败";
            AppState.Current.SetStatus($"连接失败：{ex.Message}");
            await ShowDialog("连接失败", ex.Message);
        }
        finally
        {
            ConnectButton.IsEnabled = true;
        }
    }

    private async Task ShowDialog(string title, string message)
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = message,
            CloseButtonText = "确定",
            XamlRoot = ContentFrame.XamlRoot,
        };
        await dialog.ShowAsync();
    }
}
