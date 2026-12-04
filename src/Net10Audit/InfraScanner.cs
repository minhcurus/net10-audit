using System.Text.Json;
using System.Text.RegularExpressions;

namespace Net10Audit;

/// <summary>Checks global.json, Dockerfiles and CI definitions for pinned .NET versions.</summary>
internal static partial class InfraScanner
{
    [GeneratedRegex(@"mcr\.microsoft\.com/dotnet/(?<image>sdk|aspnet|runtime|runtime-deps|monitor)(?::(?<tag>[A-Za-z0-9._-]+))?", RegexOptions.IgnoreCase)]
    private static partial Regex McrImageRegex();

    [GeneratedRegex(@"(dotnet-version|version)\s*:\s*['""]?(?<v>\d+)\.(\d+|x)", RegexOptions.IgnoreCase)]
    private static partial Regex CiVersionRegex();

    [GeneratedRegex(@"^(docker-)?compose([.-][^/\\]*)?\.ya?ml$", RegexOptions.IgnoreCase)]
    private static partial Regex ComposeFileRegex();

    [GeneratedRegex(@"^\s*RUN\b.*\bapt(-get)?\s+install", RegexOptions.IgnoreCase)]
    private static partial Regex AptInstallRegex();

    [GeneratedRegex(@"^\s*RUN\b.*\bdotnet\s+test\b", RegexOptions.IgnoreCase)]
    private static partial Regex DotnetTestRegex();

    public static IReadOnlyList<InfraItem> Scan(string root)
    {
        var items = new List<InfraItem>();
        items.AddRange(ScanGlobalJson(root));

        foreach (var file in Discovery.EnumerateFiles(root, IsDockerfile))
        {
            items.AddRange(ScanDockerfile(root, file));
        }

        foreach (var file in Discovery.EnumerateFiles(root, IsCiFile))
        {
            items.AddRange(ScanCiFile(root, file));
        }

        return items;
    }

    private static bool IsDockerfile(string path)
    {
        var name = Path.GetFileName(path);
        return name.Equals("Dockerfile", StringComparison.OrdinalIgnoreCase)
               || name.StartsWith("Dockerfile.", StringComparison.OrdinalIgnoreCase)
               || name.EndsWith(".Dockerfile", StringComparison.OrdinalIgnoreCase)
               || IsComposeFile(name);
    }

    internal static bool IsComposeFile(string path) => ComposeFileRegex().IsMatch(Path.GetFileName(path));

    private static bool IsCiFile(string path)
    {
        var norm = path.Replace('\\', '/');
        var name = Path.GetFileName(path);
        var yaml = name.EndsWith(".yml", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".yaml", StringComparison.OrdinalIgnoreCase);
        return yaml && (norm.Contains("/.github/workflows/", StringComparison.OrdinalIgnoreCase)
                        || name.StartsWith("azure-pipelines", StringComparison.OrdinalIgnoreCase)
                        || name.Equals(".gitlab-ci.yml", StringComparison.OrdinalIgnoreCase)
                        || name.Equals("bitbucket-pipelines.yml", StringComparison.OrdinalIgnoreCase));
    }

    internal static IEnumerable<InfraItem> ScanGlobalJson(string root)
    {
        var path = Path.Combine(root, "global.json");
        if (!File.Exists(path)) yield break;

        string? version = null, rollForward = null;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            if (doc.RootElement.TryGetProperty("sdk", out var sdk))
            {
                if (sdk.TryGetProperty("version", out var v)) version = v.GetString();
                if (sdk.TryGetProperty("rollForward", out var r)) rollForward = r.GetString();
            }
        }
        catch (JsonException)
        {
            yield break;
        }

        if (version is null) yield break;
        var major = int.TryParse(version.Split('.')[0], out var m) ? m : 0;
        if (major is > 0 and < 10)
        {
            yield return new InfraItem("SDK", "global.json", 1, $"sdk.version {version}" + (rollForward is null ? "" : $", rollForward {rollForward}"),
                Severity.High, "Pin the .NET 10 SDK (10.0.1xx) or the build keeps using an out-of-support SDK.");
        }
    }

    internal static IEnumerable<InfraItem> ScanDockerfile(string root, string file)
    {
        var rel = Path.GetRelativePath(root, file);
        var lines = File.ReadAllLines(file);
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            foreach (Match m in McrImageRegex().Matches(line))
            {
                var tag = m.Groups["tag"].Success ? m.Groups["tag"].Value : "latest";
                var major = int.TryParse(tag.Split('.', '-')[0], out var v) ? v : (int?)null;
                if (major is < 10)
                {
                    yield return new InfraItem("Docker", rel, i + 1, $"{m.Groups["image"].Value}:{tag}", Severity.High,
                        $"Move to the matching 10.0 image (e.g. {m.Groups["image"].Value}:10.0).");
                }
            }

            if (AptInstallRegex().IsMatch(line))
            {
                yield return new InfraItem("Docker", rel, i + 1, line.Trim(), Severity.Medium,
                    "Default .NET 10 images are Ubuntu-based; check that apt package names still exist.");
            }

            if (DotnetTestRegex().IsMatch(line))
            {
                yield return new InfraItem("Docker", rel, i + 1, line.Trim(), Severity.Low,
                    "In .NET 10, dotnet test in containers needs a writable VSTest artifacts directory.");
            }
        }
    }

    internal static IEnumerable<InfraItem> ScanCiFile(string root, string file)
    {
        var rel = Path.GetRelativePath(root, file);
        var lines = File.ReadAllLines(file);
        var mentionsDotnet = lines.Any(l => l.Contains("dotnet", StringComparison.OrdinalIgnoreCase) || l.Contains("UseDotNet", StringComparison.OrdinalIgnoreCase));
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            foreach (Match m in McrImageRegex().Matches(line))
            {
                var tag = m.Groups["tag"].Success ? m.Groups["tag"].Value : "latest";
                if (int.TryParse(tag.Split('.', '-')[0], out var v) && v < 10)
                {
                    yield return new InfraItem("CI", rel, i + 1, $"{m.Groups["image"].Value}:{tag}", Severity.High, "Use the 10.0 image.");
                }
            }

            if (!mentionsDotnet) continue;
            var cv = CiVersionRegex().Match(line);
            if (cv.Success && int.TryParse(cv.Groups["v"].Value, out var ver) && ver is >= 5 and < 10
                && (line.Contains("dotnet-version", StringComparison.OrdinalIgnoreCase) || NearUseDotNet(lines, i)))
            {
                yield return new InfraItem("CI", rel, i + 1, line.Trim(), Severity.High, "Install the 10.0.x SDK in CI.");
            }
        }
    }

    private static bool NearUseDotNet(string[] lines, int index)
    {
        for (var j = Math.Max(0, index - 4); j < index; j++)
        {
            if (lines[j].Contains("UseDotNet", StringComparison.OrdinalIgnoreCase) || lines[j].Contains("setup-dotnet", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}
