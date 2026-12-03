using System;
using System.IO;
using System.Security.Claims;
using System.Text;
using FactoryMms.Api.Middleware;
using FactoryMms.Application.Interfaces;
using FactoryMms.Application.Validators;
using FactoryMms.Infrastructure.Data;
using FactoryMms.Infrastructure.Services;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Serilog;

// 1. Load environment variables (.env / .env.test)
var searchDir = new DirectoryInfo(Directory.GetCurrentDirectory());
string? envPath = null;

while (searchDir != null)
{
    var candidates = new[] { ".env.test", Path.Combine("backend", ".env.test"), ".env", Path.Combine("backend", ".env") };
    foreach (var c in candidates)
    {
        var p = Path.Combine(searchDir.FullName, c);
        if (File.Exists(p))
        {
            envPath = p;
            break;
        }
    }
    if (envPath != null) break;
    searchDir = searchDir.Parent;
}

if (!string.IsNullOrEmpty(envPath) && File.Exists(envPath))
    DotNetEnv.Env.Load(envPath, new DotNetEnv.LoadOptions(clobberExistingVars: true));

var builder = WebApplication.CreateBuilder(args);

// Ensure user-secrets and environment variables are reloaded into configuration
builder.Configuration.AddEnvironmentVariables();

// 2. Configure Serilog
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
    .CreateLogger();

builder.Host.UseSerilog();

// 3. Database connection
var connectionString = DbConnectionHelper.BuildConnectionString(builder.Configuration);
builder.Services.AddDbContext<AppDbContext>(options =>
{
    options.UseNpgsql(connectionString, b => b.MigrationsAssembly("FactoryMms.Infrastructure"));
});

// 4. Register application services
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<IBusinessClock, BusinessClock>();
builder.Services.AddScoped<IPasswordHasher, BCryptPasswordHasher>();
builder.Services.AddScoped<IJwtTokenService, JwtTokenService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IDbHealthService, DbHealthService>();
builder.Services.AddScoped<DatabaseSeeder>();
builder.Services.AddScoped<IAuditLogService, AuditLogService>();
// Phase 10 Part 2 — Brute-force protection on login/refresh
builder.Services.AddSingleton<ILoginRateLimiter, LoginRateLimiter>();
builder.Services.AddSingleton<ITokenRevocationService, TokenRevocationService>();
builder.Services.AddSingleton<IExportRateLimiter, ExportRateLimiter>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<IUnitService, UnitService>();
builder.Services.AddScoped<IMaterialService, MaterialService>();
builder.Services.AddScoped<ISupplierService, SupplierService>();
builder.Services.AddScoped<IVehicleService, VehicleService>();
builder.Services.AddScoped<IDriverService, DriverService>();
builder.Services.AddScoped<ILookupService, LookupService>();
// Phase 3
builder.Services.AddScoped<IRequestWorkflowService, RequestWorkflowService>();
builder.Services.AddScoped<INotificationService, NotificationService>();
// Phase 4
builder.Services.AddScoped<ICheckWorkflowService, CheckWorkflowService>();
// Phase B2 — FEFO Batch Reservation
builder.Services.AddScoped<IBatchReservationService, BatchReservationService>();
// Phase 5
builder.Services.AddScoped<IApprovalWorkflowService, ApprovalWorkflowService>();
// Phase 6
builder.Services.AddSingleton<IQrCodeService, QrCodeService>();
builder.Services.AddSingleton<IGateLookupRateLimiter, GateLookupRateLimiter>();
builder.Services.AddScoped<IGateWorkflowService, GateWorkflowService>();
// Phase 7
builder.Services.AddScoped<IInventoryService, InventoryService>();
// Phase 11 — Stock Adjustments (dual-custody audit-safe)
builder.Services.AddScoped<IStockAdjustmentService, StockAdjustmentService>();
// Phase A Corrections — Customer, Unit Conversion, Storage Location
builder.Services.AddScoped<ICustomerService, CustomerService>();
builder.Services.AddScoped<IUnitConversionService, UnitConversionService>();
builder.Services.AddScoped<IStorageLocationService, StorageLocationService>();
// Phase C1 — Recipe (BOM) & Production
builder.Services.AddScoped<IRecipeService, RecipeService>();
// Phase C2 — Production Orders & Allocations
builder.Services.AddScoped<IProductionOrderService, ProductionOrderService>();
builder.Services.AddHostedService<ProductionOrderExpiryBackgroundService>();
// Phase 11 — Background service to expire stale READY_FOR_GATE requests
builder.Services.AddHostedService<RequestExpiryBackgroundService>();
// Phase B1 — Background service to sweep for expired batches and emit expiry warnings
builder.Services.AddHostedService<BatchExpiryBackgroundService>();
// Phase 11 — QR token signing/verification
builder.Services.AddSingleton<IQrTokenService, QrTokenService>();
// Phase 8
builder.Services.AddScoped<IAuditLogQueryService, AuditLogQueryService>();
builder.Services.AddScoped<IReportsService, ReportsService>();
var aiServiceUrl = Environment.GetEnvironmentVariable("AI_SERVICE_URL")
                   ?? builder.Configuration["AiService:BaseUrl"]
                   ?? "http://localhost:8000";
