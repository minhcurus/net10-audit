using Net10Audit;

var failures = 0;
var passed = 0;

void Check(string name, bool condition, string? detail = null)
{
    if (condition)
    {
        passed++;
        return;
    }
    failures++;
    Console.WriteLine($"FAIL {name}{(detail is null ? "" : $" - {detail}")}");
}

var fixtures = Path.Combine(AppContext.BaseDirectory, "fixtures");
var sample = Path.Combine(fixtures, "sample");

// --- Tfm ---
Check("tfm net8 ended", Tfm.Classify("net8.0") == TfmKind.EndedNov2026);
Check("tfm net9 windows ended", Tfm.Classify("net9.0-windows") == TfmKind.EndedNov2026);
Check("tfm net10 current", Tfm.Classify("net10.0") == TfmKind.Current);
Check("tfm net6 out", Tfm.Classify("net6.0") == TfmKind.OutOfSupport);
Check("tfm netcoreapp3.1 out", Tfm.Classify("netcoreapp3.1") == TfmKind.OutOfSupport);
Check("tfm net472 framework", Tfm.Classify("net472") == TfmKind.NetFramework);
Check("tfm v4.7.2 framework", Tfm.Classify("v4.7.2") == TfmKind.NetFramework);
Check("tfm netstandard", Tfm.Classify("netstandard2.0") == TfmKind.NetStandard);
Check("tfm property", Tfm.Classify("$(DefaultTfm)") == TfmKind.Unresolved);
Check("suggest keeps suffix", Tfm.Suggest("net8.0-windows") == "net10.0-windows");
Check("suggest leaves netstandard", Tfm.Suggest("netstandard2.0") == "netstandard2.0");

// --- Discovery ---
var (root, fromSln) = Discovery.Find(Path.Combine(sample, "Sample.sln"));
Check("sln finds 3 projects (skips solution folder)", fromSln.Count == 3, $"got {fromSln.Count}");
var (_, fromSlnx) = Discovery.Find(Path.Combine(fixtures, "slnx", "App.slnx"));
Check("slnx finds 1 project", fromSlnx.Count == 1, $"got {fromSlnx.Count}");
var (_, fromFolder) = Discovery.Find(sample);
Check("folder finds 3 projects", fromFolder.Count == 3, $"got {fromFolder.Count}");

// --- ProjectParser ---
var api = ProjectParser.Parse(Path.Combine(sample, "Api", "Api.csproj"), root);
Check("api tfm", api.TargetFrameworks.SequenceEqual(["net8.0"]));
Check("api needs upgrade", api.NeedsUpgrade);
Check("api central version resolved", api.Packages.Any(p => p.Id == "Swashbuckle.AspNetCore" && p.CentrallyManaged && p.Version == "6.6.2"));
Check("api VersionOverride read", api.Packages.Any(p => p.Id == "Microsoft.Extensions.ApiDescription.Client" && p.Version == "8.0.0"));
Check("api missing version detected", api.Packages.Any(p => p.Id == "System.Linq.Async" && p.Version is null));

var tests = ProjectParser.Parse(Path.Combine(sample, "Api.Tests", "Api.Tests.csproj"), root);
Check("tests multi tfm", tests.TargetFrameworks.SequenceEqual(["net9.0", "net10.0"]));
Check("tests is test project", tests.IsTestProject);

var legacy = ProjectParser.Parse(Path.Combine(sample, "Legacy", "Legacy.csproj"), root);
Check("legacy detected", legacy.IsLegacyFramework);

var lib = ProjectParser.Parse(fromSlnx[0], Path.Combine(fixtures, "slnx"));
Check("lib does not need upgrade", !lib.NeedsUpgrade);

var inheritedRoot = Path.Combine(fixtures, "inherited");
var inherited = ProjectParser.Parse(Path.Combine(inheritedRoot, "App", "App.csproj"), inheritedRoot);
Check("tfm inherited from Directory.Packages.props", inherited.TargetFrameworks.SequenceEqual(["net8.0"]), string.Join(",", inherited.TargetFrameworks));

