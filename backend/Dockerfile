# Build stage
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Copy project files and restore dependencies
COPY ["src/FactoryMms.Domain/FactoryMms.Domain.csproj", "src/FactoryMms.Domain/"]
COPY ["src/FactoryMms.Application/FactoryMms.Application.csproj", "src/FactoryMms.Application/"]
COPY ["src/FactoryMms.Infrastructure/FactoryMms.Infrastructure.csproj", "src/FactoryMms.Infrastructure/"]
COPY ["src/FactoryMms.Api/FactoryMms.Api.csproj", "src/FactoryMms.Api/"]

RUN dotnet restore "src/FactoryMms.Api/FactoryMms.Api.csproj"

# Copy source code and build
COPY . .
WORKDIR "/src/src/FactoryMms.Api"
RUN dotnet publish "FactoryMms.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
EXPOSE 5000
ENV ASPNETCORE_URLS=http://+:5000
ENV ASPNETCORE_ENVIRONMENT=Production

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "FactoryMms.Api.dll"]
