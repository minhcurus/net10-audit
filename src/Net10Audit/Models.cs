namespace Net10Audit;

internal enum Severity { Low, Medium, High }

internal sealed record PackageRef(string Id, string? Version, bool CentrallyManaged);

internal sealed record ProjectInfo(
    string Path,
    string Name,
    IReadOnlyList<string> TargetFrameworks,
    bool IsSdkStyle,
    bool IsTestProject,
    IReadOnlyList<PackageRef> Packages,
    IReadOnlyList<string> RawProperties)
{
    // A project that also targets modern .NET (net472;net8.0) is upgraded in place; only all-Framework or old-style projects need a port.
    public bool IsLegacyFramework =>
        !IsSdkStyle || (TargetFrameworks.Count > 0 && TargetFrameworks.All(t => Tfm.Classify(t) == TfmKind.NetFramework));

    public bool NeedsUpgrade =>
        TargetFrameworks.Any(t => Tfm.Classify(t) is TfmKind.OutOfSupport or TfmKind.EndedNov2026);
}

internal sealed record Finding(
    string RuleId,
    Severity Severity,
    string Title,
    string Introduced,
    string Kind,
    string DocUrl,
    string File,
    int Line,
    string Snippet);

internal sealed record InfraItem(
    string Area,
    string File,
    int Line,
    string Found,
    Severity Severity,
    string Advice);

internal sealed record PackageIssue(
    string Project,
    string Framework,
    string Package,
    string Resolved,
    string Category,
    string Detail,
    bool Transitive);

internal sealed record PackageScanResult(bool Ran, IReadOnlyList<PackageIssue> Issues, IReadOnlyList<string> Problems);

internal sealed record AuditResult(
    string RootPath,
    string DisplayName,
    IReadOnlyList<ProjectInfo> Projects,
    IReadOnlyList<InfraItem> Infra,
    IReadOnlyList<Finding> Findings,
    PackageScanResult Packages,
    Estimate Estimate,
    IReadOnlyList<string> NotScanned);

internal sealed record Estimate(string Size, int HoursLow, int HoursHigh, IReadOnlyList<string> Drivers);
