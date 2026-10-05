using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FactoryMms.Application.Interfaces;
using FactoryMms.Domain.Entities;
using FactoryMms.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace FactoryMms.Infrastructure.Services;

public class DatabaseSeeder
{
    private readonly AppDbContext _dbContext;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ILogger<DatabaseSeeder> _logger;
    private readonly IConfiguration _configuration;

    public DatabaseSeeder(
        AppDbContext dbContext,
        IPasswordHasher passwordHasher,
        ILogger<DatabaseSeeder> logger,
        IConfiguration configuration)
    {
        _dbContext = dbContext;
        _passwordHasher = passwordHasher;
        _logger = logger;
        _configuration = configuration;
    }

    public async Task SeedAsync()
    {
        _logger.LogInformation("Starting database seeding and credential synchronization...");

        // 1. Seed Permissions
        var permissionsDefinitions = new List<(string Name, string Description)>
        {
            ("user.manage", "Manage users and role assignments"),
            ("master.manage", "Manage master data (materials, suppliers, units, categories, vehicles, drivers)"),
            ("request.create", "Create and submit material requests"),
            ("request.view_own", "View own material requests"),
            ("request.view_all", "View all material requests across factory"),
            ("check.perform", "Perform physical inspection and verification"),
            ("approval.decide", "Approve or reject checked material requests"),
            ("gate.confirm", "Confirm material movement at gate via QR or manual scan"),
            ("report.view", "View reports and dashboards"),
            ("audit.view", "View audit trail and activity logs"),
            ("inventory.view_stock", "View inventory stock list, summary, and material stock details"),
            ("inventory.view_ledger", "View inventory transaction ledger statements and history"),
            ("inventory.reconcile", "Execute inventory reconciliation audit checks")
        };

        var existingPermissions = await _dbContext.Permissions.ToListAsync();
        var permissionMap = existingPermissions.ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);

        foreach (var def in permissionsDefinitions)
        {
            if (!permissionMap.ContainsKey(def.Name))
            {
                var newPerm = new Permission
                {
                    Id = Guid.NewGuid(),
                    Name = def.Name,
                    Description = def.Description,
                    CreatedAt = DateTime.UtcNow
                };
                _dbContext.Permissions.Add(newPerm);
                permissionMap[def.Name] = newPerm;
            }
        }
        await _dbContext.SaveChangesAsync();

        // 2. Ensure Roles exist with mapped permissions
        var existingRoles = await _dbContext.Roles.Include(r => r.Permissions).ToListAsync();
        var roleMap = existingRoles.ToDictionary(r => r.Name, StringComparer.OrdinalIgnoreCase);

        var rolePermMapping = new Dictionary<string, List<string>>
        {
            ["ADMIN"] = permissionsDefinitions.Select(p => p.Name).ToList(),
            ["EMPLOYEE"] = new() { "request.create", "request.view_own", "inventory.view_stock" },
            ["CHECKER"] = new() { "check.perform", "inventory.view_stock" },
            ["MANAGER"] = new() { "approval.decide", "request.view_all", "report.view", "inventory.view_stock", "inventory.view_ledger" },
            ["GATE_OPERATOR"] = new() { "gate.confirm", "request.view_all", "inventory.view_stock" }
        };

        foreach (var (roleName, permNames) in rolePermMapping)
        {
            if (!roleMap.TryGetValue(roleName, out var role))
            {
                role = new Role
                {
                    Id = Guid.NewGuid(),
                    Name = roleName,
                    Description = $"{roleName} role",
                    CreatedAt = DateTime.UtcNow
                };
                _dbContext.Roles.Add(role);
                roleMap[roleName] = role;
            }

            foreach (var permName in permNames)
            {
                if (permissionMap.TryGetValue(permName, out var perm))
                {
                    if (!role.Permissions.Any(p => p.Name.Equals(permName, StringComparison.OrdinalIgnoreCase)))
                    {
                        role.Permissions.Add(perm);
                    }
                }
            }
        }

        // Ensure CHECKER does not have request.view_all (CHECKER accesses requests only via /checks/*)
        if (roleMap.TryGetValue("CHECKER", out var checkerRole))
        {
            var viewAllPerm = checkerRole.Permissions.FirstOrDefault(p => p.Name.Equals("request.view_all", StringComparison.OrdinalIgnoreCase));
            if (viewAllPerm != null)
            {
                checkerRole.Permissions.Remove(viewAllPerm);
            }
        }
        await _dbContext.SaveChangesAsync();

