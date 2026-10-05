using System;
using System.Runtime.CompilerServices;
using Xunit;

// Disable parallel test execution across classes to prevent database deadlocks on the shared PostgreSQL database
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace FactoryMms.Tests.Integration;

public static class TestStartup
{
    [ModuleInitializer]
    public static void Initialize()
    {
        Environment.SetEnvironmentVariable("DB_NAME", "FactoryManagementSystem_Test");
        Environment.SetEnvironmentVariable("DB_PASSWORD", "8ETj7@Zv");
        Environment.SetEnvironmentVariable("JWT_SECRET", "super_secret_jwt_key_factory_material_tracking_system_2026_secure!");
        Environment.SetEnvironmentVariable("SWAGGER_ENABLED", "true");
    }
}