var isProductionEnv = builder.Environment.IsProduction();

var aiApiKey = Environment.GetEnvironmentVariable("AI_SERVICE_API_KEY")
               ?? builder.Configuration["AiService:ApiKey"];

if (isProductionEnv && (string.IsNullOrWhiteSpace(aiApiKey) || aiApiKey.Length < 32 || aiApiKey == "secret" || aiApiKey == "changeme"))
{
    throw new InvalidOperationException("FATAL: In Production, AI_SERVICE_API_KEY must be provided via environment variable and cannot use default/fallback keys!");
}
aiApiKey ??= "test_ai_key_secure_random_32_chars_2026";

builder.Services.AddTransient<CorrelationIdDelegatingHandler>();

builder.Services.AddHttpClient<IAiInsightsClient, AiInsightsClient>(client =>
{
    client.BaseAddress = new Uri(aiServiceUrl);
    client.Timeout = TimeSpan.FromSeconds(10); // overall hard timeout; each method also sets its own
    client.DefaultRequestHeaders.Add("X-AI-Service-Key", aiApiKey);
})
.AddHttpMessageHandler<CorrelationIdDelegatingHandler>();


// 5. Register FluentValidation validators
builder.Services.AddValidatorsFromAssemblyContaining<LoginRequestValidator>();
builder.Services.AddValidatorsFromAssemblyContaining<CreateCategoryDtoValidator>();
builder.Services.AddValidatorsFromAssemblyContaining<CreateRequestDtoValidator>();
builder.Services.AddValidatorsFromAssemblyContaining<FactoryMms.Application.Validators.SubmitInspectionDtoValidator>();
builder.Services.AddValidatorsFromAssemblyContaining<FactoryMms.Application.Validators.SubmitApprovalDtoValidator>();
builder.Services.AddValidatorsFromAssemblyContaining<FactoryMms.Application.Validators.ConfirmGateValidator>();
builder.Services.AddValidatorsFromAssemblyContaining<FactoryMms.Application.Validators.StockFilterParamsValidator>();
builder.Services.AddValidatorsFromAssemblyContaining<FactoryMms.Application.Validators.CreateProductionOrderValidator>();

// 6. Configure Authentication & JWT Bearer
var jwtSecret = Environment.GetEnvironmentVariable("JWT_SECRET") 
                ?? builder.Configuration["JwtSettings:Secret"];

if (isProductionEnv)
{
    var devSecretExact = new[] { "default", "changeme", "super_secret", "secret", "factory_material", "dev", "test" };
    var devSecretPrefixes = new[] { "super_secret_jwt", "factory_material_", "dev_", "test_" };
    if (string.IsNullOrWhiteSpace(jwtSecret) || jwtSecret.Length < 32 || 
        devSecretExact.Contains(jwtSecret.Trim().ToLowerInvariant()) || 
        devSecretPrefixes.Any(p => jwtSecret.Trim().ToLowerInvariant().StartsWith(p)))
    {
        throw new InvalidOperationException("FATAL: In Production environment, JWT_SECRET must be at least 32 characters long, cryptographically random, and cannot use default/development secrets!");
    }
}
jwtSecret ??= "super_secret_jwt_key_factory_material_tracking_system_2026_secure!";


