namespace Net10Audit;

/// <summary>
/// Rough size estimate. The weights are a starting heuristic, not a measurement:
/// tune them after comparing estimates with real hours on finished upgrades.
/// </summary>
internal static class Estimator
{
    public static Estimate Calculate(IReadOnlyList<ProjectInfo> projects, IReadOnlyList<InfraItem> infra, IReadOnlyList<Finding> findings, PackageScanResult packages)
    {
        var drivers = new List<string>();
        double points = 0;

        var toUpgrade = projects.Where(p => p.NeedsUpgrade && !p.IsLegacyFramework).ToList();
        var appProjects = toUpgrade.Count(p => !p.IsTestProject);
        var testProjects = toUpgrade.Count(p => p.IsTestProject);
        points += appProjects * 0.75 + testProjects * 0.35;
        if (toUpgrade.Count > 0) drivers.Add($"{appProjects} app/library and {testProjects} test project(s) to retarget");

        var legacy = projects.Count(p => p.IsLegacyFramework);
        if (legacy > 0) drivers.Add($"{legacy} .NET Framework project(s) need a separate port and are excluded from this estimate");

        var distinctRules = findings
            .GroupBy(f => f.RuleId)
            .Select(g => g.First())
            .ToList();
        foreach (var f in distinctRules)
        {
            points += f.Severity switch { Severity.High => 2.0, Severity.Medium => 1.0, _ => 0.25 };
        }
        if (distinctRules.Count > 0) drivers.Add($"{distinctRules.Count} breaking-change area(s) to review ({distinctRules.Count(f => f.Severity == Severity.High)} high)");

        var infraHigh = infra.Count(i => i.Severity >= Severity.Medium);
        points += infraHigh * 0.5;
        if (infraHigh > 0) drivers.Add($"{infraHigh} build/deploy file change(s) (SDK, Docker, CI)");

        if (packages.Ran)
        {
            var vulnerable = packages.Issues.Where(i => i.Category == "vulnerable").Select(i => i.Package).Distinct().Count();
            var deprecated = packages.Issues.Where(i => i.Category == "deprecated" && !i.Transitive).Select(i => i.Package).Distinct().Count();
            var outdated = packages.Issues.Where(i => i.Category == "outdated" && !i.Transitive).Select(i => i.Package).Distinct().Count();
            points += vulnerable * 0.5 + deprecated * 0.5 + Math.Min(outdated * 0.15, 4);
            if (vulnerable + deprecated + outdated > 0)
                drivers.Add($"packages: {vulnerable} vulnerable, {deprecated} deprecated, {outdated} outdated (direct)");
        }
        else
        {
            drivers.Add("package scan not run - estimate excludes package work");
        }

        // Base: setup, baseline build/test run, PR write-up and rollout notes.
        var hours = 2 + points * 1.25;
        var low = (int)Math.Max(1, Math.Floor(hours * 0.8));
        var high = (int)Math.Ceiling(hours * 1.4);
        var size = high <= 10 ? "S" : high <= 24 ? "M" : "L";
        // Projects already on .NET 10 can still ship on an old SDK or image; that is work too.
        if (toUpgrade.Count == 0 && infraHigh == 0)
        {
            size = "-";
            drivers.Insert(0, "no project targets an out-of-support .NET version");
        }

        return new Estimate(size, low, high, drivers);
    }
}
