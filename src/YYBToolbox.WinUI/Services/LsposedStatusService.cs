using System.IO;
using Microsoft.Data.Sqlite;

namespace YYBToolbox.WinUI.Services;

/// <summary>
/// LSPosed 模块在配置库中的精确状态。
/// </summary>
public sealed record LsposedModuleStatus(bool Found, bool Enabled, bool ScopedSystem);

public static class LsposedStatusService
{
    private const string ConfigDir = "/data/adb/lspd/config";
    private const string DbName = "modules_config.db";

    /// <summary>
    /// 拉取 LSPosed 配置库（主库 + WAL + SHM）到临时目录，只读查询指定模块的启用状态与系统框架作用域。
    /// 无 root、库不可读或查询异常时返回 null，由调用方回退到启发式判断。
    /// </summary>
    public static LsposedModuleStatus? Check(AdbClient adb, string modulePkg, int timeout = 60)
    {
        if (!HasRoot(adb)) return null;

        var tmpDir = Path.Combine(Path.GetTempPath(), "lspd_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmpDir);
        try
        {
            foreach (var suffix in new[] { "", "-wal", "-shm" })
            {
                var remote = $"{ConfigDir}/{DbName}{suffix}";
                var local = Path.Combine(tmpDir, DbName + suffix);
                try { adb.PullFile(remote, local, rootMode: true, timeout: timeout); }
                catch { /* WAL / SHM 为可选项，缺失时忽略 */ }
            }

            var dbPath = Path.Combine(tmpDir, DbName);
            if (!File.Exists(dbPath) || new FileInfo(dbPath).Length == 0) return null;

            using var conn = new SqliteConnection($"Data Source={dbPath};Pooling=False");
            conn.Open();

            int? enabled = null;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT enabled FROM modules_state WHERE module_pkg_name = $p AND user_id = 0 LIMIT 1";
                cmd.Parameters.AddWithValue("$p", modulePkg);
                var v = cmd.ExecuteScalar();
                if (v != null && v != DBNull.Value) enabled = Convert.ToInt32(v);
            }

            int scopeCount = 0;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT COUNT(*) FROM scope WHERE module_pkg_name = $p AND app_pkg_name = 'system' AND user_id = 0";
                cmd.Parameters.AddWithValue("$p", modulePkg);
                scopeCount = Convert.ToInt32(cmd.ExecuteScalar());
            }

            return new LsposedModuleStatus(enabled.HasValue, enabled == 1, scopeCount > 0);
        }
        catch
        {
            return null;
        }
        finally
        {
            try { Directory.Delete(tmpDir, true); } catch { }
        }
    }

    private static bool HasRoot(AdbClient adb)
    {
        try { return adb.Shell("id", root: true, timeout: 15).Contains("uid=0"); }
        catch { return false; }
    }
}
