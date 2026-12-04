using System.Xml.Linq;

namespace Net10Audit;

/// <summary>Reads target frameworks and package references from project files without running MSBuild.</summary>
internal static class ProjectParser
{
    private static readonly string[] InheritedFiles = ["Directory.Build.props", "Directory.Packages.props", "Directory.Build.targets"];

    public static ProjectInfo Parse(string projectPath, string scanRoot)
    {
        var doc = XDocument.Load(projectPath);
        var root = doc.Root ?? throw new InvalidDataException($"Empty project file: {projectPath}");
        var isSdkStyle = root.Attribute("Sdk") is not null || root.Elements().Any(e => e.Name.LocalName == "Sdk");

        var tfms = ReadTfms(root);
        var notes = new List<string>();
        if (tfms.Count == 0)
        {
            // Fall back to files the SDK imports automatically, nearest first.
            var inheritedFrom = InheritedFiles
                .SelectMany(f => WalkUp(Path.GetDirectoryName(projectPath)!, scanRoot, f))
                .OrderByDescending(p => p.Length);
            foreach (var props in inheritedFrom)
            {
                var inherited = ReadTfms(XDocument.Load(props).Root!);
                if (inherited.Count > 0)
                {
                    tfms = inherited;
                    notes.Add($"TargetFramework inherited from {Path.GetRelativePath(scanRoot, props)}");
                    break;
                }
            }
        }

        if (tfms.Any(t => t.Contains("$(")))
        {
            var props = Properties(projectPath, scanRoot, root);
            tfms = tfms.SelectMany(t => Expand(t, props).Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).Distinct().ToList();
            if (!tfms.Any(t => t.Contains("$("))) notes.Add("TargetFramework resolved from MSBuild properties");
        }

        if (!isSdkStyle)
        {
            var legacyVersion = Value(root, "TargetFrameworkVersion");
            if (legacyVersion is not null) tfms = [legacyVersion];
        }

        var central = CentralVersions(Path.GetDirectoryName(projectPath)!, scanRoot);
        var packages = root.Descendants()
            .Where(e => e.Name.LocalName == "PackageReference")
            .Select(e =>
            {
                var id = (string?)e.Attribute("Include") ?? (string?)e.Attribute("Update") ?? "";
                var version = (string?)e.Attribute("Version")
                              ?? (string?)e.Attribute("VersionOverride")
                              ?? e.Elements().FirstOrDefault(c => c.Name.LocalName == "Version")?.Value;
                var isCentral = version is null && central is not null && central.ContainsKey(id);
                if (isCentral) version = central![id];
                return new PackageRef(id, version, isCentral);
            })
            .Where(p => p.Id.Length > 0)
            .ToList();

        var isTest = packages.Any(p => p.Id is "Microsoft.NET.Test.Sdk" or "xunit" or "xunit.v3" or "NUnit" or "MSTest" or "MSTest.TestFramework")
                     || string.Equals(Value(root, "IsTestProject"), "true", StringComparison.OrdinalIgnoreCase);

        var rawProps = root.Descendants()
            .Where(e => e.Name.LocalName is "ToolCommandName" or "PackAsTool" or "IncludeOpenAPIAnalyzers" or "EnableDynamicNativeInstrumentation")
            .Select(e => $"{e.Name.LocalName}={e.Value.Trim()}")
            .Concat(notes)
            .ToList();

        return new ProjectInfo(
            projectPath,
            Path.GetFileNameWithoutExtension(projectPath),
            tfms,
            isSdkStyle,
            isTest,
            packages,
            rawProps);
    }

    private static List<string> ReadTfms(XElement root)
    {
        var multi = Value(root, "TargetFrameworks");
        if (multi is not null)
        {
            return multi.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct().ToList();
        }

        var single = Value(root, "TargetFramework");
        return single is null ? [] : [single.Trim()];
    }

    /// <summary>Plain PropertyGroup values from inherited files (farthest first) and the project, later ones winning.</summary>
    // shortcut: ignores Condition attributes and imports other than Directory.*; upgrade to MSBuild evaluation if real repos need it.
    private static Dictionary<string, string> Properties(string projectPath, string scanRoot, XElement projectRoot)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var roots = InheritedFiles
            .SelectMany(f => WalkUp(Path.GetDirectoryName(projectPath)!, scanRoot, f))
            .OrderBy(p => p.Length)
            .Select(p => XDocument.Load(p).Root!)
            .Append(projectRoot);
        foreach (var r in roots)
        {
            foreach (var e in r.Elements().Where(g => g.Name.LocalName == "PropertyGroup").SelectMany(g => g.Elements()))
            {
                if (!e.HasElements && !string.IsNullOrWhiteSpace(e.Value)) map[e.Name.LocalName] = e.Value.Trim();
            }
        }
        return map;
    }

    internal static string Expand(string value, IReadOnlyDictionary<string, string> props)
    {
        var original = value;
        for (var i = 0; i < 5 && value.Contains("$("); i++) // bounded: a property may refer to itself
        {
            value = System.Text.RegularExpressions.Regex.Replace(value, @"\$\((\w+)\)", m => props.TryGetValue(m.Groups[1].Value, out var v) ? v : m.Value);
            if (value.Length > 4096) return original; // repeated references can grow exponentially; leave it for a manual check
        }
        return value;
    }

    private static string? Value(XElement root, string name) =>
        root.Descendants().FirstOrDefault(e => e.Name.LocalName == name && !string.IsNullOrWhiteSpace(e.Value))?.Value.Trim();

    /// <summary>Reads PackageVersion items from the nearest Directory.Packages.props (Central Package Management).</summary>
    internal static Dictionary<string, string>? CentralVersions(string projectDir, string scanRoot)
    {
        var file = WalkUp(projectDir, scanRoot, "Directory.Packages.props").FirstOrDefault();
        if (file is null) return null;
        var doc = XDocument.Load(file);
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in doc.Descendants().Where(e => e.Name.LocalName == "PackageVersion"))
        {
            var id = (string?)e.Attribute("Include");
            var v = (string?)e.Attribute("Version");
            if (id is not null && v is not null) map[id] = v;
        }
        return map;
    }

    /// <summary>Yields files with the given name from <paramref name="start"/> up to and including <paramref name="stop"/>.</summary>
    internal static IEnumerable<string> WalkUp(string start, string stop, string fileName)
    {
        var dir = new DirectoryInfo(start);
        var stopFull = Path.GetFullPath(stop).TrimEnd(Path.DirectorySeparatorChar);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, fileName);
            if (File.Exists(candidate)) yield return candidate;
            if (string.Equals(dir.FullName.TrimEnd(Path.DirectorySeparatorChar), stopFull, StringComparison.OrdinalIgnoreCase)) yield break;
            dir = dir.Parent;
        }
    }
}
