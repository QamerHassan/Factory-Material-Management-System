using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.MasterData;
using FactoryMms.Application.Exceptions;
using FactoryMms.Application.Interfaces;
using FactoryMms.Domain.Entities;
using FactoryMms.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FactoryMms.Infrastructure.Services;

// ==========================================
// Category Service
// ==========================================
public class CategoryService : ICategoryService
{
    private readonly AppDbContext _dbContext;
    private readonly IAuditLogService _auditLogService;

    public CategoryService(AppDbContext dbContext, IAuditLogService auditLogService)
    {
        _dbContext = dbContext;
        _auditLogService = auditLogService;
    }

    public async Task<PagedResult<CategoryDto>> GetAllAsync(PaginationParams pagination)
    {
        var query = _dbContext.MaterialCategories.AsNoTracking().AsQueryable();

        if (pagination.IsActive.HasValue)
        {
            query = query.Where(c => c.IsActive == pagination.IsActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(pagination.Search))
        {
            var search = pagination.Search.Trim().ToLower();
            query = query.Where(c => c.Name.ToLower().Contains(search) || (c.Description != null && c.Description.ToLower().Contains(search)));
        }

        var totalCount = await query.CountAsync();

        // Sorting
        query = (pagination.SortBy?.ToLower()) switch
        {
            "name" => pagination.SortDescending ? query.OrderByDescending(c => c.Name) : query.OrderBy(c => c.Name),
            "isactive" => pagination.SortDescending ? query.OrderByDescending(c => c.IsActive) : query.OrderBy(c => c.IsActive),
            _ => pagination.SortDescending ? query.OrderByDescending(c => c.CreatedAt) : query.OrderBy(c => c.CreatedAt)
        };

        var items = await query
            .Skip((pagination.Page - 1) * pagination.PageSize)
            .Take(pagination.PageSize)
            .Select(c => new CategoryDto
            {
                Id = c.Id,
                Name = c.Name,
                Description = c.Description,
                IsActive = c.IsActive,
                CreatedAt = c.CreatedAt
            })
            .ToListAsync();

        return new PagedResult<CategoryDto>(items, totalCount, pagination.Page, pagination.PageSize);
    }

    public async Task<CategoryDto> GetByIdAsync(Guid id)
    {
        var category = await _dbContext.MaterialCategories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id);
        if (category == null)
        {
            throw new NotFoundException($"Category with ID '{id}' was not found.");
        }

        return new CategoryDto
        {
            Id = category.Id,
            Name = category.Name,
            Description = category.Description,
            IsActive = category.IsActive,
            CreatedAt = category.CreatedAt
        };
    }

    public async Task<CategoryDto> CreateAsync(CreateCategoryDto dto, Guid? userId = null, string? ipAddress = null)
    {
        var normalizedName = dto.Name.Trim();
        var exists = await _dbContext.MaterialCategories.AnyAsync(c => c.Name.ToLower() == normalizedName.ToLower());
        if (exists)
        {
            throw new ConflictException($"A category with name '{normalizedName}' already exists.");
        }

        var entity = new MaterialCategory
        {
            Id = Guid.NewGuid(),
            Name = normalizedName,
            Description = dto.Description?.Trim(),
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.MaterialCategories.Add(entity);
        await _dbContext.SaveChangesAsync();

        await _auditLogService.LogAsync(
            action: "CREATE",
            entityName: "MaterialCategory",
            entityId: entity.Id,
            oldValues: null,
            newValues: new { entity.Id, entity.Name, entity.Description, entity.IsActive, entity.CreatedAt },
            userId: userId,
            ipAddress: ipAddress
        );

        return new CategoryDto
        {
            Id = entity.Id,
            Name = entity.Name,
            Description = entity.Description,
            IsActive = entity.IsActive,
            CreatedAt = entity.CreatedAt
        };
    }

    public async Task<CategoryDto> UpdateAsync(Guid id, UpdateCategoryDto dto, Guid? userId = null, string? ipAddress = null)
    {
        var entity = await _dbContext.MaterialCategories.FirstOrDefaultAsync(c => c.Id == id);
        if (entity == null)
        {
            throw new NotFoundException($"Category with ID '{id}' was not found.");
        }

        var normalizedName = dto.Name.Trim();
        var duplicate = await _dbContext.MaterialCategories.AnyAsync(c => c.Id != id && c.Name.ToLower() == normalizedName.ToLower());
        if (duplicate)
        {
            throw new ConflictException($"A category with name '{normalizedName}' already exists.");
        }

        var oldValues = new { entity.Id, entity.Name, entity.Description, entity.IsActive };

        entity.Name = normalizedName;
        entity.Description = dto.Description?.Trim();

        await _dbContext.SaveChangesAsync();

        await _auditLogService.LogAsync(
            action: "UPDATE",
            entityName: "MaterialCategory",
            entityId: entity.Id,
            oldValues: oldValues,
            newValues: new { entity.Id, entity.Name, entity.Description, entity.IsActive },
            userId: userId,
            ipAddress: ipAddress
        );

        return new CategoryDto
        {
            Id = entity.Id,
            Name = entity.Name,
            Description = entity.Description,
            IsActive = entity.IsActive,
            CreatedAt = entity.CreatedAt
        };
    }

    public async Task<CategoryDto> UpdateStatusAsync(Guid id, bool isActive, Guid? userId = null, string? ipAddress = null)
    {
        var entity = await _dbContext.MaterialCategories.FirstOrDefaultAsync(c => c.Id == id);
        if (entity == null)
        {
            throw new NotFoundException($"Category with ID '{id}' was not found.");
        }

        var oldValues = new { entity.Id, entity.Name, entity.IsActive };
        entity.IsActive = isActive;
        await _dbContext.SaveChangesAsync();

        await _auditLogService.LogAsync(
            action: "STATUS_CHANGE",
            entityName: "MaterialCategory",
            entityId: entity.Id,
            oldValues: oldValues,
            newValues: new { entity.Id, entity.Name, entity.IsActive },
            userId: userId,
            ipAddress: ipAddress
        );

        return new CategoryDto
        {
            Id = entity.Id,
            Name = entity.Name,
            Description = entity.Description,
            IsActive = entity.IsActive,
            CreatedAt = entity.CreatedAt
        };
    }
}

// ==========================================
// Unit Service
// ==========================================
public class UnitService : IUnitService
{
    private readonly AppDbContext _dbContext;
    private readonly IAuditLogService _auditLogService;

