# net10-audit

[![NuGet](https://img.shields.io/nuget/v/Net10Audit.svg)](https://www.nuget.org/packages/Net10Audit) [![CI](https://github.com/minhcurus/net10-audit/actions/workflows/ci.yml/badge.svg)](https://github.com/minhcurus/net10-audit/actions/workflows/ci.yml)

Find out what has to change before you move a .NET solution to **.NET 10 LTS**.

.NET 8 and .NET 9 reached end of support on **10 November 2026**. Apps still on them no longer get security patches. `net10-audit` scans a solution and writes a Markdown report you can hand to your team or client:

- every project's target framework and its support status
- `global.json`, Dockerfiles and CI files that pin an old SDK or base image
- vulnerable, deprecated and outdated NuGet packages (direct and transitive)
- code that touches known .NET 9 and .NET 10 breaking changes, with links to the Microsoft docs
- a suggested upgrade order and a rough size estimate

It does not change your code. It has no dependencies beyond the .NET SDK.

## Install

```bash
dotnet tool install --global Net10Audit
```

Requires the .NET 10 SDK.

## Use

```bash
# Full report (needs access to your NuGet feeds)
net10-audit path/to/YourApp.sln --restore -o audit.md

# Offline: skip the package scan
net10-audit path/to/YourApp.sln --skip-packages -o audit.md

# In CI: fail the job while any project targets an out-of-support .NET
net10-audit . --skip-packages --ci

# Machine-readable output
net10-audit . --skip-packages --format json -o audit.json
```

`<path>` can be a `.sln`, `.slnx`, `.slnf`, a project file or a folder. When you pass a solution or project file, the scan starts at the top of its git repository, so `global.json`, `Directory.Build.props` and CI files next to `.git` are included even if the solution lives in `src/`.

| Option | Meaning |
| --- | --- |
| `-o, --output <file>` | Write the report to a file instead of stdout |
| `--format <md\|json>` | Markdown report (default) or JSON with the same data, for CI and scripts |
| `-n, --name <text>` | Name in the report title |
| `--restore` | Run `dotnet restore` before the package scan |
| `--skip-packages` | Do not run `dotnet list package` |
| `--max-locations <n>` | Example locations listed per hotspot (default 5) |
| `--ci` | Exit code 3 if any project targets an out-of-support .NET |

## Sample report

See [samples/eShopOnWeb-audit.md](samples/eShopOnWeb-audit.md), generated from Microsoft's archived [eShopOnWeb](https://github.com/dotnet-architecture/eShopOnWeb) reference app (.NET 8).

## How it works

- Project files are read as XML (no MSBuild evaluation), including target frameworks inherited from `Directory.Build.props`, `Directory.Packages.props` and Central Package Management versions.
- Packages are checked with `dotnet list package --vulnerable|--deprecated|--outdated --include-transitive --format json`.
- Hotspots are name-based rules taken from the official breaking-change lists for [.NET 8](https://learn.microsoft.com/dotnet/core/compatibility/8.0), [.NET 9](https://learn.microsoft.com/dotnet/core/compatibility/9.0), [.NET 10](https://learn.microsoft.com/dotnet/core/compatibility/10.0), [ASP.NET Core 10](https://learn.microsoft.com/aspnet/core/breaking-changes/10/overview) and EF Core 7 to 9. Each row links to the specific Microsoft article. A hit means "review this", not "this is broken". Changes from .NET 8 are only reported for projects still below .NET 8.
- Docker and CI checks cover `mcr.microsoft.com/dotnet` images (including `runtime-deps`, the old `dotnet/core` path and tags set by `ARG`), the .NET 8 port change from 80 to 8080, Debian tags that have no .NET 10 image, and `setup-dotnet` / `UseDotNet` versions, including multi-line lists and `DOTNET_VERSION` variables.
- It also flags Azure Functions apps on the in-process model, whose support ended on November 10, 2026.
- Files that cannot be read and solution entries that do not exist are listed under "Files not scanned" instead of stopping the run.
- The size estimate is a heuristic (see `src/Net10Audit/Estimator.cs`). Treat it as a starting point.

## Limits

- Runtime-only behavior changes need your test suite.
- Target frameworks set through MSBuild properties (for example `$(MyTfm)`) are resolved from plain values in the project and `Directory.Build.props`. Conditions are ignored; anything still unresolved is reported as "check manually".
- On some solutions `dotnet list package --outdated --include-transitive` fails inside NuGet. The tool then checks direct references only and says so under "Scan messages".
- .NET Framework projects are detected and listed, but porting them is a different job.

## Build and test

```bash
dotnet build
dotnet run --project tests/Net10Audit.Tests
```

## Need the upgrade done?

I upgrade ASP.NET Core apps from .NET 6-9 to .NET 10 for a fixed price, delivered as pull requests with tests. Contact: minhtq.2605@gmail.com · [net10ready.pages.dev](https://net10ready.pages.dev)

## License

MIT
