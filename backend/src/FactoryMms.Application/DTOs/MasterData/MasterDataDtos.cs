using System;
using System.Collections.Generic;
using FactoryMms.Application.DTOs.Common;

namespace FactoryMms.Application.DTOs.MasterData;

// --- Categories ---
public class CategoryDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class CreateCategoryDto
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
}

public class UpdateCategoryDto
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
}

// --- Units ---
public class UnitDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Abbreviation { get; set; } = string.Empty;
    /// <summary>WEIGHT_VOLUME | COUNTED</summary>
    public string UnitType { get; set; } = "COUNTED";
    public DateTime CreatedAt { get; set; }
}

public class CreateUnitDto
{
    public string Name { get; set; } = string.Empty;
    public string Abbreviation { get; set; } = string.Empty;
    public string UnitType { get; set; } = "COUNTED";
}

public class UpdateUnitDto
{
    public string Name { get; set; } = string.Empty;
    public string Abbreviation { get; set; } = string.Empty;
    public string UnitType { get; set; } = "COUNTED";
}

// --- Materials ---
public class MaterialDto
{
    public Guid Id { get; set; }
    public string MaterialCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public Guid UnitId { get; set; }
    public string UnitName { get; set; } = string.Empty;
    public string UnitAbbreviation { get; set; } = string.Empty;
    public decimal MinimumStock { get; set; }
    public decimal? MaximumStock { get; set; }
    public decimal CurrentStock { get; set; }
    public bool IsLowStock => CurrentStock < MinimumStock;
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    // Phase A: Bakery domain fields
    /// <summary>RAW_MATERIAL | PACKAGING | FINISHED_GOOD | SEMI_FINISHED</summary>
    public string MaterialType { get; set; } = "RAW_MATERIAL";
    public bool IsPerishable { get; set; }
    public int? ShelfLifeDays { get; set; }
    /// <summary>DRY | COLD | FROZEN | AMBIENT</summary>
    public string StorageType { get; set; } = "DRY";
}

public class CreateMaterialDto
{
    public string MaterialCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid CategoryId { get; set; }
    public Guid UnitId { get; set; }
    public decimal MinimumStock { get; set; }
    public decimal? MaximumStock { get; set; }

    // Phase A
    public string MaterialType { get; set; } = "RAW_MATERIAL";
    public bool IsPerishable { get; set; } = false;
    public int? ShelfLifeDays { get; set; }
    public string StorageType { get; set; } = "DRY";
}

public class UpdateMaterialDto
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid CategoryId { get; set; }
    public Guid UnitId { get; set; }
    public decimal MinimumStock { get; set; }
    public decimal? MaximumStock { get; set; }

    // Phase A
    public string MaterialType { get; set; } = "RAW_MATERIAL";
    public bool IsPerishable { get; set; } = false;
    public int? ShelfLifeDays { get; set; }
    public string StorageType { get; set; } = "DRY";
}

public class MaterialFilterParams : PaginationParams
{
    public Guid? CategoryId { get; set; }
    public bool? LowStock { get; set; }
    public string? MaterialType { get; set; }
    public bool? IsPerishable { get; set; }
    public string? StorageType { get; set; }
}

// --- Suppliers ---
public class SupplierDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? ContactPerson { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class CreateSupplierDto
{
    public string Name { get; set; } = string.Empty;
    public string? ContactPerson { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
}

public class UpdateSupplierDto
{
    public string Name { get; set; } = string.Empty;
    public string? ContactPerson { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
}

// --- Vehicles ---
public class VehicleDto
{
    public Guid Id { get; set; }
    public string VehicleNumber { get; set; } = string.Empty;
    public string? VehicleType { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class CreateVehicleDto
{
    public string VehicleNumber { get; set; } = string.Empty;
    public string? VehicleType { get; set; }
    public string? Description { get; set; }
}

public class UpdateVehicleDto
{
    public string VehicleNumber { get; set; } = string.Empty;
    public string? VehicleType { get; set; }
    public string? Description { get; set; }
}

// --- Drivers ---
public class DriverDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? LicenseNumber { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class CreateDriverDto
{
    public string Name { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? LicenseNumber { get; set; }
}

public class UpdateDriverDto
{
    public string Name { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? LicenseNumber { get; set; }
}

// --- Lookups ---
public class LookupDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Code { get; set; }
    public string? Extra { get; set; }
}

public class StatusUpdateDto
{
    public bool IsActive { get; set; }
}

// --- Unit Conversions ---
public class UnitConversionDto
{
    public Guid Id { get; set; }
    public Guid FromUnitId { get; set; }
    public string FromUnitName { get; set; } = string.Empty;
    public string FromUnitAbbreviation { get; set; } = string.Empty;
    public Guid ToUnitId { get; set; }
    public string ToUnitName { get; set; } = string.Empty;
    public string ToUnitAbbreviation { get; set; } = string.Empty;
    /// <summary>null = global; non-null = per-material override</summary>
    public Guid? MaterialId { get; set; }
    public string? MaterialName { get; set; }
    /// <summary>FromUnit × Factor = ToUnit quantity</summary>
    public decimal Factor { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class CreateUnitConversionDto
{
    public Guid FromUnitId { get; set; }
    public Guid ToUnitId { get; set; }
    /// <summary>Null for global conversion; set to restrict to a specific material</summary>
    public Guid? MaterialId { get; set; }
    public decimal Factor { get; set; }
}

public class UpdateUnitConversionDto
{
    public decimal Factor { get; set; }
}

public class UnitConversionFilterParams : PaginationParams
{
    public Guid? FromUnitId { get; set; }
    public Guid? ToUnitId { get; set; }
    public Guid? MaterialId { get; set; }
    /// <summary>If true, return only global (material_id IS NULL) conversions</summary>
    public bool? GlobalOnly { get; set; }
}

// --- Customers ---
public class CustomerDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    /// <summary>RETAIL_SHOP | DISTRIBUTOR | EVENT_ORDER</summary>
    public string CustomerType { get; set; } = "RETAIL_SHOP";
    public string? ContactPerson { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class CreateCustomerDto
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string CustomerType { get; set; } = "RETAIL_SHOP";
    public string? ContactPerson { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
}

public class UpdateCustomerDto
{
    public string Name { get; set; } = string.Empty;
    public string CustomerType { get; set; } = "RETAIL_SHOP";
    public string? ContactPerson { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
}

public class CustomerFilterParams : PaginationParams
{
    public string? CustomerType { get; set; }
    public new bool? IsActive { get; set; }
    public new string? Search { get; set; }
}

// --- Storage Locations ---
public class StorageLocationDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    /// <summary>DRY | COLD | FROZEN | AMBIENT</summary>
    public string StorageType { get; set; } = "DRY";
    public decimal? CapacityKg { get; set; }
    public decimal? MinTempC { get; set; }
    public decimal? MaxTempC { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class CreateStorageLocationDto
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string StorageType { get; set; } = "DRY";
    public decimal? CapacityKg { get; set; }
    public decimal? MinTempC { get; set; }
    public decimal? MaxTempC { get; set; }
}

public class UpdateStorageLocationDto
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string StorageType { get; set; } = "DRY";
    public decimal? CapacityKg { get; set; }
    public decimal? MinTempC { get; set; }
    public decimal? MaxTempC { get; set; }
}

public class StorageLocationFilterParams : PaginationParams
{
    public string? StorageType { get; set; }
    public new bool? IsActive { get; set; }
}