var jwtIssuer = builder.Configuration["JwtSettings:Issuer"] ?? "FactoryMms";
var jwtAudience = builder.Configuration["JwtSettings:Audience"] ?? "FactoryMmsClient";

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = false;
    options.SaveToken = true;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
        ValidateIssuer = true,
        ValidIssuer = jwtIssuer,
        ValidateAudience = true,
        ValidAudience = jwtAudience,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromSeconds(30)
    };

    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = async context =>
        {
            var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
            var tokenRevocation = context.HttpContext.RequestServices.GetRequiredService<ITokenRevocationService>();
            var userIdStr = context.Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (Guid.TryParse(userIdStr, out var userId))
            {
                var issuedAtClaim = context.Principal?.FindFirst("token_issued_at")?.Value;
                long issuedAtMs = 0;
                if (!string.IsNullOrEmpty(issuedAtClaim) && long.TryParse(issuedAtClaim, out var ms))
                {
                    issuedAtMs = ms;
                }
                else if (context.SecurityToken != null)
                {
                    issuedAtMs = new DateTimeOffset(DateTime.SpecifyKind(context.SecurityToken.ValidFrom, DateTimeKind.Utc)).ToUnixTimeMilliseconds();
                }

                if (tokenRevocation.IsUserRevoked(userId, issuedAtMs))
                {
                    context.Fail("Token has been revoked or invalidated.");
                    return;
                }
                var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
                if (user == null || !user.IsActive)
                {
                    context.Fail("User account is inactive or disabled.");
                    return;
                }
            }
        },
        OnChallenge = context =>
        {
            // Echo the correlation ID on 401 challenge responses so callers can correlate errors
            var correlationId = context.Request.Headers["X-Correlation-Id"].FirstOrDefault()
                ?? context.HttpContext.TraceIdentifier;
            context.Response.Headers["X-Correlation-Id"] = correlationId;
            return Task.CompletedTask;
        },
        OnForbidden = context =>
        {
            var correlationId = context.Request.Headers["X-Correlation-Id"].FirstOrDefault()
                ?? context.HttpContext.TraceIdentifier;
            context.Response.Headers["X-Correlation-Id"] = correlationId;
            return Task.CompletedTask;
        }
    };
});

// 7. Configure Authorization policies
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", policy => policy.RequireRole("ADMIN"));
    options.AddPolicy("EmployeeOnly", policy => policy.RequireRole("EMPLOYEE"));
    options.AddPolicy("CheckerOnly", policy => policy.RequireRole("CHECKER"));
    options.AddPolicy("ManagerOnly", policy => policy.RequireRole("MANAGER"));
    options.AddPolicy("GateOperatorOnly", policy => policy.RequireRole("GATE_OPERATOR"));
    options.AddPolicy("ProductionOnly", policy => policy.RequireRole("PRODUCTION"));

    // Permission-based policies
    options.AddPolicy("CanManageUsers", policy => policy.RequireClaim("permission", "user.manage"));
    options.AddPolicy("CanManageMasterData", policy => policy.RequireClaim("permission", "master.manage"));
    options.AddPolicy("CanCreateRequest", policy => policy.RequireClaim("permission", "request.create"));
    options.AddPolicy("CanViewRequests", policy =>
        policy.RequireAssertion(ctx =>
            ctx.User.HasClaim("permission", "request.view_own") ||
            ctx.User.HasClaim("permission", "request.view_all")));
    options.AddPolicy("CanCheckRequest", policy => policy.RequireClaim("permission", "check.perform"));
    options.AddPolicy("CanPerformCheck", policy => policy.RequireClaim("permission", "check.perform"));
    options.AddPolicy("CanApproveRequest", policy => policy.RequireClaim("permission", "approval.decide"));
    options.AddPolicy("CanConfirmGate", policy => policy.RequireClaim("permission", "gate.confirm"));
    // Phase 7 Inventory policies
    options.AddPolicy("CanViewStock", policy => policy.RequireClaim("permission", "inventory.view_stock"));
    options.AddPolicy("CanViewLedger", policy => policy.RequireClaim("permission", "inventory.view_ledger"));
    options.AddPolicy("CanReconcileInventory", policy => policy.RequireClaim("permission", "inventory.reconcile"));
    options.AddPolicy("CanAdjustInventory", policy => policy.RequireClaim("permission", "inventory.adjust"));

    // Phase C1 Recipe & Production policies
    options.AddPolicy("CanManageRecipes", policy => policy.RequireClaim("permission", "recipe.manage"));
    options.AddPolicy("CanViewRecipes", policy =>
        policy.RequireAssertion(ctx =>
            ctx.User.HasClaim("permission", "recipe.manage") ||
            ctx.User.HasClaim("permission", "production.view") ||
            ctx.User.HasClaim("permission", "inventory.view_stock")));
    options.AddPolicy("CanCreateProduction", policy => policy.RequireClaim("permission", "production.create"));
    options.AddPolicy("CanViewProduction", policy => policy.RequireClaim("permission", "production.view"));
});

