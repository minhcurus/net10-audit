# .NET 10 upgrade audit: eShopOnWeb (Microsoft reference app)

Generated 2026-12-05 by net10-audit 0.3.0.

## Summary

- **10 of 10 project(s)** target a .NET version that no longer receives security patches.
- **10 package(s) with known vulnerabilities** (direct and transitive).
- **2 breaking-change area(s)** to review in code, 1 rated high.
- **7 build or deployment setting(s)** to update (SDK, Docker, CI).
- **Estimated size: L** (26-47 hours).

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
| High | Docker | src/Web/Dockerfile:10 | `sdk:8.0` | Move to the matching 10.0 image (e.g. sdk:10.0). |
| High | Docker | src/Web/Dockerfile:20 | `aspnet:8.0` | Move to the matching 10.0 image (e.g. aspnet:10.0). |
| High | Docker | src/PublicApi/Dockerfile:3 | `aspnet:8.0` | Move to the matching 10.0 image (e.g. aspnet:10.0). |
| High | Docker | src/PublicApi/Dockerfile:8 | `sdk:8.0` | Move to the matching 10.0 image (e.g. sdk:10.0). |
| High | CI | .github/workflows/dotnetcore.yml:15 | `dotnet-version: '8.0.x'` | Install the 10.0.x SDK in CI. |
| High | CI | .github/workflows/richnav.yml:15 | `dotnet-version: 8.0.x` | Install the 10.0.x SDK in CI. |

## Packages

### Vulnerable

| Package | Version | Projects | Via | Detail |
| --- | --- | --- | --- | --- |
| AutoMapper | 12.0.1 | Web, UnitTests, IntegrationTests, FunctionalTests, PublicApi, PublicApiIntegrationTests | transitive | High https://github.com/advisories/GHSA-rvv3-g6hj-g44x; High https://github.com/advisories/GHSA-gpwp-5797-mjff; High https://github.com/advisories/GHSA-6vhm-j9h7-f9gh |
| Azure.Identity | 1.10.4 | Web, UnitTests, IntegrationTests, FunctionalTests, PublicApiIntegrationTests | direct | Moderate https://github.com/advisories/GHSA-m5vv-6r4h-3vj9; Moderate https://github.com/advisories/GHSA-wvxc-855f-jvrv |
| Azure.Identity | 1.10.3 | Infrastructure, PublicApi | transitive | Moderate https://github.com/advisories/GHSA-wvxc-855f-jvrv; Moderate https://github.com/advisories/GHSA-m5vv-6r4h-3vj9 |
| Microsoft.AspNetCore.Components.WebAssembly.Server | 8.0.2 | Web, UnitTests, IntegrationTests, FunctionalTests, PublicApiIntegrationTests | direct | High https://github.com/advisories/GHSA-qjpx-jqm5-h2c4 |
| Microsoft.Extensions.Caching.Memory | 8.0.0 | Web, Infrastructure, UnitTests, IntegrationTests, FunctionalTests, PublicApi, PublicApiIntegrationTests | transitive | High https://github.com/advisories/GHSA-qj66-m88j-hmgj |
| Microsoft.Identity.Client | 4.56.0 | Web, Infrastructure, UnitTests, IntegrationTests, FunctionalTests, PublicApi, PublicApiIntegrationTests | transitive | Low https://github.com/advisories/GHSA-x674-v45j-fwxw; Moderate https://github.com/advisories/GHSA-m5vv-6r4h-3vj9 |
| NuGet.Common | 6.3.1 | Web, UnitTests, IntegrationTests, FunctionalTests, PublicApi, PublicApiIntegrationTests | transitive | High https://github.com/advisories/GHSA-6qmf-mmc7-6c2p |
| NuGet.Packaging | 6.3.1 | Web, UnitTests, IntegrationTests, FunctionalTests, PublicApi, PublicApiIntegrationTests | transitive | Critical https://github.com/advisories/GHSA-68w7-72jg-6qpp |
| NuGet.Protocol | 6.3.1 | Web, UnitTests, IntegrationTests, FunctionalTests, PublicApi, PublicApiIntegrationTests | transitive | High https://github.com/advisories/GHSA-6qmf-mmc7-6c2p |
| System.Formats.Asn1 | 5.0.0 | Web, Infrastructure, UnitTests, IntegrationTests, FunctionalTests, PublicApi, PublicApiIntegrationTests | transitive | High https://github.com/advisories/GHSA-447r-wph3-92pm |
| System.Text.Json | 8.0.3 | Web, Infrastructure, ApplicationCore, UnitTests, IntegrationTests, FunctionalTests, PublicApi, PublicApiIntegrationTests | direct | High https://github.com/advisories/GHSA-hh2w-p6rv-4g7w; High https://github.com/advisories/GHSA-8g4q-xg66-9fp4 |
| System.Text.Json | 8.0.0 | BlazorAdmin | transitive | High https://github.com/advisories/GHSA-hh2w-p6rv-4g7w; High https://github.com/advisories/GHSA-8g4q-xg66-9fp4 |