    public UnitService(AppDbContext dbContext, IAuditLogService auditLogService)
    {
        _dbContext = dbContext;
        _auditLogService = auditLogService;
    }

    public async Task<PagedResult<UnitDto>> GetAllAsync(PaginationParams pagination)
    {
        var query = _dbContext.Units.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(pagination.Search))
        {
            var search = pagination.Search.Trim().ToLower();
            query = query.Where(u => u.Name.ToLower().Contains(search) || u.Abbreviation.ToLower().Contains(search));
        }

        var totalCount = await query.CountAsync();

        query = (pagination.SortBy?.ToLower()) switch
        {
            "name" => pagination.SortDescending ? query.OrderByDescending(u => u.Name) : query.OrderBy(u => u.Name),
            "abbreviation" => pagination.SortDescending ? query.OrderByDescending(u => u.Abbreviation) : query.OrderBy(u => u.Abbreviation),
            _ => pagination.SortDescending ? query.OrderByDescending(u => u.CreatedAt) : query.OrderBy(u => u.CreatedAt)
        };

        var items = await query
            .Skip((pagination.Page - 1) * pagination.PageSize)
            .Take(pagination.PageSize)
            .Select(u => new UnitDto
            {
                Id = u.Id,
                Name = u.Name,
                Abbreviation = u.Abbreviation,
                CreatedAt = u.CreatedAt
            })
            .ToListAsync();

        return new PagedResult<UnitDto>(items, totalCount, pagination.Page, pagination.PageSize);
    }

    public async Task<UnitDto> GetByIdAsync(Guid id)
    {
        var unit = await _dbContext.Units.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id);
        if (unit == null)
        {
            throw new NotFoundException($"Unit with ID '{id}' was not found.");
        }

        return new UnitDto
        {
            Id = unit.Id,
            Name = unit.Name,
            Abbreviation = unit.Abbreviation,
            CreatedAt = unit.CreatedAt
        };
    }

    public async Task<UnitDto> CreateAsync(CreateUnitDto dto, Guid? userId = null, string? ipAddress = null)
    {
        var normalizedName = dto.Name.Trim();
        var normalizedAbbr = dto.Abbreviation.Trim().ToUpperInvariant();

        if (await _dbContext.Units.AnyAsync(u => u.Name.ToLower() == normalizedName.ToLower()))
        {
            throw new ConflictException($"A unit with name '{normalizedName}' already exists.");
        }

        if (await _dbContext.Units.AnyAsync(u => u.Abbreviation.ToLower() == normalizedAbbr.ToLower()))
        {
            throw new ConflictException($"A unit with abbreviation '{normalizedAbbr}' already exists.");
        }

        var entity = new Unit
        {
            Id = Guid.NewGuid(),
            Name = normalizedName,
            Abbreviation = normalizedAbbr,
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.Units.Add(entity);
        await _dbContext.SaveChangesAsync();

        await _auditLogService.LogAsync(
            action: "CREATE",
            entityName: "Unit",
            entityId: entity.Id,
            oldValues: null,
            newValues: new { entity.Id, entity.Name, entity.Abbreviation, entity.CreatedAt },
            userId: userId,
            ipAddress: ipAddress
        );

        return new UnitDto
        {
            Id = entity.Id,
            Name = entity.Name,
            Abbreviation = entity.Abbreviation,
            CreatedAt = entity.CreatedAt
        };
    }

    public async Task<UnitDto> UpdateAsync(Guid id, UpdateUnitDto dto, Guid? userId = null, string? ipAddress = null)
    {
        var entity = await _dbContext.Units.FirstOrDefaultAsync(u => u.Id == id);
        if (entity == null)
        {
            throw new NotFoundException($"Unit with ID '{id}' was not found.");
        }

        var normalizedName = dto.Name.Trim();
        var normalizedAbbr = dto.Abbreviation.Trim().ToUpperInvariant();

        if (await _dbContext.Units.AnyAsync(u => u.Id != id && u.Name.ToLower() == normalizedName.ToLower()))
        {
            throw new ConflictException($"A unit with name '{normalizedName}' already exists.");
        }

        if (await _dbContext.Units.AnyAsync(u => u.Id != id && u.Abbreviation.ToLower() == normalizedAbbr.ToLower()))
        {
            throw new ConflictException($"A unit with abbreviation '{normalizedAbbr}' already exists.");
        }

        var oldValues = new { entity.Id, entity.Name, entity.Abbreviation };

        entity.Name = normalizedName;
        entity.Abbreviation = normalizedAbbr;

        await _dbContext.SaveChangesAsync();

        await _auditLogService.LogAsync(
            action: "UPDATE",
            entityName: "Unit",
            entityId: entity.Id,
            oldValues: oldValues,
            newValues: new { entity.Id, entity.Name, entity.Abbreviation },
            userId: userId,
            ipAddress: ipAddress
        );

        return new UnitDto
        {
            Id = entity.Id,
            Name = entity.Name,
            Abbreviation = entity.Abbreviation,
            CreatedAt = entity.CreatedAt
        };
    }
}

