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

    public static string BundledToolsDir => Path.Combine(ConfigService.AppDirectory, "tools", "root");
    public static string BundledDd => Path.Combine(BundledToolsDir, "dd.exe");
    public static string BundledQemuInstaller => Path.Combine(BundledToolsDir, "qemu-w64-setup.exe");

    public static string WorkingImg(string workDir) => Path.Combine(workDir, "system.img");
    public static string ExtractedBoot(string workDir) => Path.Combine(workDir, "boot.img");
    public static string PatchedWork(string workDir) => Path.Combine(workDir, "2.boot_a.img");
    public static string FinalVhd(string workDir) => Path.Combine(workDir, "system.vhd");

    public static bool HasBundledDd => File.Exists(BundledDd);
    public static bool HasBundledQemuInstaller => File.Exists(BundledQemuInstaller);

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
        if (HasBundledDd) return BundledDd;
        throw new AdbError("未找到内置 dd 工具（tools\\root\\dd.exe）。");
    }

    private static string RequireQemuImg(Action<string> log)
    {
        var qemu = FindQemuImg();
        if (!string.IsNullOrEmpty(qemu)) return qemu;
        if (HasBundledQemuInstaller)
            throw new AdbError("未检测到 QEMU，请先点击「安装 QEMU」运行内置安装器，安装完成后重试。");
        throw new AdbError("未检测到 qemu-img（QEMU 未安装），请先安装 QEMU 后重试。");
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
