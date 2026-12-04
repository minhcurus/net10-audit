using System.Text.RegularExpressions;

namespace Net10Audit;

internal enum TfmKind { Current, Newer, EndedNov2026, OutOfSupport, NetStandard, NetFramework, Unresolved, Unknown }

/// <summary>Classifies target framework monikers against the .NET support policy (as of Dec 2026).</summary>
internal static partial class Tfm
{
    // .NET 8 (LTS) and .NET 9 (STS) both reached end of support on 2026-11-10.
    // .NET 10 (LTS) is supported until November 2028.
    // Source: https://dotnet.microsoft.com/platform/support/policy/dotnet-core
    public const string EndOfSupportDate = "2026-11-10";

    [GeneratedRegex(@"^net(?<maj>\d+)\.(?<min>\d+)(-[a-z0-9.]+)?$", RegexOptions.IgnoreCase)]
    private static partial Regex ModernRegex();

    [GeneratedRegex(@"^netcoreapp\d", RegexOptions.IgnoreCase)]
    private static partial Regex CoreAppRegex();

    [GeneratedRegex(@"^netstandard\d", RegexOptions.IgnoreCase)]
    private static partial Regex StandardRegex();

    [GeneratedRegex(@"^(net[1-4]\d{1,2}|v[1-4]\.\d)", RegexOptions.IgnoreCase)]
    private static partial Regex FrameworkRegex();

    public static int? Major(string tfm)
    {
        var m = ModernRegex().Match(tfm.Trim());
        return m.Success ? int.Parse(m.Groups["maj"].Value) : null;
    }

    public static TfmKind Classify(string tfm)
    {
        tfm = tfm.Trim();
        if (tfm.Contains("$(")) return TfmKind.Unresolved;
        if (StandardRegex().IsMatch(tfm)) return TfmKind.NetStandard;
        if (CoreAppRegex().IsMatch(tfm)) return TfmKind.OutOfSupport;
        var major = Major(tfm);
        if (major is not null)
        {
            return major switch
            {
                >= 11 => TfmKind.Newer,
                10 => TfmKind.Current,
                8 or 9 => TfmKind.EndedNov2026,
                >= 5 => TfmKind.OutOfSupport,
                _ => TfmKind.Unknown,
            };
        }
        if (FrameworkRegex().IsMatch(tfm)) return TfmKind.NetFramework;
        return TfmKind.Unknown;
    }

    public static string Describe(string tfm) => Classify(tfm) switch
    {
        TfmKind.Current => "Supported (LTS until Nov 2028)",
        TfmKind.Newer => "Newer than .NET 10 - check its support window",
        TfmKind.EndedNov2026 => $"Out of support since {EndOfSupportDate}",
        TfmKind.OutOfSupport => "Out of support (older release)",
        TfmKind.NetStandard => "Library target - can stay",
        TfmKind.NetFramework => ".NET Framework - needs a port, not an in-place upgrade",
        TfmKind.Unresolved => "Set via MSBuild property - check manually",
        _ => "Unrecognised",
    };

    /// <summary>Suggested replacement for a TFM, keeping OS-specific suffixes such as -windows.</summary>
    public static string Suggest(string tfm)
    {
        var kind = Classify(tfm);
        if (kind is not (TfmKind.EndedNov2026 or TfmKind.OutOfSupport)) return tfm;
        var dash = tfm.IndexOf('-');
        var suffix = dash > 0 && tfm.StartsWith("net", StringComparison.OrdinalIgnoreCase) && Major(tfm) is not null
            ? tfm[dash..]
            : "";
        return "net10.0" + suffix;
    }
}
