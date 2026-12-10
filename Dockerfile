# syntax=docker/dockerfile:1

# Build stage: full SDK, never shipped — multi-stage keeps the SDK (and everything it
# pulls in) out of the final image, so the only thing that reaches runtime is the
# published app + the ASP.NET Core runtime.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy csproj files first (not the full src/ yet) so `dotnet restore` is its own Docker
# layer — it's cached and skipped on rebuilds where only .cs files changed, not the
# dependency list.
COPY ["src/ContractHub.Api/ContractHub.Api.csproj", "src/ContractHub.Api/"]
COPY ["src/ContractHub.Modules.Contracts/ContractHub.Modules.Contracts.csproj", "src/ContractHub.Modules.Contracts/"]
COPY ["src/ContractHub.Modules.Orders/ContractHub.Modules.Orders.csproj", "src/ContractHub.Modules.Orders/"]
RUN dotnet restore "src/ContractHub.Api/ContractHub.Api.csproj"

COPY src/ src/
RUN dotnet publish "src/ContractHub.Api/ContractHub.Api.csproj" \
    -c Release \
    -o /app/publish \
    --no-restore

# Runtime stage: ASP.NET Core runtime only, no SDK. mcr.microsoft.com/dotnet/aspnet
# images (.NET 8+) already create and default to a non-root "app" user (APP_UID) —
# USER $APP_UID below makes that explicit instead of relying on an implicit default
# (ADR-006 AWS Well-Architected Lens: container must not run as root).
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "ContractHub.Api.dll"]