// 8. Configure CORS
var corsOriginsStr = Environment.GetEnvironmentVariable("CORS_ALLOWED_ORIGINS");
if (isProductionEnv && string.IsNullOrWhiteSpace(corsOriginsStr))
{
    throw new InvalidOperationException("FATAL: In Production environment, CORS_ALLOWED_ORIGINS environment variable is required and cannot be empty!");
}
corsOriginsStr ??= builder.Configuration["Cors:AllowedOrigins"]
    ?? "http://localhost:3000,http://127.0.0.1:3000,http://localhost:3001";

var corsOrigins = corsOriginsStr.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);


builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.WithOrigins(corsOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
    });

builder.Services.AddEndpointsApiExplorer();

// 9. Configure Swagger with JWT Support
var swaggerEnabledStr = Environment.GetEnvironmentVariable("SWAGGER_ENABLED") 
    ?? builder.Configuration["Swagger:Enabled"];
var swaggerEnabled = !string.IsNullOrEmpty(swaggerEnabledStr)
    ? bool.TryParse(swaggerEnabledStr, out var se) && se
    : !builder.Environment.IsProduction();

if (swaggerEnabled)
{
    builder.Services.AddSwaggerGen(c =>
    {
        c.SwaggerDoc("v1", new OpenApiInfo
        {
            Title = "Factory Material Management System API",
            Version = "v1",
            Description = "REST API for Factory Material Tracking & Verification System"
        });

        c.SchemaFilter<FactoryMms.Api.Filters.SwaggerExampleSchemaFilter>();
        c.OperationFilter<FactoryMms.Api.Filters.AuthorizeCheckOperationFilter>();

        var xmlFile = $"{System.Reflection.Assembly.GetExecutingAssembly().GetName().Name}.xml";
        var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
        if (File.Exists(xmlPath))
        {
            c.IncludeXmlComments(xmlPath);
        }

        c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
        {
            Description = "JWT Authorization header using the Bearer scheme. Enter 'Bearer {token}' or just '{token}'.",
            Name = "Authorization",
            In = ParameterLocation.Header,
            Type = SecuritySchemeType.Http,
            Scheme = "Bearer",
            BearerFormat = "JWT"
        });
    });
}

var app = builder.Build();

// 10. Startup verification and seed
using (var scope = app.Services.CreateScope())
{
    // Apply all pending EF Core migrations — this is the single source of truth for schema.
    // Both the main database and the test database (via WebApplicationFactory<Program>)
    // go through this path, so no separate patching scripts are needed.
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();

    // Apply additive SQL migrations (Phase 3+)
    var migrationsDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "migrations"));
    if (!Directory.Exists(migrationsDir))
    {
        // Fallback: look from project root
        var searchDir2 = new DirectoryInfo(AppContext.BaseDirectory);
        while (searchDir2 != null)
        {
            var candidate = Path.Combine(searchDir2.FullName, "migrations");
            if (Directory.Exists(candidate)) { migrationsDir = candidate; break; }
            searchDir2 = searchDir2.Parent;
        }
    }

    var migrationLogger = app.Services.GetRequiredService<ILogger<FactoryMms.Infrastructure.Data.SqlMigrationRunner>>();
    var migrationRunner = new FactoryMms.Infrastructure.Data.SqlMigrationRunner(connectionString, migrationLogger);
    await migrationRunner.RunPendingMigrationsAsync(migrationsDir);

    var dbHealthService = scope.ServiceProvider.GetRequiredService<IDbHealthService>();
    await dbHealthService.VerifyStartupDatabaseAsync();

    var seeder = scope.ServiceProvider.GetRequiredService<DatabaseSeeder>();
    await seeder.SeedAsync();
}

// 11. Middleware pipeline
// Security headers MUST be first — they protect every response including error responses
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseMiddleware<GlobalExceptionMiddleware>();

if (swaggerEnabled)
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Factory MMS API v1");
        c.RoutePrefix = "swagger";
        c.DocumentTitle = "Factory MMS API Documentation";
    });

    if (app.Environment.IsDevelopment())
    {
        app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();
    }
}

app.UseCors("AllowFrontend");
app.UseAuthentication();
app.UseAuthorization();
// Phase 11 — Password-change enforcement (must run after auth so principal is set)
app.UseMiddleware<PasswordChangeEnforcementMiddleware>();

app.MapControllers();

app.Run();

// Required for WebApplicationFactory in integration tests
public partial class Program { }
