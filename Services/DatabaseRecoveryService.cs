using System;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Data.Sqlite;
using RestaurantManager.Data;

namespace RestaurantManager.Services
{
    public static class DatabaseRecoveryService
    {
        private static readonly byte[] SqliteHeaderMagic = Encoding.ASCII.GetBytes("SQLite format 3\0");

        private static string GetAppDataDir()
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var folder = Path.Combine(appData, "TamasLounge");
            if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);
            return folder;
        }

        public static string GetBackupsDir()
        {
            var backupsDir = Path.Combine(GetAppDataDir(), "backups");
            if (!Directory.Exists(backupsDir)) Directory.CreateDirectory(backupsDir);
            return backupsDir;
        }

        public static void CleanupStaleTempBackups()
        {
            try
            {
                var backupsDir = GetBackupsDir();
                foreach (var tempFile in Directory.GetFiles(backupsDir, "temp_*.db*"))
                {
                    try { File.Delete(tempFile); } catch { }
                }
            }
            catch { }
        }

        public static bool VerifyDatabaseIntegrity(string dbPath)
        {
            if (!File.Exists(dbPath)) return false;

            try
            {
                if (new FileInfo(dbPath).Length == 0) return false;

                using var conn = new SqliteConnection(
                    RestaurantDbContext.BuildConnectionString(dbPath, pooling: false, mode: SqliteOpenMode.ReadOnly, defaultTimeout: 15));
                conn.Open();
                using (var busyCmd = conn.CreateCommand())
                {
                    busyCmd.CommandText = "PRAGMA busy_timeout = 10000;";
                    busyCmd.ExecuteNonQuery();
                }
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "PRAGMA quick_check;";
                var result = cmd.ExecuteScalar()?.ToString();
                conn.Close();
                return string.Equals(result, "ok", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Distinguishes actual SQLite structural corruption from transient file locks (SQLITE_BUSY/SQLITE_LOCKED)
        /// so a busy live database is never falsely quarantined.
        /// </summary>
        private static bool IsDatabaseDefinitelyCorrupt(string dbPath, out string reason)
        {
            reason = string.Empty;
            if (!File.Exists(dbPath)) return false;

            try
            {
                var fi = new FileInfo(dbPath);
                if (fi.Length == 0)
                {
                    reason = "Database file is 0 bytes.";
                    return true;
                }

                // Quick header magic verification using permissive sharing
                if (fi.Length >= 16)
                {
                    try
                    {
                        using var fs = new FileStream(dbPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                        var header = new byte[16];
                        int read = fs.Read(header, 0, 16);
                        if (read == 16 && !header.AsSpan().SequenceEqual(SqliteHeaderMagic))
                        {
                            reason = "Invalid SQLite file header magic bytes.";
                            return true;
                        }
                    }
                    catch (IOException)
                    {
                        // Locked externally; fall through to SQLite check rather than declaring corrupt
                    }
                }

                using var conn = new SqliteConnection(
                    RestaurantDbContext.BuildConnectionString(dbPath, pooling: false, mode: SqliteOpenMode.ReadWrite, defaultTimeout: 15));
                conn.Open();
                using (var busyCmd = conn.CreateCommand())
                {
                    busyCmd.CommandText = "PRAGMA busy_timeout = 10000;";
                    busyCmd.ExecuteNonQuery();
                }
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "PRAGMA quick_check;";
                var result = cmd.ExecuteScalar()?.ToString();
                conn.Close();

                if (string.Equals(result, "ok", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                reason = $"PRAGMA quick_check failed: {result ?? "null"}";
                return true;
            }
            catch (SqliteException sqEx)
            {
                // SQLITE_CORRUPT (11) or SQLITE_NOTADB (26) indicate actual file corruption
                if (sqEx.SqliteErrorCode == 11 || sqEx.SqliteErrorCode == 26)
                {
                    reason = $"SQLite error {sqEx.SqliteErrorCode}: {sqEx.Message}";
                    return true;
                }

                // SQLITE_BUSY (5), SQLITE_LOCKED (6), etc. are transient lock contention, NOT corruption
                return false;
            }
            catch
            {
                return false;
            }
        }

        public static bool AutoRecoverIfCorrupted(string dbPath, out string recoveryMessage)
        {
            recoveryMessage = "Database is healthy.";
            if (!File.Exists(dbPath)) return false; // Handled by default copy logic

            // 1. Only quarantine if SQLite itself reports structural corruption (never on transient busy lock)
            if (!IsDatabaseDefinitelyCorrupt(dbPath, out var corruptReason))
            {
                return false;
            }

            // Database is corrupted! Initiate disaster recovery
            var timeStamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            var quarantinePath = $"{dbPath}.corrupted_{timeStamp}";

            try
            {
                // Force-release SQLite file locks and quarantine corrupted file
                SqliteConnection.ClearAllPools();
                File.Move(dbPath, quarantinePath);

                // Also move any orphaned WAL / SHM files
                if (File.Exists($"{dbPath}-wal"))
                {
                    try { File.Move($"{dbPath}-wal", $"{quarantinePath}-wal"); } catch { }
                }
                if (File.Exists($"{dbPath}-shm"))
                {
                    try { File.Move($"{dbPath}-shm", $"{quarantinePath}-shm"); } catch { }
                }
            }
            catch (Exception ex)
            {
                recoveryMessage = $"Failed to quarantine corrupted database ({corruptReason}): {ex.Message}";
                return true;
            }

            // 2. Search for latest healthy automatic backup
            var backupsDir = GetBackupsDir();
            var backupFiles = Directory.GetFiles(backupsDir, "restaurant_backup_*.db")
                .OrderByDescending(f => f)
                .ToList();

            foreach (var bFile in backupFiles)
            {
                if (VerifyDatabaseIntegrity(bFile))
                {
                    try
                    {
                        File.Copy(bFile, dbPath, true);
                        recoveryMessage = $"Database corruption detected ({corruptReason}) and resolved! Automatically restored from backup: {Path.GetFileName(bFile)} (Corrupted state saved to {Path.GetFileName(quarantinePath)}).";
                        LogRecoveryEvent(recoveryMessage);
                        return true;
                    }
                    catch { }
                }
            }

            // 3. Fallback: Restore from default installation database
            var baseDir = AppDomain.CurrentDomain.BaseDirectory;
            var defaultDb = Path.Combine(baseDir, "default_restaurant.db");
            if (!File.Exists(defaultDb))
            {
                defaultDb = Path.Combine(Directory.GetCurrentDirectory(), "default_restaurant.db");
            }

            if (File.Exists(defaultDb))
            {
                try
                {
                    File.Copy(defaultDb, dbPath, true);
                    recoveryMessage = $"Database corruption detected ({corruptReason})! Restored default clean catalog and branding database. (Corrupted file saved to {Path.GetFileName(quarantinePath)}).";
                    LogRecoveryEvent(recoveryMessage);
                    return true;
                }
                catch (Exception ex)
                {
                    recoveryMessage = $"Critical error: Failed to restore default database: {ex.Message}";
                    return true;
                }
            }

            recoveryMessage = "Critical: Database is corrupt and no backup or default database could be found.";
            return true;
        }

        public static bool CreateAutomaticDailyBackup(string dbPath)
        {
            CleanupStaleTempBackups();
            if (!File.Exists(dbPath)) return false;

            try
            {
                if (new FileInfo(dbPath).Length == 0) return false;

                var backupsDir = GetBackupsDir();
                var todayTag = DateTime.Now.ToString("yyyyMMdd");
                var backupFileName = $"restaurant_backup_{todayTag}.db";
                var backupPath = Path.Combine(backupsDir, backupFileName);

                // If today's backup already exists and was modified within the last 4 hours, skip redundant writes
                if (File.Exists(backupPath) && (DateTime.Now - File.GetLastWriteTime(backupPath)).TotalHours < 4)
                {
                    return true;
                }

                var tempBackup = Path.Combine(backupsDir, $"temp_{Guid.NewGuid():N}.db");
                try
                {
                    // Use SQLite Online Backup API with Pooling=False so handles close deterministically
                    // and WAL frames are included without locking or corrupting live connections.
                    using (var sourceConn = new SqliteConnection(
                        RestaurantDbContext.BuildConnectionString(dbPath, pooling: false, mode: SqliteOpenMode.ReadWrite, defaultTimeout: 15)))
                    using (var destConn = new SqliteConnection(
                        RestaurantDbContext.BuildConnectionString(tempBackup, pooling: false, mode: SqliteOpenMode.ReadWriteCreate, defaultTimeout: 15)))
                    {
                        sourceConn.Open();
                        destConn.Open();
                        using (var busyCmd = sourceConn.CreateCommand())
                        {
                            busyCmd.CommandText = "PRAGMA busy_timeout = 10000;";
                            busyCmd.ExecuteNonQuery();
                        }
                        sourceConn.BackupDatabase(destConn);
                    }

                    if (File.Exists(tempBackup) && VerifyDatabaseIntegrity(tempBackup))
                    {
                        File.Move(tempBackup, backupPath, overwrite: true);
                    }
                    else
                    {
                        return false;
                    }
                }
                finally
                {
                    try { if (File.Exists(tempBackup)) File.Delete(tempBackup); } catch { }
                    try { if (File.Exists($"{tempBackup}-wal")) File.Delete($"{tempBackup}-wal"); } catch { }
                    try { if (File.Exists($"{tempBackup}-shm")) File.Delete($"{tempBackup}-shm"); } catch { }
                }

                // Prune backups older than 14 days
                PruneOldBackups(backupsDir, maxBackupsToKeep: 14);
                return true;
            }
            catch (Exception ex)
            {
                LogRecoveryEvent($"Automatic daily backup failed cleanly without risking live copy: {ex.Message}");
                return false;
            }
        }

        public static bool CreateManualBackup(string dbPath, string destinationPath, out string error)
        {
            error = string.Empty;
            if (!File.Exists(dbPath))
            {
                error = "Database file does not exist.";
                return false;
            }

            var tempDest = $"{destinationPath}.tmp_{Guid.NewGuid():N}";
            try
            {
                using (var sourceConn = new SqliteConnection(
                    RestaurantDbContext.BuildConnectionString(dbPath, pooling: false, mode: SqliteOpenMode.ReadWrite, defaultTimeout: 15)))
                using (var destConn = new SqliteConnection(
                    RestaurantDbContext.BuildConnectionString(tempDest, pooling: false, mode: SqliteOpenMode.ReadWriteCreate, defaultTimeout: 15)))
                {
                    sourceConn.Open();
                    destConn.Open();
                    using (var busyCmd = sourceConn.CreateCommand())
                    {
                        busyCmd.CommandText = "PRAGMA busy_timeout = 10000;";
                        busyCmd.ExecuteNonQuery();
                    }
                    sourceConn.BackupDatabase(destConn);
                }

                if (!File.Exists(tempDest) || !VerifyDatabaseIntegrity(tempDest))
                {
                    error = "Backup verification failed: generated snapshot did not pass integrity check.";
                    return false;
                }

                File.Move(tempDest, destinationPath, overwrite: true);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
            finally
            {
                try { if (File.Exists(tempDest)) File.Delete(tempDest); } catch { }
                try { if (File.Exists($"{tempDest}-wal")) File.Delete($"{tempDest}-wal"); } catch { }
                try { if (File.Exists($"{tempDest}-shm")) File.Delete($"{tempDest}-shm"); } catch { }
            }
        }

        public static bool RestoreFromManualBackup(string backupSourcePath, string dbPath, out string error)
        {
            error = string.Empty;
            if (!File.Exists(backupSourcePath))
            {
                error = "Backup file not found.";
                return false;
            }

            if (!VerifyDatabaseIntegrity(backupSourcePath))
            {
                error = "The selected backup file is corrupt or not a valid SQLite database.";
                return false;
            }

            try
            {
                RestaurantDbContext.CheckpointAndCloseAll(dbPath);

                // Take safety copy of existing database first
                if (File.Exists(dbPath))
                {
                    var safetyBackup = Path.Combine(GetBackupsDir(), $"pre_restore_safety_{DateTime.Now:yyyyMMdd_HHmmss}.db");
                    File.Copy(dbPath, safetyBackup, true);
                }

                File.Copy(backupSourcePath, dbPath, true);

                // Clean up any old wal/shm files
                if (File.Exists($"{dbPath}-wal")) try { File.Delete($"{dbPath}-wal"); } catch { }
                if (File.Exists($"{dbPath}-shm")) try { File.Delete($"{dbPath}-shm"); } catch { }

                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private static void PruneOldBackups(string backupsDir, int maxBackupsToKeep)
        {
            try
            {
                var files = Directory.GetFiles(backupsDir, "restaurant_backup_*.db")
                    .OrderByDescending(f => f)
                    .Skip(maxBackupsToKeep)
                    .ToList();

                foreach (var f in files)
                {
                    try { File.Delete(f); } catch { }
                }
            }
            catch { }
        }

        private static void LogRecoveryEvent(string message)
        {
            try
            {
                var logFile = Path.Combine(GetAppDataDir(), "recovery_log.txt");
                File.AppendAllText(logFile, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}");
            }
            catch { }
        }
    }
}
