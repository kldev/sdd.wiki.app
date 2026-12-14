---
title: .NET 10 and 11
summary: Which .NET version a service should run, how support works and how to move a service from 10 to 11.
tags: [dotnet, upgrade, lts]
---

## Release types in one paragraph

.NET ships a new major version every November. **Even versions are LTS** (Long Term Support, three years of
patches); **odd versions are STS** (Standard Term Support, 24 months since the policy change in 2025). Both get the
same monthly patches while they are supported - STS is not a "preview", only a shorter life. Always check the dates on
the official [support policy](https://dotnet.microsoft.com/platform/support/policy/dotnet-core) page before you plan.

| Version | Type | Released | Support ends |
|---|---|---|---|
| .NET 8 | LTS | November 2023 | November 2026 - **out of support**, move off it |
| .NET 9 | STS | November 2024 | November 2026 - **out of support**, move off it |
| .NET 10 | LTS | November 2025 | November 2028 |
| .NET 11 | STS | November 2026 | November 2028 |

## Which one do we pick

- **New service:** .NET 11. It gets the newest C# and runtime work and is supported as long as .NET 10.
- **Existing service on .NET 10:** stay, unless you need something from 11. Plan the move together with other work, not as its own project.
- **Library shared between teams:** target the lowest version still in use (`net10.0`), or multi-target (`<TargetFrameworks>net10.0;net11.0</TargetFrameworks>`) when 11 brings something you need.
- **Anything on .NET 8 or 9:** move now - it no longer receives security fixes.

## Pinning the SDK: global.json

Every repository has a `global.json` in its root, so the build on a laptop and in CI uses the same SDK:

```json
{
  "sdk": {
    "version": "11.0.101",
    "rollForward": "latestFeature"
  }
}
```

`latestFeature` accepts newer patches and feature bands of the same major version (11.0.1xx, 11.0.2xx…) but never
jumps to 12. Bump the version in the same pull request that changes the target framework.

## Versions in one place

`Directory.Build.props` - settings every project shares:

```xml
<Project>
  <PropertyGroup>
    <TargetFramework>net11.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
</Project>
```

`Directory.Packages.props` - central package management: projects reference a package without a version, the
version lives here once.

```xml
<Project>
  <PropertyGroup>
    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
  </PropertyGroup>
  <ItemGroup>
    <PackageVersion Include="Microsoft.EntityFrameworkCore" Version="11.0.1" />
    <PackageVersion Include="Npgsql.EntityFrameworkCore.PostgreSQL" Version="11.0.0" />
  </ItemGroup>
</Project>
```

## Moving a service from 10 to 11

1. Read the official list of breaking changes in .NET 11 for the areas the service uses (ASP.NET Core, EF Core, serialization, containers).
2. `global.json`: SDK `11.0.1xx`.
3. `Directory.Build.props`: `net11.0`.
4. `Directory.Packages.props`: every `Microsoft.*` package and the EF Core provider to their 11.x versions, together - mixing majors is the usual source of odd runtime errors.
5. Dockerfile: base images `mcr.microsoft.com/dotnet/sdk:11.0` and `mcr.microsoft.com/dotnet/aspnet:11.0`.
6. Build with warnings as errors, run all tests, run the service locally against a real database.
7. Deploy to staging first and watch memory and CPU for a day: GC defaults change between versions, so check the numbers in [requests and limits](../kubernetes/requests-and-limits.md) still fit.

## C# conventions

The language version follows the target framework - do not set `<LangVersion>` by hand. How we write C# is on
[C# conventions](csharp-conventions.md).
