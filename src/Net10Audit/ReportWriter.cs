using System.Text;

namespace Net10Audit;

/// <summary>Renders the audit as a client-ready Markdown report.</summary>
internal static class ReportWriter
{
    public static string Write(AuditResult r, string toolVersion, int maxLocations, DateTime generatedUtc)
    {
        var sb = new StringBuilder();
        var toUpgrade = r.Projects.Where(p => p.NeedsUpgrade).ToList();
        var vulnerable = r.Packages.Issues.Where(i => i.Category == "vulnerable").ToList();
        var highFindings = r.Findings.Where(f => f.Severity == Severity.High).Select(f => f.RuleId).Distinct().Count();

        sb.AppendLine($"# .NET 10 upgrade audit: {Esc(r.DisplayName)}");
        sb.AppendLine();
        sb.AppendLine($"Generated {generatedUtc:yyyy-MM-dd} by net10-audit {toolVersion}.");
        sb.AppendLine();

        // Summary
        sb.AppendLine("## Summary");
        sb.AppendLine();
        sb.AppendLine($"- **{toUpgrade.Count} of {r.Projects.Count} project(s)** target a .NET version that no longer receives security patches.");
        if (r.Packages.Ran)
            sb.AppendLine($"- **{vulnerable.Select(v => v.Package).Distinct().Count()} package(s) with known vulnerabilities** (direct and transitive).");
        else
            sb.AppendLine("- Package vulnerability scan **not run** (see Packages).");
        sb.AppendLine($"- **{r.Findings.Select(f => f.RuleId).Distinct().Count()} breaking-change area(s)** to review in code, {highFindings} rated high.");
        sb.AppendLine($"- **{r.Infra.Count(i => i.Severity >= Severity.Medium)} build or deployment setting(s)** to update (SDK, Docker, CI).");
        var legacyCount = r.Projects.Count(p => p.IsLegacyFramework);
        if (legacyCount > 0)
            sb.AppendLine($"- **{legacyCount} .NET Framework project(s)** need a port to modern .NET, which is a separate project and not part of this estimate.");
        if (r.NotScanned.Count > 0)
            sb.AppendLine($"- **{r.NotScanned.Count} file(s) could not be read** and are not in this report (see the end).");
        if (r.Estimate.Size != "-")
            sb.AppendLine($"- **Estimated size: {r.Estimate.Size}** ({r.Estimate.HoursLow}-{r.Estimate.HoursHigh} hours).");
        sb.AppendLine();
        sb.AppendLine($".NET 8 and .NET 9 reached end of support on {Tfm.EndOfSupportDate}; .NET 10 is the LTS release supported until November 2028 " +
                      "([policy](https://dotnet.microsoft.com/platform/support/policy/dotnet-core)).");
        sb.AppendLine();

        // Projects
        sb.AppendLine("## Projects");
        sb.AppendLine();
        if (r.Projects.Count == 0)
        {
            sb.AppendLine("No project files found.");
        }
        else
        {
            sb.AppendLine("| Project | Target framework(s) | Status | Move to | Type |");
            sb.AppendLine("| --- | --- | --- | --- | --- |");
            foreach (var p in r.Projects.OrderByDescending(p => p.NeedsUpgrade).ThenBy(p => p.Name))
            {
                var tfms = p.TargetFrameworks.Count == 0 ? "(none found)" : string.Join(", ", p.TargetFrameworks);
                var status = p.TargetFrameworks.Count == 0 ? "Check manually" : string.Join("; ", p.TargetFrameworks.Select(Tfm.Describe).Distinct());
                var moveTo = p.IsLegacyFramework ? "port" : string.Join(", ", p.TargetFrameworks.Select(Tfm.Suggest).Distinct());
                var type = p.IsLegacyFramework ? "legacy" : p.IsTestProject ? "test" : "app/lib";
                sb.AppendLine($"| {Esc(Rel(r, p.Path))} | {Esc(tfms)} | {Esc(status)} | {Esc(moveTo)} | {type} |");
            }
        }
        sb.AppendLine();

        // Infra
        sb.AppendLine("## Build and deployment");
        sb.AppendLine();
        if (r.Infra.Count == 0)
        {
            sb.AppendLine("No pinned SDK, Docker image or CI version below 10 was found in global.json, Dockerfiles or CI files.");
        }
        else
        {
            sb.AppendLine("| Severity | Area | Location | Found | Action |");
            sb.AppendLine("| --- | --- | --- | --- | --- |");
            foreach (var i in r.Infra.OrderByDescending(i => i.Severity))
                sb.AppendLine($"| {i.Severity} | {i.Area} | {Esc(i.File)}:{i.Line} | `{Code(i.Found)}` | {Esc(i.Advice)} |");
        }
        sb.AppendLine();

        // Packages
        sb.AppendLine("## Packages");
        sb.AppendLine();
        if (!r.Packages.Ran)
        {
            sb.AppendLine("The package scan did not run. Run `net10-audit <path> --restore` on a machine that can reach your NuGet feeds to include vulnerable, deprecated and outdated packages.");
            sb.AppendLine();
        }
        else
        {
            WritePackageTable(sb, "Vulnerable", vulnerable, includeTransitive: true);
            WritePackageTable(sb, "Deprecated", r.Packages.Issues.Where(i => i.Category == "deprecated").ToList(), includeTransitive: true);
            var outdated = r.Packages.Issues.Where(i => i.Category == "outdated" && !i.Transitive).ToList();
            WritePackageTable(sb, "Outdated (direct references)", outdated, includeTransitive: false);
        }
        if (r.Packages.Problems.Count > 0)
        {
            sb.AppendLine("<details><summary>Scan messages</summary>");
            sb.AppendLine();
            foreach (var p in r.Packages.Problems.Take(20)) sb.AppendLine($"- {Esc(p)}");
            sb.AppendLine();
            sb.AppendLine("</details>");
            sb.AppendLine();
        }

        // Findings
        sb.AppendLine("## Breaking-change hotspots");
        sb.AppendLine();
        if (r.Findings.Count == 0)
        {
            sb.AppendLine("No known hotspot patterns were found. Behavioral changes can still apply; run the full test suite after retargeting.");
        }
        else
        {
            sb.AppendLine("Each row is a place to review, not a confirmed break. Whether it breaks depends on how the API is used.");
            sb.AppendLine();
            sb.AppendLine("| Severity | Change | Since | Kind | Hits | Example locations |");
            sb.AppendLine("| --- | --- | --- | --- | --- | --- |");
            foreach (var g in r.Findings.GroupBy(f => f.RuleId).OrderByDescending(g => g.First().Severity).ThenByDescending(g => g.Count()))
            {
                var f = g.First();
                var locations = string.Join("<br>", g.Take(maxLocations).Select(x => x.Line > 0 ? $"{Esc(x.File)}:{x.Line}" : Esc(x.File)));
                if (g.Count() > maxLocations) locations += $"<br>+{g.Count() - maxLocations} more";
                sb.AppendLine($"| {f.Severity} | [{Esc(f.Title)}]({f.DocUrl}) | {f.Introduced} | {f.Kind} | {g.Count()} | {locations} |");
            }
        }
        sb.AppendLine();

        // Plan
        sb.AppendLine("## Suggested upgrade plan");
        sb.AppendLine();
        var step = 1;
        sb.AppendLine($"{step++}. Run the current build and tests on the old version and record the result as a baseline.");
        sb.AppendLine($"{step++}. Add contract tests around the endpoints and jobs other systems depend on.");
        if (r.Infra.Any(i => i.Area == "SDK")) sb.AppendLine($"{step++}. Update global.json to the .NET 10 SDK.");
        sb.AppendLine($"{step++}. Retarget projects to net10.0 (one commit), then update Microsoft.* packages to 10.x (one commit).");
        if (r.Packages.Ran && vulnerable.Count > 0) sb.AppendLine($"{step++}. Replace or update the vulnerable packages listed above.");
        sb.AppendLine($"{step++}. Update remaining third-party packages, then fix the hotspots above, one area per commit.");
        if (r.Infra.Any(i => i.Area is "Docker" or "CI")) sb.AppendLine($"{step++}. Update Docker base images and CI to 10.0.");
        sb.AppendLine($"{step++}. Run the full test suite, deploy to staging, and keep the previous image ready for rollback.");
        sb.AppendLine();

        // Estimate
        sb.AppendLine("## Estimate");
        sb.AppendLine();
        if (r.Estimate.Size == "-")
        {
            sb.AppendLine(r.Projects.Any(p => p.IsLegacyFramework)
                ? "No in-place upgrade to estimate: the projects that are not on a supported version are .NET Framework projects, which need a port (not covered by this estimate)."
                : "Nothing to upgrade: every project already targets a supported version.");
        }
        else
        {
            sb.AppendLine($"Size **{r.Estimate.Size}**, about **{r.Estimate.HoursLow}-{r.Estimate.HoursHigh} hours**, based on:");
            sb.AppendLine();
            foreach (var d in r.Estimate.Drivers) sb.AppendLine($"- {Esc(d)}");
        }
        sb.AppendLine();

        sb.AppendLine("## What this scan does not check");
        sb.AppendLine();
        sb.AppendLine("- Behavior that only shows at runtime (serialization output, HTTP handler defaults, logging). The test suite and a staging deploy cover these.");
        sb.AppendLine("- Code generated at build time, private NuGet feeds the scan could not reach, and projects outside the scanned path.");
        sb.AppendLine("- Porting from .NET Framework, which is a separate, larger project.");
        sb.AppendLine("- Code hotspots cover documented changes in .NET 8 to 10 and EF Core 7 to 9 that can be found by name; the full lists are linked in each row.");
        sb.AppendLine();

        if (r.NotScanned.Count > 0)
        {
            sb.AppendLine("## Files not scanned");
            sb.AppendLine();
            foreach (var n in r.NotScanned.Take(50)) sb.AppendLine($"- {Esc(n)}");
            if (r.NotScanned.Count > 50) sb.AppendLine($"- and {r.NotScanned.Count - 50} more");
            sb.AppendLine();
        }
        return sb.ToString();
    }

