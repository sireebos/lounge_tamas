using System;
using System.IO;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RestaurantManager.Models;

namespace RestaurantManager.Data
{
    public class RestaurantDbContext : DbContext
    {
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
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var folder = Path.Combine(appData, "TamasLounge");
            if (!Directory.Exists(folder))
            {
                Directory.CreateDirectory(folder);
            }
            DbPath = Path.Combine(folder, "restaurant.db");
            EnsureDefaultDatabaseCopied(DbPath);
        }

        public RestaurantDbContext(DbContextOptions<RestaurantDbContext> options)
            : base(options)
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var folder = Path.Combine(appData, "TamasLounge");
            if (!Directory.Exists(folder))
            {
                Directory.CreateDirectory(folder);
            }
            DbPath = Path.Combine(folder, "restaurant.db");
            EnsureDefaultDatabaseCopied(DbPath);
        }

        private static void EnsureDefaultDatabaseCopied(string targetDbPath)
        {
            try
            {
                if (File.Exists(targetDbPath) && !Services.DatabaseRecoveryService.VerifyDatabaseIntegrity(targetDbPath))
                {
                    Services.DatabaseRecoveryService.AutoRecoverIfCorrupted(targetDbPath, out _);
                }

                if (!File.Exists(targetDbPath) || new FileInfo(targetDbPath).Length == 0)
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
                        if (File.Exists(src) && new FileInfo(src).Length > 0 && Services.DatabaseRecoveryService.VerifyDatabaseIntegrity(src))
                        {
                            var targetDir = Path.GetDirectoryName(targetDbPath);
                            if (!string.IsNullOrEmpty(targetDir) && !Directory.Exists(targetDir))
                            {
                                Directory.CreateDirectory(targetDir);
                            }
                            File.Copy(src, targetDbPath, true);
                            break;
                        }
                    }
                }
            }
            catch { }
        }

        protected override void OnConfiguring(DbContextOptionsBuilder options)
        {
            if (!options.IsConfigured)
            {
                options.UseSqlite($"Data Source={DbPath}");
            }
        }

        public void EnableWalMode()
        {
            try
            {
                using var conn = new SqliteConnection($"Data Source={DbPath}");
                conn.Open();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "PRAGMA journal_mode=WAL; PRAGMA synchronous=NORMAL; PRAGMA foreign_keys=ON;";
                cmd.ExecuteNonQuery();
                conn.Close();
            }
            catch
            {
                // Ignore if in-memory or already configured
            }
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Configure relationships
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
