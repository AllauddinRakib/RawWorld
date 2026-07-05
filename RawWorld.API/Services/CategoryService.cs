namespace RawWorld.API.Services;

using Microsoft.EntityFrameworkCore;
using RawWorld.API.Data;
using RawWorld.API.DTOs;
using RawWorld.API.Models;

public interface ICategoryService
{
    Task<List<CategoryDto>> GetAllAsync();
    Task<CategoryDto> CreateAsync(CreateCategoryDto dto);
    Task<bool> UpdateAsync(int id, CreateCategoryDto dto);
    Task<bool> DeleteAsync(int id);
}

public class CategoryService(AppDbContext db) : ICategoryService
{
    public async Task<List<CategoryDto>> GetAllAsync() =>
        await db.Categories
            .Select(c => new CategoryDto(c.Id, c.Name, db.Products.Count(p => p.CategoryId == c.Id && p.IsActive)))
            .ToListAsync();

    public async Task<CategoryDto> CreateAsync(CreateCategoryDto dto)
    {
        var c = new Category { Name = dto.Name };
        db.Categories.Add(c);
        await db.SaveChangesAsync();
        return new CategoryDto(c.Id, c.Name, 0);
    }

    public async Task<bool> UpdateAsync(int id, CreateCategoryDto dto)
    {
        var c = await db.Categories.FindAsync(id);
        if (c == null) return false;
        c.Name = dto.Name;
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteAsync(int id)
    {
        var c = await db.Categories.FindAsync(id);
        if (c == null) return false;
        await db.Products.Where(p => p.CategoryId == id)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.CategoryId, (int?)null));
        db.Categories.Remove(c);
        await db.SaveChangesAsync();
        return true;
    }
}