// ==========================================
// Material Service
// ==========================================
public class MaterialService : IMaterialService
{
    private readonly AppDbContext _dbContext;
    private readonly IAuditLogService _auditLogService;

    public MaterialService(AppDbContext dbContext, IAuditLogService auditLogService)
    {
        _dbContext = dbContext;
        _auditLogService = auditLogService;
    }

    public async Task<PagedResult<MaterialDto>> GetAllAsync(MaterialFilterParams filter)
    {
        var query = _dbContext.Materials
            .Include(m => m.Category)
            .Include(m => m.Unit)
            .Include(m => m.InventoryStock)
            .AsNoTracking()
            .AsQueryable();

        if (filter.IsActive.HasValue)
        {
            query = query.Where(m => m.IsActive == filter.IsActive.Value);
        }

        if (filter.CategoryId.HasValue)
        {
            query = query.Where(m => m.CategoryId == filter.CategoryId.Value);
        }

        if (filter.LowStock == true)
        {
            query = query.Where(m => (m.InventoryStock != null ? m.InventoryStock.Quantity : 0m) < m.MinimumStock);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var search = filter.Search.Trim().ToLower();
            query = query.Where(m =>
                m.MaterialCode.ToLower().Contains(search) ||
                m.Name.ToLower().Contains(search) ||
                (m.Description != null && m.Description.ToLower().Contains(search)));
        }

        var totalCount = await query.CountAsync();

        query = (filter.SortBy?.ToLower()) switch
        {
            "materialcode" => filter.SortDescending ? query.OrderByDescending(m => m.MaterialCode) : query.OrderBy(m => m.MaterialCode),
            "name" => filter.SortDescending ? query.OrderByDescending(m => m.Name) : query.OrderBy(m => m.Name),
            "minimumstock" => filter.SortDescending ? query.OrderByDescending(m => m.MinimumStock) : query.OrderBy(m => m.MinimumStock),
            "currentstock" => filter.SortDescending ? query.OrderByDescending(m => m.InventoryStock != null ? m.InventoryStock.Quantity : 0m) : query.OrderBy(m => m.InventoryStock != null ? m.InventoryStock.Quantity : 0m),
            "isactive" => filter.SortDescending ? query.OrderByDescending(m => m.IsActive) : query.OrderBy(m => m.IsActive),
            _ => filter.SortDescending ? query.OrderByDescending(m => m.CreatedAt) : query.OrderBy(m => m.CreatedAt)
        };

        var items = await query
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(m => new MaterialDto
            {
                Id = m.Id,
                MaterialCode = m.MaterialCode,
                Name = m.Name,
                Description = m.Description,
                CategoryId = m.CategoryId,
                CategoryName = m.Category.Name,
                UnitId = m.UnitId,
                UnitName = m.Unit.Name,
                UnitAbbreviation = m.Unit.Abbreviation,
                MinimumStock = m.MinimumStock,
                MaximumStock = m.MaximumStock,
                CurrentStock = m.InventoryStock != null ? m.InventoryStock.Quantity : 0m,
                IsActive = m.IsActive,
                CreatedAt = m.CreatedAt,
                UpdatedAt = m.UpdatedAt
            })
            .ToListAsync();

        return new PagedResult<MaterialDto>(items, totalCount, filter.Page, filter.PageSize);
    }

    public async Task<MaterialDto> GetByIdAsync(Guid id)
    {
        var m = await _dbContext.Materials
            .Include(x => x.Category)
            .Include(x => x.Unit)
            .Include(x => x.InventoryStock)
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id);

        if (m == null)
        {
            throw new NotFoundException($"Material with ID '{id}' was not found.");
        }

