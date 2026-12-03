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
            ("inventory.reconcile", "Execute inventory reconciliation audit checks"),
            ("inventory.adjust", "Request and decide inventory stock adjustments"),
            // Phase C1: Recipe (BOM) & Production
            ("recipe.manage", "Create, edit, activate, and retire product recipes (BOM)"),
            ("production.create", "Create and execute production orders"),
            ("production.view", "View production orders and recipe requirements")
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
            ["ADMIN"] = new()
            {
                "user.manage", "master.manage", "request.create", "request.view_own", "request.view_all",
                "report.view", "audit.view", "inventory.view_stock", "inventory.view_ledger", "inventory.reconcile", "inventory.adjust",
                "recipe.manage", "production.view"
            },
            ["EMPLOYEE"] = new() { "request.create", "request.view_own", "inventory.view_stock" },
            ["CHECKER"] = new() { "check.perform", "inventory.view_stock" },
            ["MANAGER"] = new() { "approval.decide", "request.view_all", "report.view", "inventory.view_stock", "inventory.view_ledger", "production.view" },
            ["GATE_OPERATOR"] = new() { "gate.confirm", "request.view_all", "inventory.view_stock" },
            ["PRODUCTION"] = new() { "production.create", "production.view", "inventory.view_stock" }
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

        // Segregation cleanup: Ensure ADMIN does NOT have check.perform, approval.decide, gate.confirm, or production.create
        if (roleMap.TryGetValue("ADMIN", out var adminRoleObj))
        {
            var segPerms = adminRoleObj.Permissions
                .Where(p => p.Name is "check.perform" or "approval.decide" or "gate.confirm" or "production.create")
                .ToList();
            foreach (var sp in segPerms)
            {
                adminRoleObj.Permissions.Remove(sp);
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

        // Environment check
        var currentEnv = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? _configuration["ASPNETCORE_ENVIRONMENT"];
        bool isProduction = string.Equals(currentEnv, "Production", StringComparison.OrdinalIgnoreCase);
        // Demo data (materials, suppliers, vehicles, drivers, locations) seeds ONLY in Development or Testing.
        // Categories and units seed everywhere (they are small reference data, not demo data).
        // Under NO circumstances may demo data seed in Production, even if TEST_RUN=true.
        bool isDevelopmentOrTesting = !isProduction && (
            string.Equals(currentEnv, "Development", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(currentEnv, "Testing", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(Environment.GetEnvironmentVariable("TEST_RUN"), "true", StringComparison.OrdinalIgnoreCase));
        
        var forceChangeConfig = _configuration["Security:ForcePasswordChangeOnSeed"];
        bool forcePasswordChange = false;
        if (!string.IsNullOrWhiteSpace(forceChangeConfig))
        {
            bool.TryParse(forceChangeConfig, out forcePasswordChange);
        }
        else if (isProduction)
        {
            forcePasswordChange = true;
        }

        if (isProduction && (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SEED_ADMIN_PASSWORD")) || adminPassword == "5121472"))
        {
            throw new InvalidOperationException("SEED_ADMIN_PASSWORD environment variable must be set to a secure custom password in Production.");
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
                MustChangePassword = forcePasswordChange,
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

        // 5. Seed other demo users idempotently (employee, checker, manager, gate, gate2, testops) - Development/Testing only
        if (isDevelopmentOrTesting)
        {
            // Create test-only multi-role role for segregation scenarios
            if (!roleMap.TryGetValue("TESTOPS", out var testOpsRole))
            {
                testOpsRole = new Role
                {
                    Id = Guid.NewGuid(),
                    Name = "TESTOPS",
                    Description = "Test-only multi-role operator for segregation testing",
                    CreatedAt = DateTime.UtcNow
                };
                _dbContext.Roles.Add(testOpsRole);
                roleMap["TESTOPS"] = testOpsRole;
            }

            var testOpsPerms = new[] { "request.create", "check.perform", "approval.decide", "gate.confirm", "inventory.view_stock" };
            foreach (var permName in testOpsPerms)
            {
                if (permissionMap.TryGetValue(permName, out var perm) && !testOpsRole.Permissions.Any(p => p.Name.Equals(permName, StringComparison.OrdinalIgnoreCase)))
                {
                    testOpsRole.Permissions.Add(perm);
                }
            }

            var otherDemoUsers = new List<(string Username, string Email, string FullName, string Password, string RoleName)>
            {
                ("employee", "employee@factorymms.local", "John Requester", "Employee123!", "EMPLOYEE"),
                ("checker", "checker@factorymms.local", "Sarah Inspector", "Checker123!", "CHECKER"),
                ("manager", "manager@factorymms.local", "Michael Approver", "Manager123!", "MANAGER"),
                ("gate", "gate@factorymms.local", "David Gatekeeper", "Gate123!", "GATE_OPERATOR"),
                ("gate2", "gate2@factorymms.local", "Second Gatekeeper", "Gate2User123!", "GATE_OPERATOR"),
                ("testops", "testops@factorymms.local", "Test Ops MultiRole", "TestOps123!", "TESTOPS"),
                ("production", "production@factorymms.local", "Paul Production", "Production123!", "PRODUCTION")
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
                        MustChangePassword = false,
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
            _logger.LogInformation("Production environment: Skipping demo users.");
        }

        // 6. Seed Master Data idempotently
        // Categories — Sweets & Bakery domain
        var categoriesToSeed = new List<(string Name, string Description)>
        {
            ("Flour & Grains",       "Wheat flour, maida, semolina, corn flour, oats, rice flour"),
            ("Sugar & Sweeteners",   "Refined sugar, brown sugar, jaggery, glucose syrup, honey, stevia"),
            ("Dairy & Fats",         "Butter, ghee, milk powder, condensed milk, cream, vegetable shortening"),
            ("Flavours & Essences",  "Vanilla, cardamom, rose water, food colours, emulsifiers"),
            ("Nuts & Dry Fruits",    "Almonds, cashews, pistachios, raisins, dates"),
            ("Leavening & Additives","Baking powder, baking soda, yeast, salt, citric acid, preservatives"),
            ("Oils & Liquids",       "Refined oil, coconut oil, water, liquid glucose"),
            ("Packaging",            "Boxes, trays, foil wraps, poly bags, labels, ribbons"),
            ("Finished Goods",       "Packaged mithai, cakes, rusks, biscuits, bread, namkeen"),
            ("Semi-Finished",        "Dough, batter, pre-mix, partially cooked items")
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

        // Units — Sweets & Bakery (Exactly 9 required units: kg, g, l, ml, pcs, dozen, tray, box, carton)
        var unitsToSeed = new List<(string Name, string Abbreviation, string UnitType)>
        {
            ("Kilogram",   "KG",   "WEIGHT_VOLUME"),
            ("Gram",       "G",    "WEIGHT_VOLUME"),
            ("Liter",      "L",    "WEIGHT_VOLUME"),
            ("Milliliter", "ML",   "WEIGHT_VOLUME"),
            ("Pieces",     "PCS",  "COUNTED"),
            ("Dozen",      "DOZ",  "COUNTED"),
            ("Tray",       "TRAY", "COUNTED"),
            ("Box",        "BOX",  "COUNTED"),
            ("Carton",     "CTN",  "COUNTED")
        };

        var existingUnits = await _dbContext.Units.ToListAsync();

        foreach (var (name, abbr, uType) in unitsToSeed)
        {
            // Match either by Name or by Abbreviation (handles legacy GM->G, LTR->L, TRY->TRAY)
            var unit = existingUnits.FirstOrDefault(u =>
                u.Name.Equals(name, StringComparison.OrdinalIgnoreCase) ||
                u.Abbreviation.Equals(abbr, StringComparison.OrdinalIgnoreCase));

            if (unit == null)
            {
                unit = new Unit
                {
                    Id = Guid.NewGuid(),
                    Name = name,
                    Abbreviation = abbr,
                    UnitType = uType,
                    CreatedAt = DateTime.UtcNow
                };
                _dbContext.Units.Add(unit);
                existingUnits.Add(unit);
            }
            else
            {
                if (unit.Name != name)
                {
                    unit.Name = name;
                }
                if (unit.Abbreviation != abbr)
                {
                    unit.Abbreviation = abbr;
                }
                if (unit.UnitType != uType)
                {
                    unit.UnitType = uType;
                }
            }
        }
        await _dbContext.SaveChangesAsync();

        var unitMap = existingUnits.ToDictionary(u => u.Abbreviation, StringComparer.OrdinalIgnoreCase);

        // Seed standard global conversions (1 KG = 1000 G, 1 L = 1000 ML, 1 DOZ = 12 PCS)
        var conversionsToSeed = new List<(string FromAbbr, string ToAbbr, decimal Factor)>
        {
            ("KG",  "G",   1000m),
            ("L",   "ML",  1000m),
            ("DOZ", "PCS", 12m)
        };

        // Also add aliases for legacy "GM" / "LTR" if those unit rows exist in database
        if (unitMap.ContainsKey("GM"))
        {
            conversionsToSeed.Add(("KG", "GM", 1000m));
        }
        if (unitMap.ContainsKey("LTR"))
        {
            conversionsToSeed.Add(("LTR", "ML", 1000m));
        }

        var existingConversions = await _dbContext.UnitConversions.Where(uc => uc.MaterialId == null).ToListAsync();
        foreach (var (fromAbbr, toAbbr, factor) in conversionsToSeed)
        {
            if (unitMap.TryGetValue(fromAbbr, out var fromUnit) && unitMap.TryGetValue(toAbbr, out var toUnit))
            {
                var exists = existingConversions.Any(c => c.FromUnitId == fromUnit.Id && c.ToUnitId == toUnit.Id);
                if (!exists)
                {
                    var newUc = new UnitConversion
                    {
                        Id = Guid.NewGuid(),
                        FromUnitId = fromUnit.Id,
                        ToUnitId = toUnit.Id,
                        MaterialId = null,
                        Factor = factor,
                        CreatedAt = DateTime.UtcNow
                    };
                    _dbContext.UnitConversions.Add(newUc);
                    existingConversions.Add(newUc);
                }
            }
        }
        await _dbContext.SaveChangesAsync();

        // Sample Materials, Suppliers, Vehicles, Drivers, StorageLocations (Development/Testing only)
        if (isDevelopmentOrTesting)
        {
            // Sample Materials for Sweets & Bakery — Non-Production only
            var materialsToSeed = new List<(string Code, string Name, string Desc, string CatName, string UnitAbbr, decimal MinStock, decimal MaxStock, string MatType, bool IsPerishable, int? ShelfLife, string StorageType)>
        {
            // Flour & Grains
            ("RM-FLR-001", "Wheat Flour (Maida)",      "Refined white wheat flour for bakery products",       "Flour & Grains",       "KG",   50m,  500m, "RAW_MATERIAL", true,  30,  "DRY"),
            ("RM-FLR-002", "Whole Wheat Atta",          "Stone-ground whole wheat flour",                     "Flour & Grains",       "KG",   30m,  300m, "RAW_MATERIAL", true,  45,  "DRY"),
            ("RM-FLR-003", "Semolina (Suji)",           "Coarse wheat semolina for halwa and namkeen",         "Flour & Grains",       "KG",   20m,  200m, "RAW_MATERIAL", true,  60,  "DRY"),
            ("RM-FLR-004", "Gram Flour (Besan)",        "Fine stone-ground chickpea gram flour",              "Flour & Grains",       "KG",   30m,  300m, "RAW_MATERIAL", true,  60,  "DRY"),
            // Sugar & Sweeteners
            ("RM-SUG-001", "Refined White Sugar",        "Food-grade refined cane sugar",                      "Sugar & Sweeteners",   "KG",   100m, 1000m,"RAW_MATERIAL", false, null,"DRY"),
            ("RM-SUG-002", "Jaggery (Gur)",              "Unrefined cane sugar jaggery blocks",                "Sugar & Sweeteners",   "KG",   50m,  500m, "RAW_MATERIAL", true,  90,  "DRY"),
            ("RM-SUG-003", "Glucose Syrup",              "Liquid glucose for confectionery binding",           "Sugar & Sweeteners",   "KG",   20m,  200m, "RAW_MATERIAL", true,  180, "DRY"),
            // Dairy & Fats
            ("RM-DRY-001", "Full Cream Milk Powder",     "Spray-dried full-fat milk powder",                   "Dairy & Fats",         "KG",   25m,  250m, "RAW_MATERIAL", true,  270, "DRY"),
            ("RM-DRY-002", "Unsalted Butter",             "Pasteurized cream unsalted butter",                  "Dairy & Fats",         "KG",   20m,  150m, "RAW_MATERIAL", true,  30,  "COLD"),
            ("RM-DRY-003", "Pure Desi Ghee",              "Cow milk clarified butter",                          "Dairy & Fats",         "KG",   30m,  300m, "RAW_MATERIAL", true,  180, "DRY"),
            // Flavours & Essences
            ("RM-FLV-001", "Cocoa Powder",                "Dutch processed unsweetened cocoa powder",           "Flavours & Essences",  "KG",   10m,  100m, "RAW_MATERIAL", true,  365, "DRY"),
            ("RM-FLV-002", "Green Cardamom (Elaichi)",     "Aromatic green cardamom seed powder",                "Flavours & Essences",  "KG",   2m,   20m,  "RAW_MATERIAL", true,  365, "DRY"),
            // Nuts & Dry Fruits
            ("RM-NUT-001", "Cashew Nuts (W320)",          "Whole white cashew kernels grade W320",              "Nuts & Dry Fruits",    "KG",   10m,  100m, "RAW_MATERIAL", true,  365, "DRY"),
            ("RM-NUT-002", "Almonds (Mamra)",             "Premium mamra almonds",                              "Nuts & Dry Fruits",    "KG",   10m,  100m, "RAW_MATERIAL", true,  365, "DRY"),
            ("RM-NUT-003", "Pistachio Kernels",           "Shelled green pistachio kernels",                   "Nuts & Dry Fruits",    "KG",   5m,   50m,  "RAW_MATERIAL", true,  365, "DRY"),
            // Leavening
            ("RM-LEV-001", "Baking Powder",               "Double-acting baking powder",                        "Leavening & Additives","KG",   5m,   50m,  "RAW_MATERIAL", false, null,"DRY"),
            ("RM-LEV-002", "Instant Dry Yeast",            "Instant active dried yeast for bread",               "Leavening & Additives","KG",   5m,   50m,  "RAW_MATERIAL", true,  365, "DRY"),
            // Packaging
            ("PK-BOX-001", "Mithai Box 250g",              "Printed cardboard sweet box with insert",           "Packaging",            "PCS",  500m, 5000m,"PACKAGING",    false, null,"DRY"),
            ("PK-BOX-002", "Cake Box 500g",                "White windowed cake box",                           "Packaging",            "PCS",  300m, 3000m,"PACKAGING",    false, null,"DRY"),
            ("PK-PLY-001", "BOPP Poly Bag (Small)",        "Heat-sealable BOPP transparent bag 100g",           "Packaging",            "PCS",  1000m,10000m,"PACKAGING",   false, null,"DRY"),
            // Semi-Finished
            ("SF-DGH-001", "Bread Dough",                 "Fermented whole wheat bakery dough",                 "Semi-Finished",        "KG",   50m,  500m, "SEMI_FINISHED",true,  2,   "COLD"),
            // Finished Goods
            ("FG-CAK-001", "Chocolate Cake 500g",         "Rich Dutch chocolate frosted sponge cake",           "Finished Goods",       "PCS",  20m,  200m, "FINISHED_GOOD",true,  5,   "COLD"),
            ("FG-MIT-001", "Kaju Katli 250g Pack",         "Cashew fudge sweet 250g retail pack",               "Finished Goods",       "PCS",  100m, 2000m,"FINISHED_GOOD",true,  7,   "AMBIENT"),
            ("FG-MIT-002", "Gulab Jamun Tin 1kg",          "Gulab jamun in sugar syrup 1kg tin",                "Finished Goods",       "PCS",  50m,  1000m,"FINISHED_GOOD",true,  90,  "AMBIENT"),
            ("FG-MIT-003", "Kaju Barfi 250g Pack",         "Traditional cashew and silver leaf barfi",           "Finished Goods",       "PCS",  30m,  500m, "FINISHED_GOOD",true,  14,  "AMBIENT"),
            ("FG-MIT-004", "Besan Ladoo 250g Pack",        "Roasted gram flour sweet roundels with cardamom",    "Finished Goods",       "PCS",  40m,  600m, "FINISHED_GOOD",true,  21,  "AMBIENT"),
            ("FG-BRD-001", "Whole Wheat Bread Loaf",       "Sliced whole wheat bread 400g",                     "Finished Goods",       "PCS",  200m, 2000m,"FINISHED_GOOD",true,  3,   "AMBIENT"),
            ("FG-RSK-001", "Butter Rusk 200g Pack",        "Crispy double-baked toast rusk",                    "Finished Goods",       "PCS",  200m, 3000m,"FINISHED_GOOD",true,  90,  "AMBIENT"),
        };

        var existingMaterials = await _dbContext.Materials.Include(m => m.StockRows).ToListAsync();
        var materialMap = existingMaterials.ToDictionary(m => m.MaterialCode, StringComparer.OrdinalIgnoreCase);

        foreach (var item in materialsToSeed)
        {
            if (!materialMap.ContainsKey(item.Code))
            {
                if (categoryMap.TryGetValue(item.CatName, out var cat) && unitMap.TryGetValue(item.UnitAbbr, out var uom))
                {
                    var now = DateTime.UtcNow;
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
                        CreatedAt = now,
                        UpdatedAt = now,
                        // Phase A fields
                        MaterialType = item.MatType,
                        IsPerishable = item.IsPerishable,
                        ShelfLifeDays = item.ShelfLife,
                        StorageType = item.StorageType
                    };

                    var batch = new MaterialBatch
                    {
                        Id = Guid.NewGuid(),
                        MaterialId = mat.Id,
                        BatchNo = $"LEGACY-{item.Code}",
                        Status = "LEGACY",
                        CreatedAt = now,
                        UpdatedAt = now
                    };

                    var stock = new InventoryStock
                    {
                        Id = Guid.NewGuid(),
                        MaterialId = mat.Id,
                        BatchId = batch.Id,
                        LocationId = null,
                        Quantity = 0m,
                        UpdatedAt = now
                    };

                    _dbContext.Materials.Add(mat);
                    _dbContext.MaterialBatches.Add(batch);
                    _dbContext.InventoryStocks.Add(stock);
                    materialMap[item.Code] = mat;
                }
            }
            else
            {
                // Ensure inventory_stock row exists even if material was previously seeded without it
                var existingMat = materialMap[item.Code];
                if (!existingMat.StockRows.Any())
                {
                    var stockExists = await _dbContext.InventoryStocks.AnyAsync(s => s.MaterialId == existingMat.Id);
                    if (!stockExists)
                    {
                        var now = DateTime.UtcNow;
                        var batch = await _dbContext.MaterialBatches.FirstOrDefaultAsync(b => b.MaterialId == existingMat.Id);
                        if (batch == null)
                        {
                            batch = new MaterialBatch
                            {
                                Id = Guid.NewGuid(),
                                MaterialId = existingMat.Id,
                                BatchNo = $"LEGACY-{existingMat.MaterialCode}",
                                Status = "LEGACY",
                                CreatedAt = now,
                                UpdatedAt = now
                            };
                            _dbContext.MaterialBatches.Add(batch);
                        }

                        var stock = new InventoryStock
                        {
                            Id = Guid.NewGuid(),
                            MaterialId = existingMat.Id,
                            BatchId = batch.Id,
                            LocationId = null,
                            Quantity = 0m,
                            UpdatedAt = now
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

        // Seed material-specific BAG -> KG conversions (Factor = 50) for confirmed 50 kg bulk commodities
        if (unitMap.TryGetValue("BAG", out var bagUnit) && unitMap.TryGetValue("KG", out var kgUnit))
        {
            var confirmedBagCodes = new[] { "RM-FLR-001", "RM-FLR-002", "RM-FLR-003", "RM-SUG-001" };
            var existingMatConversions = await _dbContext.UnitConversions
                .Where(uc => uc.MaterialId != null && uc.FromUnitId == bagUnit.Id && uc.ToUnitId == kgUnit.Id)
                .ToListAsync();

            foreach (var code in confirmedBagCodes)
            {
                if (materialMap.TryGetValue(code, out var mat))
                {
                    if (!existingMatConversions.Any(c => c.MaterialId == mat.Id))
                    {
                        var matUc = new UnitConversion
                        {
                            Id = Guid.NewGuid(),
                            FromUnitId = bagUnit.Id,
                            ToUnitId = kgUnit.Id,
                            MaterialId = mat.Id,
                            Factor = 50m,
                            CreatedAt = DateTime.UtcNow
                        };
                        _dbContext.UnitConversions.Add(matUc);
                    }
                }
            }
            await _dbContext.SaveChangesAsync();
        }

        // Suppliers — Sweets & Bakery
        var suppliersToSeed = new List<(string Name, string Contact, string Phone, string Email, string Address)>
        {
            ("Punjab Flour Mills",      "Saleem Chaudhry",  "+92 300 5001000", "orders@punjabflour.com",    "GT Road, Lahore"),
            ("National Foods Karachi",  "Asma Tariq",       "+92 321 4002000", "supply@nationalfoods.pk",  "SITE Area, Karachi"),
            ("Kashmir Dry Fruits",      "Waqar Ahmed",      "+92 333 6003000", "sales@kashmirdryfruits.pk","Kashmir Road, Islamabad"),
            ("Al-Madina Packaging",     "Farhan Siddiqui",  "+92 311 7004000", "info@almadinapack.com",    "Gulshan, Karachi"),
            ("Bake Masters Distributors","Rubina Malik",    "+92 345 8005000", "bm@bakemasters.pk",        "MM Alam Road, Lahore")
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

        // Vehicles — Sweets & Bakery delivery fleet
        var vehiclesToSeed = new List<(string Number, string Type, string Desc)>
        {
            ("TRK-BAKERY-01", "Refrigerated Truck",  "3-ton refrigerated truck for dairy and cold items"),
            ("VAN-DELV-02",   "Delivery Van",         "1-ton enclosed cargo van for finished goods delivery"),
            ("MINI-01",       "Mini Loader",          "Light electric loader for intra-factory movement")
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

        // Drivers — Sweets & Bakery delivery drivers
        var driversToSeed = new List<(string Name, string Phone, string License)>
        {
            ("Muhammad Adeel",   "+92 300 1234567", "PB-CDL-001"),
            ("Imran Shafiq",     "+92 321 2345678", "PB-CDL-002"),
            ("Khalid Mehmood",   "+92 333 3456789", "PB-CDL-003")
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

        // Phase A: StorageLocations — Sweets & Bakery (7 required locations with temperature bounds)
        var locationsToSeed = new List<(string Code, string Name, string Description, string StorageType, decimal? MinTemp, decimal? MaxTemp, decimal? CapacityKg)>
        {
            ("DRY-01",    "Dry Store",            "Primary dry ingredients warehouse",              "DRY",     18m,  25m,  5000m),
            ("DRY-02",    "Packaging Store",      "Packaging materials, boxes, trays and wrappers", "DRY",     15m,  30m,  2000m),
            ("COLD-01",   "Cold Room",            "Cold room for dairy, milk, khoya and yeast",     "COLD",    2m,   6m,   500m),
            ("FROZEN-01", "Freezer",              "Deep freeze storage for frozen perishables",     "FROZEN",  -25m, -18m, 300m),
            ("PRD-01",    "Production Floor",     "Active production mixing and baking floor",      "AMBIENT", 18m,  26m,  1000m),
            ("AMB-01",    "Finished Goods Store", "Packaged mithai and bakery goods store",         "AMBIENT", 16m,  22m,  3000m),
            ("DSP-01",    "Dispatch Area",        "Outbound staging and dispatch dock",             "AMBIENT", 16m,  28m,  1500m)
        };

        var existingLocations = await _dbContext.StorageLocations.ToListAsync();
        var locationMap = existingLocations.ToDictionary(l => l.Code, StringComparer.OrdinalIgnoreCase);

        foreach (var loc in locationsToSeed)
        {
            if (!locationMap.TryGetValue(loc.Code, out var sl))
            {
                sl = new StorageLocation
                {
                    Id = Guid.NewGuid(),
                    Code = loc.Code,
                    Name = loc.Name,
                    Description = loc.Description,
                    StorageType = loc.StorageType,
                    MinTempC = loc.MinTemp,
                    MaxTempC = loc.MaxTemp,
                    CapacityKg = loc.CapacityKg,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };
                _dbContext.StorageLocations.Add(sl);
                locationMap[loc.Code] = sl;
            }
            else
            {
                if (sl.MinTempC == null && loc.MinTemp.HasValue) sl.MinTempC = loc.MinTemp;
                if (sl.MaxTempC == null && loc.MaxTemp.HasValue) sl.MaxTempC = loc.MaxTemp;
                if (sl.Name == "Main Dry Store" && loc.Code == "DRY-01") sl.Name = "Dry Store";
                if (sl.Name == "Cold Room 1" && loc.Code == "COLD-01") sl.Name = "Cold Room";
                if (sl.Name == "Freezer Unit 1" && loc.Code == "FROZEN-01") sl.Name = "Freezer";
            }
        }
        await _dbContext.SaveChangesAsync();

        // Customers / Destinations — Sweets & Bakery (Retail shops, distributors, event orders)
        var customersToSeed = new List<(string Code, string Name, string CustType, string Contact, string Phone, string Email, string Address)>
        {
            ("CUST-RET-001", "Gulberg Sweets Retail Shop",   "RETAIL_SHOP",  "Hamza Tariq",     "+92 300 8112233", "gulberg@sweetsretail.pk",   "Main Market, Gulberg II, Lahore"),
            ("CUST-RET-002", "DHA Bakery Branch Outlet",     "RETAIL_SHOP",  "Ayesha Malik",    "+92 321 8223344", "dha@bakeryoutlets.pk",      "Commercial Phase 5, DHA, Lahore"),
            ("CUST-DST-001", "Metro Food Distributors",      "DISTRIBUTOR",  "Kamran Siddiqui", "+92 333 8334455", "orders@metrodistributors.pk", "Wholesale Hub, Badami Bagh, Lahore"),
            ("CUST-EVT-001", "Royal Wedding Event Catering", "EVENT_ORDER",  "Bilal Cheema",    "+92 345 8445566", "events@royalcatering.pk",   "Cavalry Ground, Lahore Cantt")
        };

        var existingCustomers = await _dbContext.Customers.ToListAsync();
        var customerMap = existingCustomers.ToDictionary(c => c.Code, StringComparer.OrdinalIgnoreCase);

        foreach (var c in customersToSeed)
        {
            if (!customerMap.ContainsKey(c.Code))
            {
                var cust = new Customer
                {
                    Id = Guid.NewGuid(),
                    Code = c.Code,
                    Name = c.Name,
                    CustomerType = c.CustType,
                    ContactPerson = c.Contact,
                    Phone = c.Phone,
                    Email = c.Email,
                    Address = c.Address,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };
                _dbContext.Customers.Add(cust);
                customerMap[c.Code] = cust;
            }
        }
        await _dbContext.SaveChangesAsync();
        }
        else
        {
            _logger.LogInformation("Non-Development/Testing environment: Skipping demo materials, suppliers, vehicles, drivers, and storage locations.");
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
                var materials = await _dbContext.Materials.Include(m => m.StockRows).ToListAsync();
                var admin = adminUser ?? await _dbContext.Users.FirstOrDefaultAsync(u => u.Username.ToLower() == "admin");
                var adminId = admin?.Id ?? Guid.Empty;
                var now = DateTime.UtcNow;

                foreach (var mat in materials)
                {
                    decimal openingQty = 100.000m;
                    var batch = await _dbContext.MaterialBatches.FirstOrDefaultAsync(b => b.MaterialId == mat.Id);
                    if (batch == null)
                    {
                        batch = new MaterialBatch
                        {
                            Id = Guid.NewGuid(),
                            MaterialId = mat.Id,
                            BatchNo = $"LEGACY-{mat.MaterialCode}",
                            Status = "LEGACY",
                            CreatedAt = now,
                            UpdatedAt = now
                        };
                        _dbContext.MaterialBatches.Add(batch);
                    }

                    var stock = mat.StockRows.FirstOrDefault() ?? await _dbContext.InventoryStocks.FirstOrDefaultAsync(s => s.MaterialId == mat.Id);
                    if (stock == null)
                    {
                        stock = new InventoryStock
                        {
                            Id = Guid.NewGuid(),
                            MaterialId = mat.Id,
                            BatchId = batch.Id,
                            LocationId = null,
                            Quantity = openingQty,
                            UpdatedAt = now
                        };
                        _dbContext.InventoryStocks.Add(stock);
                    }
                    else
                    {
                        stock.Quantity = openingQty;
                        stock.UpdatedAt = now;
                    }

                    var tx = new InventoryTransaction
                    {
                        Id = Guid.NewGuid(),
                        MaterialId = mat.Id,
                        BatchId = batch.Id,
                        LocationId = stock.LocationId,
                        RequestId = null,
                        TransactionType = "ADJUSTMENT",
                        Quantity = openingQty,
                        QuantityBefore = 0m,
                        QuantityAfter = openingQty,
                        PerformedBy = adminId,
                        CreatedAt = now
                    };
                    _dbContext.InventoryTransactions.Add(tx);
                }

                await _dbContext.SaveChangesAsync();
                _logger.LogInformation("Dev-only opening stock seed completed successfully: {Count} materials initialized with 100.000 stock units each (ADJUSTMENT ledger entries created).", (object)materials.Count);
            }
            else
            {
                _logger.LogInformation("Dev-only opening stock seed skipped: inventory_transactions table already contains {Count} records.", txCount);
            }

            // Seed Demo Recipes (Development/Testing only)
            await SeedDemoRecipesAsync();
        }

        _logger.LogInformation("Database seeding and synchronization completed successfully.");
    }

    private async Task SeedDemoRecipesAsync()
    {
        var currentEnv = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? _configuration["ASPNETCORE_ENVIRONMENT"];
        bool isProduction = string.Equals(currentEnv, "Production", StringComparison.OrdinalIgnoreCase);
        bool isDevOrTesting = !isProduction && (
            string.Equals(currentEnv, "Development", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(currentEnv, "Testing", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(Environment.GetEnvironmentVariable("TEST_RUN"), "true", StringComparison.OrdinalIgnoreCase));

        if (!isDevOrTesting)
            return;

        var existingRecipes = await _dbContext.Recipes.Include(r => r.Lines).ToListAsync();
        var materials = await _dbContext.Materials.ToListAsync();
        var materialMap = materials.ToDictionary(m => m.MaterialCode, StringComparer.OrdinalIgnoreCase);
        var units = await _dbContext.Units.ToListAsync();
        var unitMap = units.ToDictionary(u => u.Abbreviation, StringComparer.OrdinalIgnoreCase);
        var now = DateTime.UtcNow;

        var recipeDefs = new List<(
            string ProductCode,
            string RecipeName,
            string Description,
            decimal OutputQty,
            string OutputUnitAbbr,
            decimal ExpectedYield,
            List<(string MatCode, decimal Qty, string UnitAbbr, decimal WastagePct, string Notes)> Lines
        )>
        {
            // 1. Chocolate Cake
            (
                "FG-CAK-001",
                "Chocolate Cake 500g - Standard Recipe",
                "Standard batch producing 10 cakes (500g each) with Dutch cocoa and butter frosting",
                10m, "PCS", 100m,
                new()
                {
                    ("RM-FLR-001", 2.5m,  "KG",  2.0m, "Flour sifted with baking powder"),
                    ("RM-FLV-001", 500m,  "G",   1.0m, "Dutch processed cocoa powder"),
                    ("RM-SUG-001", 2.0m,  "KG",  1.0m, "Refined sugar"),
                    ("RM-DRY-002", 1.5m,  "KG",  3.0m, "Unsalted butter (room temp)"),
                    ("RM-LEV-001", 100m,  "G",   0.0m, "Baking powder"),
                    ("PK-BOX-002", 10m,   "PCS", 0.0m, "Individual cake boxes")
                }
            ),
            // 2. Gulab Jamun
            (
                "FG-MIT-002",
                "Gulab Jamun Tin 1kg - Traditional Recipe",
                "Standard batch producing 20 tins (1kg each) in rose-infused sugar syrup",
                20m, "PCS", 100m,
                new()
                {
                    ("RM-DRY-001", 5.0m,  "KG",  2.0m, "Full cream milk powder for mawa"),
                    ("RM-FLR-001", 1.0m,  "KG",  1.0m, "Maida for binding"),
                    ("RM-DRY-003", 3.0m,  "KG",  5.0m, "Desi ghee for deep frying"),
                    ("RM-SUG-001", 8.0m,  "KG",  2.0m, "Sugar syrup base"),
                    ("RM-FLV-002", 50m,   "G",   0.0m, "Cardamom flavoring")
                }
            ),
            // 3. Barfi
            (
                "FG-MIT-003",
                "Kaju Barfi 250g - Silver Leaf Batch",
                "Standard batch producing 25 boxes (250g each) rich cashew diamond fudge",
                25m, "PCS", 100m,
                new()
                {
                    ("RM-NUT-001", 4.0m,  "KG",  2.0m, "Cashew paste grade W320"),
                    ("RM-SUG-001", 2.5m,  "KG",  1.0m, "One-string sugar syrup"),
                    ("RM-DRY-003", 500m,  "G",   2.0m, "Desi ghee for tray greasing and shine"),
                    ("PK-BOX-001", 25m,   "PCS", 0.0m, "Mithai boxes with divider")
                }
            ),
            // 4. Ladoo
            (
                "FG-MIT-004",
                "Besan Ladoo 250g - Festival Batch",
                "Standard batch producing 30 boxes (250g each) golden roasted gram flour roundels",
                30m, "PCS", 100m,
                new()
                {
                    ("RM-FLR-004", 5.0m,  "KG",  3.0m, "Roasted coarse besan"),
                    ("RM-DRY-003", 3.0m,  "KG",  2.0m, "Pure desi ghee"),
                    ("RM-SUG-001", 3.5m,  "KG",  1.0m, "Boora / powdered sugar"),
                    ("RM-FLV-002", 50m,   "G",   0.0m, "Crushed green cardamom"),
                    ("PK-BOX-001", 30m,   "PCS", 0.0m, "Retail 250g boxes")
                }
            ),
            // 5. Bread Dough (Semi-Finished)
            (
                "SF-DGH-001",
                "Whole Wheat Bread Dough - Standard 50kg Batch",
                "Bulk fermented dough batch for bread loaf slicing and rolls",
                50m, "KG", 100m,
                new()
                {
                    ("RM-FLR-002", 35.0m, "KG",  1.0m, "Stone ground whole wheat atta"),
                    ("RM-LEV-002", 500m,  "G",   0.0m, "Active instant yeast"),
                    ("RM-SUG-001", 1.0m,  "KG",  0.0m, "Yeast activator sugar"),
                    ("RM-DRY-002", 2.0m,  "KG",  2.0m, "Softened unsalted butter")
                }
            )
        };

        foreach (var def in recipeDefs)
        {
            if (!materialMap.TryGetValue(def.ProductCode, out var productMat))
                continue;

            if (!unitMap.TryGetValue(def.OutputUnitAbbr, out var outputUnit))
                continue;

            var existing = existingRecipes.FirstOrDefault(r =>
                r.ProductId == productMat.Id && r.Name.Equals(def.RecipeName, StringComparison.OrdinalIgnoreCase));

            if (existing == null)
            {
                var recipe = new Recipe
                {
                    Id = Guid.NewGuid(),
                    ProductId = productMat.Id,
                    Name = def.RecipeName,
                    Description = def.Description,
                    OutputQuantity = def.OutputQty,
                    OutputUnitId = outputUnit.Id,
                    ExpectedYield = def.ExpectedYield,
                    Version = 1,
                    Status = "ACTIVE",
                    CreatedAt = now,
                    UpdatedAt = now
                };

                foreach (var lineDef in def.Lines)
                {
                    if (materialMap.TryGetValue(lineDef.MatCode, out var lineMat) &&
                        unitMap.TryGetValue(lineDef.UnitAbbr, out var lineUnit))
                    {
                        recipe.Lines.Add(new RecipeLine
                        {
                            Id = Guid.NewGuid(),
                            RecipeId = recipe.Id,
                            MaterialId = lineMat.Id,
                            Quantity = lineDef.Qty,
                            UnitId = lineUnit.Id,
                            AllowedWastagePercentage = lineDef.WastagePct,
                            Notes = lineDef.Notes
                        });
                    }
                }

                _dbContext.Recipes.Add(recipe);
                existingRecipes.Add(recipe);
                _logger.LogInformation("Seeded demo recipe: {RecipeName} ({Status})", def.RecipeName, recipe.Status);
            }
        }

        await _dbContext.SaveChangesAsync();
    }
}
