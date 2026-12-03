using System;
using System.Collections.Generic;
using FactoryMms.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FactoryMms.Infrastructure.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<ApprovalHistory> ApprovalHistories { get; set; } = null!;
    public virtual DbSet<AuditLog> AuditLogs { get; set; } = null!;
    public virtual DbSet<Driver> Drivers { get; set; } = null!;
    public virtual DbSet<GateTransaction> GateTransactions { get; set; } = null!;
    public virtual DbSet<Inspection> Inspections { get; set; } = null!;
    public virtual DbSet<InventoryStock> InventoryStocks { get; set; } = null!;
    public virtual DbSet<InventoryTransaction> InventoryTransactions { get; set; } = null!;
    public virtual DbSet<Material> Materials { get; set; } = null!;
    public virtual DbSet<MaterialCategory> MaterialCategories { get; set; } = null!;
    public virtual DbSet<MaterialRequest> MaterialRequests { get; set; } = null!;
    public virtual DbSet<Notification> Notifications { get; set; } = null!;
    public virtual DbSet<NumberSequence> NumberSequences { get; set; } = null!;
    public virtual DbSet<Permission> Permissions { get; set; } = null!;
    public virtual DbSet<QrCode> QrCodes { get; set; } = null!;
    public virtual DbSet<RequestItem> RequestItems { get; set; } = null!;
    public virtual DbSet<RequestStatusHistory> RequestStatusHistories { get; set; } = null!;
    public virtual DbSet<Role> Roles { get; set; } = null!;
    public virtual DbSet<Supplier> Suppliers { get; set; } = null!;
    public virtual DbSet<Unit> Units { get; set; } = null!;
    public virtual DbSet<User> Users { get; set; } = null!;
    public virtual DbSet<Vehicle> Vehicles { get; set; } = null!;
    public virtual DbSet<RefreshToken> RefreshTokens { get; set; } = null!;
    public virtual DbSet<StockAdjustmentRequest> StockAdjustmentRequests { get; set; } = null!;

    // Phase A: Sweets & Bakery
    public virtual DbSet<StorageLocation> StorageLocations { get; set; } = null!;
    public virtual DbSet<MaterialBatch> MaterialBatches { get; set; } = null!;
    public virtual DbSet<UnitConversion> UnitConversions { get; set; } = null!;
    public virtual DbSet<Customer> Customers { get; set; } = null!;

    // Phase B2: FEFO Batch Reservation
    public virtual DbSet<RequestItemBatchAllocation> RequestItemBatchAllocations { get; set; } = null!;

    // Phase C1: Recipe (BOM)
    public virtual DbSet<Recipe> Recipes { get; set; } = null!;
    public virtual DbSet<RecipeLine> RecipeLines { get; set; } = null!;

    // Phase C2: Production Orders & Allocations
    public virtual DbSet<ProductionOrder> ProductionOrders { get; set; } = null!;
    public virtual DbSet<ProductionOrderStatusHistory> ProductionOrderStatusHistories { get; set; } = null!;
    public virtual DbSet<ProductionOrderBatchAllocation> ProductionOrderBatchAllocations { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasPostgresExtension("pgcrypto");

        modelBuilder.Entity<ApprovalHistory>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("approval_history_pkey");
            entity.ToTable("approval_history");

            entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()").HasColumnName("id");
            entity.Property(e => e.Action).HasMaxLength(20).HasColumnName("action");
            entity.Property(e => e.ApprovedBy).HasColumnName("approved_by");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()").HasColumnName("created_at");
            entity.Property(e => e.Remarks).HasMaxLength(1000).HasColumnName("remarks");
            entity.Property(e => e.RequestId).HasColumnName("request_id");

            entity.HasOne(d => d.ApprovedByNavigation).WithMany(p => p.ApprovalHistories)
                .HasForeignKey(d => d.ApprovedBy)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_approval_user");

            entity.HasOne(d => d.Request).WithMany(p => p.ApprovalHistories)
                .HasForeignKey(d => d.RequestId)
                .HasConstraintName("fk_approval_request");
        });

        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("audit_logs_pkey");
            entity.ToTable("audit_logs");

            entity.HasIndex(e => e.CreatedAt, "idx_audit_logs_created");
            entity.HasIndex(e => new { e.EntityName, e.EntityId }, "idx_audit_logs_entity");

            entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()").HasColumnName("id");
            entity.Property(e => e.Action).HasMaxLength(100).HasColumnName("action");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()").HasColumnName("created_at");
            entity.Property(e => e.EntityId).HasColumnName("entity_id");
            entity.Property(e => e.EntityName).HasMaxLength(100).HasColumnName("entity_name");
            entity.Property(e => e.IpAddress).HasMaxLength(100).HasColumnName("ip_address");
            entity.Property(e => e.NewValues).HasColumnType("jsonb").HasColumnName("new_values");
            entity.Property(e => e.OldValues).HasColumnType("jsonb").HasColumnName("old_values");
            entity.Property(e => e.UserId).HasColumnName("user_id");

            entity.HasOne(d => d.User).WithMany(p => p.AuditLogs)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_audit_user");
        });

        modelBuilder.Entity<Driver>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("drivers_pkey");
            entity.ToTable("drivers");

            entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()").HasColumnName("id");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()").HasColumnName("created_at");
            entity.Property(e => e.IsActive).HasDefaultValue(true).HasColumnName("is_active");
            entity.Property(e => e.LicenseNumber).HasMaxLength(100).HasColumnName("license_number");
            entity.Property(e => e.Name).HasMaxLength(200).HasColumnName("name");
            entity.Property(e => e.Phone).HasMaxLength(50).HasColumnName("phone");
        });

        modelBuilder.Entity<GateTransaction>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("gate_transactions_pkey");
            entity.ToTable("gate_transactions");
            entity.HasIndex(e => e.RequestId, "gate_transactions_request_id_key").IsUnique();

            entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()").HasColumnName("id");
            entity.Property(e => e.ConfirmedAt).HasDefaultValueSql("now()").HasColumnName("confirmed_at");
            entity.Property(e => e.DriverName).HasMaxLength(200).HasColumnName("driver_name");
            entity.Property(e => e.GateAction).HasMaxLength(10).HasColumnName("gate_action");
            entity.Property(e => e.ScanMethod).HasMaxLength(10).HasColumnName("scan_method");
            entity.Property(e => e.GateOperatorId).HasColumnName("gate_operator_id");
            entity.Property(e => e.Remarks).HasMaxLength(500).HasColumnName("remarks");
            entity.Property(e => e.RequestId).HasColumnName("request_id");
            entity.Property(e => e.VehicleNumber).HasMaxLength(100).HasColumnName("vehicle_number");

            entity.HasOne(d => d.GateOperator).WithMany(p => p.GateTransactions)
                .HasForeignKey(d => d.GateOperatorId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_gate_user");

            entity.HasOne(d => d.Request).WithOne(p => p.GateTransaction)
                .HasForeignKey<GateTransaction>(d => d.RequestId)
                .HasConstraintName("fk_gate_request");
        });

        modelBuilder.Entity<Inspection>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("inspections_pkey");
            entity.ToTable("inspections");
            entity.HasIndex(e => e.RequestId, "inspections_request_id_key").IsUnique();

            entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()").HasColumnName("id");
            entity.Property(e => e.CheckedAt).HasDefaultValueSql("now()").HasColumnName("checked_at");
            entity.Property(e => e.CheckedBy).HasColumnName("checked_by");
            entity.Property(e => e.Remarks).HasMaxLength(1000).HasColumnName("remarks");
            entity.Property(e => e.RequestId).HasColumnName("request_id");
            entity.Property(e => e.Result).HasMaxLength(20).HasColumnName("result");

            entity.HasOne(d => d.CheckedByNavigation).WithMany(p => p.Inspections)
                .HasForeignKey(d => d.CheckedBy)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_inspection_user");

            entity.HasOne(d => d.Request).WithOne(p => p.Inspection)
                .HasForeignKey<Inspection>(d => d.RequestId)
                .HasConstraintName("fk_inspection_request");
        });

        modelBuilder.Entity<InventoryStock>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("inventory_stock_pkey");
            entity.ToTable("inventory_stock");

            // Unique per (material, batch, location) — NULLs treated as distinct by Postgres
            entity.HasIndex(e => new { e.MaterialId, e.BatchId, e.LocationId }, "uq_stock_mat_batch_loc").IsUnique();
            entity.HasIndex(e => e.BatchId, "idx_stock_batch");
            entity.HasIndex(e => e.MaterialId, "idx_stock_material");

            entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()").HasColumnName("id");
            entity.Property(e => e.MaterialId).HasColumnName("material_id");
            entity.Property(e => e.BatchId).HasColumnName("batch_id");
            entity.Property(e => e.LocationId).HasColumnName("location_id");
            entity.Property(e => e.Quantity).HasPrecision(18, 3).HasDefaultValue(0m).HasColumnName("quantity");
            entity.Property(e => e.ReservedQuantity).HasPrecision(18, 3).HasDefaultValue(0m).HasColumnName("reserved_quantity");
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("now()").HasColumnName("updated_at");

            entity.HasOne(d => d.Material).WithMany(p => p.StockRows)
                .HasForeignKey(d => d.MaterialId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_stock_material");

            entity.HasOne(d => d.Batch).WithMany(p => p.StockRows)
                .HasForeignKey(d => d.BatchId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_stock_batch");

            entity.HasOne(d => d.Location).WithMany()
                .HasForeignKey(d => d.LocationId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_stock_location");
        });

        modelBuilder.Entity<InventoryTransaction>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("inventory_transactions_pkey");
            entity.ToTable("inventory_transactions");

            entity.HasIndex(e => e.CreatedAt, "idx_inv_trans_created");
            entity.HasIndex(e => e.MaterialId, "idx_inv_trans_material");
            entity.HasIndex(e => e.RequestId, "idx_inv_trans_request");
            entity.HasIndex(e => new { e.MaterialId, e.Seq }, "idx_inv_trans_mat_seq");

            entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()").HasColumnName("id");
            entity.Property(e => e.Seq).HasColumnName("seq").ValueGeneratedOnAdd();
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()").HasColumnName("created_at");
            entity.Property(e => e.MaterialId).HasColumnName("material_id");
            entity.Property(e => e.BatchId).HasColumnName("batch_id");
            entity.Property(e => e.LocationId).HasColumnName("location_id");
            entity.Property(e => e.PerformedBy).HasColumnName("performed_by");
            entity.Property(e => e.Quantity).HasPrecision(18, 3).HasColumnName("quantity");
            entity.Property(e => e.QuantityAfter).HasPrecision(18, 3).HasColumnName("quantity_after");
            entity.Property(e => e.QuantityBefore).HasPrecision(18, 3).HasColumnName("quantity_before");
            entity.Property(e => e.RequestId).HasColumnName("request_id");
            entity.Property(e => e.TransactionType).HasMaxLength(20).HasColumnName("transaction_type");

            entity.HasOne(d => d.Material).WithMany(p => p.InventoryTransactions)
                .HasForeignKey(d => d.MaterialId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_trans_material");

            entity.HasOne(d => d.Batch).WithMany(p => p.Transactions)
                .HasForeignKey(d => d.BatchId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_trans_batch");

            entity.HasOne(d => d.Location).WithMany()
                .HasForeignKey(d => d.LocationId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_trans_location");

            entity.HasOne(d => d.PerformedByNavigation).WithMany(p => p.InventoryTransactions)
                .HasForeignKey(d => d.PerformedBy)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_trans_user");

            entity.HasOne(d => d.Request).WithMany(p => p.InventoryTransactions)
                .HasForeignKey(d => d.RequestId)
                .HasConstraintName("fk_trans_request");
        });

        modelBuilder.Entity<Material>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("materials_pkey");
            entity.ToTable("materials");

            entity.HasIndex(e => e.CategoryId, "idx_materials_category");
            entity.HasIndex(e => e.MaterialCode, "idx_materials_code");
            entity.HasIndex(e => e.MaterialCode, "materials_material_code_key").IsUnique();

            entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()").HasColumnName("id");
            entity.Property(e => e.CategoryId).HasColumnName("category_id");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()").HasColumnName("created_at");
            entity.Property(e => e.Description).HasMaxLength(500).HasColumnName("description");
            entity.Property(e => e.IsActive).HasDefaultValue(true).HasColumnName("is_active");
            entity.Property(e => e.MaterialCode).HasMaxLength(100).HasColumnName("material_code");
            entity.Property(e => e.MaximumStock).HasPrecision(18, 3).HasColumnName("maximum_stock");
            entity.Property(e => e.GateVarianceTolerancePct).HasPrecision(5, 2).HasColumnName("gate_variance_tolerance_pct");
            entity.Property(e => e.MinimumStock).HasPrecision(18, 3).HasDefaultValue(0m).HasColumnName("minimum_stock");
            entity.Property(e => e.Name).HasMaxLength(200).HasColumnName("name");
            entity.Property(e => e.UnitId).HasColumnName("unit_id");
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("now()").HasColumnName("updated_at");

            // Phase A additions — additive, all have defaults
            entity.Property(e => e.MaterialType).HasMaxLength(20).HasDefaultValue("RAW_MATERIAL").HasColumnName("material_type");
            entity.Property(e => e.IsPerishable).HasDefaultValue(false).HasColumnName("is_perishable");
            entity.Property(e => e.ShelfLifeDays).HasColumnName("shelf_life_days");
            entity.Property(e => e.StorageType).HasMaxLength(10).HasDefaultValue("DRY").HasColumnName("storage_type");

            entity.HasOne(d => d.Category).WithMany(p => p.Materials)
                .HasForeignKey(d => d.CategoryId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_material_category");

            entity.HasOne(d => d.Unit).WithMany(p => p.Materials)
                .HasForeignKey(d => d.UnitId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_material_unit");
        });

        modelBuilder.Entity<MaterialCategory>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("material_categories_pkey");
            entity.ToTable("material_categories");
            entity.HasIndex(e => e.Name, "material_categories_name_key").IsUnique();

            entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()").HasColumnName("id");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()").HasColumnName("created_at");
            entity.Property(e => e.Description).HasMaxLength(500).HasColumnName("description");
            entity.Property(e => e.IsActive).HasDefaultValue(true).HasColumnName("is_active");
            entity.Property(e => e.Name).HasMaxLength(150).HasColumnName("name");
        });

        modelBuilder.Entity<MaterialRequest>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("material_requests_pkey");
            entity.ToTable("material_requests");

            entity.HasIndex(e => e.RequestedAt, "idx_requests_date");
            entity.HasIndex(e => e.RequestNo, "idx_requests_no");
            entity.HasIndex(e => e.RequestedBy, "idx_requests_requester");
            entity.HasIndex(e => e.Status, "idx_requests_status");
            entity.HasIndex(e => new { e.Status, e.CreatedAt }, "idx_requests_status_created");
            entity.HasIndex(e => e.RequestNo, "material_requests_request_no_key").IsUnique();

            entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()").HasColumnName("id");
            entity.Property(e => e.CompletedAt).HasColumnName("completed_at");
            entity.Property(e => e.ExpiresAt).HasColumnName("expires_at");
            entity.Property(e => e.GateVarianceRemarks).HasColumnName("gate_variance_remarks");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()").HasColumnName("created_at");
            entity.Property(e => e.Destination).HasMaxLength(500).HasColumnName("destination");
            entity.Property(e => e.DriverId).HasColumnName("driver_id");
            entity.Property(e => e.Reason).HasMaxLength(500).HasColumnName("reason");
            entity.Property(e => e.RequestNo).HasMaxLength(50).HasColumnName("request_no");
            entity.Property(e => e.RequestType).HasMaxLength(10).HasColumnName("request_type");
            entity.Property(e => e.RequestedAt).HasDefaultValueSql("now()").HasColumnName("requested_at");
            entity.Property(e => e.RequestedBy).HasColumnName("requested_by");
            entity.Property(e => e.RowVersion).HasColumnName("row_version").HasDefaultValue(0).IsConcurrencyToken();
            entity.Property(e => e.Status).HasMaxLength(30).HasDefaultValue("DRAFT").HasColumnName("status");
            entity.Property(e => e.SubmittedAt).HasColumnName("submitted_at");
            entity.Property(e => e.SupplierId).HasColumnName("supplier_id");
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("now()").HasColumnName("updated_at");
            entity.Property(e => e.VehicleId).HasColumnName("vehicle_id");

            entity.HasOne(d => d.Driver).WithMany(p => p.MaterialRequests)
                .HasForeignKey(d => d.DriverId)
                .HasConstraintName("fk_request_driver");

            entity.HasOne(d => d.RequestedByNavigation).WithMany(p => p.MaterialRequests)
                .HasForeignKey(d => d.RequestedBy)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_request_user");

            entity.HasOne(d => d.Supplier).WithMany(p => p.MaterialRequests)
                .HasForeignKey(d => d.SupplierId)
                .HasConstraintName("fk_request_supplier");

            entity.HasOne(d => d.Vehicle).WithMany(p => p.MaterialRequests)
                .HasForeignKey(d => d.VehicleId)
                .HasConstraintName("fk_request_vehicle");
        });

        modelBuilder.Entity<Notification>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("notifications_pkey");
            entity.ToTable("notifications");
            entity.HasIndex(e => new { e.UserId, e.IsRead }, "idx_notifications_user_unread");

            entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()").HasColumnName("id");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()").HasColumnName("created_at");
            entity.Property(e => e.IsRead).HasDefaultValue(false).HasColumnName("is_read");
            entity.Property(e => e.Message).HasMaxLength(1000).HasColumnName("message");
            entity.Property(e => e.NotificationType).HasMaxLength(50).HasColumnName("notification_type");
            entity.Property(e => e.Title).HasMaxLength(200).HasColumnName("title");
            entity.Property(e => e.UserId).HasColumnName("user_id");

            entity.HasOne(d => d.User).WithMany(p => p.Notifications)
                .HasForeignKey(d => d.UserId)
                .HasConstraintName("fk_notification_user");
        });

        modelBuilder.Entity<Permission>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("permissions_pkey");
            entity.ToTable("permissions");
            entity.HasIndex(e => e.Name, "permissions_name_key").IsUnique();

            entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()").HasColumnName("id");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()").HasColumnName("created_at");
            entity.Property(e => e.Description).HasMaxLength(255).HasColumnName("description");
            entity.Property(e => e.Name).HasMaxLength(100).HasColumnName("name");
        });

        modelBuilder.Entity<QrCode>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("qr_codes_pkey");
            entity.ToTable("qr_codes");
            entity.HasIndex(e => e.QrValue, "qr_codes_qr_value_key").IsUnique();
            entity.HasIndex(e => e.RequestId, "qr_codes_request_id_key").IsUnique();

            entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()").HasColumnName("id");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()").HasColumnName("created_at");
            entity.Property(e => e.IsActive).HasDefaultValue(true).HasColumnName("is_active");
            entity.Property(e => e.TokenNonce).HasMaxLength(16).HasColumnName("token_nonce");
            entity.Property(e => e.QrValue).HasMaxLength(512).HasColumnName("qr_value");
            entity.Property(e => e.RequestId).HasColumnName("request_id");

            entity.HasOne(d => d.Request).WithOne(p => p.QrCode)
                .HasForeignKey<QrCode>(d => d.RequestId)
                .HasConstraintName("fk_qr_request");
        });

        modelBuilder.Entity<RequestItem>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("request_items_pkey");
            entity.ToTable("request_items");

            entity.HasIndex(e => e.MaterialId, "idx_request_items_material");
            entity.HasIndex(e => e.RequestId, "idx_request_items_request");
            entity.HasIndex(e => new { e.RequestId, e.MaterialId }, "uq_request_material").IsUnique();

            entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()").HasColumnName("id");
            entity.Property(e => e.ActualQuantity).HasPrecision(18, 3).HasColumnName("actual_quantity");
            entity.Property(e => e.ConfirmedQuantity).HasPrecision(18, 3).HasColumnName("confirmed_quantity");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()").HasColumnName("created_at");
            entity.Property(e => e.MaterialId).HasColumnName("material_id");
            entity.Property(e => e.Remarks).HasMaxLength(500).HasColumnName("remarks");
            entity.Property(e => e.RequestId).HasColumnName("request_id");
            entity.Property(e => e.RequestedQuantity).HasPrecision(18, 3).HasColumnName("requested_quantity");

            entity.HasOne(d => d.Material).WithMany(p => p.RequestItems)
                .HasForeignKey(d => d.MaterialId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_request_item_material");

            entity.HasOne(d => d.Request).WithMany(p => p.RequestItems)
                .HasForeignKey(d => d.RequestId)
                .HasConstraintName("fk_request_item_request");
        });

        modelBuilder.Entity<Role>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("roles_pkey");
            entity.ToTable("roles");
            entity.HasIndex(e => e.Name, "roles_name_key").IsUnique();

            entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()").HasColumnName("id");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()").HasColumnName("created_at");
            entity.Property(e => e.Description).HasMaxLength(255).HasColumnName("description");
            entity.Property(e => e.Name).HasMaxLength(50).HasColumnName("name");

            entity.HasMany(d => d.Permissions).WithMany(p => p.Roles)
                .UsingEntity<Dictionary<string, object>>(
                    "RolePermission",
                    r => r.HasOne<Permission>().WithMany()
                        .HasForeignKey("PermissionId")
                        .HasConstraintName("fk_role_permissions_permission"),
                    l => l.HasOne<Role>().WithMany()
                        .HasForeignKey("RoleId")
                        .HasConstraintName("fk_role_permissions_role"),
                    j =>
                    {
                        j.HasKey("RoleId", "PermissionId").HasName("role_permissions_pkey");
                        j.ToTable("role_permissions");
                        j.IndexerProperty<Guid>("RoleId").HasColumnName("role_id");
                        j.IndexerProperty<Guid>("PermissionId").HasColumnName("permission_id");
                    });
        });

        modelBuilder.Entity<Supplier>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("suppliers_pkey");
            entity.ToTable("suppliers");

            entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()").HasColumnName("id");
            entity.Property(e => e.Address).HasMaxLength(500).HasColumnName("address");
            entity.Property(e => e.ContactPerson).HasMaxLength(200).HasColumnName("contact_person");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()").HasColumnName("created_at");
            entity.Property(e => e.Email).HasMaxLength(255).HasColumnName("email");
            entity.Property(e => e.IsActive).HasDefaultValue(true).HasColumnName("is_active");
            entity.Property(e => e.Name).HasMaxLength(200).HasColumnName("name");
            entity.Property(e => e.Phone).HasMaxLength(50).HasColumnName("phone");
        });

        modelBuilder.Entity<Unit>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("units_pkey");
            entity.ToTable("units");
            entity.HasIndex(e => e.Abbreviation, "units_abbreviation_key").IsUnique();
            entity.HasIndex(e => e.Name, "units_name_key").IsUnique();

            entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()").HasColumnName("id");
            entity.Property(e => e.Abbreviation).HasMaxLength(20).HasColumnName("abbreviation");
            entity.Property(e => e.UnitType).HasMaxLength(20).HasDefaultValue("COUNTED").HasColumnName("unit_type");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()").HasColumnName("created_at");
            entity.Property(e => e.Name).HasMaxLength(100).HasColumnName("name");
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("users_pkey");
            entity.ToTable("users");

            entity.HasIndex(e => e.Email, "idx_users_email");
            entity.HasIndex(e => e.Username, "idx_users_username");
            entity.HasIndex(e => e.Email, "users_email_key").IsUnique();
            entity.HasIndex(e => e.Username, "users_username_key").IsUnique();

            entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()").HasColumnName("id");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()").HasColumnName("created_at");
            entity.Property(e => e.Email).HasMaxLength(255).HasColumnName("email");
            entity.Property(e => e.FullName).HasMaxLength(200).HasColumnName("full_name");
            entity.Property(e => e.IsActive).HasDefaultValue(true).HasColumnName("is_active");
            entity.Property(e => e.MustChangePassword).HasDefaultValue(false).HasColumnName("must_change_password");
            entity.Property(e => e.PasswordHash).HasColumnName("password_hash");
            entity.Property(e => e.Phone).HasMaxLength(50).HasColumnName("phone");
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("now()").HasColumnName("updated_at");
            entity.Property(e => e.Username).HasMaxLength(100).HasColumnName("username");

            entity.HasMany(d => d.Roles).WithMany(p => p.Users)
                .UsingEntity<Dictionary<string, object>>(
                    "UserRole",
                    r => r.HasOne<Role>().WithMany()
                        .HasForeignKey("RoleId")
                        .HasConstraintName("fk_user_roles_role"),
                    l => l.HasOne<User>().WithMany()
                        .HasForeignKey("UserId")
                        .HasConstraintName("fk_user_roles_user"),
                    j =>
                    {
                        j.HasKey("UserId", "RoleId").HasName("user_roles_pkey");
                        j.ToTable("user_roles");
                        j.IndexerProperty<Guid>("UserId").HasColumnName("user_id");
                        j.IndexerProperty<Guid>("RoleId").HasColumnName("role_id");
                    });
        });

        modelBuilder.Entity<Vehicle>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("vehicles_pkey");
            entity.ToTable("vehicles");
            entity.HasIndex(e => e.VehicleNumber, "vehicles_vehicle_number_key").IsUnique();

            entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()").HasColumnName("id");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()").HasColumnName("created_at");
            entity.Property(e => e.Description).HasMaxLength(255).HasColumnName("description");
            entity.Property(e => e.IsActive).HasDefaultValue(true).HasColumnName("is_active");
            entity.Property(e => e.VehicleNumber).HasMaxLength(100).HasColumnName("vehicle_number");
            entity.Property(e => e.VehicleType).HasMaxLength(100).HasColumnName("vehicle_type");
        });

        // Additive table: refresh_tokens
        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("refresh_tokens_pkey");
            entity.ToTable("refresh_tokens");

            entity.HasIndex(e => e.TokenHash, "idx_refresh_tokens_token_hash");
            entity.HasIndex(e => e.UserId, "idx_refresh_tokens_user_id");

            entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()").HasColumnName("id");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.TokenHash).HasMaxLength(255).HasColumnName("token_hash");
            entity.Property(e => e.ExpiresAt).HasColumnName("expires_at");
            entity.Property(e => e.RevokedAt).HasColumnName("revoked_at");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()").HasColumnName("created_at");

            entity.HasOne(d => d.User).WithMany(p => p.RefreshTokens)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("fk_refresh_tokens_user");
        });

        // Phase 3: NumberSequence
        modelBuilder.Entity<NumberSequence>(entity =>
        {
            entity.HasKey(e => e.Name).HasName("pk_number_sequences");
            entity.ToTable("number_sequences");

            entity.Property(e => e.Name).HasMaxLength(50).HasColumnName("name");
            entity.Property(e => e.LastValue).HasColumnName("last_value").HasDefaultValue(0L);
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("now()").HasColumnName("updated_at");
        });

        // Phase 3: RequestStatusHistory
        modelBuilder.Entity<RequestStatusHistory>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("pk_request_status_history");
            entity.ToTable("request_status_history");

            entity.HasIndex(e => e.RequestId, "idx_rsh_request");
            entity.HasIndex(e => e.ChangedAt, "idx_rsh_changed_at");

            entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()").HasColumnName("id");
            entity.Property(e => e.RequestId).HasColumnName("request_id");
            entity.Property(e => e.FromStatus).HasMaxLength(30).HasColumnName("from_status");
            entity.Property(e => e.ToStatus).HasMaxLength(30).HasColumnName("to_status");
            entity.Property(e => e.ChangedBy).HasColumnName("changed_by");
            entity.Property(e => e.Comment).HasMaxLength(1000).HasColumnName("comment");
            entity.Property(e => e.ChangedAt).HasDefaultValueSql("now()").HasColumnName("changed_at");

            entity.HasOne(d => d.Request).WithMany(p => p.StatusHistories)
                .HasForeignKey(d => d.RequestId)
                .HasConstraintName("fk_rsh_request");

            entity.HasOne(d => d.ChangedByNavigation).WithMany()
                .HasForeignKey(d => d.ChangedBy)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_rsh_user");
        });

        // Phase 11: StockAdjustmentRequest
        modelBuilder.Entity<StockAdjustmentRequest>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("stock_adjustment_requests_pkey");
            entity.ToTable("stock_adjustment_requests");

            entity.HasIndex(e => e.Status, "idx_stock_adjustment_requests_status");
            entity.HasIndex(e => e.MaterialId, "idx_stock_adjustment_requests_material");

            entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()").HasColumnName("id");
            entity.Property(e => e.MaterialId).HasColumnName("material_id");
            entity.Property(e => e.AdjustmentType).HasMaxLength(10).HasColumnName("adjustment_type");
            entity.Property(e => e.Quantity).HasPrecision(18, 3).HasColumnName("quantity");
            entity.Property(e => e.Reason).HasMaxLength(1000).HasColumnName("reason");
            entity.Property(e => e.Status).HasMaxLength(20).HasDefaultValue("PENDING").HasColumnName("status");
            entity.Property(e => e.CreatedBy).HasColumnName("created_by");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()").HasColumnName("created_at");
            entity.Property(e => e.DecidedBy).HasColumnName("decided_by");
            entity.Property(e => e.DecidedAt).HasColumnName("decided_at");
            entity.Property(e => e.DecisionRemarks).HasMaxLength(1000).HasColumnName("decision_remarks");

            entity.HasOne(d => d.Material).WithMany()
                .HasForeignKey(d => d.MaterialId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_stock_adj_material");

            entity.HasOne(d => d.CreatedByNavigation).WithMany()
                .HasForeignKey(d => d.CreatedBy)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_stock_adj_created_by");

            entity.HasOne(d => d.DecidedByNavigation).WithMany()
                .HasForeignKey(d => d.DecidedBy)
                .HasConstraintName("fk_stock_adj_decided_by");
        });

        // ── Phase A: StorageLocation ──────────────────────────────────────────
        modelBuilder.Entity<StorageLocation>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("storage_locations_pkey");
            entity.ToTable("storage_locations");
            entity.HasIndex(e => e.Code, "storage_locations_code_key").IsUnique();

            entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()").HasColumnName("id");
            entity.Property(e => e.Code).HasMaxLength(50).HasColumnName("code");
            entity.Property(e => e.Name).HasMaxLength(200).HasColumnName("name");
            entity.Property(e => e.Description).HasMaxLength(500).HasColumnName("description");
            entity.Property(e => e.StorageType).HasMaxLength(10).HasDefaultValue("DRY").HasColumnName("storage_type");
            entity.Property(e => e.CapacityKg).HasPrecision(10, 2).HasColumnName("capacity_kg");
            entity.Property(e => e.MinTempC).HasPrecision(5, 1).HasColumnName("min_temp_c");
            entity.Property(e => e.MaxTempC).HasPrecision(5, 1).HasColumnName("max_temp_c");
            entity.Property(e => e.IsActive).HasDefaultValue(true).HasColumnName("is_active");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()").HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("now()").HasColumnName("updated_at");
        });

        // ── Phase B1: MaterialBatch ───────────────────────────────────────────
        // Batch holds identity+metadata only. Stock is derived from inventory_stock.
        modelBuilder.Entity<MaterialBatch>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("material_batches_pkey");
            entity.ToTable("material_batches");

            entity.HasIndex(e => e.MaterialId, "idx_batches_material");
            entity.HasIndex(e => e.ExpiryDate, "idx_batches_expiry");
            entity.HasIndex(e => new { e.MaterialId, e.BatchNo }, "uq_batch_material_no").IsUnique();

            entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()").HasColumnName("id");
            entity.Property(e => e.MaterialId).HasColumnName("material_id");
            entity.Property(e => e.BatchNo).HasMaxLength(100).HasColumnName("batch_no");
            entity.Property(e => e.SupplierBatchRef).HasMaxLength(100).HasColumnName("supplier_batch_ref");
            entity.Property(e => e.ManufacturedDate).HasColumnName("manufactured_date");
            entity.Property(e => e.ExpiryDate).HasColumnName("expiry_date");
            entity.Property(e => e.Status).HasMaxLength(20).HasDefaultValue("AVAILABLE").HasColumnName("status");
            entity.Property(e => e.SourceRequestId).HasColumnName("source_request_id");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()").HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("now()").HasColumnName("updated_at");

            entity.HasOne(d => d.Material).WithMany(p => p.Batches)
                .HasForeignKey(d => d.MaterialId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_batch_material");

            entity.HasOne(d => d.SourceRequest).WithMany()
                .HasForeignKey(d => d.SourceRequestId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_batch_request");
        });

        // ── Phase A Corrections: UnitConversion ──────────────────────────────
        modelBuilder.Entity<UnitConversion>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("unit_conversions_pkey");
            entity.ToTable("unit_conversions");

            // Unique: (from_unit_id, to_unit_id, material_id) — null material_id treated as global
            entity.HasIndex(e => new { e.FromUnitId, e.ToUnitId, e.MaterialId }, "uq_unit_conversion")
                  .IsUnique();

            entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()").HasColumnName("id");
            entity.Property(e => e.FromUnitId).HasColumnName("from_unit_id");
            entity.Property(e => e.ToUnitId).HasColumnName("to_unit_id");
            entity.Property(e => e.MaterialId).HasColumnName("material_id");
            entity.Property(e => e.Factor).HasPrecision(18, 6).HasColumnName("factor");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()").HasColumnName("created_at");

            entity.HasOne(d => d.FromUnit).WithMany()
                .HasForeignKey(d => d.FromUnitId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_uc_from_unit");

            entity.HasOne(d => d.ToUnit).WithMany()
                .HasForeignKey(d => d.ToUnitId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_uc_to_unit");

            entity.HasOne(d => d.Material).WithMany()
                .HasForeignKey(d => d.MaterialId)
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired(false)
                .HasConstraintName("fk_uc_material");
        });

        // ── Phase A Corrections: Customer ─────────────────────────────────────
        modelBuilder.Entity<Customer>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("customers_pkey");
            entity.ToTable("customers");

            entity.HasIndex(e => e.Code, "customers_code_key").IsUnique();

            entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()").HasColumnName("id");
            entity.Property(e => e.Code).HasMaxLength(50).HasColumnName("code");
            entity.Property(e => e.Name).HasMaxLength(200).HasColumnName("name");
            entity.Property(e => e.CustomerType).HasMaxLength(20).HasDefaultValue("RETAIL_SHOP").HasColumnName("customer_type");
            entity.Property(e => e.ContactPerson).HasMaxLength(200).HasColumnName("contact_person");
            entity.Property(e => e.Phone).HasMaxLength(30).HasColumnName("phone");
            entity.Property(e => e.Email).HasMaxLength(200).HasColumnName("email");
            entity.Property(e => e.Address).HasMaxLength(500).HasColumnName("address");
            entity.Property(e => e.IsActive).HasDefaultValue(true).HasColumnName("is_active");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()").HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("now()").HasColumnName("updated_at");
        });

        // ── Phase B2: RequestItemBatchAllocation ─────────────────────────────
        modelBuilder.Entity<RequestItemBatchAllocation>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("request_item_batch_allocations_pkey");
            entity.ToTable("request_item_batch_allocations");

            entity.HasIndex(e => e.RequestItemId, "idx_riba_request_item");
            entity.HasIndex(e => e.BatchId, "idx_riba_batch");

            entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()").HasColumnName("id");
            entity.Property(e => e.RequestItemId).HasColumnName("request_item_id");
            entity.Property(e => e.BatchId).HasColumnName("batch_id");
            entity.Property(e => e.LocationId).HasColumnName("location_id");
            entity.Property(e => e.Quantity).HasPrecision(18, 3).HasColumnName("quantity");
            entity.Property(e => e.Status).HasMaxLength(20).HasDefaultValue("ACTIVE").HasColumnName("status");
            entity.Property(e => e.AllocatedAt).HasDefaultValueSql("now()").HasColumnName("allocated_at");
            entity.Property(e => e.ReleasedAt).HasColumnName("released_at");
            entity.Property(e => e.ReleaseReason).HasMaxLength(255).HasColumnName("release_reason");
            entity.Property(e => e.StockId).HasColumnName("stock_id");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()").HasColumnName("created_at");

            entity.HasOne(d => d.RequestItem).WithMany(p => p.BatchAllocations)
                .HasForeignKey(d => d.RequestItemId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("fk_riba_request_item");

            entity.HasOne(d => d.Batch).WithMany(p => p.Allocations)
                .HasForeignKey(d => d.BatchId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_riba_batch");

            entity.HasOne(d => d.Location).WithMany()
                .HasForeignKey(d => d.LocationId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_riba_location");

            entity.HasOne(d => d.Stock).WithMany(p => p.Allocations)
                .HasForeignKey(d => d.StockId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_riba_stock");
        });

        // ── Phase C1: Recipe (BOM) ───────────────────────────────────────────
        modelBuilder.Entity<Recipe>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("recipes_pkey");
            entity.ToTable("recipes");

            entity.HasIndex(e => e.ProductId, "idx_recipes_product_id");
            entity.HasIndex(e => e.Status, "idx_recipes_status");
            // Physical DB enforcement: Only one ACTIVE version per product
            entity.HasIndex(e => e.ProductId, "idx_recipes_single_active_per_product")
                .IsUnique()
                .HasFilter("status = 'ACTIVE'");

            entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()").HasColumnName("id");
            entity.Property(e => e.ProductId).HasColumnName("product_id");
            entity.Property(e => e.Name).HasMaxLength(200).HasColumnName("name");
            entity.Property(e => e.Description).HasMaxLength(1000).HasColumnName("description");
            entity.Property(e => e.OutputQuantity).HasPrecision(18, 3).HasColumnName("output_quantity");
            entity.Property(e => e.OutputUnitId).HasColumnName("output_unit_id");
            entity.Property(e => e.ExpectedYield).HasPrecision(18, 2).HasDefaultValue(100m).HasColumnName("expected_yield");
            entity.Property(e => e.Version).HasDefaultValue(1).HasColumnName("version");
            entity.Property(e => e.Status).HasMaxLength(20).HasDefaultValue("DRAFT").HasColumnName("status");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()").HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("now()").HasColumnName("updated_at");

            entity.HasOne(d => d.Product).WithMany()
                .HasForeignKey(d => d.ProductId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_recipes_product");

            entity.HasOne(d => d.OutputUnit).WithMany()
                .HasForeignKey(d => d.OutputUnitId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_recipes_output_unit");
        });

        modelBuilder.Entity<RecipeLine>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("recipe_lines_pkey");
            entity.ToTable("recipe_lines");

            entity.HasIndex(e => e.RecipeId, "idx_recipe_lines_recipe_id");
            entity.HasIndex(e => e.MaterialId, "idx_recipe_lines_material_id");

            entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()").HasColumnName("id");
            entity.Property(e => e.RecipeId).HasColumnName("recipe_id");
            entity.Property(e => e.MaterialId).HasColumnName("material_id");
            entity.Property(e => e.Quantity).HasPrecision(18, 3).HasColumnName("quantity");
            entity.Property(e => e.UnitId).HasColumnName("unit_id");
            entity.Property(e => e.AllowedWastagePercentage).HasPrecision(5, 2).HasDefaultValue(0m).HasColumnName("allowed_wastage_pct");
            entity.Property(e => e.Notes).HasMaxLength(500).HasColumnName("notes");

            entity.HasOne(d => d.Recipe).WithMany(p => p.Lines)
                .HasForeignKey(d => d.RecipeId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("fk_recipe_lines_recipe");

            entity.HasOne(d => d.Material).WithMany()
                .HasForeignKey(d => d.MaterialId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_recipe_lines_material");

            entity.HasOne(d => d.Unit).WithMany()
                .HasForeignKey(d => d.UnitId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_recipe_lines_unit");
        });

        // ── Phase C2: Production Orders & Allocations ────────────────────────
        modelBuilder.Entity<ProductionOrder>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("production_orders_pkey");
            entity.ToTable("production_orders", t =>
            {
                t.HasCheckConstraint("chk_po_status",
                    "status IN ('DRAFT', 'PENDING_APPROVAL', 'APPROVED', 'IN_PRODUCTION', 'COMPLETED', 'REJECTED', 'CANCELLED')");
                t.HasCheckConstraint("chk_po_diff_users",
                    "approved_by_id IS NULL OR approved_by_id <> created_by_id");
            });

            entity.HasIndex(e => e.OrderNumber, "production_orders_order_number_key").IsUnique();
            entity.HasIndex(e => e.Status, "idx_production_orders_status");
            entity.HasIndex(e => e.RecipeId, "idx_production_orders_recipe_id");
            entity.HasIndex(e => e.CreatedById, "idx_production_orders_created_by");

            entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()").HasColumnName("id");
            entity.Property(e => e.OrderNumber).HasMaxLength(50).HasColumnName("order_number");
            entity.Property(e => e.RecipeId).HasColumnName("recipe_id");
            entity.Property(e => e.RecipeVersion).HasColumnName("recipe_version");
            entity.Property(e => e.PlannedOutputQuantity).HasPrecision(18, 4).HasColumnName("planned_output_quantity");
            entity.Property(e => e.PlannedDate).HasColumnName("planned_date");
            entity.Property(e => e.Status).HasMaxLength(30).HasDefaultValue("DRAFT").HasColumnName("status");
            entity.Property(e => e.CreatedById).HasColumnName("created_by_id");
            entity.Property(e => e.ApprovedById).HasColumnName("approved_by_id");
            entity.Property(e => e.StartedById).HasColumnName("started_by_id");
            entity.Property(e => e.Remarks).HasMaxLength(1000).HasColumnName("remarks");
            entity.Property(e => e.ApprovedAt).HasColumnName("approved_at");
            entity.Property(e => e.StartedAt).HasColumnName("started_at");
            entity.Property(e => e.CompletedAt).HasColumnName("completed_at");
            entity.Property(e => e.CancelledAt).HasColumnName("cancelled_at");
            entity.Property(e => e.RejectedAt).HasColumnName("rejected_at");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()").HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("now()").HasColumnName("updated_at");
            entity.Property(e => e.RowVersion).HasDefaultValue(0).HasColumnName("row_version");

            entity.HasOne(d => d.Recipe).WithMany()
                .HasForeignKey(d => d.RecipeId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_po_recipe");

            entity.HasOne(d => d.CreatedBy).WithMany()
                .HasForeignKey(d => d.CreatedById)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_po_created_by");

            entity.HasOne(d => d.ApprovedBy).WithMany()
                .HasForeignKey(d => d.ApprovedById)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_po_approved_by");

            entity.HasOne(d => d.StartedBy).WithMany()
                .HasForeignKey(d => d.StartedById)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_po_started_by");
        });

        modelBuilder.Entity<ProductionOrderStatusHistory>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("production_order_status_history_pkey");
            entity.ToTable("production_order_status_history");

            entity.HasIndex(e => e.ProductionOrderId, "idx_posh_order_id");

            entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()").HasColumnName("id");
            entity.Property(e => e.ProductionOrderId).HasColumnName("production_order_id");
            entity.Property(e => e.FromStatus).HasMaxLength(30).HasColumnName("from_status");
            entity.Property(e => e.ToStatus).HasMaxLength(30).HasColumnName("to_status");
            entity.Property(e => e.ChangedById).HasColumnName("changed_by_id");
            entity.Property(e => e.ChangedAt).HasDefaultValueSql("now()").HasColumnName("changed_at");
            entity.Property(e => e.Remarks).HasMaxLength(1000).HasColumnName("remarks");

            entity.HasOne(d => d.ProductionOrder).WithMany(p => p.StatusHistories)
                .HasForeignKey(d => d.ProductionOrderId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("fk_posh_order");

            entity.HasOne(d => d.ChangedBy).WithMany()
                .HasForeignKey(d => d.ChangedById)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_posh_user");
        });

        modelBuilder.Entity<ProductionOrderBatchAllocation>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("production_order_batch_allocations_pkey");
            entity.ToTable("production_order_batch_allocations");

            entity.HasIndex(e => e.ProductionOrderId, "idx_poba_order_id");
            entity.HasIndex(e => e.MaterialId, "idx_poba_material_id");
            entity.HasIndex(e => e.BatchId, "idx_poba_batch_id");
            entity.HasIndex(e => e.StockId, "idx_poba_stock_id");
            entity.HasIndex(e => e.Status, "idx_poba_status");

            entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()").HasColumnName("id");
            entity.Property(e => e.ProductionOrderId).HasColumnName("production_order_id");
            entity.Property(e => e.RecipeLineId).HasColumnName("recipe_line_id");
            entity.Property(e => e.MaterialId).HasColumnName("material_id");
            entity.Property(e => e.BatchId).HasColumnName("batch_id");
            entity.Property(e => e.StockId).HasColumnName("stock_id");
            entity.Property(e => e.LocationId).HasColumnName("location_id");
            entity.Property(e => e.Quantity).HasPrecision(18, 4).HasColumnName("quantity");
            entity.Property(e => e.Status).HasMaxLength(20).HasDefaultValue("ACTIVE").HasColumnName("status");
            entity.Property(e => e.AllocatedAt).HasDefaultValueSql("now()").HasColumnName("allocated_at");
            entity.Property(e => e.ReleasedAt).HasColumnName("released_at");
            entity.Property(e => e.ReleaseReason).HasMaxLength(500).HasColumnName("release_reason");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()").HasColumnName("created_at");

            entity.HasOne(d => d.ProductionOrder).WithMany(p => p.Allocations)
                .HasForeignKey(d => d.ProductionOrderId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("fk_poba_order");

            entity.HasOne(d => d.RecipeLine).WithMany()
                .HasForeignKey(d => d.RecipeLineId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_poba_recipe_line");

            entity.HasOne(d => d.Material).WithMany()
                .HasForeignKey(d => d.MaterialId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_poba_material");

            entity.HasOne(d => d.Batch).WithMany()
                .HasForeignKey(d => d.BatchId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_poba_batch");

            entity.HasOne(d => d.Stock).WithMany()
                .HasForeignKey(d => d.StockId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_poba_stock");

            entity.HasOne(d => d.Location).WithMany()
                .HasForeignKey(d => d.LocationId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_poba_location");
        });
    }
}
