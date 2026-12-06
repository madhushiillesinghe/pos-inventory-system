using Microsoft.Data.SqlClient;

namespace YasiruMotorsPOS.Core;

/// <summary>
/// Full SQL Server database backup (.bak). Runs when a user logs out / exits.
/// The file is written by SQL Server itself, so the folder is on the PC that runs SQL Server.
/// </summary>
public static class BackupService
{
    /// <summary>Creates a backup and returns the full path of the .bak file. Throws if it fails.</summary>
    public static string Run()
    {
        var st = AppConfig.Settings;
        var db = new SqlConnectionStringBuilder(AppConfig.ConnectionString).InitialCatalog;
        if (string.IsNullOrWhiteSpace(db)) db = "YasiruMotorsPOS";

        var fileName = $"{db}_{DateTime.Now:yyyyMMdd_HHmmss}.bak";
        var folder = string.IsNullOrWhiteSpace(st.BackupFolder) ? @"C:\POS_Backups" : st.BackupFolder.Trim();
        try { Directory.CreateDirectory(folder); } catch { /* SQL Server may still be able to create it */ }

        var path = Path.Combine(folder, fileName);
        try
        {
            BackupTo(db, path);
        }
        catch (SqlException ex) when (IsFolderProblem(ex))
        {
            // SQL Server is not allowed to write to that folder -> use its own default backup folder instead
            var serverFolder = ServerBackupFolder();
            if (string.IsNullOrWhiteSpace(serverFolder))
                throw new BusinessException(
                    $"SQL Server cannot write to \"{folder}\".\n\nChoose another folder in appsettings.json (BackupFolder), " +
                    "for example C:\\POS_Backups, and make sure it exists.\n\n" + ex.Message);
            path = Path.Combine(serverFolder, fileName);
            BackupTo(db, path);
        }

        CopyToSecondFolder(path, fileName, db);
        DeleteOldBackups(Path.GetDirectoryName(path), db);
        return path;
    }

    private static void BackupTo(string db, string path)
    {
        using var c = Db.Open();
        var sql = $"BACKUP DATABASE [{db.Replace("]", "]]")}] TO DISK = @p WITH INIT, CHECKSUM, NAME = @n";
        using var cmd = new SqlCommand(sql, c) { CommandTimeout = 600 };
        cmd.Parameters.AddWithValue("@p", path);
        cmd.Parameters.AddWithValue("@n", db + " backup " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
        cmd.ExecuteNonQuery();
    }

    private static bool IsFolderProblem(SqlException ex)
    {
        var m = ex.Message ?? "";
        return m.Contains("Cannot open backup device", StringComparison.OrdinalIgnoreCase)
            || m.Contains("Operating system error", StringComparison.OrdinalIgnoreCase)
            || m.Contains("Access is denied", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The default backup folder of the SQL Server instance (it always has permission there).</summary>
    private static string ServerBackupFolder()
    {
        try
        {
            using var c = Db.Open();
            using (var cmd = new SqlCommand("SELECT CAST(SERVERPROPERTY('InstanceDefaultBackupPath') AS NVARCHAR(512))", c))
            {
                var v = cmd.ExecuteScalar();
                if (v != null && v != DBNull.Value && Convert.ToString(v).Length > 0) return Convert.ToString(v);
            }
            using var reg = new SqlCommand(
                @"DECLARE @d NVARCHAR(512);
                  EXEC master.dbo.xp_instance_regread N'HKEY_LOCAL_MACHINE', N'Software\Microsoft\MSSQLServer\MSSQLServer', N'BackupDirectory', @d OUTPUT;
                  SELECT @d;", c);
            var r = reg.ExecuteScalar();
            return r == null || r == DBNull.Value ? null : Convert.ToString(r);
        }
        catch { return null; }
    }

    /// <summary>Optional extra copy (USB drive / cloud folder). Failure here never fails the backup.</summary>
    private static void CopyToSecondFolder(string path, string fileName, string db)
    {
        var second = AppConfig.Settings.BackupCopyFolder;
        if (string.IsNullOrWhiteSpace(second)) return;
        try
        {
            Directory.CreateDirectory(second.Trim());
            File.Copy(path, Path.Combine(second.Trim(), fileName), true);
            DeleteOldBackups(second.Trim(), db);
        }
        catch { /* USB not plugged in / no permission: the main backup is already saved */ }
    }

    private static void DeleteOldBackups(string folder, string db)
    {
        try
        {
            var keep = Math.Max(1, AppConfig.Settings.BackupKeepCount);
            var old = Directory.GetFiles(folder, db + "_*.bak").OrderByDescending(f => f).Skip(keep);
            foreach (var f in old) { try { File.Delete(f); } catch { } }
        }
        catch { /* folder not readable by the app: ignore */ }
    }
}