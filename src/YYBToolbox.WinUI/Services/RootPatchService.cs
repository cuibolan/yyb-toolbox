using System.Diagnostics;
using System.IO;
using System.Text;
using YYBToolbox.WinUI.Models;

namespace YYBToolbox.WinUI.Services;

/// <summary>
/// 应用宝引擎离线镜像修补（Root）流水线：
/// 用 qemu-img 在 VHD/RAW 之间转换，用 dd 按固定扇区抽取 / 写回 boot 分区。
/// 对应原「腾讯应用宝root.bat」流程，扇区参数来自社区方案。
/// </summary>
public static class RootPatchService
{
    public const int SectorSize = 512;
    public const int PartStart = 137216;
    public const int PartSize = 81920;

    // 内置（离线包随安装包预置）目录与首次运行按需下载（online 包）目录
    public static string BundledToolsDir => Path.Combine(ConfigService.AppDirectory, "tools", "root");
    public static string UserToolsDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "YYBToolbox", "tools", "root");

    public static string BundledDd => Path.Combine(BundledToolsDir, "dd.exe");
    public static string BundledQemuInstaller => Path.Combine(BundledToolsDir, "qemu-w64-setup.exe");
    public static string UserDd => Path.Combine(UserToolsDir, "dd.exe");
    public static string UserQemuInstaller => Path.Combine(UserToolsDir, "qemu-w64-setup.exe");

    // 工具附件所在的独立 Release（dd.exe 与 QEMU 安装器双端共用，不随版本包发布）
    public const string ToolsReleaseApi = "https://api.github.com/repos/cuibolan/yyb-toolbox/releases/tags/tools";
    public const string DdAssetName = "dd.exe";
    public const string QemuInstallerAssetName = "qemu-w64-setup.exe";

    public static string WorkingImg(string workDir) => Path.Combine(workDir, "system.img");
    public static string ExtractedBoot(string workDir) => Path.Combine(workDir, "boot.img");
    public static string PatchedWork(string workDir) => Path.Combine(workDir, "2.boot_a.img");
    public static string FinalVhd(string workDir) => Path.Combine(workDir, "system.vhd");

    public static bool HasBundledDd => File.Exists(BundledDd);
    public static bool HasBundledQemuInstaller => File.Exists(BundledQemuInstaller);
    public static bool HasUserDd => File.Exists(UserDd);
    public static bool HasUserQemuInstaller => File.Exists(UserQemuInstaller);

    public static bool HasDd => HasBundledDd || HasUserDd;
    public static bool HasQemuInstaller => HasBundledQemuInstaller || HasUserQemuInstaller;

    public static string ResolveDd() => HasBundledDd ? BundledDd : UserDd;
    public static string ResolveQemuInstaller() => HasBundledQemuInstaller ? BundledQemuInstaller : UserQemuInstaller;

    /// <summary>确保 dd.exe 就位：本地（内置或已下载）存在则跳过，否则从 Release 按需下载。</summary>
    public static async Task EnsureDdAsync(Action<string>? log, Action<string, double>? progress)
    {
        if (HasDd) { log?.Invoke("dd.exe 已就位。"); return; }
        log?.Invoke("本地缺少 dd.exe，正在从 Release 下载 …");
        var rel = await GithubReleaseService.FetchReleaseAsync(ToolsReleaseApi, "tools_release.json", log);
        var asset = GithubReleaseService.FindAssetExact(rel, DdAssetName)
            ?? throw new AdbError("Release 中未找到 dd.exe 工具附件，请从发布页手动获取。");
        Directory.CreateDirectory(UserToolsDir);
        await GithubReleaseService.DownloadAsync(asset, UserDd, false, progress, "dd.exe");
        if (!HasUserDd) throw new AdbError("dd.exe 下载后仍不可用，请重试。");
        log?.Invoke("dd.exe 下载完成。");
    }

    /// <summary>确保 QEMU 安装器就位：本地存在则跳过，否则从 Release 按需下载。</summary>
    public static async Task EnsureQemuInstallerAsync(Action<string>? log, Action<string, double>? progress)
    {
        if (HasQemuInstaller) { log?.Invoke("QEMU 安装器已就位。"); return; }
        log?.Invoke("本地缺少 QEMU 安装器，正在从 Release 下载（体积较大，请耐心等待）…");
        var rel = await GithubReleaseService.FetchReleaseAsync(ToolsReleaseApi, "tools_release.json", log);
        var asset = GithubReleaseService.FindAssetExact(rel, QemuInstallerAssetName)
            ?? throw new AdbError("Release 中未找到 QEMU 安装器附件，请从发布页手动获取。");
        Directory.CreateDirectory(UserToolsDir);
        await GithubReleaseService.DownloadAsync(asset, UserQemuInstaller, false, progress, "QEMU 安装器");
        if (!HasUserQemuInstaller) throw new AdbError("QEMU 安装器下载后仍不可用，请重试。");
        log?.Invoke("QEMU 安装器下载完成，请运行它完成 QEMU 安装。");
    }

    /// <summary>定位 Androws\Image\&lt;版本&gt;\system.vhd 所在目录，按版本号倒序。</summary>
    public static List<string> FindEngineImageDirs()
    {
        var res = new List<string>();
        foreach (var drive in new[] { "C:", "D:", "E:", "F:" })
        foreach (var pf in new[] { "Program Files", "Program Files (x86)" })
        {
            var img = Path.Combine(drive, pf, "Tencent", "Androws", "Image");
            if (!Directory.Exists(img)) continue;
            try
            {
                foreach (var d in Directory.GetDirectories(img))
                    if (File.Exists(Path.Combine(d, "system.vhd"))) res.Add(d);
            }
            catch { }
        }
        return res.OrderByDescending(x => x, StringComparer.OrdinalIgnoreCase).Distinct().ToList();
    }

    /// <summary>在已安装的 QEMU 目录里查找 qemu-img.exe；未安装返回空串。</summary>
    public static string FindQemuImg()
    {
        foreach (var drive in new[] { "C:", "D:", "E:", "F:" })
        foreach (var pf in new[] { "Program Files", "Program Files (x86)" })
        {
            var exe = Path.Combine(drive, pf, "qemu", "qemu-img.exe");
            if (File.Exists(exe)) return exe;
        }
        return "";
    }

    /// <summary>第一步：源镜像若是 VHD 先转 RAW，再用 dd 抽出 boot.img。</summary>
    public static void PrepareExtract(string inputFile, string workDir, Action<string> log)
    {
        Directory.CreateDirectory(workDir);
        var workingImg = WorkingImg(workDir);
        var boot = ExtractedBoot(workDir);
        var qemu = RequireQemuImg(log);
        var dd = RequireDd();

        var ext = Path.GetExtension(inputFile).ToLowerInvariant();
        if (ext == ".img")
        {
            log($"源文件为 IMG，直接作为工作镜像：{inputFile}");
            File.Copy(inputFile, workingImg, overwrite: true);
        }
        else
        {
            log("将 VHD 转换为 RAW IMG …");
            Run(qemu, new[] { "convert", "-p", "-f", "vpc", "-O", "raw", inputFile, workingImg }, log, 600);
        }

        log("用 dd 抽取 boot 分区 …");
        Run(dd, new[]
        {
            $"if={workingImg}", $"of={boot}",
            $"bs={SectorSize}", $"skip={PartStart}", $"count={PartSize}"
        }, log, 600);

        log($"boot.img 已导出：{boot}");
    }

    /// <summary>第二步：把 Magisk 修补后的 boot 写回工作镜像，再转回 VHD。</summary>
    public static void WriteBack(string patchedBoot, string workDir, Action<string> log)
    {
        var workingImg = WorkingImg(workDir);
        var patchedWork = PatchedWork(workDir);
        var finalVhd = FinalVhd(workDir);
        var qemu = RequireQemuImg(log);
        var dd = RequireDd();

        if (!File.Exists(workingImg))
            throw new AdbError("工作镜像 system.img 不存在，请先执行「提取 boot」。");
        if (!File.Exists(patchedBoot))
            throw new AdbError("找不到 Magisk 修补后的文件。");

        log("复制修补包为 2.boot_a.img …");
        File.Copy(patchedBoot, patchedWork, overwrite: true);

        log("用 dd 写回 boot 分区（notrunc）…");
        Run(dd, new[]
        {
            $"if={patchedWork}", $"of={workingImg}",
            $"bs={SectorSize}", $"seek={PartStart}", "conv=notrunc"
        }, log, 600);

        log("将 RAW IMG 转换回 VHD …");
        Run(qemu, new[] { "convert", "-p", "-f", "raw", "-O", "vpc", workingImg, finalVhd }, log, 600);

        var size = new FileInfo(finalVhd).Length;
        log($"完成：{finalVhd}（{size} 字节）");
    }

    private static string RequireDd()
    {
        if (HasDd) return ResolveDd();
        throw new AdbError("未找到 dd 工具（tools\\root\\dd.exe），请先完成工具下载。");
    }

    private static string RequireQemuImg(Action<string> log)
    {
        var qemu = FindQemuImg();
        if (!string.IsNullOrEmpty(qemu)) return qemu;
        throw new AdbError("未检测到 qemu-img（QEMU 未安装）。请先点「安装 QEMU」运行安装器，完成后重试。");
    }

    private static void Run(string exe, string[] args, Action<string> log, int timeoutSec)
    {
        var psi = new ProcessStartInfo
        {
            FileName = exe,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var a in args) psi.ArgumentList.Add(a);

        using var p = new Process { StartInfo = psi };
        p.OutputDataReceived += (_, e) => { if (e.Data != null) log(e.Data); };
        p.ErrorDataReceived += (_, e) => { if (e.Data != null) log(e.Data); };
        p.Start();
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();

        if (!p.WaitForExit(timeoutSec * 1000))
        {
            try { p.Kill(); } catch { }
            throw new AdbError($"进程超时：{Path.GetFileName(exe)}");
        }
        if (p.ExitCode != 0)
            throw new AdbError($"{Path.GetFileName(exe)} 退出码 {p.ExitCode}");
    }
}
