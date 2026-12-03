using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RestaurantManager.Data;
using RestaurantManager.Services;

namespace RestaurantManager.Services.Infrastructure;

/// <summary>
/// Centralized dependency injection configuration
/// </summary>
public static class DependencyInjectionSetup
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        // Thread-safe DbContext factory + transient context for startup/migrations
        services.AddDbContextFactory<RestaurantDbContext>(options =>
            RestaurantDbContext.ConfigureSqliteOptions(options));
        services.AddTransient<RestaurantDbContext>(sp =>
            sp.GetRequiredService<IDbContextFactory<RestaurantDbContext>>().CreateDbContext());

        // Data services (stateless per-operation DbContext via IDbContextFactory)
        services.AddSingleton<IOrderService, OrderService>();
        services.AddSingleton<IInventoryService, InventoryService>();
        services.AddSingleton<IUserService, UserService>();
        services.AddSingleton<ISyncService, SyncService>();
        services.AddSingleton<IBrandingService, BrandingService>();
        services.AddSingleton<ICategoryService, CategoryService>();
        services.AddSingleton<IDepartmentService, DepartmentService>();
        services.AddSingleton<ICategoryDepartmentService, CategoryDepartmentService>();
        services.AddSingleton<ISubCategoryService, SubCategoryService>();
        services.AddSingleton<IMenuItemService, MenuItemService>();
        services.AddSingleton<IWaiterService, WaiterService>();
        services.AddSingleton<InventoryReconciliationService>();

        // Infrastructure services
        services.AddSingleton<ILoggerService, LoggerService>();
        services.AddSingleton<IUpdateService, UpdateService>();
        services.AddScoped<IValidationService, ValidationService>();
        services.AddScoped<INotificationService, NotificationService>();

        return services;
    }

    public static IServiceProvider BuildServiceProvider()
    {
        var services = new ServiceCollection();
        services.AddApplicationServices();
        return services.BuildServiceProvider();
    }
}
