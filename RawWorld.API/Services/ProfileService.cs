namespace RawWorld.API.Services;

using Microsoft.EntityFrameworkCore;
using RawWorld.API.Data;
using RawWorld.API.DTOs;

public interface IProfileService
{
    Task<ProfileDto?> GetAsync(int userId);

    /// <summary>Writes the display fields only; see the implementation for why.</summary>
    Task<bool> UpdateAsync(int userId, UpdateProfileDto dto);
}

public class ProfileService(AppDbContext db) : IProfileService
{
    public async Task<ProfileDto?> GetAsync(int userId)
    {
        var user = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.Id, u.FullName, u.Email, u.PhoneNumber, u.Role, u.CreatedAt })
            .FirstOrDefaultAsync();
        if (user == null) return null;

        var orders = db.Orders.Where(o => o.UserId == userId);
        var orderCount = await orders.CountAsync();

        // Nullable cast keeps SUM over an empty set out of the "sequence contains no
        // elements" path -- SQL returns NULL, not 0.
        var totalSpent = await orders
            .Where(o => o.Status != "Cancelled")
            .SumAsync(o => (decimal?)o.TotalAmount) ?? 0;

        return new ProfileDto(user.Id, user.FullName, user.Email, user.PhoneNumber,
            user.Role, user.CreatedAt, orderCount, totalSpent);
    }

    public async Task<bool> UpdateAsync(int userId, UpdateProfileDto dto)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user == null) return false;

        // Deliberately only these two. Email is the login identity (changing it here
        // would be an unverified account takeover) and Role is the authorisation
        // level, so neither belongs on a self-service endpoint. Passwords rotate
        // through api/auth/change-password, which re-checks the current one.
        user.FullName = dto.FullName;
        user.PhoneNumber = dto.PhoneNumber;

        await db.SaveChangesAsync();
        return true;
    }
}
