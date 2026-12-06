# Build context: the repository root (see docker/docker-compose-*.yml).
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS restore
WORKDIR /src
# Only the manifests: the NuGet packages and the dotnet-ef tool are restored in a layer that is reused
# until a project file, the package versions or the tool manifest change.
COPY life-backend/global.json life-backend/Directory.Build.props life-backend/Directory.Packages.props life-backend/life-backend.slnx ./
COPY life-backend/.config/ ./.config/
COPY life-backend/API/Life.API.csproj API/
COPY life-backend/Application/Life.Application.csproj Application/
COPY life-backend/Domain/Life.Domain.csproj Domain/
COPY life-backend/Infrastructure/Life.Infrastructure.csproj Infrastructure/
COPY life-backend/Persistence/Life.Persistence.csproj Persistence/
COPY life-backend/Support/Life.Support.csproj Support/
COPY life-backend/tests/API.Tests/Life.API.Tests.csproj tests/API.Tests/
COPY life-backend/tests/Application.Tests/Life.Application.Tests.csproj tests/Application.Tests/
COPY life-backend/tests/Domain.Tests/Life.Domain.Tests.csproj tests/Domain.Tests/
COPY life-backend/tests/Flows.Tests/Life.Flows.Tests.csproj tests/Flows.Tests/
COPY life-backend/tests/Infrastructure.Tests/Life.Infrastructure.Tests.csproj tests/Infrastructure.Tests/
COPY life-backend/tests/Support.Tests/Life.Support.Tests.csproj tests/Support.Tests/
COPY life-backend/tests/Support.Tool/Life.Support.Tool.csproj tests/Support.Tool/
RUN dotnet restore life-backend.slnx
# dotnet-ef comes from the tool manifest of the repository (.config/dotnet-tools.json).
RUN dotnet tool restore

FROM restore AS build
COPY life-backend/ ./
RUN dotnet build life-backend.slnx --configuration Release --no-restore

FROM build AS test
# Unit tests only: the integration and critical-flow tests need the test database server.
CMD ["sh", "-c", "dotnet test tests/Domain.Tests/Life.Domain.Tests.csproj --configuration Release --no-build && dotnet test tests/Application.Tests/Life.Application.Tests.csproj --configuration Release --no-build"]

FROM build AS verify
# Pre-push check with the same steps as the CI (format, analyzers and every test project). The integration
# and critical-flow tests need the test database server in ConnectionStrings__Test.
COPY docker/backend/verify.sh /usr/local/bin/verify.sh
RUN sed -i 's/\r$//' /usr/local/bin/verify.sh && chmod +x /usr/local/bin/verify.sh
CMD ["verify.sh"]

FROM build AS migrations
# Applies the pending migrations to the database set in ConnectionStrings__Default and exits.
CMD ["dotnet", "ef", "database", "update", "--project", "Persistence/Life.Persistence.csproj", "--startup-project", "API/Life.API.csproj", "--configuration", "Release", "--no-build"]

FROM build AS publish
RUN dotnet publish API/Life.API.csproj --configuration Release --no-build --output /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=publish /app ./
ENV ASPNETCORE_URLS=http://+:5187
EXPOSE 5187
ENTRYPOINT ["dotnet", "Life.API.dll"]