        return new MaterialDto
        {
            Id = m.Id,
            MaterialCode = m.MaterialCode,
            Name = m.Name,
            Description = m.Description,
            CategoryId = m.CategoryId,
            CategoryName = m.Category.Name,
            UnitId = m.UnitId,
            UnitName = m.Unit.Name,
            UnitAbbreviation = m.Unit.Abbreviation,
            MinimumStock = m.MinimumStock,
            MaximumStock = m.MaximumStock,
            CurrentStock = m.InventoryStock != null ? m.InventoryStock.Quantity : 0m,
            IsActive = m.IsActive,
            CreatedAt = m.CreatedAt,
            UpdatedAt = m.UpdatedAt
        };
    }

    public async Task<MaterialDto> CreateAsync(CreateMaterialDto dto, Guid? userId = null, string? ipAddress = null)
    {
        var normalizedCode = dto.MaterialCode.Trim().ToUpperInvariant();
        if (await _dbContext.Materials.AnyAsync(m => m.MaterialCode.ToLower() == normalizedCode.ToLower()))
        {
            throw new ConflictException($"A material with code '{normalizedCode}' already exists.");
        }

        var category = await _dbContext.MaterialCategories.FirstOrDefaultAsync(c => c.Id == dto.CategoryId);
        if (category == null)
        {
            throw new NotFoundException($"Category with ID '{dto.CategoryId}' does not exist.");
        }
        if (!category.IsActive)
        {
            throw new ConflictException("Referenced category is inactive and cannot be assigned to new materials.");
        }

        var unit = await _dbContext.Units.FirstOrDefaultAsync(u => u.Id == dto.UnitId);
        if (unit == null)
        {
            throw new NotFoundException($"Unit with ID '{dto.UnitId}' does not exist.");
        }

        var material = new Material
        {
            Id = Guid.NewGuid(),
            MaterialCode = normalizedCode,
            Name = dto.Name.Trim(),
            Description = dto.Description?.Trim(),
            CategoryId = dto.CategoryId,
            UnitId = dto.UnitId,
            MinimumStock = dto.MinimumStock,
            MaximumStock = dto.MaximumStock,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        var initialStock = new InventoryStock
        {
            Id = Guid.NewGuid(),
            MaterialId = material.Id,
            Quantity = 0m,
            UpdatedAt = DateTime.UtcNow
        };

        _dbContext.Materials.Add(material);
        _dbContext.InventoryStocks.Add(initialStock);

        await _dbContext.SaveChangesAsync();

        await _auditLogService.LogAsync(
            action: "CREATE",
            entityName: "Material",
            entityId: material.Id,
            oldValues: null,
            newValues: new
            {
                material.Id,
                material.MaterialCode,
                material.Name,
                material.CategoryId,
                material.UnitId,
                material.MinimumStock,
                material.MaximumStock,
                InitialStock = 0m
            },
            userId: userId,
            ipAddress: ipAddress
        );

        return new MaterialDto
        {
            Id = material.Id,
            MaterialCode = material.MaterialCode,
            Name = material.Name,
            Description = material.Description,
            CategoryId = material.CategoryId,
            CategoryName = category.Name,
            UnitId = material.UnitId,
            UnitName = unit.Name,
            UnitAbbreviation = unit.Abbreviation,
            MinimumStock = material.MinimumStock,
            MaximumStock = material.MaximumStock,
            CurrentStock = 0m,
            IsActive = material.IsActive,
            CreatedAt = material.CreatedAt,
            UpdatedAt = material.UpdatedAt
        };
    }

    public async Task<MaterialDto> UpdateAsync(Guid id, UpdateMaterialDto dto, Guid? userId = null, string? ipAddress = null)
    {
        var material = await _dbContext.Materials
            .Include(m => m.InventoryStock)
            .FirstOrDefaultAsync(m => m.Id == id);

        if (material == null)
        {
            throw new NotFoundException($"Material with ID '{id}' was not found.");
        }

        var category = await _dbContext.MaterialCategories.FirstOrDefaultAsync(c => c.Id == dto.CategoryId);
        if (category == null)
        {
            throw new NotFoundException($"Category with ID '{dto.CategoryId}' does not exist.");
        }
        if (!category.IsActive)
        {
            throw new ConflictException("Referenced category is inactive and cannot be assigned to materials.");
        }

        var unit = await _dbContext.Units.FirstOrDefaultAsync(u => u.Id == dto.UnitId);
        if (unit == null)
        {
            throw new NotFoundException($"Unit with ID '{dto.UnitId}' does not exist.");
        }

        // Referential safety: Changing UnitId is blocked if inventory transactions or request items exist
        if (dto.UnitId != material.UnitId)
        {
            var hasTransactions = await _dbContext.InventoryTransactions.AnyAsync(t => t.MaterialId == id);
            var hasRequestItems = await _dbContext.RequestItems.AnyAsync(r => r.MaterialId == id);
            if (hasTransactions || hasRequestItems)
            {
                throw new ConflictException("Cannot change unit of measure for material because inventory transactions or request items already exist.");
            }
        }

        var oldValues = new
        {
            material.Id,
            material.Name,
            material.Description,
            material.CategoryId,
            material.UnitId,
            material.MinimumStock,
            material.MaximumStock
        };

        material.Name = dto.Name.Trim();
        material.Description = dto.Description?.Trim();
        material.CategoryId = dto.CategoryId;
        material.UnitId = dto.UnitId;
        material.MinimumStock = dto.MinimumStock;
        material.MaximumStock = dto.MaximumStock;
        material.UpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync();

        await _auditLogService.LogAsync(
            action: "UPDATE",
            entityName: "Material",
            entityId: material.Id,
            oldValues: oldValues,
            newValues: new
            {
                material.Id,
                material.Name,
                material.Description,
                material.CategoryId,
                material.UnitId,
                material.MinimumStock,
                material.MaximumStock
            },
            userId: userId,
            ipAddress: ipAddress
        );

        return new MaterialDto
        {
            Id = material.Id,
            MaterialCode = material.MaterialCode,
            Name = material.Name,
            Description = material.Description,
            CategoryId = material.CategoryId,
            CategoryName = category.Name,
            UnitId = material.UnitId,
            UnitName = unit.Name,
            UnitAbbreviation = unit.Abbreviation,
            MinimumStock = material.MinimumStock,
            MaximumStock = material.MaximumStock,
            CurrentStock = material.InventoryStock != null ? material.InventoryStock.Quantity : 0m,
            IsActive = material.IsActive,
            CreatedAt = material.CreatedAt,
            UpdatedAt = material.UpdatedAt
        };
    }

    public async Task<MaterialDto> UpdateStatusAsync(Guid id, bool isActive, Guid? userId = null, string? ipAddress = null)
    {
        var material = await _dbContext.Materials
            .Include(m => m.Category)
            .Include(m => m.Unit)
            .Include(m => m.InventoryStock)
            .FirstOrDefaultAsync(m => m.Id == id);

        if (material == null)
        {
            throw new NotFoundException($"Material with ID '{id}' was not found.");
        }

        var oldValues = new { material.Id, material.MaterialCode, material.IsActive };

        material.IsActive = isActive;
        material.UpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync();

        await _auditLogService.LogAsync(
            action: "STATUS_CHANGE",
            entityName: "Material",
            entityId: material.Id,
            oldValues: oldValues,
            newValues: new { material.Id, material.MaterialCode, material.IsActive },
            userId: userId,
            ipAddress: ipAddress
        );

        return new MaterialDto
        {
            Id = material.Id,
            MaterialCode = material.MaterialCode,
            Name = material.Name,
            Description = material.Description,
            CategoryId = material.CategoryId,
            CategoryName = material.Category.Name,
            UnitId = material.UnitId,
            UnitName = material.Unit.Name,
            UnitAbbreviation = material.Unit.Abbreviation,
            MinimumStock = material.MinimumStock,
            MaximumStock = material.MaximumStock,
            CurrentStock = material.InventoryStock != null ? material.InventoryStock.Quantity : 0m,
            IsActive = material.IsActive,
            CreatedAt = material.CreatedAt,
            UpdatedAt = material.UpdatedAt
        };
    }
}

