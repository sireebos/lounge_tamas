using System;
using System.Data.Common;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using RestaurantManager.Models;

namespace RestaurantManager.Data
{
    /// <summary>
    /// Enforces SQLite WAL mode, busy timeout, and foreign keys on every opened EF Core connection
    /// so concurrent async reads/writes never throw immediate SQLITE_BUSY errors.
    /// </summary>
    public sealed class SqlitePragmaInterceptor : DbConnectionInterceptor
    {
        public static readonly SqlitePragmaInterceptor Instance = new();

        private SqlitePragmaInterceptor() { }

        public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
        {
            ApplyPragmas(connection);
            base.ConnectionOpened(connection, eventData);
        }

        public override async Task ConnectionOpenedAsync(
            DbConnection connection,
            ConnectionEndEventData eventData,
            CancellationToken cancellationToken = default)
        {
            await ApplyPragmasAsync(connection, cancellationToken).ConfigureAwait(false);
            await base.ConnectionOpenedAsync(connection, eventData, cancellationToken).ConfigureAwait(false);
        }

        private static string BuildPragmaSql(DbConnection connection)
        {
            var connStr = connection.ConnectionString ?? string.Empty;
            bool isReadOnly = connStr.Contains("Mode=ReadOnly", StringComparison.OrdinalIgnoreCase);
            bool isMemory = connStr.Contains(":memory:", StringComparison.OrdinalIgnoreCase);
            return (isReadOnly || isMemory)
                ? "PRAGMA busy_timeout = 15000; PRAGMA foreign_keys = ON;"
                : "PRAGMA busy_timeout = 15000; PRAGMA journal_mode = WAL; PRAGMA synchronous = NORMAL; PRAGMA foreign_keys = ON;";
        }

        private static void ApplyPragmas(DbConnection connection)
        {
            try
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = BuildPragmaSql(connection);
                cmd.ExecuteNonQuery();
            }
            catch
            {
                // Ignore if provider does not support PRAGMA statements
            }
        }

