FROM mcr.microsoft.com/dotnet/sdk:8.0 AS restore
WORKDIR /src

# Copy solution and project files first to cache NuGet restore layer
COPY EduHub.sln ./
COPY EduHub.Api/EduHub.Api.csproj EduHub.Api/
COPY src/EduHub.Shared/EduHub.Shared.csproj src/EduHub.Shared/
COPY src/EduHub.Contracts/EduHub.Contracts.csproj src/EduHub.Contracts/
COPY src/Modules/EduHub.Identity/EduHub.Identity.csproj src/Modules/EduHub.Identity/
COPY src/Modules/EduHub.Academics/EduHub.Academics.csproj src/Modules/EduHub.Academics/
COPY src/Modules/EduHub.Assignments/EduHub.Assignments.csproj src/Modules/EduHub.Assignments/
COPY src/Modules/EduHub.Communication/EduHub.Communication.csproj src/Modules/EduHub.Communication/
COPY src/Modules/EduHub.Materials/EduHub.Materials.csproj src/Modules/EduHub.Materials/
COPY src/Modules/EduHub.Statistics/EduHub.Statistics.csproj src/Modules/EduHub.Statistics/
COPY tests/EduHub.Tests/EduHub.Tests.csproj tests/EduHub.Tests/
COPY tests/EduHub.UnitTests/EduHub.UnitTests.csproj tests/EduHub.UnitTests/
COPY tests/EduHub.ArchTests/EduHub.ArchTests.csproj tests/EduHub.ArchTests/

RUN dotnet restore EduHub.sln

COPY . .

FROM restore AS test
RUN dotnet test EduHub.sln --no-restore --configuration Release

FROM restore AS publish
RUN dotnet publish EduHub.Api/EduHub.Api.csproj --no-restore -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
COPY --from=publish /out .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
HEALTHCHECK --interval=10s --timeout=5s --start-period=15s --retries=5 \
  CMD curl -f http://localhost:8080/health || exit 1
ENTRYPOINT ["dotnet", "EduHub.Api.dll"]
