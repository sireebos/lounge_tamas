using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using RestaurantManager.Data;
using RestaurantManager.Models;

namespace RestaurantManager.Services
{
    public class InventoryReconciliationService
    {
        private readonly IDbContextFactory<RestaurantDbContext> _dbFactory;

        public InventoryReconciliationService(IDbContextFactory<RestaurantDbContext> dbFactory)
        {
            _dbFactory = dbFactory;
        }

        // Run automatically when completing an order
        public async Task DeductStockOnOrderCompleteAsync(Order order)
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            foreach (var item in order.Items)
            {
                if (item.InventoryItemId.HasValue)
                {
                    var inventory = await db.InventoryItems.FindAsync(item.InventoryItemId.Value);
                    if (inventory != null)
                    {
                        if (inventory.Quantity < item.Quantity)
                        {
                            throw new InvalidOperationException($"Insufficient stock for '{inventory.Name}'. Available in stock: {inventory.Quantity}, Requested: {item.Quantity}");
                        }

                        inventory.Quantity -= item.Quantity;
                        inventory.UpdatedAt = DateTime.Now;

                        db.InventoryLogs.Add(new InventoryLog
                        {
                            ItemId = inventory.Id,
                            QuantityChange = -item.Quantity,
                            Reason = $"Sold in Order #{order.OrderNumber} by Waiter: {order.WaiterName} (Table: {order.TableNumber})",
                            CreatedAt = DateTime.Now
                        });
                    }
                }
            }
            await db.SaveChangesAsync();
        }

        // Record Intake or Wastage
        public async Task RecordStockAdjustmentAsync(int inventoryItemId, int quantityChange, string reason)
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var item = await db.InventoryItems.FindAsync(inventoryItemId);
            if (item == null) throw new ArgumentException("Item not found");

            if (item.Quantity + quantityChange < 0)
            {
                throw new InvalidOperationException($"Cannot adjust below 0. Current stock: {item.Quantity}, Requested change: {quantityChange}");
            }

            item.Quantity += quantityChange;
            item.UpdatedAt = DateTime.Now;

            db.InventoryLogs.Add(new InventoryLog
            {
                ItemId = item.Id,
                QuantityChange = quantityChange,
                Reason = reason,
                CreatedAt = DateTime.Now
            });

            await db.SaveChangesAsync();
        }

        // Generate Daily Stock Balance Sheet (Opening, Sold Today, Wastage, Intake, Remaining for Tomorrow)
        public async Task<List<DailyStockSnapshot>> GenerateDailyStockReportAsync(DateTime date)
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var targetDate = date.Date;

            // Historical Date Lookup: If saved snapshot exists for a past business date, load it directly
            if (targetDate < DateTime.Today)
            {
                var existingSnapshots = await db.DailyStockSnapshots
                    .AsNoTracking()
                    .Where(s => s.Date.Date == targetDate)
                    .OrderBy(s => s.ItemName)
                    .ToListAsync();

                if (existingSnapshots.Any())
                {
                    return existingSnapshots;
                }
            }

            var items = await db.InventoryItems.AsNoTracking().OrderBy(i => i.Name).ToListAsync();
            var startOfDay = targetDate;
            var endOfDay = startOfDay.AddDays(1).AddTicks(-1);

            // Fetch completed order items for the target date
            var salesItems = await db.OrderItems
                .AsNoTracking()
                .Include(oi => oi.Order)
                .Where(oi => oi.Order != null &&
                             oi.Order.CreatedAt >= startOfDay &&
                             oi.Order.CreatedAt <= endOfDay &&
                             oi.Order.Status == "completed")
                .ToListAsync();

            // Fetch adjustment logs for today (Restock intake or wastage)
            var logsToday = await db.InventoryLogs
                .AsNoTracking()
                .Where(l => l.CreatedAt >= startOfDay && l.CreatedAt <= endOfDay)
                .ToListAsync();

            var report = new List<DailyStockSnapshot>();

            foreach (var item in items)
            {
                var totalSoldToday = salesItems
                    .Where(s => s.InventoryItemId == item.Id)
                    .Sum(s => s.Quantity);

                var actualRevenue = salesItems
                    .Where(s => s.InventoryItemId == item.Id)
                    .Sum(s => s.Price * s.Quantity);

                // Intake: positive logs not from order cancellations
                var addedStock = logsToday
                    .Where(l => l.ItemId == item.Id && l.QuantityChange > 0)
                    .Sum(l => l.QuantityChange);

                // Wastage/Damage: negative logs that are NOT sold in orders
                var wastageOrDamage = Math.Abs(logsToday
                    .Where(l => l.ItemId == item.Id && l.QuantityChange < 0 && (l.Reason == null || !l.Reason.StartsWith("Sold in Order")))
                    .Sum(l => l.QuantityChange));

                // Reconstruct opening stock: Current stock + Sold + Wastage - Added
                var closingStock = item.Quantity;
                var openingStock = closingStock + totalSoldToday + wastageOrDamage - addedStock;
                if (openingStock < 0) openingStock = 0;

                report.Add(new DailyStockSnapshot
                {
                    Date = date,
                    InventoryItemId = item.Id,
                    ItemName = item.Name,
                    OpeningStock = openingStock,
                    AddedStock = addedStock,
                    QuantitySold = totalSoldToday,
                    WastageOrDamage = wastageOrDamage,
                    ClosingStock = closingStock, // Ready as Opening Stock for next day
                    UnitPrice = item.SellingPrice,
                    ActualRevenue = actualRevenue,
                    RecordedAt = DateTime.Now
                });
            }

            return report;
        }

        // Save Snapshot to database
        public async Task SaveDailyStockSnapshotAsync(DateTime date)
        {
            var snapshots = await GenerateDailyStockReportAsync(date);
            await using var db = await _dbFactory.CreateDbContextAsync();
            await using var tx = await db.Database.BeginTransactionAsync();
            try
            {
                // Remove existing snapshot for this day if any
                var existing = await db.DailyStockSnapshots
                    .Where(s => s.Date.Date == date.Date)
                    .ToListAsync();

                if (existing.Any())
                {
                    db.DailyStockSnapshots.RemoveRange(existing);
                }

                db.DailyStockSnapshots.AddRange(snapshots);
                await db.SaveChangesAsync();
                await tx.CommitAsync();
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }
    }
}
