namespace RawWorld.API.Services;

using Microsoft.EntityFrameworkCore;
using RawWorld.API.Data;
using RawWorld.API.DTOs;

public interface IAdminAnalyticsService
{
    Task<AdminDashboardDto> GetDashboardAsync();
}

public class AdminAnalyticsService(AppDbContext db) : IAdminAnalyticsService
{
    private const int LowStockThreshold = 10;

    public async Task<AdminDashboardDto> GetDashboardAsync()
    {
        var revenueOrders = db.Orders.Where(o => o.Status != "Cancelled");

        var totalRevenue = await revenueOrders.SumAsync(o => (decimal?)o.TotalAmount) ?? 0;
        var totalOrders = await db.Orders.CountAsync();

        var ordersByStatus = await db.Orders
            .GroupBy(o => o.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Status, g => g.Count);

        // EF Core can't translate a GroupBy with multiple aggregates over a joined
        // navigation into one SQL query; pull the (already-filtered) rows back and
        // group in memory instead. Order volumes at this scale make that cheap.
        var soldItemRows = await db.OrderItems
            .Where(i => i.Order!.Status != "Cancelled")
            .Select(i => new { i.ProductId, ProductName = i.Product!.Name, i.Quantity, i.UnitPrice })
            .ToListAsync();

        var topProducts = soldItemRows
            .GroupBy(i => new { i.ProductId, i.ProductName })
            .Select(g => new TopProductDto(g.Key.ProductId, g.Key.ProductName,
                g.Sum(i => i.Quantity), g.Sum(i => i.Quantity * i.UnitPrice)))
            .OrderByDescending(p => p.UnitsSold)
            .Take(5)
            .ToList();

        var lowStock = await db.Products
            .Where(p => p.IsActive && p.StockQuantity < LowStockThreshold)
            .OrderBy(p => p.StockQuantity)
            .Select(p => new LowStockProductDto(p.Id, p.Name, p.StockQuantity))
            .Take(10)
            .ToListAsync();

        return new AdminDashboardDto(totalRevenue, totalOrders, ordersByStatus, topProducts, lowStock);
    }
}
