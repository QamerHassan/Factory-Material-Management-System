using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.MasterData;

namespace FactoryMms.Application.Interfaces;

public interface ICategoryService
{
    Task<PagedResult<CategoryDto>> GetAllAsync(PaginationParams pagination);
    Task<CategoryDto> GetByIdAsync(Guid id);
    Task<CategoryDto> CreateAsync(CreateCategoryDto dto, Guid? userId = null, string? ipAddress = null);
    Task<CategoryDto> UpdateAsync(Guid id, UpdateCategoryDto dto, Guid? userId = null, string? ipAddress = null);
    Task<CategoryDto> UpdateStatusAsync(Guid id, bool isActive, Guid? userId = null, string? ipAddress = null);
}

public interface IUnitService
{
    Task<PagedResult<UnitDto>> GetAllAsync(PaginationParams pagination);
    Task<UnitDto> GetByIdAsync(Guid id);
    Task<UnitDto> CreateAsync(CreateUnitDto dto, Guid? userId = null, string? ipAddress = null);
    Task<UnitDto> UpdateAsync(Guid id, UpdateUnitDto dto, Guid? userId = null, string? ipAddress = null);
}

public interface IMaterialService
{
    Task<PagedResult<MaterialDto>> GetAllAsync(MaterialFilterParams filter);
    Task<MaterialDto> GetByIdAsync(Guid id);
    Task<MaterialDto> CreateAsync(CreateMaterialDto dto, Guid? userId = null, string? ipAddress = null);
    Task<MaterialDto> UpdateAsync(Guid id, UpdateMaterialDto dto, Guid? userId = null, string? ipAddress = null);
    Task<MaterialDto> UpdateStatusAsync(Guid id, bool isActive, Guid? userId = null, string? ipAddress = null);
}

public interface ISupplierService
{
    Task<PagedResult<SupplierDto>> GetAllAsync(PaginationParams pagination);
    Task<SupplierDto> GetByIdAsync(Guid id);
    Task<SupplierDto> CreateAsync(CreateSupplierDto dto, Guid? userId = null, string? ipAddress = null);
    Task<SupplierDto> UpdateAsync(Guid id, UpdateSupplierDto dto, Guid? userId = null, string? ipAddress = null);
    Task<SupplierDto> UpdateStatusAsync(Guid id, bool isActive, Guid? userId = null, string? ipAddress = null);
}

public interface IVehicleService
{
    Task<PagedResult<VehicleDto>> GetAllAsync(PaginationParams pagination);
    Task<VehicleDto> GetByIdAsync(Guid id);
    Task<VehicleDto> CreateAsync(CreateVehicleDto dto, Guid? userId = null, string? ipAddress = null);
    Task<VehicleDto> UpdateAsync(Guid id, UpdateVehicleDto dto, Guid? userId = null, string? ipAddress = null);
    Task<VehicleDto> UpdateStatusAsync(Guid id, bool isActive, Guid? userId = null, string? ipAddress = null);
}

public interface IDriverService
{
    Task<PagedResult<DriverDto>> GetAllAsync(PaginationParams pagination);
    Task<DriverDto> GetByIdAsync(Guid id);
    Task<DriverDto> CreateAsync(CreateDriverDto dto, Guid? userId = null, string? ipAddress = null);
    Task<DriverDto> UpdateAsync(Guid id, UpdateDriverDto dto, Guid? userId = null, string? ipAddress = null);
    Task<DriverDto> UpdateStatusAsync(Guid id, bool isActive, Guid? userId = null, string? ipAddress = null);
}

public interface ILookupService
{
    Task<List<LookupDto>> GetCategoriesAsync();
    Task<List<LookupDto>> GetUnitsAsync();
    Task<List<LookupDto>> GetMaterialsAsync();
    Task<List<LookupDto>> GetSuppliersAsync();
    Task<List<LookupDto>> GetVehiclesAsync();
    Task<List<LookupDto>> GetDriversAsync();
    Task<List<LookupDto>> GetCustomersAsync();
    Task<List<LookupDto>> GetStorageLocationsAsync();
}

// --- Phase A Corrections ---

public interface ICustomerService
{
    Task<PagedResult<CustomerDto>> GetAllAsync(CustomerFilterParams filter);
    Task<CustomerDto> GetByIdAsync(Guid id);
    Task<CustomerDto> CreateAsync(CreateCustomerDto dto, Guid? userId = null, string? ipAddress = null);
    Task<CustomerDto> UpdateAsync(Guid id, UpdateCustomerDto dto, Guid? userId = null, string? ipAddress = null);
    Task<CustomerDto> UpdateStatusAsync(Guid id, bool isActive, Guid? userId = null, string? ipAddress = null);
}

public interface IUnitConversionService
{
    Task<PagedResult<UnitConversionDto>> GetAllAsync(UnitConversionFilterParams filter);
    Task<UnitConversionDto> GetByIdAsync(Guid id);
    Task<UnitConversionDto> CreateAsync(CreateUnitConversionDto dto, Guid? userId = null, string? ipAddress = null);
    Task<UnitConversionDto> UpdateAsync(Guid id, UpdateUnitConversionDto dto, Guid? userId = null, string? ipAddress = null);
    Task DeleteAsync(Guid id, Guid? userId = null, string? ipAddress = null);
}

public interface IStorageLocationService
{
    Task<PagedResult<StorageLocationDto>> GetAllAsync(StorageLocationFilterParams filter);
    Task<StorageLocationDto> GetByIdAsync(Guid id);
    Task<StorageLocationDto> CreateAsync(CreateStorageLocationDto dto, Guid? userId = null, string? ipAddress = null);
    Task<StorageLocationDto> UpdateAsync(Guid id, UpdateStorageLocationDto dto, Guid? userId = null, string? ipAddress = null);
    Task<StorageLocationDto> UpdateStatusAsync(Guid id, bool isActive, Guid? userId = null, string? ipAddress = null);
}
