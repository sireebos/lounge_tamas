
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Linq;
using RestaurantManager.Models;
using RestaurantManager.Data;
using RestaurantManager.Services.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace RestaurantManager.Services;

public interface ISyncService
{
    Task<bool> SyncDataAsync();
    Task<bool> IsOnlineAsync();
    Task<(int Pending, DateTime? LastSync)> GetSyncStatusAsync();
}

public class SyncService : ISyncService
{
    private readonly HttpClient _httpClient;
    private readonly IDbContextFactory<RestaurantDbContext> _dbFactory;
    private readonly ILoggerService? _logger;
    private readonly string _apiBaseUrl = "http://localhost:8000/api";

    public SyncService(IDbContextFactory<RestaurantDbContext> dbFactory, ILoggerService? logger = null)
    {
        _dbFactory = dbFactory;
        _logger = logger;
        _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
    }

    public async Task<bool> IsOnlineAsync()
    {
        try
        {
            var response = await _httpClient.GetAsync($"{_apiBaseUrl}/health");
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    public async Task<(int Pending, DateTime? LastSync)> GetSyncStatusAsync()
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        var pending = await db.SyncLogs.CountAsync(s => !s.IsSynced);
        var lastSync = await db.SyncLogs
            .Where(s => s.IsSynced)
            .OrderByDescending(s => s.CreatedAt)
            .Select(s => s.CreatedAt)
            .FirstOrDefaultAsync();

        return (pending, lastSync);
    }

    public async Task<bool> SyncDataAsync()
    {
        try
        {
            if (!await IsOnlineAsync())
            {
                _logger?.LogDebug("Offline - skipping sync");
                return false;
            }

            await using var db = await _dbFactory.CreateDbContextAsync();
            // Get pending changes
            var pendingChanges = await db.SyncLogs
                .Where(s => !s.IsSynced)
                .ToListAsync();

            if (pendingChanges.Count == 0)
            {
                _logger?.LogDebug("No changes to sync");
                await FetchLatestDataAsync(db);
                return true;
            }

            // Send changes to server
            var syncPayload = new
            {
                changes = pendingChanges.Select(c => new
                {
                    entity_type = c.EntityType,
                    entity_id = c.EntityId,
                    action = c.Action,
                    data = c.Data
                })
            };

            var json = JsonSerializer.Serialize(syncPayload);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync($"{_apiBaseUrl}/sync", content);

            if (response.IsSuccessStatusCode)
            {
                // Mark as synced
                foreach (var change in pendingChanges)
                {
                    change.IsSynced = true;
                }
                await db.SaveChangesAsync();

                _logger?.LogInformation("Synced {ChangeCount} changes", pendingChanges.Count);

                // Fetch latest data
                await FetchLatestDataAsync(db);

                return true;
            }

            return false;
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Sync error occurred");
            return false;
        }
    }

    private async Task FetchLatestDataAsync(RestaurantDbContext db)
    {
        try
        {
            // Fetch orders
            await FetchAndUpdateAsync("orders",
                async (data) =>
                {
                    var orders = JsonSerializer.Deserialize<List<Order>>(data);
                    if (orders != null)
                    {
                        foreach (var order in orders)
                        {
                            var existing = await db.Orders.FindAsync(order.Id);
                            if (existing == null)
                            {
                                db.Orders.Add(order);
                            }
                            else
                            {
                                db.Entry(existing).CurrentValues.SetValues(order);
                            }
                        }
                        await db.SaveChangesAsync();
                    }
                });

            // Fetch inventory
            await FetchAndUpdateAsync("inventory",
                async (data) =>
                {
                    var items = JsonSerializer.Deserialize<List<InventoryItem>>(data);
                    if (items != null)
                    {
                        foreach (var item in items)
                        {
                            var existing = await db.InventoryItems.FindAsync(item.Id);
                            if (existing == null)
                            {
                                db.InventoryItems.Add(item);
                            }
                            else
                            {
                                db.Entry(existing).CurrentValues.SetValues(item);
                            }
                        }
                        await db.SaveChangesAsync();
                    }
                });

            // Fetch menu items
            await FetchAndUpdateAsync("menu-items",
                async (data) =>
                {
                    var items = JsonSerializer.Deserialize<List<MenuItem>>(data);
                    if (items != null)
                    {
                        foreach (var item in items)
                        {
                            var existing = await db.MenuItems.FindAsync(item.Id);
                            if (existing == null)
                            {
                                db.MenuItems.Add(item);
                            }
                            else
                            {
                                db.Entry(existing).CurrentValues.SetValues(item);
                            }
                        }
                        await db.SaveChangesAsync();
                    }
                });
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Failed to fetch latest data from server");
        }
    }

    private async Task FetchAndUpdateAsync(string endpoint, Func<string, Task> updateAction)
    {
        try
        {
            var response = await _httpClient.GetAsync($"{_apiBaseUrl}/{endpoint}");
            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(content);
                // Try to extract a "data" property, or use the root
                string dataArray;
                if (doc.RootElement.TryGetProperty("data", out var dataProp))
                    dataArray = dataProp.GetRawText();
                else
                    dataArray = content;
                await updateAction(dataArray);
            }
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Failed to fetch {Endpoint}", endpoint);
        }
    }
}