    private static void WritePackageTable(StringBuilder sb, string title, IReadOnlyList<PackageIssue> rows, bool includeTransitive)
    {
        sb.AppendLine($"### {title}");
        sb.AppendLine();
        if (rows.Count == 0)
        {
            sb.AppendLine("None found.");
            sb.AppendLine();
            return;
        }

        sb.AppendLine(includeTransitive ? "| Package | Version | Projects | Via | Detail |" : "| Package | Version | Projects | Detail |");
        sb.AppendLine(includeTransitive ? "| --- | --- | --- | --- | --- |" : "| --- | --- | --- | --- |");
        foreach (var g in rows.GroupBy(i => (i.Package, i.Resolved)).OrderBy(g => g.Key.Package))
        {
            var projects = string.Join(", ", g.Select(i => i.Project).Distinct());
            var via = g.All(i => i.Transitive) ? "transitive" : "direct";
            var detail = g.First().Detail;
            sb.AppendLine(includeTransitive
                ? $"| {Esc(g.Key.Package)} | {Esc(g.Key.Resolved)} | {Esc(projects)} | {via} | {Esc(detail)} |"
                : $"| {Esc(g.Key.Package)} | {Esc(g.Key.Resolved)} | {Esc(projects)} | {Esc(detail)} |");
        }
        sb.AppendLine();
    }

