namespace RawWorld.API.Services;

using Microsoft.EntityFrameworkCore;
using RawWorld.API.Data;
using RawWorld.API.DTOs;
using RawWorld.API.Models;

public interface IAddressService
{
    /// <summary>Upper bound on one customer's address book.</summary>
    const int MaxAddressesPerUser = 20;

    Task<List<AddressDto>> GetAllAsync(int userId);
    Task<AddressDto?> GetByIdAsync(int userId, int id);

    /// <summary>Returns null when the caller is already at <see cref="MaxAddressesPerUser"/>.</summary>
    Task<AddressDto?> CreateAsync(int userId, SaveAddressDto dto);

    Task<bool> UpdateAsync(int userId, int id, SaveAddressDto dto);
    Task<bool> DeleteAsync(int userId, int id);
    Task<bool> SetDefaultAsync(int userId, int id);
}

public class AddressService(AppDbContext db) : IAddressService
{
    public async Task<List<AddressDto>> GetAllAsync(int userId)
    {
        // SingleLine is computed in .NET, so the rows are materialised before mapping
        // rather than projected in SQL.
        var addresses = await OwnedBy(userId).AsNoTracking()
            .OrderByDescending(a => a.IsDefault)
            .ThenByDescending(a => a.CreatedAt)
            .ThenByDescending(a => a.Id)
            .ToListAsync();

        return [.. addresses.Select(ToDto)];
    }

    public async Task<AddressDto?> GetByIdAsync(int userId, int id)
    {
        var address = await OwnedBy(userId).AsNoTracking().FirstOrDefaultAsync(a => a.Id == id);
        return address == null ? null : ToDto(address);
    }

    public async Task<AddressDto?> CreateAsync(int userId, SaveAddressDto dto)
    {
        var existing = await OwnedBy(userId).ToListAsync();
        if (existing.Count >= IAddressService.MaxAddressesPerUser) return null;

        var address = new Address { UserId = userId };
        Apply(address, dto);

        // The very first address is the default whatever the client asked for: an
        // address book that has entries but no default has no sane checkout behaviour.
        address.IsDefault = dto.IsDefault || existing.Count == 0;

        if (address.IsDefault)
            foreach (var other in existing) other.IsDefault = false;

        db.Addresses.Add(address);

        // One SaveChanges covers the insert and the demotions, so no commit ever
        // exposes two defaults (or none) to a concurrent reader.
        await db.SaveChangesAsync();
        return ToDto(address);
    }

    public async Task<bool> UpdateAsync(int userId, int id, SaveAddressDto dto)
    {
        // Filtering on id AND UserId in one query means a row belonging to someone
        // else is simply "not found" -- its existence is never disclosed.
        var address = await OwnedBy(userId).FirstOrDefaultAsync(a => a.Id == id);
        if (address == null) return false;

        var wasDefault = address.IsDefault;
        Apply(address, dto);

        // The flag can only be turned on here. Clearing it on the current default
        // would leave the account with none, so demotion happens exclusively as the
        // side effect of promoting another address.
        address.IsDefault = dto.IsDefault || wasDefault;
        if (address.IsDefault) await ClearOtherDefaultsAsync(userId, id);

        await db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteAsync(int userId, int id)
    {
        var address = await OwnedBy(userId).FirstOrDefaultAsync(a => a.Id == id);
        if (address == null) return false;

        db.Addresses.Remove(address);

        if (address.IsDefault)
        {
            var promoted = await OwnedBy(userId)
                .Where(a => a.Id != id)
                .OrderByDescending(a => a.CreatedAt)
                .ThenByDescending(a => a.Id)
                .FirstOrDefaultAsync();
            if (promoted != null) promoted.IsDefault = true;
        }

        await db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> SetDefaultAsync(int userId, int id)
    {
        var address = await OwnedBy(userId).FirstOrDefaultAsync(a => a.Id == id);
        if (address == null) return false;

        address.IsDefault = true;
        await ClearOtherDefaultsAsync(userId, id);
        await db.SaveChangesAsync();
        return true;
    }

    private IQueryable<Address> OwnedBy(int userId) => db.Addresses.Where(a => a.UserId == userId);

    /// <summary>
    /// Stages the demotions on the change tracker instead of running ExecuteUpdate, so
    /// they flush with the caller's SaveChanges as one transaction.
    /// </summary>
    private async Task ClearOtherDefaultsAsync(int userId, int keepId)
    {
        var others = await OwnedBy(userId)
            .Where(a => a.Id != keepId && a.IsDefault)
            .ToListAsync();
        foreach (var other in others) other.IsDefault = false;
    }

    private static void Apply(Address address, SaveAddressDto dto)
    {
        address.Label = dto.Label;
        address.RecipientName = dto.RecipientName;
        address.Line1 = dto.Line1;
        address.Line2 = dto.Line2;
        address.City = dto.City;
        address.Postcode = dto.Postcode;
        address.Country = dto.Country;
        address.PhoneNumber = dto.PhoneNumber;
    }

    private static AddressDto ToDto(Address a) =>
        new(a.Id, a.Label, a.RecipientName, a.Line1, a.Line2, a.City, a.Postcode,
            a.Country, a.PhoneNumber, a.IsDefault, a.ToSingleLine());
}