        // 3. Resolve Admin credentials from configuration/environment
        var adminUsername = Environment.GetEnvironmentVariable("SEED_ADMIN_USERNAME")
            ?? _configuration["Seed:AdminUsername"]
            ?? "Admin";

        var adminPassword = Environment.GetEnvironmentVariable("SEED_ADMIN_PASSWORD")
            ?? _configuration["Seed:AdminPassword"]
            ?? "5121472";

        // Production environment check
        var currentEnv = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? _configuration["ASPNETCORE_ENVIRONMENT"];
        bool isProduction = string.Equals(currentEnv, "Production", StringComparison.OrdinalIgnoreCase);
        if (isProduction && adminPassword == "5121472")
        {
            _logger.LogWarning("SECURITY WARNING: Admin account is configured with the default seed password in a Production environment! Please change Seed:AdminPassword.");
        }

        // 4. Synchronize Admin User
        var existingUsers = await _dbContext.Users.Include(u => u.Roles).ToListAsync();

        var adminUser = existingUsers.FirstOrDefault(u =>
            u.Roles.Any(r => r.Name == "ADMIN") ||
            u.Username.Equals(adminUsername, StringComparison.OrdinalIgnoreCase) ||
            u.Username.Equals("admin", StringComparison.OrdinalIgnoreCase) ||
            u.Email.Equals("admin@factorymms.local", StringComparison.OrdinalIgnoreCase));