    /// <summary>Same data as the Markdown report, for CI and scripts. Paths are relative to the scanned root.</summary>
    public static string WriteJson(AuditResult r, string toolVersion, DateTime generatedUtc)
    {
        static string Slash(string p) => p.Replace('\\', '/');
        var data = new
        {
            toolVersion,
            generatedUtc,
            name = r.DisplayName,
            projects = r.Projects.Select(p => new
            {
                path = Rel(r, p.Path),
                p.Name,
                p.TargetFrameworks,
                status = p.TargetFrameworks.Select(Tfm.Describe),
                p.NeedsUpgrade,
                p.IsLegacyFramework,
                p.IsTestProject,
                p.Packages,
                notes = p.RawProperties,
            }),
            infra = r.Infra.Select(i => i with { File = Slash(i.File) }),
            findings = r.Findings.Select(f => f with { File = Slash(f.File) }),
            packages = r.Packages,
            estimate = r.Estimate,
            notScanned = r.NotScanned,
        };
        return System.Text.Json.JsonSerializer.Serialize(data, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)
        {
            WriteIndented = true,
            Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
        }) + "\n";
    }

    private static string Rel(AuditResult r, string path) => Path.GetRelativePath(r.RootPath, path).Replace('\\', '/');

    // Paths, names and messages come from the scanned repository: keep them from adding HTML to a report that is sent to clients.
    private static string Esc(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("|", "\\|").Replace("\r", "").Replace("\n", " ");

    private static string Code(string s) => s.Replace("`", "'").Replace("|", "\\|");
}
