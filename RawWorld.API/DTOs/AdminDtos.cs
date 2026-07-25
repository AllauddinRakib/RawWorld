namespace RawWorld.API.DTOs;

public record TopProductDto(int ProductId, string Name, int UnitsSold, decimal Revenue);
public record LowStockProductDto(int Id, string Name, int Stock);

public record AdminDashboardDto(decimal TotalRevenue, int TotalOrders,
                                Dictionary<string, int> OrdersByStatus,
                                List<TopProductDto> TopProducts,
                                List<LowStockProductDto> LowStockProducts);
