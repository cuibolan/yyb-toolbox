using System.IO;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using YYBToolbox.WinUI.Services;

namespace YYBToolbox.WinUI.Pages;

public sealed partial class AboutPage : UserControl
{
    private const string RepoUrl = "https://github.com/cuibolan/yyb-toolbox";

    public AboutPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        var version = $"v{AppState.Version}";
        var runtime = RuntimeInformation.FrameworkDescription;
        var os = $"{Environment.OSVersion.VersionString}";
        var arch = RuntimeInformation.OSArchitecture.ToString();
        var dir = AppContext.BaseDirectory;

        VersionLine.Text = version;
        RuntimeLine.Text = runtime;
        OsLine.Text = os;

        BuildVersionLine.Text = version;
        BuildRuntimeLine.Text = runtime;
        BuildArchLine.Text = arch;
        BuildDirLine.Text = dir;
    }

    private void OnHomeClicked(object sender, RoutedEventArgs e) =>
        AppState.Current.RequestNavigate("home");

    private void OnShareClicked(object sender, RoutedEventArgs e)
    {
        var package = new DataPackage();
        package.SetText(RepoUrl);
        Clipboard.SetContent(package);
        AppState.Current.SetStatus($"已复制仓库链接：{RepoUrl}");
    }

    private async void OnDocClicked(object sender, RoutedEventArgs e)
    {
        await Launcher.LaunchUriAsync(new Uri(AppState.ReleasesPage));
    }
}