// ==========================================
// Supplier Service
// ==========================================
public class SupplierService : ISupplierService
{
    private readonly AppDbContext _dbContext;
    private readonly IAuditLogService _auditLogService;

    public SupplierService(AppDbContext dbContext, IAuditLogService auditLogService)
    {
        _dbContext = dbContext;
        _auditLogService = auditLogService;
    }

    public async Task<PagedResult<SupplierDto>> GetAllAsync(PaginationParams pagination)
    {
        var query = _dbContext.Suppliers.AsNoTracking().AsQueryable();

        if (pagination.IsActive.HasValue)
        {
            query = query.Where(s => s.IsActive == pagination.IsActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(pagination.Search))
        {
            var search = pagination.Search.Trim().ToLower();
            query = query.Where(s =>
                s.Name.ToLower().Contains(search) ||
                (s.ContactPerson != null && s.ContactPerson.ToLower().Contains(search)) ||
                (s.Email != null && s.Email.ToLower().Contains(search)) ||
                (s.Phone != null && s.Phone.ToLower().Contains(search)));
        }

        var totalCount = await query.CountAsync();

        query = (pagination.SortBy?.ToLower()) switch
        {
            "name" => pagination.SortDescending ? query.OrderByDescending(s => s.Name) : query.OrderBy(s => s.Name),
            "contactperson" => pagination.SortDescending ? query.OrderByDescending(s => s.ContactPerson) : query.OrderBy(s => s.ContactPerson),
            "isactive" => pagination.SortDescending ? query.OrderByDescending(s => s.IsActive) : query.OrderBy(s => s.IsActive),
            _ => pagination.SortDescending ? query.OrderByDescending(s => s.CreatedAt) : query.OrderBy(s => s.CreatedAt)
        };

        var items = await query
            .Skip((pagination.Page - 1) * pagination.PageSize)
            .Take(pagination.PageSize)
            .Select(s => new SupplierDto
            {
                Id = s.Id,
                Name = s.Name,
                ContactPerson = s.ContactPerson,
                Phone = s.Phone,
                Email = s.Email,
                Address = s.Address,
                IsActive = s.IsActive,
                CreatedAt = s.CreatedAt
            })
            .ToListAsync();

        return new PagedResult<SupplierDto>(items, totalCount, pagination.Page, pagination.PageSize);
    }

    public async Task<SupplierDto> GetByIdAsync(Guid id)
    {
        var s = await _dbContext.Suppliers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (s == null)
        {
            throw new NotFoundException($"Supplier with ID '{id}' was not found.");
        }

        return new SupplierDto
        {
            Id = s.Id,
            Name = s.Name,
            ContactPerson = s.ContactPerson,
            Phone = s.Phone,
            Email = s.Email,
            Address = s.Address,
            IsActive = s.IsActive,
            CreatedAt = s.CreatedAt
        };
    }

    public async Task<SupplierDto> CreateAsync(CreateSupplierDto dto, Guid? userId = null, string? ipAddress = null)
    {
        var normalizedName = dto.Name.Trim();
        if (await _dbContext.Suppliers.AnyAsync(s => s.Name.ToLower() == normalizedName.ToLower()))
        {
            throw new ConflictException($"A supplier with name '{normalizedName}' already exists.");
        }

        var entity = new Supplier
        {
            Id = Guid.NewGuid(),
            Name = normalizedName,
            ContactPerson = dto.ContactPerson?.Trim(),
            Phone = dto.Phone?.Trim(),
            Email = dto.Email?.Trim(),
            Address = dto.Address?.Trim(),
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.Suppliers.Add(entity);
        await _dbContext.SaveChangesAsync();

        await _auditLogService.LogAsync(
            action: "CREATE",
            entityName: "Supplier",
            entityId: entity.Id,
            oldValues: null,
            newValues: entity,
            userId: userId,
            ipAddress: ipAddress
        );

        return new SupplierDto
        {
            Id = entity.Id,
            Name = entity.Name,
            ContactPerson = entity.ContactPerson,
            Phone = entity.Phone,
            Email = entity.Email,
            Address = entity.Address,
            IsActive = entity.IsActive,
            CreatedAt = entity.CreatedAt
        };
    }

    public async Task<SupplierDto> UpdateAsync(Guid id, UpdateSupplierDto dto, Guid? userId = null, string? ipAddress = null)
    {
        var entity = await _dbContext.Suppliers.FirstOrDefaultAsync(s => s.Id == id);
        if (entity == null)
        {
            throw new NotFoundException($"Supplier with ID '{id}' was not found.");
        }

        var normalizedName = dto.Name.Trim();
        if (await _dbContext.Suppliers.AnyAsync(s => s.Id != id && s.Name.ToLower() == normalizedName.ToLower()))
        {
            throw new ConflictException($"A supplier with name '{normalizedName}' already exists.");
        }

        var oldValues = new { entity.Id, entity.Name, entity.ContactPerson, entity.Phone, entity.Email, entity.Address };

        entity.Name = normalizedName;
        entity.ContactPerson = dto.ContactPerson?.Trim();
        entity.Phone = dto.Phone?.Trim();
        entity.Email = dto.Email?.Trim();
        entity.Address = dto.Address?.Trim();

        await _dbContext.SaveChangesAsync();

        await _auditLogService.LogAsync(
            action: "UPDATE",
            entityName: "Supplier",
            entityId: entity.Id,
            oldValues: oldValues,
            newValues: entity,
            userId: userId,
            ipAddress: ipAddress
        );

        return new SupplierDto
        {
            Id = entity.Id,
            Name = entity.Name,
            ContactPerson = entity.ContactPerson,
            Phone = entity.Phone,
            Email = entity.Email,
            Address = entity.Address,
            IsActive = entity.IsActive,
            CreatedAt = entity.CreatedAt
        };
    }

    public async Task<SupplierDto> UpdateStatusAsync(Guid id, bool isActive, Guid? userId = null, string? ipAddress = null)
    {
        var entity = await _dbContext.Suppliers.FirstOrDefaultAsync(s => s.Id == id);
        if (entity == null)
        {
            throw new NotFoundException($"Supplier with ID '{id}' was not found.");
        }

        var oldValues = new { entity.Id, entity.Name, entity.IsActive };
        entity.IsActive = isActive;
        await _dbContext.SaveChangesAsync();

        await _auditLogService.LogAsync(
            action: "STATUS_CHANGE",
            entityName: "Supplier",
            entityId: entity.Id,
            oldValues: oldValues,
            newValues: new { entity.Id, entity.Name, entity.IsActive },
            userId: userId,
            ipAddress: ipAddress
        );

        return new SupplierDto
        {
            Id = entity.Id,
            Name = entity.Name,
            ContactPerson = entity.ContactPerson,
            Phone = entity.Phone,
            Email = entity.Email,
            Address = entity.Address,
            IsActive = entity.IsActive,
            CreatedAt = entity.CreatedAt
        };
    }
}

// ==========================================
// Vehicle Service
// ==========================================
public class VehicleService : IVehicleService
{
    private readonly AppDbContext _dbContext;
    private readonly IAuditLogService _auditLogService;

    public VehicleService(AppDbContext dbContext, IAuditLogService auditLogService)
    {
        _dbContext = dbContext;
        _auditLogService = auditLogService;
    }

    public async Task<PagedResult<VehicleDto>> GetAllAsync(PaginationParams pagination)
    {
        var query = _dbContext.Vehicles.AsNoTracking().AsQueryable();

        if (pagination.IsActive.HasValue)
        {
            query = query.Where(v => v.IsActive == pagination.IsActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(pagination.Search))
        {
            var search = pagination.Search.Trim().ToLower();
            query = query.Where(v =>
                v.VehicleNumber.ToLower().Contains(search) ||
                (v.VehicleType != null && v.VehicleType.ToLower().Contains(search)) ||
                (v.Description != null && v.Description.ToLower().Contains(search)));
        }

        var totalCount = await query.CountAsync();

        query = (pagination.SortBy?.ToLower()) switch
        {
            "vehiclenumber" => pagination.SortDescending ? query.OrderByDescending(v => v.VehicleNumber) : query.OrderBy(v => v.VehicleNumber),
            "vehicletype" => pagination.SortDescending ? query.OrderByDescending(v => v.VehicleType) : query.OrderBy(v => v.VehicleType),
            "isactive" => pagination.SortDescending ? query.OrderByDescending(v => v.IsActive) : query.OrderBy(v => v.IsActive),
            _ => pagination.SortDescending ? query.OrderByDescending(v => v.CreatedAt) : query.OrderBy(v => v.CreatedAt)
        };

        var items = await query
            .Skip((pagination.Page - 1) * pagination.PageSize)
            .Take(pagination.PageSize)
            .Select(v => new VehicleDto
            {
                Id = v.Id,
                VehicleNumber = v.VehicleNumber,
                VehicleType = v.VehicleType,
                Description = v.Description,
                IsActive = v.IsActive,
                CreatedAt = v.CreatedAt
            })
            .ToListAsync();

        return new PagedResult<VehicleDto>(items, totalCount, pagination.Page, pagination.PageSize);
    }

    public async Task<VehicleDto> GetByIdAsync(Guid id)
    {
        var v = await _dbContext.Vehicles.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (v == null)
        {
            throw new NotFoundException($"Vehicle with ID '{id}' was not found.");
        }

        return new VehicleDto
        {
            Id = v.Id,
            VehicleNumber = v.VehicleNumber,
            VehicleType = v.VehicleType,
            Description = v.Description,
            IsActive = v.IsActive,
            CreatedAt = v.CreatedAt
        };
    }

    public async Task<VehicleDto> CreateAsync(CreateVehicleDto dto, Guid? userId = null, string? ipAddress = null)
    {
        var normalizedNumber = dto.VehicleNumber.Trim().ToUpperInvariant();
        if (await _dbContext.Vehicles.AnyAsync(v => v.VehicleNumber.ToLower() == normalizedNumber.ToLower()))
        {
            throw new ConflictException($"A vehicle with number '{normalizedNumber}' already exists.");
        }

        var entity = new Vehicle
        {
            Id = Guid.NewGuid(),
            VehicleNumber = normalizedNumber,
            VehicleType = dto.VehicleType?.Trim(),
            Description = dto.Description?.Trim(),
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.Vehicles.Add(entity);
        await _dbContext.SaveChangesAsync();

        await _auditLogService.LogAsync(
            action: "CREATE",
            entityName: "Vehicle",
            entityId: entity.Id,
            oldValues: null,
            newValues: entity,
            userId: userId,
            ipAddress: ipAddress
        );

        return new VehicleDto
        {
            Id = entity.Id,
            VehicleNumber = entity.VehicleNumber,
            VehicleType = entity.VehicleType,
            Description = entity.Description,
            IsActive = entity.IsActive,
            CreatedAt = entity.CreatedAt
        };
    }

    public async Task<VehicleDto> UpdateAsync(Guid id, UpdateVehicleDto dto, Guid? userId = null, string? ipAddress = null)
    {
        var entity = await _dbContext.Vehicles.FirstOrDefaultAsync(v => v.Id == id);
        if (entity == null)
        {
            throw new NotFoundException($"Vehicle with ID '{id}' was not found.");
        }

        var normalizedNumber = dto.VehicleNumber.Trim().ToUpperInvariant();
        if (await _dbContext.Vehicles.AnyAsync(v => v.Id != id && v.VehicleNumber.ToLower() == normalizedNumber.ToLower()))
        {
            throw new ConflictException($"A vehicle with number '{normalizedNumber}' already exists.");
        }

        var oldValues = new { entity.Id, entity.VehicleNumber, entity.VehicleType, entity.Description };

        entity.VehicleNumber = normalizedNumber;
        entity.VehicleType = dto.VehicleType?.Trim();
        entity.Description = dto.Description?.Trim();

        await _dbContext.SaveChangesAsync();

        await _auditLogService.LogAsync(
            action: "UPDATE",
            entityName: "Vehicle",
            entityId: entity.Id,
            oldValues: oldValues,
            newValues: entity,
            userId: userId,
            ipAddress: ipAddress
        );

        return new VehicleDto
        {
            Id = entity.Id,
            VehicleNumber = entity.VehicleNumber,
            VehicleType = entity.VehicleType,
            Description = entity.Description,
            IsActive = entity.IsActive,
            CreatedAt = entity.CreatedAt
        };
    }

    public async Task<VehicleDto> UpdateStatusAsync(Guid id, bool isActive, Guid? userId = null, string? ipAddress = null)
    {
        var entity = await _dbContext.Vehicles.FirstOrDefaultAsync(v => v.Id == id);
        if (entity == null)
        {
            throw new NotFoundException($"Vehicle with ID '{id}' was not found.");
        }

        var oldValues = new { entity.Id, entity.VehicleNumber, entity.IsActive };
        entity.IsActive = isActive;
        await _dbContext.SaveChangesAsync();

        await _auditLogService.LogAsync(
            action: "STATUS_CHANGE",
            entityName: "Vehicle",
            entityId: entity.Id,
            oldValues: oldValues,
            newValues: new { entity.Id, entity.VehicleNumber, entity.IsActive },
            userId: userId,
            ipAddress: ipAddress
        );

        return new VehicleDto
        {
            Id = entity.Id,
            VehicleNumber = entity.VehicleNumber,
            VehicleType = entity.VehicleType,
            Description = entity.Description,
            IsActive = entity.IsActive,
            CreatedAt = entity.CreatedAt
        };
    }
}

// ==========================================
// Driver Service
// ==========================================
public class DriverService : IDriverService
{
    private readonly AppDbContext _dbContext;
    private readonly IAuditLogService _auditLogService;

    public DriverService(AppDbContext dbContext, IAuditLogService auditLogService)
    {
        _dbContext = dbContext;
        _auditLogService = auditLogService;
    }

    public async Task<PagedResult<DriverDto>> GetAllAsync(PaginationParams pagination)
    {
        var query = _dbContext.Drivers.AsNoTracking().AsQueryable();

        if (pagination.IsActive.HasValue)
        {
            query = query.Where(d => d.IsActive == pagination.IsActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(pagination.Search))
        {
            var search = pagination.Search.Trim().ToLower();
            query = query.Where(d =>
                d.Name.ToLower().Contains(search) ||
                (d.Phone != null && d.Phone.ToLower().Contains(search)) ||
                (d.LicenseNumber != null && d.LicenseNumber.ToLower().Contains(search)));
        }

        var totalCount = await query.CountAsync();

        query = (pagination.SortBy?.ToLower()) switch
        {
            "name" => pagination.SortDescending ? query.OrderByDescending(d => d.Name) : query.OrderBy(d => d.Name),
            "licensenumber" => pagination.SortDescending ? query.OrderByDescending(d => d.LicenseNumber) : query.OrderBy(d => d.LicenseNumber),
            "isactive" => pagination.SortDescending ? query.OrderByDescending(d => d.IsActive) : query.OrderBy(d => d.IsActive),
            _ => pagination.SortDescending ? query.OrderByDescending(d => d.CreatedAt) : query.OrderBy(d => d.CreatedAt)
        };

        var items = await query
            .Skip((pagination.Page - 1) * pagination.PageSize)
            .Take(pagination.PageSize)
            .Select(d => new DriverDto
            {
                Id = d.Id,
                Name = d.Name,
                Phone = d.Phone,
                LicenseNumber = d.LicenseNumber,
                IsActive = d.IsActive,
                CreatedAt = d.CreatedAt
            })
            .ToListAsync();

        return new PagedResult<DriverDto>(items, totalCount, pagination.Page, pagination.PageSize);
    }

    public async Task<DriverDto> GetByIdAsync(Guid id)
    {
        var d = await _dbContext.Drivers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (d == null)
        {
            throw new NotFoundException($"Driver with ID '{id}' was not found.");
        }

        return new DriverDto
        {
            Id = d.Id,
            Name = d.Name,
            Phone = d.Phone,
            LicenseNumber = d.LicenseNumber,
            IsActive = d.IsActive,
            CreatedAt = d.CreatedAt
        };
    }

    public async Task<DriverDto> CreateAsync(CreateDriverDto dto, Guid? userId = null, string? ipAddress = null)
    {
        var entity = new Driver
        {
            Id = Guid.NewGuid(),
            Name = dto.Name.Trim(),
            Phone = dto.Phone?.Trim(),
            LicenseNumber = dto.LicenseNumber?.Trim(),
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.Drivers.Add(entity);
        await _dbContext.SaveChangesAsync();

        await _auditLogService.LogAsync(
            action: "CREATE",
            entityName: "Driver",
            entityId: entity.Id,
            oldValues: null,
            newValues: entity,
            userId: userId,
            ipAddress: ipAddress
        );

        return new DriverDto
        {
            Id = entity.Id,
            Name = entity.Name,
            Phone = entity.Phone,
            LicenseNumber = entity.LicenseNumber,
            IsActive = entity.IsActive,
            CreatedAt = entity.CreatedAt
        };
    }

    public async Task<DriverDto> UpdateAsync(Guid id, UpdateDriverDto dto, Guid? userId = null, string? ipAddress = null)
    {
        var entity = await _dbContext.Drivers.FirstOrDefaultAsync(d => d.Id == id);
        if (entity == null)
        {
            throw new NotFoundException($"Driver with ID '{id}' was not found.");
        }

        var oldValues = new { entity.Id, entity.Name, entity.Phone, entity.LicenseNumber };

        entity.Name = dto.Name.Trim();
        entity.Phone = dto.Phone?.Trim();
        entity.LicenseNumber = dto.LicenseNumber?.Trim();

        await _dbContext.SaveChangesAsync();

        await _auditLogService.LogAsync(
            action: "UPDATE",
            entityName: "Driver",
            entityId: entity.Id,
            oldValues: oldValues,
            newValues: entity,
            userId: userId,
            ipAddress: ipAddress
        );

        return new DriverDto
        {
            Id = entity.Id,
            Name = entity.Name,
            Phone = entity.Phone,
            LicenseNumber = entity.LicenseNumber,
            IsActive = entity.IsActive,
            CreatedAt = entity.CreatedAt
        };
    }

    public async Task<DriverDto> UpdateStatusAsync(Guid id, bool isActive, Guid? userId = null, string? ipAddress = null)
    {
        var entity = await _dbContext.Drivers.FirstOrDefaultAsync(d => d.Id == id);
        if (entity == null)
        {
            throw new NotFoundException($"Driver with ID '{id}' was not found.");
        }

        var oldValues = new { entity.Id, entity.Name, entity.IsActive };
        entity.IsActive = isActive;
        await _dbContext.SaveChangesAsync();

        await _auditLogService.LogAsync(
            action: "STATUS_CHANGE",
            entityName: "Driver",
            entityId: entity.Id,
            oldValues: oldValues,
            newValues: new { entity.Id, entity.Name, entity.IsActive },
            userId: userId,
            ipAddress: ipAddress
        );

        return new DriverDto
        {
            Id = entity.Id,
            Name = entity.Name,
            Phone = entity.Phone,
            LicenseNumber = entity.LicenseNumber,
            IsActive = entity.IsActive,
            CreatedAt = entity.CreatedAt
        };
    }
}

// ==========================================
// Lookup Service
// ==========================================
public class LookupService : ILookupService
{
    private readonly AppDbContext _dbContext;

    public LookupService(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<List<LookupDto>> GetCategoriesAsync()
    {
        return await _dbContext.MaterialCategories
            .AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.Name)
            .Select(c => new LookupDto
            {
                Id = c.Id,
                Name = c.Name,
                Code = null,
                Extra = c.Description
            })
            .ToListAsync();
    }

    public async Task<List<LookupDto>> GetUnitsAsync()
    {
        return await _dbContext.Units
            .AsNoTracking()
            .OrderBy(u => u.Name)
            .Select(u => new LookupDto
            {
                Id = u.Id,
                Name = u.Name,
                Code = u.Abbreviation,
                Extra = null
            })
            .ToListAsync();
    }

    public async Task<List<LookupDto>> GetMaterialsAsync()
    {
        return await _dbContext.Materials
            .AsNoTracking()
            .Include(m => m.Unit)
            .Where(m => m.IsActive)
            .OrderBy(m => m.Name)
            .Select(m => new LookupDto
            {
                Id = m.Id,
                Name = m.Name,
                Code = m.MaterialCode,
                Extra = m.Unit.Abbreviation
            })
            .ToListAsync();
    }

    public async Task<List<LookupDto>> GetSuppliersAsync()
    {
        return await _dbContext.Suppliers
            .AsNoTracking()
            .Where(s => s.IsActive)
            .OrderBy(s => s.Name)
            .Select(s => new LookupDto
            {
                Id = s.Id,
                Name = s.Name,
                Code = null,
                Extra = s.Phone
            })
            .ToListAsync();
    }

    public async Task<List<LookupDto>> GetVehiclesAsync()
    {
        return await _dbContext.Vehicles
            .AsNoTracking()
            .Where(v => v.IsActive)
            .OrderBy(v => v.VehicleNumber)
            .Select(v => new LookupDto
            {
                Id = v.Id,
                Name = v.VehicleNumber,
                Code = v.VehicleType,
                Extra = v.Description
            })
            .ToListAsync();
    }

    public async Task<List<LookupDto>> GetDriversAsync()
    {
        return await _dbContext.Drivers
            .AsNoTracking()
            .Where(d => d.IsActive)
            .OrderBy(d => d.Name)
            .Select(d => new LookupDto
            {
                Id = d.Id,
                Name = d.Name,
                Code = d.LicenseNumber,
                Extra = d.Phone
            })
            .ToListAsync();
    }
}
