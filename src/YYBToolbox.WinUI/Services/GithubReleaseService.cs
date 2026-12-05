using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using YYBToolbox.WinUI.Models;

namespace YYBToolbox.WinUI.Services;

/// <summary>GitHub Release 查询、资源挑选与带进度缓存下载。</summary>
public static class GithubReleaseService
{
    private static readonly HttpClient Http = new(new HttpClientHandler
    {
        AutomaticDecompression = DecompressionMethods.All,
    })
    {
        Timeout = TimeSpan.FromSeconds(25),
    };

    public static async Task<ReleaseInfo> FetchReleaseAsync(string api, string cacheName, Action<string>? log = null)
    {
        var cachePath = Path.Combine(ConfigService.CacheDir, cacheName);
        string json;
        try
        {
            log?.Invoke($"读取 {api} …");
            using var req = new HttpRequestMessage(HttpMethod.Get, api);
            req.Headers.UserAgent.ParseAdd("YYB-Toolbox/1.0");
            req.Headers.Accept.ParseAdd("application/vnd.github+json");
            using var resp = await Http.SendAsync(req);
            resp.EnsureSuccessStatusCode();
            json = await resp.Content.ReadAsStringAsync();
            Directory.CreateDirectory(ConfigService.CacheDir);
            File.WriteAllText(cachePath, json);
        }
        catch (Exception e)
        {
            log?.Invoke($"在线查询失败：{e.Message}，尝试使用本地缓存");
            if (File.Exists(cachePath)) json = File.ReadAllText(cachePath);
            else throw;
        }
        return Parse(json);
    }

    private static ReleaseInfo Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var rel = new ReleaseInfo
        {
            Tag = root.TryGetProperty("tag_name", out var tag) ? tag.GetString() ?? "" : "",
            Body = root.TryGetProperty("body", out var body) ? body.GetString() ?? "" : "",
            HtmlUrl = root.TryGetProperty("html_url", out var url) ? url.GetString() ?? "" : "",
        };
        if (root.TryGetProperty("assets", out var assets))
        {
            foreach (var a in assets.EnumerateArray())
            {
                rel.Assets.Add(new ReleaseAsset
                {
                    Name = a.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "",
                    Url = a.TryGetProperty("browser_download_url", out var u) ? u.GetString() ?? "" : "",
                    Size = a.TryGetProperty("size", out var s) && s.TryGetInt64(out var sz) ? sz : 0,
                });
            }
        }
        return rel;
    }

    /// <summary>按文件名精确匹配附件（忽略大小写）。</summary>
    public static ReleaseAsset? FindAssetExact(ReleaseInfo rel, string name)
    {
        return rel.Assets.FirstOrDefault(a =>
            string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>按文件名前缀挑 asset；忽略校验文件与 hw 架构包。</summary>
    public static ReleaseAsset? PickAsset(ReleaseInfo rel, string prefix, params string[] excludeSuffixes)
    {
        foreach (var a in rel.Assets)
        {
            if (!a.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
            if (excludeSuffixes.Any(x => a.Name.EndsWith(x, StringComparison.OrdinalIgnoreCase))) continue;
            if (a.Name.Contains("hw", StringComparison.OrdinalIgnoreCase)) continue;
            return a;
        }
        return null;
    }

    public static async Task<FileInfo> DownloadAsync(ReleaseAsset asset, string destPath, bool force,
        Action<string, double>? progress, string label)
    {
        var dest = new FileInfo(destPath);
        if (dest.Exists && !force)
        {
            progress?.Invoke(label, 100);
            return dest;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(destPath)!);
        var tmp = destPath + ".part";
        using var resp = await Http.GetAsync(asset.Url, HttpCompletionOption.ResponseHeadersRead);
        resp.EnsureSuccessStatusCode();
        var total = resp.Content.Headers.ContentLength ?? 0;

        await using var src = await resp.Content.ReadAsStreamAsync();
        await using var fs = File.Create(tmp);
        var buf = new byte[262144];
        long done = 0;
        int n;
        while ((n = await src.ReadAsync(buf.AsMemory())) > 0)
        {
            await fs.WriteAsync(buf.AsMemory(0, n));
            done += n;
            if (total > 0) progress?.Invoke(label, done * 100.0 / total);
        }
        await fs.FlushAsync();
        fs.Close();
        if (File.Exists(destPath)) File.Delete(destPath);
        File.Move(tmp, destPath);
        dest.Refresh();
        return dest;
    }

    /// <summary>把 v1.3.4.1 / 1.3.4 解析成最多 4 段数字并比较。</summary>
    public static int CompareVersions(string? tag, string? current)
    {
        var x = ParseTuple(tag);
        var y = ParseTuple(current);
        for (var i = 0; i < 4; i++)
        {
            var c = x[i].CompareTo(y[i]);
            if (c != 0) return c;
        }
        return 0;
    }

    private static List<int> ParseTuple(string? text)
    {
        var nums = System.Text.RegularExpressions.Regex.Matches(text ?? "", @"\d+")
            .Select(m => int.TryParse(m.Value, out var v) ? v : 0).Take(4).ToList();
        if (nums.Count == 0) nums.Add(0);
        while (nums.Count < 4) nums.Add(0);
        return nums;
    }
}