        private static async Task ApplyPragmasAsync(DbConnection connection, CancellationToken cancellationToken)
        {
            try
            {
                await using var cmd = connection.CreateCommand();
                cmd.CommandText = BuildPragmaSql(connection);
                await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                // Ignore if provider does not support PRAGMA statements
            }
        }
    }

    public class RestaurantDbContext : DbContext
    {
        private static readonly object _bootstrapLock = new();
        private static bool _bootstrapped;

        public DbSet<User> Users => Set<User>();
        public DbSet<Waiter> Waiters => Set<Waiter>();
        public DbSet<Order> Orders => Set<Order>();
        public DbSet<OrderItem> OrderItems => Set<OrderItem>();
        public DbSet<MenuItem> MenuItems => Set<MenuItem>();
        public DbSet<InventoryItem> InventoryItems => Set<InventoryItem>();
        public DbSet<InventoryLog> InventoryLogs => Set<InventoryLog>();
        public DbSet<DailyStockSnapshot> DailyStockSnapshots => Set<DailyStockSnapshot>();
        public DbSet<Category> Categories => Set<Category>();
        public DbSet<SubCategory> SubCategories => Set<SubCategory>();
        public DbSet<Department> Departments => Set<Department>();
        public DbSet<UserDepartment> UserDepartments => Set<UserDepartment>();
        public DbSet<CategoryDepartment> CategoryDepartments => Set<CategoryDepartment>();
        public DbSet<BrandingSettings> BrandingSettings => Set<BrandingSettings>();
        public DbSet<SyncLog> SyncLogs => Set<SyncLog>();

        public string DbPath { get; }

        public RestaurantDbContext()
        {
            DbPath = GetDefaultDbPath();
        }

        public RestaurantDbContext(DbContextOptions<RestaurantDbContext> options)
            : base(options)
        {
            DbPath = ResolveDbPathFromOptions(options) ?? GetDefaultDbPath();
        }

        public static string GetDefaultDbPath()
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var folder = Path.Combine(appData, "TamasLounge");
            if (!Directory.Exists(folder))
            {
                Directory.CreateDirectory(folder);
            }
            return Path.Combine(folder, "restaurant.db");
        }

        public static string BuildConnectionString(
            string dbPath,
            bool pooling = true,
            SqliteOpenMode mode = SqliteOpenMode.ReadWriteCreate,
            int defaultTimeout = 30)
        {
            var builder = new SqliteConnectionStringBuilder
            {
                DataSource = dbPath,
                Mode = mode,
                Cache = SqliteCacheMode.Shared,
                DefaultTimeout = defaultTimeout,
                Pooling = pooling
            };
            return builder.ToString();
        }

        public static void ConfigureSqliteOptions(DbContextOptionsBuilder options, string? customDbPath = null)
        {
            if (!options.IsConfigured)
            {
                var path = string.IsNullOrWhiteSpace(customDbPath) ? GetDefaultDbPath() : customDbPath;
                options.UseSqlite(BuildConnectionString(path));
            }
            options.AddInterceptors(SqlitePragmaInterceptor.Instance);
        }

        private static string? ResolveDbPathFromOptions(DbContextOptions options)
        {
            try
            {
                var relExt = options.Extensions.OfType<RelationalOptionsExtension>().FirstOrDefault();
                if (relExt?.ConnectionString != null)
                {
                    var csb = new SqliteConnectionStringBuilder(relExt.ConnectionString);
                    if (!string.IsNullOrWhiteSpace(csb.DataSource))
                        return csb.DataSource;
                }
            }
            catch
            {
                // Fall back to default path
            }
            return null;
        }

        /// <summary>
        /// Ensures the default seed database is copied once if no user database exists yet.
        /// Does not run destructive checks or touch files on every query/context instantiation.
        /// </summary>
        public static void EnsureDefaultDatabaseBootstrap(string? targetDbPath = null)
        {
            lock (_bootstrapLock)
            {
                var path = string.IsNullOrWhiteSpace(targetDbPath) ? GetDefaultDbPath() : targetDbPath;
                if (_bootstrapped && File.Exists(path) && new FileInfo(path).Length > 0)
                    return;

                try
                {
                    var targetDir = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(targetDir) && !Directory.Exists(targetDir))
                    {
                        Directory.CreateDirectory(targetDir);
                    }

                    if (!File.Exists(path) || new FileInfo(path).Length == 0)
                    {
                        var baseDir = AppDomain.CurrentDomain.BaseDirectory;
                        var candidates = new[]
                        {
                            Path.Combine(baseDir, "default_restaurant.db"),
                            Path.Combine(baseDir, "restaurant.db"),
                            Path.Combine(Directory.GetCurrentDirectory(), "default_restaurant.db")
                        };

                        foreach (var src in candidates)
                        {
                            if (File.Exists(src) && new FileInfo(src).Length > 0 &&
                                Services.DatabaseRecoveryService.VerifyDatabaseIntegrity(src))
                            {
                                File.Copy(src, path, true);
                                break;
                            }
                        }
                    }

                    _bootstrapped = true;
                }
                catch
                {
                    // Handled safely during startup recovery/EnsureCreated
                }
            }
        }

        protected override void OnConfiguring(DbContextOptionsBuilder options)
        {
            ConfigureSqliteOptions(options, DbPath);
        }

        public void EnableWalMode()
        {
            try
            {
                using var conn = new SqliteConnection(BuildConnectionString(DbPath, pooling: false, defaultTimeout: 15));
                conn.Open();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "PRAGMA busy_timeout=15000; PRAGMA journal_mode=WAL; PRAGMA synchronous=NORMAL; PRAGMA foreign_keys=ON;";
                cmd.ExecuteNonQuery();
                conn.Close();
            }
            catch
            {
                // Ignore if in-memory or already configured
            }
        }

        /// <summary>
        /// Flushes WAL changes cleanly into the main database file and releases all pooled SQLite handles.
        /// </summary>
        public static void CheckpointAndCloseAll(string? dbPath = null)
        {
            try
            {
                var path = string.IsNullOrWhiteSpace(dbPath) ? GetDefaultDbPath() : dbPath;
                SqliteConnection.ClearAllPools();
                if (File.Exists(path))
                {
                    using var conn = new SqliteConnection(BuildConnectionString(path, pooling: false, defaultTimeout: 10));
                    conn.Open();
                    using var cmd = conn.CreateCommand();
                    cmd.CommandText = "PRAGMA busy_timeout=5000; PRAGMA wal_checkpoint(TRUNCATE);";
                    cmd.ExecuteNonQuery();
                    conn.Close();
                }
            }
            catch
            {
                // Ignore errors on shutdown
            }
            finally
            {
                try { SqliteConnection.ClearAllPools(); } catch { }
            }
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Configure relationships
            modelBuilder.Entity<Order>()
                .HasOne(o => o.User)
                .WithMany()
                .HasForeignKey(o => o.UserId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<Order>()
                .HasOne(o => o.Waiter)
                .WithMany()
                .HasForeignKey(o => o.WaiterId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<Order>()
                .HasMany(o => o.Items)
                .WithOne(oi => oi.Order)
                .HasForeignKey(oi => oi.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<OrderItem>()
                .HasOne(oi => oi.InventoryItem)
                .WithMany()
                .HasForeignKey(oi => oi.InventoryItemId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<OrderItem>()
                .Ignore(oi => oi.MenuItem);

            modelBuilder.Entity<InventoryItem>()
                .HasOne(i => i.CategoryNav)
                .WithMany()
                .HasForeignKey(i => i.CategoryId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<MenuItem>()
                .HasOne(m => m.CategoryNav)
                .WithMany()
                .HasForeignKey(m => m.CategoryId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<MenuItem>()
                .HasOne(m => m.InventoryItem)
                .WithMany()
                .HasForeignKey(m => m.InventoryItemId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<InventoryLog>()
                .HasOne(l => l.Item)
                .WithMany()
                .HasForeignKey(l => l.ItemId)
                .OnDelete(DeleteBehavior.Cascade);

            // Indexes for fast waiter daily reporting & order lookup
            modelBuilder.Entity<Order>()
                .HasIndex(o => o.OrderNumber)
                .IsUnique();

            modelBuilder.Entity<Order>()
                .HasIndex(o => o.CreatedAt);

            modelBuilder.Entity<Order>()
                .HasIndex(o => o.WaiterId);

            modelBuilder.Entity<Order>()
                .HasIndex(o => o.Status);

            modelBuilder.Entity<User>()
                .HasIndex(u => u.Email)
                .IsUnique();

            modelBuilder.Entity<OrderItem>()
                .HasIndex(oi => oi.OrderId);

            modelBuilder.Entity<OrderItem>()
                .HasIndex(oi => oi.InventoryItemId);

            modelBuilder.Entity<DailyStockSnapshot>()
                .HasIndex(s => s.Date);

            modelBuilder.Entity<DailyStockSnapshot>()
                .HasIndex(s => s.InventoryItemId);

            modelBuilder.Entity<InventoryLog>()
                .HasIndex(l => l.CreatedAt);

            modelBuilder.Entity<UserDepartment>()
                .HasOne(ud => ud.User)
                .WithMany(u => u.UserDepartments)
                .HasForeignKey(ud => ud.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<UserDepartment>()
                .HasOne(ud => ud.Department)
                .WithMany(d => d.UserDepartments)
                .HasForeignKey(ud => ud.DepartmentId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<UserDepartment>()
                .HasIndex(ud => new { ud.UserId, ud.DepartmentId })
                .IsUnique();

            modelBuilder.Entity<CategoryDepartment>()
                .HasOne(cd => cd.Category)
                .WithMany(c => c.CategoryDepartments)
                .HasForeignKey(cd => cd.CategoryId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<CategoryDepartment>()
                .HasOne(cd => cd.Department)
                .WithMany()
                .HasForeignKey(cd => cd.DepartmentId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<CategoryDepartment>()
                .HasIndex(cd => new { cd.CategoryId, cd.DepartmentId })
                .IsUnique();

            modelBuilder.Entity<SubCategory>()
                .HasOne(sc => sc.Category)
                .WithMany(c => c.SubCategories)
                .HasForeignKey(sc => sc.CategoryId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