var varRoot = Path.Combine(fixtures, "msbuildvar");
var varApp = ProjectParser.Parse(Path.Combine(varRoot, "App", "App.csproj"), varRoot);
Check("tfm property resolved from Directory.Build.props", varApp.TargetFrameworks.SequenceEqual(["net8.0"]), string.Join(",", varApp.TargetFrameworks));
var varLib = ProjectParser.Parse(Path.Combine(varRoot, "Lib", "Lib.csproj"), varRoot);
Check("nested tfm property resolved to a list", varLib.TargetFrameworks.SequenceEqual(["net8.0", "netstandard2.0"]), string.Join(",", varLib.TargetFrameworks));
var varOdd = ProjectParser.Parse(Path.Combine(varRoot, "Odd", "Odd.csproj"), varRoot);
Check("unknown tfm property left for manual check", varOdd.TargetFrameworks.SequenceEqual(["$(DefinedElsewhere)"]), string.Join(",", varOdd.TargetFrameworks));
var bomb = new Dictionary<string, string> { ["A"] = string.Concat(Enumerable.Repeat("$(B)", 10)), ["B"] = string.Concat(Enumerable.Repeat("$(C)", 10)), ["C"] = string.Concat(Enumerable.Repeat("$(D)", 10)), ["D"] = new string('x', 100) };
Check("property expansion is size-capped", ProjectParser.Expand("$(A)", bomb) == "$(A)");
Check("self-referencing property terminates", ProjectParser.Expand("$(T)", new Dictionary<string, string> { ["T"] = "$(T);net8.0" }).Contains("net8.0"));

// --- Infra ---
var infra = InfraScanner.Scan(sample);
Check("global.json flagged", infra.Any(i => i.Area == "SDK" && i.Found.Contains("8.0.404")));
Check("docker sdk:8.0 flagged", infra.Any(i => i.Area == "Docker" && i.Found == "sdk:8.0"));
Check("docker aspnet tag with suffix flagged", infra.Any(i => i.Area == "Docker" && i.Found == "aspnet:8.0-bookworm-slim"));
Check("docker apt flagged", infra.Any(i => i.Area == "Docker" && i.Severity == Severity.Medium));
Check("docker dotnet test flagged", infra.Any(i => i.Area == "Docker" && i.Severity == Severity.Low));
Check("ci dotnet-version flagged", infra.Any(i => i.Area == "CI" && i.Found.Contains("8.0.x")));
Check("compose override image flagged as Docker", infra.Any(i => i.Area == "Docker" && i.File.EndsWith("docker-compose.override.yml") && i.Found == "aspnet:8.0"));
Check("compose 10.0 and non-dotnet images ignored", infra.Count(i => i.File.EndsWith("docker-compose.override.yml")) == 1);
Check("compose file names", InfraScanner.IsComposeFile("compose.yaml") && InfraScanner.IsComposeFile("docker-compose.prod.yml") && !InfraScanner.IsComposeFile("composer.json"));

// --- Code rules ---
var projects = fromSln.Select(p => ProjectParser.Parse(p, root)).ToList();
var findings = CodeRules.Scan(root, projects);
Check("binaryformatter found once (comment skipped)", findings.Count(f => f.RuleId == "N9-BINFMT") == 1, $"got {findings.Count(f => f.RuleId == "N9-BINFMT")}");
Check("webhostbuilder found once (block comment and builder.WebHost skipped)", findings.Count(f => f.RuleId == "A10-WEBHOST") == 1, $"got {findings.Count(f => f.RuleId == "A10-WEBHOST")}");
Check("withopenapi found", findings.Any(f => f.RuleId == "A10-WITHOPENAPI"));
Check("backgroundservice found", findings.Any(f => f.RuleId == "N10-BGSERVICE"));
Check("apidescription package found", findings.Any(f => f.RuleId == "A10-APIDESCCLIENT"));
Check("linq async package found", findings.Any(f => f.RuleId == "N10-LINQASYNC"));
Check("nu1015 found", findings.Any(f => f.RuleId == "N10-NU1015" && f.Snippet.Contains("System.Linq.Async")));
Check("no nu1015 for central package", !findings.Any(f => f.RuleId == "N10-NU1015" && f.Snippet.Contains("Swashbuckle")));

