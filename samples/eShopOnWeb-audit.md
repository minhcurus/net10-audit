# .NET 10 upgrade audit: eShopOnWeb (Microsoft reference app)

Generated 2026-12-04 by net10-audit 0.1.0.

## Summary

- **10 of 10 project(s)** target a .NET version that no longer receives security patches.
- Package vulnerability scan **not run** (see Packages).
- **1 breaking-change area(s)** to review in code, 0 rated high.
- **7 build or deployment setting(s)** pin an old SDK or image.
- **Estimated size: M** (12-21 hours).

.NET 8 and .NET 9 reached end of support on 2026-11-10; .NET 10 is the LTS release supported until November 2028 ([policy](https://dotnet.microsoft.com/platform/support/policy/dotnet-core)).

## Projects

| Project | Target framework(s) | Status | Move to | Type |
| --- | --- | --- | --- | --- |
| src/ApplicationCore/ApplicationCore.csproj | net8.0 | Out of support since 2026-11-10 | net10.0 | app/lib |
| src/BlazorAdmin/BlazorAdmin.csproj | net8.0 | Out of support since 2026-11-10 | net10.0 | app/lib |
| src/BlazorShared/BlazorShared.csproj | net8.0 | Out of support since 2026-11-10 | net10.0 | app/lib |
| tests/FunctionalTests/FunctionalTests.csproj | net8.0 | Out of support since 2026-11-10 | net10.0 | test |
| src/Infrastructure/Infrastructure.csproj | net8.0 | Out of support since 2026-11-10 | net10.0 | app/lib |
| tests/IntegrationTests/IntegrationTests.csproj | net8.0 | Out of support since 2026-11-10 | net10.0 | test |
| src/PublicApi/PublicApi.csproj | net8.0 | Out of support since 2026-11-10 | net10.0 | app/lib |
| tests/PublicApiIntegrationTests/PublicApiIntegrationTests.csproj | net8.0 | Out of support since 2026-11-10 | net10.0 | test |
| tests/UnitTests/UnitTests.csproj | net8.0 | Out of support since 2026-11-10 | net10.0 | test |
| src/Web/Web.csproj | net8.0 | Out of support since 2026-11-10 | net10.0 | app/lib |

## Build and deployment

| Severity | Area | Location | Found | Action |
| --- | --- | --- | --- | --- |
| High | SDK | global.json:1 | `sdk.version 8.0.x, rollForward latestFeature` | Pin the .NET 10 SDK (10.0.1xx) or the build keeps using an out-of-support SDK. |
| High | Docker | src/PublicApi/Dockerfile:3 | `aspnet:8.0` | Move to the matching 10.0 image (e.g. aspnet:10.0). |
| High | Docker | src/PublicApi/Dockerfile:8 | `sdk:8.0` | Move to the matching 10.0 image (e.g. sdk:10.0). |
| High | Docker | src/Web/Dockerfile:10 | `sdk:8.0` | Move to the matching 10.0 image (e.g. sdk:10.0). |
| High | Docker | src/Web/Dockerfile:20 | `aspnet:8.0` | Move to the matching 10.0 image (e.g. aspnet:10.0). |
| High | CI | .github/workflows/richnav.yml:15 | `dotnet-version: 8.0.x` | Install the 10.0.x SDK in CI. |
| High | CI | .github/workflows/dotnetcore.yml:15 | `dotnet-version: '8.0.x'` | Install the 10.0.x SDK in CI. |

## Packages

The package scan did not run. Run `net10-audit <path> --restore` on a machine that can reach your NuGet feeds to include vulnerable, deprecated and outdated packages.

## Breaking-change hotspots

Each row is a place to review, not a confirmed break. Whether it breaks depends on how the API is used.

| Severity | Change | Since | Kind | Hits | Example locations |
| --- | --- | --- | --- | --- | --- |
| Medium | [Cookie login redirects disabled for known API endpoints](https://learn.microsoft.com/aspnet/core/breaking-changes/10/overview) | .NET 10 | Behavioral | 1 | src/Web/Program.cs:48 |

## Suggested upgrade plan

1. Run the current build and tests on the old version and record the result as a baseline.
2. Add contract tests around the endpoints and jobs other systems depend on.
3. Update global.json to the .NET 10 SDK.
4. Retarget projects to net10.0 (one commit), then update Microsoft.* packages to 10.x (one commit).
5. Update remaining third-party packages, then fix the hotspots above, one area per commit.
6. Update Docker base images and CI to 10.0.
7. Run the full test suite, deploy to staging, and keep the previous image ready for rollback.

## Estimate

Size **M**, about **12-21 hours**, based on:

- 6 app/library and 4 test project(s) to retarget
- 1 breaking-change area(s) to review (0 high)
- 7 build/deploy file change(s) (SDK, Docker, CI)
- package scan not run - estimate excludes package work

## What this scan does not check

- Behavior that only shows at runtime (serialization output, HTTP handler defaults, logging). The test suite and a staging deploy cover these.
- Code generated at build time, private NuGet feeds the scan could not reach, and projects outside the scanned path.
- Porting from .NET Framework, which is a separate, larger project.
