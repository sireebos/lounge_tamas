using System;
using System.IO;
using System.Linq;
using Microsoft.Data.Sqlite;

namespace RestaurantManager.Services
{
    public static class DatabaseRecoveryService
    {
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

        public static bool VerifyDatabaseIntegrity(string dbPath)
        {
            if (!File.Exists(dbPath) || new FileInfo(dbPath).Length == 0) return false;

            try
            {
                using var conn = new SqliteConnection($"Data Source={dbPath};Mode=ReadOnly;");
                conn.Open();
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

        public static bool AutoRecoverIfCorrupted(string dbPath, out string recoveryMessage)
        {
            recoveryMessage = "Database is healthy.";
            if (!File.Exists(dbPath)) return false; // Handled by default copy logic

            // 1. Check if database is intact
            if (VerifyDatabaseIntegrity(dbPath))
            {
                return false; // No corruption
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
                recoveryMessage = $"Failed to quarantine corrupted database: {ex.Message}";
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
                        recoveryMessage = $"Database corruption detected and resolved! Automatically restored from backup: {Path.GetFileName(bFile)} (Corrupted state saved to {Path.GetFileName(quarantinePath)}).";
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
                    recoveryMessage = $"Database corruption detected! Restored default clean catalog and branding database. (Corrupted file saved to {Path.GetFileName(quarantinePath)}).";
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
            if (!File.Exists(dbPath) || new FileInfo(dbPath).Length == 0) return false;

            try
            {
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
                    // Use SQLite Online Vacuum into backup destination (atomic & non-blocking)
                    using (var conn = new SqliteConnection($"Data Source={dbPath};"))
                    {
                        conn.Open();
                        using var cmd = conn.CreateCommand();
                        cmd.CommandText = $"VACUUM INTO '{tempBackup.Replace("'", "''")}';";
                        cmd.ExecuteNonQuery();
                        conn.Close();
                    }

                    if (File.Exists(tempBackup) && VerifyDatabaseIntegrity(tempBackup))
                    {
                        File.Copy(tempBackup, backupPath, true);
                    }
                }
                finally
                {
                    try { if (File.Exists(tempBackup)) File.Delete(tempBackup); } catch { }
                }

                // Prune backups older than 14 days
                PruneOldBackups(backupsDir, maxBackupsToKeep: 14);
                return true;
            }
            catch
            {
                // Fallback to safe file copy if VACUUM INTO fails
                try
                {
                    var backupsDir = GetBackupsDir();
                    var todayTag = DateTime.Now.ToString("yyyyMMdd");
                    var backupPath = Path.Combine(backupsDir, $"restaurant_backup_{todayTag}.db");
                    File.Copy(dbPath, backupPath, true);
                    return true;
                }
                catch
                {
                    return false;
                }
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

            try
            {
                if (File.Exists(destinationPath)) File.Delete(destinationPath);

                using (var conn = new SqliteConnection($"Data Source={dbPath};"))
                {
                    conn.Open();
                    using var cmd = conn.CreateCommand();
                    cmd.CommandText = $"VACUUM INTO '{destinationPath.Replace("'", "''")}';";
                    cmd.ExecuteNonQuery();
                    conn.Close();
                }

                if (!File.Exists(destinationPath) || !VerifyDatabaseIntegrity(destinationPath))
                {
                    // Fallback copy
                    File.Copy(dbPath, destinationPath, true);
                }

                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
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
                SqliteConnection.ClearAllPools();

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
