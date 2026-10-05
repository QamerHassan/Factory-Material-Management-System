using FactoryMms.Application.DTOs.Auth;
using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace FactoryMms.Api.Filters;

public class SwaggerExampleSchemaFilter : ISchemaFilter
{
    public void Apply(OpenApiSchema schema, SchemaFilterContext context)
    {
        if (context.Type == typeof(LoginRequestDto))
        {
            schema.Example = new OpenApiObject
            {
                ["usernameOrEmail"] = new OpenApiString("Admin"),
                ["password"] = new OpenApiString("5121472")
            };
        }
        else if (context.Type == typeof(RefreshTokenRequestDto))
        {
            schema.Example = new OpenApiObject
            {
                ["refreshToken"] = new OpenApiString("eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...")
            };
        }
    }
}