### Deprecated

| Package | Version | Projects | Via | Detail |
| --- | --- | --- | --- | --- |
| AutoMapper.Extensions.Microsoft.DependencyInjection | 12.0.1 | Web, UnitTests, IntegrationTests, FunctionalTests, PublicApi, PublicApiIntegrationTests | direct | Legacy; use AutoMapper |
| Azure.Identity | 1.10.4 | Web, UnitTests, IntegrationTests, FunctionalTests, PublicApiIntegrationTests | direct | Other |
| Azure.Identity | 1.10.3 | Infrastructure, PublicApi | transitive | Other |
| MSTest.TestAdapter | 3.2.2 | PublicApiIntegrationTests | direct | Legacy |
| MSTest.TestFramework | 3.2.2 | PublicApiIntegrationTests | direct | Legacy |
| Microsoft.ApplicationInsights | 2.21.0 | PublicApiIntegrationTests | transitive | Other |
| Microsoft.AspNetCore.Authorization | 3.1.0-preview3.19555.2 | Infrastructure, ApplicationCore, PublicApi, BlazorShared | transitive | Other, Legacy |
| Microsoft.AspNetCore.Components | 3.1.0-preview3.19555.2 | Infrastructure, ApplicationCore, PublicApi, BlazorShared | transitive | Other, Legacy |
| Microsoft.AspNetCore.Components.Analyzers | 3.1.0-preview3.19555.2 | Infrastructure, ApplicationCore, PublicApi, BlazorShared | transitive | Other, Legacy |
| Microsoft.AspNetCore.Components.Forms | 3.1.0-preview3.19555.2 | Infrastructure, ApplicationCore, PublicApi, BlazorShared | transitive | Other, Legacy |
| Microsoft.AspNetCore.Components.Web | 3.1.0-preview3.19555.2 | Infrastructure, ApplicationCore, PublicApi, BlazorShared | transitive | Other, Legacy |
| Microsoft.AspNetCore.Http.Abstractions | 2.2.0 | Web, UnitTests, IntegrationTests, FunctionalTests, PublicApiIntegrationTests | transitive | Other, Legacy |
| Microsoft.AspNetCore.Http.Features | 2.2.0 | Web, UnitTests, IntegrationTests, FunctionalTests, PublicApiIntegrationTests | transitive | Other, Legacy |
| Microsoft.AspNetCore.Metadata | 3.1.0-preview3.19555.2 | Infrastructure, ApplicationCore, PublicApi, BlazorShared | transitive | Other, Legacy |
| Microsoft.Extensions.DependencyInjection | 3.1.0-preview3.19553.2 | ApplicationCore, BlazorShared | transitive | Other, Legacy |
| Microsoft.Extensions.DependencyInjection.Abstractions | 3.1.0-preview3.19553.2 | ApplicationCore, BlazorShared | transitive | Other, Legacy |
| Microsoft.Extensions.Logging.Abstractions | 3.1.0-preview3.19553.2 | ApplicationCore, BlazorShared | transitive | Other, Legacy |
| Microsoft.Extensions.Options | 3.1.0-preview3.19553.2 | ApplicationCore, BlazorShared | transitive | Other, Legacy |
| Microsoft.Extensions.Primitives | 3.1.0-preview3.19553.2 | ApplicationCore, BlazorShared | transitive | Other, Legacy |
| Microsoft.Identity.Client | 4.56.0 | Web, Infrastructure, UnitTests, IntegrationTests, FunctionalTests, PublicApi, PublicApiIntegrationTests | transitive | Legacy |
| Microsoft.Identity.Client.Extensions.Msal | 4.56.0 | Web, Infrastructure, UnitTests, IntegrationTests, FunctionalTests, PublicApi, PublicApiIntegrationTests | transitive | Legacy |
| Microsoft.IdentityModel.Abstractions | 7.3.1 | Web, Infrastructure, UnitTests, IntegrationTests, FunctionalTests, PublicApi, PublicApiIntegrationTests | transitive | Legacy |
| Microsoft.IdentityModel.JsonWebTokens | 7.3.1 | Web, Infrastructure, UnitTests, IntegrationTests, FunctionalTests, PublicApi, PublicApiIntegrationTests | transitive | Legacy |
| Microsoft.IdentityModel.Logging | 7.3.1 | Web, Infrastructure, UnitTests, IntegrationTests, FunctionalTests, PublicApi, PublicApiIntegrationTests | transitive | Legacy |
| Microsoft.IdentityModel.Protocols | 7.1.2 | Web, UnitTests, IntegrationTests, FunctionalTests, PublicApi, PublicApiIntegrationTests | transitive | Legacy |
| Microsoft.IdentityModel.Protocols | 6.24.0 | Infrastructure | transitive | Legacy |
| Microsoft.IdentityModel.Protocols.OpenIdConnect | 7.1.2 | Web, UnitTests, IntegrationTests, FunctionalTests, PublicApi, PublicApiIntegrationTests | transitive | Legacy, CriticalBugs |
| Microsoft.IdentityModel.Protocols.OpenIdConnect | 6.24.0 | Infrastructure | transitive | Legacy |
| Microsoft.IdentityModel.Tokens | 7.3.1 | Web, Infrastructure, UnitTests, IntegrationTests, FunctionalTests, PublicApi, PublicApiIntegrationTests | transitive | Legacy |
| Microsoft.JSInterop | 3.1.0-preview3.19553.2 | Infrastructure, ApplicationCore, PublicApi, BlazorShared | transitive | Other, Legacy |
| Microsoft.NETCore.Platforms | 5.0.0 | Web, UnitTests, IntegrationTests, FunctionalTests, PublicApi, PublicApiIntegrationTests | transitive | Other, Legacy |
| Microsoft.Testing.Extensions.Telemetry | 1.0.2 | PublicApiIntegrationTests | transitive | Legacy |
| Microsoft.Testing.Extensions.TrxReport.Abstractions | 1.0.2 | PublicApiIntegrationTests | transitive | Legacy |
| Microsoft.Testing.Extensions.VSTestBridge | 1.0.2 | PublicApiIntegrationTests | transitive | Legacy |
| Microsoft.Testing.Platform | 1.0.2 | PublicApiIntegrationTests | transitive | Legacy |
| Microsoft.Testing.Platform.MSBuild | 1.0.2 | PublicApiIntegrationTests | transitive | Legacy |
| System.CodeDom | 5.0.0 | Web, UnitTests, IntegrationTests, FunctionalTests, PublicApi, PublicApiIntegrationTests | transitive | Other, Legacy |
| System.IdentityModel.Tokens.Jwt | 7.3.1 | Web, Infrastructure, UnitTests, IntegrationTests, FunctionalTests, PublicApi, PublicApiIntegrationTests | direct | Legacy |
| System.Security.AccessControl | 5.0.0 | Web, UnitTests, IntegrationTests, FunctionalTests, PublicApi, PublicApiIntegrationTests | transitive | Other, Legacy |
| System.Security.Cryptography.Pkcs | 5.0.0 | Web, UnitTests, IntegrationTests, FunctionalTests, PublicApi, PublicApiIntegrationTests | transitive | Other, Legacy |
| xunit | 2.7.0 | UnitTests, IntegrationTests, FunctionalTests | direct | Legacy; use xunit.v3 |
| xunit.assert | 2.7.0 | UnitTests, IntegrationTests, FunctionalTests | transitive | Legacy; use xunit.v3.assert |
| xunit.core | 2.7.0 | UnitTests, IntegrationTests, FunctionalTests | transitive | Legacy; use xunit.v3.core |
| xunit.extensibility.core | 2.7.0 | UnitTests, IntegrationTests, FunctionalTests | transitive | Legacy; use xunit.v3.extensibility.core |
| xunit.extensibility.execution | 2.7.0 | UnitTests, IntegrationTests, FunctionalTests | transitive | Legacy; use xunit.v3.extensibility.core |
| xunit.runner.console | 2.7.0 | UnitTests, IntegrationTests | direct | Legacy; use xunit.v3.runner.console |