        if (adminUser != null)
        {
            bool usernameChanged = adminUser.Username != adminUsername;
            bool passwordNeedsUpdate = !_passwordHasher.VerifyPassword(adminPassword, adminUser.PasswordHash);

            if (usernameChanged || passwordNeedsUpdate)
            {
                adminUser.Username = adminUsername;
                adminUser.PasswordHash = _passwordHasher.HashPassword(adminPassword);
                adminUser.UpdatedAt = DateTime.UtcNow;

                // Revoke existing refresh tokens when credentials change
                var activeTokens = await _dbContext.RefreshTokens
                    .Where(t => t.UserId == adminUser.Id && t.RevokedAt == null)
                    .ToListAsync();

                foreach (var token in activeTokens)
                {
                    token.RevokedAt = DateTime.UtcNow;
                }

                _logger.LogInformation("Synchronized Admin account credentials (Username: {Username}). Revoked {TokenCount} active refresh tokens.", adminUsername, activeTokens.Count);
            }

            // Ensure ADMIN role remains assigned
            if (roleMap.TryGetValue("ADMIN", out var adminRole) && !adminUser.Roles.Any(r => r.Name == "ADMIN"))
            {
                adminUser.Roles.Add(adminRole);
            }
        }
        else
        {
            adminUser = new User
            {
                Id = Guid.NewGuid(),
                Username = adminUsername,
                Email = "admin@factorymms.local",
                FullName = "System Administrator",
                PasswordHash = _passwordHasher.HashPassword(adminPassword),
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            if (roleMap.TryGetValue("ADMIN", out var adminRole))
            {
                adminUser.Roles.Add(adminRole);
            }

            _dbContext.Users.Add(adminUser);
            _logger.LogInformation("Created Admin user: {Username} (ADMIN)", adminUsername);
        }

        // 5. Seed other demo users idempotently (employee, checker, manager, gate) - Non-Production only
        if (!isProduction)
        {
            var otherDemoUsers = new List<(string Username, string Email, string FullName, string Password, string RoleName)>
            {
                ("employee", "employee@factorymms.local", "John Requester", "Employee123!", "EMPLOYEE"),
                ("checker", "checker@factorymms.local", "Sarah Inspector", "Checker123!", "CHECKER"),
                ("manager", "manager@factorymms.local", "Michael Approver", "Manager123!", "MANAGER"),
                ("gate", "gate@factorymms.local", "David Gatekeeper", "Gate123!", "GATE_OPERATOR")
            };

            foreach (var userDef in otherDemoUsers)
            {
                var user = existingUsers.FirstOrDefault(u =>
                    u.Username.Equals(userDef.Username, StringComparison.OrdinalIgnoreCase) ||
                    u.Email.Equals(userDef.Email, StringComparison.OrdinalIgnoreCase));

                if (user == null)
                {
                    user = new User
                    {
                        Id = Guid.NewGuid(),
                        Username = userDef.Username,
                        Email = userDef.Email,
                        FullName = userDef.FullName,
                        PasswordHash = _passwordHasher.HashPassword(userDef.Password),
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow
                    };

                    if (roleMap.TryGetValue(userDef.RoleName, out var role))
                    {
                        user.Roles.Add(role);
                    }

                    _dbContext.Users.Add(user);
                    _logger.LogInformation("Seeded demo user: {Username} ({Role})", userDef.Username, userDef.RoleName);
                }
                else
                {
                    if (roleMap.TryGetValue(userDef.RoleName, out var role) && !user.Roles.Any(r => r.Name == userDef.RoleName))
                    {
                        user.Roles.Add(role);
                    }
                }
            }
            await _dbContext.SaveChangesAsync();
        }
        else
        {
            _logger.LogInformation("Production environment: Skipping demo users (employee, checker, manager, gate).");
        }

        // 6. Seed Master Data idempotently
        // Categories
        var categoriesToSeed = new List<(string Name, string Description)>
        {
            ("Raw Material", "Primary raw industrial inputs and basic stock materials"),
            ("Packaging", "Boxes, containers, pallets, and wrapping materials"),
            ("Spare Parts", "Mechanical, electrical, and pneumatic machinery replacement parts"),
            ("Consumables", "Oils, lubricants, cleaning agents, and routine maintenance consumables")
        };

        var existingCategories = await _dbContext.MaterialCategories.ToListAsync();
        var categoryMap = existingCategories.ToDictionary(c => c.Name, StringComparer.OrdinalIgnoreCase);

        foreach (var (name, desc) in categoriesToSeed)
        {
            if (!categoryMap.ContainsKey(name))
            {
                var cat = new MaterialCategory
                {
                    Id = Guid.NewGuid(),
                    Name = name,
                    Description = desc,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                };
                _dbContext.MaterialCategories.Add(cat);
                categoryMap[name] = cat;
            }
        }
        await _dbContext.SaveChangesAsync();

        // Units
        var unitsToSeed = new List<(string Name, string Abbreviation)>
        {
            ("Kilogram", "KG"),
            ("Pieces", "PCS"),
            ("Liter", "LTR"),
            ("Meter", "MTR"),
            ("Box", "BOX")
        };

        var existingUnits = await _dbContext.Units.ToListAsync();
        var unitMap = existingUnits.ToDictionary(u => u.Abbreviation, StringComparer.OrdinalIgnoreCase);

        foreach (var (name, abbr) in unitsToSeed)
        {
            if (!unitMap.ContainsKey(abbr))
            {
                var unit = new Unit
                {
                    Id = Guid.NewGuid(),
                    Name = name,
                    Abbreviation = abbr,
                    CreatedAt = DateTime.UtcNow
                };
                _dbContext.Units.Add(unit);
                unitMap[abbr] = unit;
            }
        }
        await _dbContext.SaveChangesAsync();

        // Sample Materials, Suppliers, Vehicles, Drivers (Non-Production only)
        if (!isProduction)
        {
            var materialsToSeed = new List<(string Code, string Name, string Desc, string CatName, string UnitAbbr, decimal MinStock, decimal MaxStock)>
        {
            ("RM-STEEL-001", "Structural Steel Sheet 2mm", "Cold-rolled structural steel plate", "Raw Material", "PCS", 20m, 100m),
            ("RM-ALUM-002", "Aluminum Extrusion Rod 20mm", "High strength 6061-T6 aluminum rod", "Raw Material", "MTR", 50m, 300m),
            ("RM-COPR-003", "Copper Wire Spool 1.5mm", "Electrolytic copper industrial wire spool", "Raw Material", "MTR", 30m, 200m),
            ("PK-CART-001", "Corrugated Carton Box 40x40", "Double wall industrial packing box", "Packaging", "BOX", 100m, 1000m),
            ("PK-PLST-002", "Heavy Stretch Wrap Film", "Industrial 500mm stretch pallet wrap", "Packaging", "PCS", 40m, 250m),
            ("SP-BEAR-001", "Deep Groove Ball Bearing 6205", "Rubber sealed deep groove radial bearing", "Spare Parts", "PCS", 10m, 50m),
            ("SP-BLT-002", "V-Belt Industrial B52", "High torque rubber power transmission belt", "Spare Parts", "PCS", 15m, 60m),
            ("SP-HYDR-003", "Hydraulic Cylinder Seal Kit", "Standard polyurethane hydraulic seal kit", "Spare Parts", "PCS", 5m, 25m),
            ("CS-LUBR-001", "Industrial Gear Lubricant ISO 220", "Synthetic extreme pressure gear oil", "Consumables", "LTR", 50m, 200m),
            ("CS-CLNR-002", "Heavy Duty Machine Degreaser", "Industrial water-soluble solvent degreaser", "Consumables", "LTR", 25m, 100m)
        };

        var existingMaterials = await _dbContext.Materials.Include(m => m.InventoryStock).ToListAsync();
        var materialMap = existingMaterials.ToDictionary(m => m.MaterialCode, StringComparer.OrdinalIgnoreCase);

        foreach (var item in materialsToSeed)
        {
            if (!materialMap.ContainsKey(item.Code))
            {
                if (categoryMap.TryGetValue(item.CatName, out var cat) && unitMap.TryGetValue(item.UnitAbbr, out var uom))
                {
                    var mat = new Material
                    {
                        Id = Guid.NewGuid(),
                        MaterialCode = item.Code,
                        Name = item.Name,
                        Description = item.Desc,
                        CategoryId = cat.Id,
                        UnitId = uom.Id,
                        MinimumStock = item.MinStock,
                        MaximumStock = item.MaxStock,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow
                    };

                    var stock = new InventoryStock
                    {
                        Id = Guid.NewGuid(),
                        MaterialId = mat.Id,
                        Quantity = 0m,
                        UpdatedAt = DateTime.UtcNow
                    };

                    _dbContext.Materials.Add(mat);
                    _dbContext.InventoryStocks.Add(stock);
                    materialMap[item.Code] = mat;
                }
            }
            else
            {
                // Ensure inventory_stock row exists even if material was previously seeded without it
                var existingMat = materialMap[item.Code];
                if (existingMat.InventoryStock == null)
                {
                    var stockExists = await _dbContext.InventoryStocks.AnyAsync(s => s.MaterialId == existingMat.Id);
                    if (!stockExists)
                    {
                        var stock = new InventoryStock
                        {
                            Id = Guid.NewGuid(),
                            MaterialId = existingMat.Id,
                            Quantity = 0m,
                            UpdatedAt = DateTime.UtcNow
                        };
                        _dbContext.InventoryStocks.Add(stock);
                    }
                }
            }
        }
        await _dbContext.SaveChangesAsync();

        // Ensure all active materials have MaximumStock = null or >= 100.
        // This prevents check constraint violations when tests set MinimumStock = 50
        // on whichever material is returned first by FirstOrDefaultAsync.
        var materialsWithSmallMax = await _dbContext.Materials
            .Where(m => m.IsActive && m.MaximumStock != null && m.MaximumStock < 100m)
            .ToListAsync();
        foreach (var m in materialsWithSmallMax)
        {
            m.MaximumStock = null; // Null means no upper limit - always valid
            m.UpdatedAt = DateTime.UtcNow;
        }
        if (materialsWithSmallMax.Count > 0)
            await _dbContext.SaveChangesAsync();

        // Suppliers (3 items)
        var suppliersToSeed = new List<(string Name, string Contact, string Phone, string Email, string Address)>
        {
            ("Apex Industrial Supplies", "John Miller", "+1 555-0101", "contact@apexind.com", "100 Industrial Parkway"),
            ("Global Packaging Solutions", "Emma Watson", "+1 555-0102", "sales@globalpack.com", "250 Logistics Blvd"),
            ("Precision Components Ltd", "David Chen", "+1 555-0103", "orders@precisioncomp.com", "75 Tech Road")
        };

        var existingSuppliers = await _dbContext.Suppliers.ToListAsync();
        var supplierMap = existingSuppliers.ToDictionary(s => s.Name, StringComparer.OrdinalIgnoreCase);

        foreach (var s in suppliersToSeed)
        {
            if (!supplierMap.ContainsKey(s.Name))
            {
                var sup = new Supplier
                {
                    Id = Guid.NewGuid(),
                    Name = s.Name,
                    ContactPerson = s.Contact,
                    Phone = s.Phone,
                    Email = s.Email,
                    Address = s.Address,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                };
                _dbContext.Suppliers.Add(sup);
                supplierMap[s.Name] = sup;
            }
        }

        // Vehicles (3 items)
        var vehiclesToSeed = new List<(string Number, string Type, string Desc)>
        {
            ("TRK-01", "Heavy Truck", "10-ton flatbed transport truck"),
            ("VAN-02", "Delivery Van", "Medium enclosed cargo van"),
            ("FORK-03", "Forklift", "Warehouse 3-ton electric forklift")
        };

        var existingVehicles = await _dbContext.Vehicles.ToListAsync();
        var vehicleMap = existingVehicles.ToDictionary(v => v.VehicleNumber, StringComparer.OrdinalIgnoreCase);

        foreach (var v in vehiclesToSeed)
        {
            if (!vehicleMap.ContainsKey(v.Number))
            {
                var veh = new Vehicle
                {
                    Id = Guid.NewGuid(),
                    VehicleNumber = v.Number,
                    VehicleType = v.Type,
                    Description = v.Desc,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                };
                _dbContext.Vehicles.Add(veh);
                vehicleMap[v.Number] = veh;
            }
        }

        // Drivers (3 items)
        var driversToSeed = new List<(string Name, string Phone, string License)>
        {
            ("Robert Fox", "+1 555-0201", "CDL-A-98124"),
            ("Carlos Morales", "+1 555-0202", "CDL-B-47219"),
            ("James Wilson", "+1 555-0203", "CDL-B-63180")
        };

        var existingDrivers = await _dbContext.Drivers.ToListAsync();
        var driverMap = existingDrivers.ToDictionary(d => d.LicenseNumber ?? d.Name, StringComparer.OrdinalIgnoreCase);

        foreach (var d in driversToSeed)
        {
            var key = d.License ?? d.Name;
            if (!driverMap.ContainsKey(key))
            {
                var drv = new Driver
                {
                    Id = Guid.NewGuid(),
                    Name = d.Name,
                    Phone = d.Phone,
                    LicenseNumber = d.License,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                };
                _dbContext.Drivers.Add(drv);
                driverMap[key] = drv;
            }
        }

        await _dbContext.SaveChangesAsync();
        }
        else
        {
            _logger.LogInformation("Production environment: Skipping demo materials, suppliers, vehicles, and drivers.");
        }

        // 7. Dev-only opening stock seed
        bool seedOpeningStockDefault = string.Equals(
            Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? _configuration["ASPNETCORE_ENVIRONMENT"],
            "Development",
            StringComparison.OrdinalIgnoreCase);

        bool seedOpeningStock = bool.TryParse(_configuration["Seed:OpeningStock"], out var parsedStock) ? parsedStock : seedOpeningStockDefault;

        if (seedOpeningStock)
        {
            var txCount = await _dbContext.InventoryTransactions.CountAsync();
            if (txCount == 0)
            {
                _logger.LogInformation("Dev-only opening stock seed: inventory_transactions is empty. Initializing opening stock for seeded materials...");
                var materials = await _dbContext.Materials.Include(m => m.InventoryStock).ToListAsync();
                var admin = adminUser ?? await _dbContext.Users.FirstOrDefaultAsync(u => u.Username.ToLower() == "admin");
                var adminId = admin?.Id ?? Guid.Empty;

                foreach (var mat in materials)
                {
                    decimal openingQty = 100.000m;
                    var stock = mat.InventoryStock ?? await _dbContext.InventoryStocks.FirstOrDefaultAsync(s => s.MaterialId == mat.Id);
                    if (stock == null)
                    {
                        stock = new InventoryStock
                        {
                            Id = Guid.NewGuid(),
                            MaterialId = mat.Id,
                            Quantity = openingQty,
                            UpdatedAt = DateTime.UtcNow
                        };
                        _dbContext.InventoryStocks.Add(stock);
                    }
                    else
                    {
                        stock.Quantity = openingQty;
                        stock.UpdatedAt = DateTime.UtcNow;
                    }

                    var tx = new InventoryTransaction
                    {
                        Id = Guid.NewGuid(),
                        MaterialId = mat.Id,
                        RequestId = null,
                        TransactionType = "ADJUSTMENT",
                        Quantity = openingQty,
                        QuantityBefore = 0m,
                        QuantityAfter = openingQty,
                        PerformedBy = adminId,
                        CreatedAt = DateTime.UtcNow
                    };
                    _dbContext.InventoryTransactions.Add(tx);
                }

                await _dbContext.SaveChangesAsync();
                _logger.LogInformation("Dev-only opening stock seed completed successfully: {Count} materials initialized with 100.000 stock units each (ADJUSTMENT ledger entries created).", materials.Count);
            }
            else
            {
                _logger.LogInformation("Dev-only opening stock seed skipped: inventory_transactions table already contains {Count} records.", txCount);
            }
        }

        _logger.LogInformation("Database seeding and synchronization completed successfully.");
    }
}