// --- Package JSON ---
var problems = new List<string>();
var issues = PackageScanner.Parse(File.ReadAllText(Path.Combine(fixtures, "json", "vulnerable.json")), "vulnerable", "Api", problems);
Check("json parses 2 packages", issues.Count == 2, $"got {issues.Count}");
Check("json transitive flag", issues.Single(i => i.Package == "Example.Transitive").Transitive);
Check("json advisory url", issues.Single(i => i.Package == "Example.Direct").Detail.Contains("GHSA-test-0001"));
Check("json problems collected", problems.Count == 1);

// Shapes copied from real `dotnet list package` output (SDK 10.0.400, eShopOnWeb).
var deprecated = PackageScanner.Parse(File.ReadAllText(Path.Combine(fixtures, "json", "deprecated-real.json")), "deprecated", "Web", problems);
Check("real deprecated alternative", deprecated.Single(i => i.Package.StartsWith("AutoMapper.")).Detail == "Legacy; use AutoMapper");
Check("real deprecated transitive reasons", deprecated.Single(i => i.Transitive).Detail == "Other, Legacy");
var outdated = PackageScanner.Parse(File.ReadAllText(Path.Combine(fixtures, "json", "outdated-real.json")), "outdated", "Web", problems);
Check("real outdated latest", outdated.Single().Detail == "latest 10.0.0" && outdated.Single().Resolved == "7.0.0");
Check("nuget error text is not json", !PackageScanner.LooksLikeJson("Error: Sequence contains no matching element"));
Check("json output detected", PackageScanner.LooksLikeJson("\r\n{ \"version\": 1 }"));

// --- End to end ---
var result = Cli.Audit(Path.Combine(sample, "Sample.sln"), "Sample", restore: false, skipPackages: true, log: TextWriter.Null);
var report = ReportWriter.Write(result, "test", 5, new DateTime(2026, 12, 4));
Check("report title", report.StartsWith("# .NET 10 upgrade audit: Sample"));
Check("report counts upgrades", report.Contains("**2 of 3 project(s)**"), "expected 2 of 3");
Check("report mentions skipped package scan", report.Contains("Package vulnerability scan **not run**"));
Check("estimate has size", result.Estimate.Size is "S" or "M" or "L");
Check("estimate excludes legacy", result.Estimate.Drivers.Any(d => d.Contains(".NET Framework")));

var exit = Cli.Run([Path.Combine(sample, "Sample.sln"), "--skip-packages", "--ci", "-o", Path.Combine(Path.GetTempPath(), "net10-audit-test.md")], TextWriter.Null, TextWriter.Null);
Check("--ci exits 3 when upgrade needed", exit == 3, $"got {exit}");
Check("unknown option exits 1", Cli.Run(["--nope"], TextWriter.Null, TextWriter.Null) == 1);

var jsonOut = new StringWriter();
var jsonExit = Cli.Run([Path.Combine(sample, "Sample.sln"), "--skip-packages", "--ci", "--format", "json"], jsonOut, TextWriter.Null);
using (var jdoc = System.Text.Json.JsonDocument.Parse(jsonOut.ToString()))
{
    var j = jdoc.RootElement;
    Check("json format keeps --ci exit code", jsonExit == 3, $"got {jsonExit}");
    Check("json has tool version", j.GetProperty("toolVersion").GetString()!.Length > 0);
    Check("json lists projects with needsUpgrade", j.GetProperty("projects").EnumerateArray().Count(p => p.GetProperty("needsUpgrade").GetBoolean()) == 2);
    Check("json project paths are relative", j.GetProperty("projects").EnumerateArray().All(p => !Path.IsPathRooted(p.GetProperty("path").GetString())));
    Check("json severity as text", j.GetProperty("infra").EnumerateArray().Any(i => i.GetProperty("severity").GetString() == "High"));
    Check("json estimate size", j.GetProperty("estimate").GetProperty("size").GetString() is "S" or "M" or "L");
}
Check("bad --format exits 1", Cli.Run([Path.Combine(sample, "Sample.sln"), "--format", "xml"], TextWriter.Null, TextWriter.Null) == 1);

Console.WriteLine($"{passed} passed, {failures} failed");
return failures == 0 ? 0 : 1;