### Outdated (direct references)

| Package | Version | Projects | Detail |
| --- | --- | --- | --- |
| Ardalis.GuardClauses | 4.0.1 | ApplicationCore | latest 6.0.0 |
| Ardalis.Result | 7.0.0 | ApplicationCore | latest 10.1.0 |
| Ardalis.Specification | 7.0.0 | Web, ApplicationCore | latest 10.0.0 |
| Ardalis.Specification.EntityFrameworkCore | 7.0.0 | Infrastructure | latest 10.0.0 |
| Azure.Extensions.AspNetCore.Configuration.Secrets | 1.3.1 | Web | latest 1.5.2 |
| Azure.Identity | 1.10.4 | Web | latest 1.21.0 |
| Blazored.LocalStorage | 4.5.0 | BlazorAdmin | latest Not found at the sources |
| FluentValidation | 11.9.0 | BlazorShared | latest 12.2.0 |
| MSTest.TestAdapter | 3.2.2 | PublicApiIntegrationTests | latest 4.5.3 |
| MSTest.TestFramework | 3.2.2 | PublicApiIntegrationTests | latest 4.5.3 |
| MediatR | 12.0.1 | Web | latest 15.0.0 |
| Microsoft.AspNetCore.Authentication.JwtBearer | 8.0.2 | Web, PublicApi | latest 11.0.0 |
| Microsoft.AspNetCore.Components.Authorization | 8.0.2 | BlazorAdmin | latest 11.0.0 |
| Microsoft.AspNetCore.Components.WebAssembly | 8.0.2 | BlazorAdmin | latest 11.0.0 |
| Microsoft.AspNetCore.Components.WebAssembly.Authentication | 8.0.2 | BlazorAdmin | latest 11.0.0 |
| Microsoft.AspNetCore.Components.WebAssembly.DevServer | 8.0.2 | BlazorAdmin | latest 11.0.0 |
| Microsoft.AspNetCore.Components.WebAssembly.Server | 8.0.2 | Web | latest 11.0.0 |
| Microsoft.AspNetCore.Diagnostics.EntityFrameworkCore | 8.0.2 | Web, PublicApi | latest 11.0.0 |
| Microsoft.AspNetCore.Identity.EntityFrameworkCore | 8.0.2 | Web, Infrastructure, PublicApi | latest 11.0.0 |
| Microsoft.AspNetCore.Identity.UI | 8.0.2 | Web, PublicApi | latest 11.0.0 |
| Microsoft.AspNetCore.Mvc.Testing | 8.0.2 | FunctionalTests, PublicApiIntegrationTests | latest 11.0.0 |
| Microsoft.EntityFrameworkCore.InMemory | 8.0.2 | Web, Infrastructure, IntegrationTests, FunctionalTests, PublicApi | latest 11.0.0 |
| Microsoft.EntityFrameworkCore.SqlServer | 8.0.2 | Web, Infrastructure, PublicApi | latest 11.0.0 |
| Microsoft.EntityFrameworkCore.Tools | 8.0.2 | Web, PublicApi | latest 11.0.0 |
| Microsoft.Extensions.Identity.Core | 8.0.2 | BlazorAdmin | latest 11.0.0 |
| Microsoft.Extensions.Logging.Configuration | 8.0.0 | BlazorAdmin | latest 11.0.0 |
| Microsoft.NET.Test.Sdk | 17.9.0 | UnitTests, IntegrationTests, FunctionalTests, PublicApiIntegrationTests | latest 18.12.0 |
| Microsoft.VisualStudio.Azure.Containers.Tools.Targets | 1.19.6 | PublicApi | latest 1.23.0 |
| Microsoft.VisualStudio.Web.CodeGeneration.Design | 8.0.0 | Web, PublicApi | latest 10.0.3 |
| Microsoft.Web.LibraryManager.Build | 2.1.175 | Web | latest 3.0.114 |
| NSubstitute | 5.1.0 | UnitTests, IntegrationTests | latest 6.2.0 |
| Swashbuckle.AspNetCore | 6.5.0 | PublicApi | latest 11.0.1 |
| Swashbuckle.AspNetCore.Annotations | 6.5.0 | PublicApi | latest 11.0.1 |
| Swashbuckle.AspNetCore.SwaggerUI | 6.5.0 | PublicApi | latest 11.0.1 |
| System.IdentityModel.Tokens.Jwt | 7.3.1 | Web, Infrastructure, PublicApi | latest 8.25.0 |
| System.Net.Http.Json | 8.0.0 | BlazorAdmin | latest 11.0.0 |
| System.Text.Json | 8.0.3 | ApplicationCore | latest 11.0.0 |
| coverlet.collector | 6.0.2 | PublicApiIntegrationTests | latest 10.1.1 |
| xunit | 2.7.0 | UnitTests, IntegrationTests, FunctionalTests | latest 2.9.3 |
| xunit.runner.console | 2.7.0 | UnitTests | latest 2.9.3 |
| xunit.runner.visualstudio | 2.5.6 | UnitTests, IntegrationTests, FunctionalTests | latest 4.0.2 |

