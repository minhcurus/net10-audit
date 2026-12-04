using System.Diagnostics;
using System.Text.Json;

namespace Net10Audit;

/// <summary>
/// Runs `dotnet list package` with --vulnerable, --deprecated and --outdated (JSON output) for each project.
/// Needs network access to the package sources and a restored project (use --restore).
/// </summary>
internal static class PackageScanner
{
    private static readonly (string Flag, string Category)[] Checks =
    [
        ("--vulnerable", "vulnerable"),
        ("--deprecated", "deprecated"),
        ("--outdated", "outdated"),
    ];

    public static PackageScanResult Scan(IReadOnlyList<ProjectInfo> projects, bool restore, TextWriter log, TimeSpan timeout)
    {
        var issues = new List<PackageIssue>();
        var problems = new List<string>();
        var ran = false;

        foreach (var project in projects.Where(p => p.IsSdkStyle))
        {
            if (restore)
            {
                log.WriteLine($"  restore {project.Name}");
                var (code, _, err) = Run($"restore \"{project.Path}\"", timeout);
                if (code != 0)
                {
                    problems.Add($"{project.Name}: restore failed - {FirstLine(err)}");
                    continue;
                }
            }

            foreach (var (flag, category) in Checks)
            {
                log.WriteLine($"  list package {flag} {project.Name}");
                var (code, output, err) = Run($"list \"{project.Path}\" package {flag} --include-transitive --format json", timeout);
                if (!LooksLikeJson(output) && code != -1)
                {
                    // NuGet bug: `--outdated --include-transitive` can print "Error: Sequence contains no matching element"
                    // instead of JSON; direct packages still list fine without --include-transitive.
                    problems.Add($"{project.Name} ({flag}): transitive packages not checked - dotnet list package failed: {FirstLine(output) ?? FirstLine(err) ?? $"exit code {code}"}");
                    (code, output, err) = Run($"list \"{project.Path}\" package {flag} --format json", timeout);
                }
                if (string.IsNullOrWhiteSpace(output))
                {
                    problems.Add($"{project.Name} ({flag}): {FirstLine(err) ?? $"exit code {code}"}");
                    continue;
                }

                try
                {
                    var parsed = Parse(output, category, project.Name, problems);
                    issues.AddRange(parsed);
                    ran = true;
                }
                catch (JsonException)
                {
                    problems.Add($"{project.Name} ({flag}): could not read JSON output - {FirstLine(output)}");
                }
            }
        }

        return new PackageScanResult(ran, issues, problems.Distinct().ToList());
    }

    /// <summary>Parses the JSON produced by `dotnet list package --format json` (report format version 1).</summary>
    internal static IReadOnlyList<PackageIssue> Parse(string json, string category, string projectName, List<string> problems)
    {
        var result = new List<PackageIssue>();
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        if (root.TryGetProperty("problems", out var probs) && probs.ValueKind == JsonValueKind.Array)
        {
            foreach (var p in probs.EnumerateArray())
            {
                var text = p.TryGetProperty("text", out var t) ? t.GetString() : null;
                if (!string.IsNullOrWhiteSpace(text)) problems.Add($"{projectName}: {text}");
            }
        }

        if (!root.TryGetProperty("projects", out var projects) || projects.ValueKind != JsonValueKind.Array) return result;

        foreach (var proj in projects.EnumerateArray())
        {
            if (!proj.TryGetProperty("frameworks", out var frameworks) || frameworks.ValueKind != JsonValueKind.Array) continue;
            foreach (var fw in frameworks.EnumerateArray())
            {
                var framework = Str(fw, "framework") ?? "?";
                foreach (var (listName, transitive) in new[] { ("topLevelPackages", false), ("transitivePackages", true) })
                {
                    if (!fw.TryGetProperty(listName, out var list) || list.ValueKind != JsonValueKind.Array) continue;
                    foreach (var pkg in list.EnumerateArray())
                    {
                        var id = Str(pkg, "id") ?? "?";
                        var resolved = Str(pkg, "resolvedVersion") ?? Str(pkg, "requestedVersion") ?? "?";
                        var detail = category switch
                        {
                            "vulnerable" => Vulnerabilities(pkg),
                            "deprecated" => Deprecation(pkg),
                            _ => Str(pkg, "latestVersion") is { } latest ? $"latest {latest}" : "",
                        };
                        result.Add(new PackageIssue(projectName, framework, id, resolved, category, detail, transitive));
                    }
                }
            }
        }

        return result;
    }

    private static string Vulnerabilities(JsonElement pkg)
    {
        if (!pkg.TryGetProperty("vulnerabilities", out var vulns) || vulns.ValueKind != JsonValueKind.Array) return "";
        return string.Join("; ", vulns.EnumerateArray().Select(v =>
        {
            var sev = Str(v, "severity") ?? "?";
            var url = Str(v, "advisoryurl") ?? Str(v, "advisoryUrl") ?? "";
            return $"{sev} {url}".Trim();
        }));
    }

    private static string Deprecation(JsonElement pkg)
    {
        var reasons = pkg.TryGetProperty("deprecationReasons", out var r) && r.ValueKind == JsonValueKind.Array
            ? string.Join(", ", r.EnumerateArray().Select(x => x.GetString()))
            : "";
        if (pkg.TryGetProperty("alternativePackage", out var alt) && alt.ValueKind == JsonValueKind.Object)
        {
            var altId = Str(alt, "id");
            if (altId is not null) reasons += (reasons.Length > 0 ? "; " : "") + $"use {altId}";
        }
        return reasons;
    }

    internal static bool LooksLikeJson(string? output) => output?.TrimStart().StartsWith('{') == true;

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static string? FirstLine(string? s) =>
        string.IsNullOrWhiteSpace(s) ? null : s.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();

    private static (int Code, string Out, string Err) Run(string args, TimeSpan timeout)
    {
        var psi = new ProcessStartInfo("dotnet", args)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        psi.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        psi.Environment["DOTNET_NOLOGO"] = "1";

        using var process = Process.Start(psi) ?? throw new InvalidOperationException("Could not start dotnet");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(timeout))
        {
            try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            return (-1, "", $"timed out after {timeout.TotalSeconds:0}s");
        }
        return (process.ExitCode, stdout.Result, stderr.Result);
    }
}