<details><summary>Scan messages</summary>

- Web (--outdated): transitive packages not checked - dotnet list package failed: error: Sequence contains no matching element
- UnitTests (--outdated): transitive packages not checked - dotnet list package failed: error: Sequence contains no matching element
- IntegrationTests (--outdated): transitive packages not checked - dotnet list package failed: error: Sequence contains no matching element
- FunctionalTests (--outdated): transitive packages not checked - dotnet list package failed: error: Sequence contains no matching element
- PublicApi (--outdated): transitive packages not checked - dotnet list package failed: error: Sequence contains no matching element
- PublicApiIntegrationTests (--outdated): transitive packages not checked - dotnet list package failed: error: Sequence contains no matching element

</details>

## Breaking-change hotspots

Each row is a place to review, not a confirmed break. Whether it breaks depends on how the API is used.

| Severity | Change | Since | Kind | Hits | Example locations |
| --- | --- | --- | --- | --- | --- |
| High | [Migrate() throws on pending model changes or inside an explicit transaction](https://learn.microsoft.com/ef/core/what-is-new/ef-core-9.0/breaking-changes#pending-model-changes) | EF Core 9 | Behavioral | 2 | src/Infrastructure/Identity/AppIdentityDbContextSeed.cs:15<br>src/Infrastructure/Data/CatalogContextSeed.cs:21 |
| Medium | [Cookie login redirects disabled for known API endpoints](https://learn.microsoft.com/aspnet/core/breaking-changes/10/cookie-authentication-api-endpoints) | .NET 10 | Behavioral | 4 | src/PublicApi/Program.cs:36<br>src/Web/Program.cs:48<br>src/Web/Program.cs:55<br>src/Web/Configuration/ConfigureCookieSettings.cs:22 |

## Suggested upgrade plan

1. Run the current build and tests on the old version and record the result as a baseline.
2. Add contract tests around the endpoints and jobs other systems depend on.
3. Update global.json to the .NET 10 SDK.
4. Retarget projects to net10.0 (one commit), then update Microsoft.* packages to 10.x (one commit).
5. Replace or update the vulnerable packages listed above.
6. Update remaining third-party packages, then fix the hotspots above, one area per commit.
7. Update Docker base images and CI to 10.0.
8. Run the full test suite, deploy to staging, and keep the previous image ready for rollback.

## Estimate

Size **L**, about **26-47 hours**, based on:

- 6 app/library and 4 test project(s) to retarget
- 2 breaking-change area(s) to review (1 high)
- 7 build/deploy file change(s) (SDK, Docker, CI)
- packages: 10 vulnerable, 7 deprecated, 41 outdated (direct)

## What this scan does not check

- Behavior that only shows at runtime (serialization output, HTTP handler defaults, logging). The test suite and a staging deploy cover these.
- Code generated at build time, private NuGet feeds the scan could not reach, and projects outside the scanned path.
- Porting from .NET Framework, which is a separate, larger project.
- Code hotspots cover documented changes in .NET 8 to 10 and EF Core 7 to 9 that can be found by name; the full lists are linked in each row.

