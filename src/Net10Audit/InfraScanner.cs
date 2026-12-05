using System.Text.Json;
using System.Text.RegularExpressions;

namespace Net10Audit;

/// <summary>Checks global.json, Dockerfiles and CI definitions for pinned .NET versions.</summary>
internal static partial class InfraScanner
{
    private const string PortDoc = "https://learn.microsoft.com/dotnet/core/compatibility/containers/8.0/aspnet-port";
    private const string UbuntuDoc = "https://learn.microsoft.com/dotnet/core/compatibility/containers/10.0/default-images-use-ubuntu";

    // runtime-deps before runtime, so "runtime-deps:8.0" is not read as "runtime" with no tag.
    [GeneratedRegex(@"mcr\.microsoft\.com/dotnet/(?:core/)?(?<image>sdk|aspnet|runtime-deps|runtime|monitor)(?::(?<tag>[A-Za-z0-9._${}-]+))?", RegexOptions.IgnoreCase)]
    private static partial Regex McrImageRegex();

    // Not preceded by a letter or dash, so python-version / go-version / java-version are not read as .NET.
    [GeneratedRegex(@"(?<![\w-])(dotnet-version|version)\s*:\s*['""]?(?<v>\d+)\.(\d+|x)", RegexOptions.IgnoreCase)]
    private static partial Regex CiVersionRegex();

    [GeneratedRegex(@"^\s*dotnet-version\s*:\s*[|>][-+]?\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex CiVersionBlockRegex();

    [GeneratedRegex(@"^\s*-?\s*['""]?(?<v>\d+)\.(\d+|x)", RegexOptions.IgnoreCase)]
    private static partial Regex CiVersionItemRegex();

    // env: DOTNET_VERSION: '8.0.x', used later as ${{ env.DOTNET_VERSION }}
    [GeneratedRegex(@"^\s*\w*DOTNET\w*VERSION\w*\s*:\s*['""]?(?<v>\d+)\.(\d+|x)", RegexOptions.IgnoreCase)]
    private static partial Regex CiVersionVariableRegex();

    [GeneratedRegex(@"^(docker-)?compose([.-][^/\\]*)?\.ya?ml$", RegexOptions.IgnoreCase)]
    private static partial Regex ComposeFileRegex();

    [GeneratedRegex(@"^\s*RUN\b.*\bapt(-get)?\s+install", RegexOptions.IgnoreCase)]
    private static partial Regex AptInstallRegex();

    [GeneratedRegex(@"^\s*RUN\b.*\bdotnet\s+test\b", RegexOptions.IgnoreCase)]
    private static partial Regex DotnetTestRegex();

    [GeneratedRegex(@"^\s*ARG\s+(?<name>\w+)\s*=\s*['""]?(?<value>[^\s'""]+)", RegexOptions.IgnoreCase)]
    private static partial Regex ArgRegex();

    [GeneratedRegex(@"\$\{?(?<name>\w+)\}?")]
    private static partial Regex ArgUseRegex();

    [GeneratedRegex(@"^\s*EXPOSE\s+80(/tcp)?\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex Expose80Regex();

    [GeneratedRegex(@"ASPNETCORE_URLS|ASPNETCORE_HTTP_PORTS|HTTP_PORTS|ASPNETCORE_HTTPS_PORTS", RegexOptions.IgnoreCase)]
    private static partial Regex PortSettingRegex();

    /// <param name="root">Folder Dockerfiles and CI files are searched in; report paths are relative to it.</param>
    /// <param name="start">Folder the global.json search starts from (the solution's folder).</param>
    /// <param name="repo">Highest folder searched for global.json.</param>
    /// <param name="notScanned">Receives files that could not be read.</param>
    public static IReadOnlyList<InfraItem> Scan(string root, string? start = null, string? repo = null, List<string>? notScanned = null)
    {
        var items = new List<InfraItem>();
        items.AddRange(ScanGlobalJson(root, start ?? root, repo ?? root, notScanned));

        foreach (var file in Discovery.EnumerateFiles(root, IsDockerfile))
        {
            ReadSafely(root, file, notScanned, () => items.AddRange(ScanDockerfile(root, file)));
        }

        foreach (var file in Discovery.EnumerateFiles(root, IsCiFile))
        {
            ReadSafely(root, file, notScanned, () => items.AddRange(ScanCiFile(root, file)));
        }

        return items;
    }

    private static void ReadSafely(string root, string file, List<string>? notScanned, Action scan)
    {
        try
        {
            scan();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            notScanned?.Add($"{Path.GetRelativePath(root, file).Replace('\\', '/')}: {e.Message}");
        }
    }

    private static bool IsDockerfile(string path)
    {
        var name = Path.GetFileName(path);
        return name.Equals("Dockerfile", StringComparison.OrdinalIgnoreCase)
               || name.Equals("Containerfile", StringComparison.OrdinalIgnoreCase)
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

    /// <summary>The global.json the SDK would use: the nearest one from <paramref name="start"/> up to <paramref name="repo"/>.</summary>
    internal static IEnumerable<InfraItem> ScanGlobalJson(string root, string start, string repo, List<string>? notScanned = null)
    {
        var path = ProjectParser.WalkUp(start, repo, "global.json").FirstOrDefault();
        if (path is null) yield break;
        var rel = Path.GetRelativePath(root, path).Replace('\\', '/');

        string? version = null, rollForward = null;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            if (doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("sdk", out var sdk) && sdk.ValueKind == JsonValueKind.Object)
            {
                if (sdk.TryGetProperty("version", out var v)) version = v.ValueKind == JsonValueKind.String ? v.GetString() : v.ToString();
                if (sdk.TryGetProperty("rollForward", out var r) && r.ValueKind == JsonValueKind.String) rollForward = r.GetString();
            }
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            notScanned?.Add($"{rel}: {e.Message}");
            yield break;
        }

        if (version is null) yield break;
        var major = int.TryParse(version.Split('.')[0], out var m) ? m : 0;
        if (major is > 0 and < 10)
        {
            yield return new InfraItem("SDK", rel, 1, $"sdk.version {version}" + (rollForward is null ? "" : $", rollForward {rollForward}"),
                Severity.High, "Pin the .NET 10 SDK (10.0.1xx) or the build keeps using an out-of-support SDK.");
        }
    }

    internal static IEnumerable<InfraItem> ScanDockerfile(string root, string file)
    {
        var rel = Path.GetRelativePath(root, file).Replace('\\', '/');
        var lines = File.ReadAllLines(file);
        var args = new Dictionary<string, string>(StringComparer.Ordinal);
        var items = new List<InfraItem>();
        var oldAspNetImage = false;
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var arg = ArgRegex().Match(line);
            if (arg.Success) args[arg.Groups["name"].Value] = arg.Groups["value"].Value;

            foreach (Match m in McrImageRegex().Matches(line))
            {
                var image = m.Groups["image"].Value;
                var tag = m.Groups["tag"].Success ? m.Groups["tag"].Value : "latest";
                if (tag.Contains('$'))
                {
                    var resolved = ArgUseRegex().Replace(tag, a => args.TryGetValue(a.Groups["name"].Value, out var v) ? v : a.Value);
                    if (resolved.Contains('$'))
                    {
                        items.Add(new InfraItem("Docker", rel, i + 1, $"{image}:{tag}", Severity.Medium,
                            "The tag comes from a build argument; check which version the build passes and use a 10.0 tag."));
                        continue;
                    }
                    tag = resolved;
                }

                var major = int.TryParse(tag.Split('.', '-')[0], out var v2) ? v2 : (int?)null;
                if (major is < 10)
                {
                    if (image is "aspnet" or "runtime" or "runtime-deps" && major < 8) oldAspNetImage = true;
                    items.Add(new InfraItem("Docker", rel, i + 1, $"{image}:{tag}", Severity.High, ImageAdvice(image, tag)));
                }
            }

            if (AptInstallRegex().IsMatch(line))
            {
                items.Add(new InfraItem("Docker", rel, i + 1, line.Trim(), Severity.Medium,
                    $"Default .NET 10 images are Ubuntu-based; check that apt package names still exist ({UbuntuDoc})."));
            }

            if (DotnetTestRegex().IsMatch(line))
            {
                items.Add(new InfraItem("Docker", rel, i + 1, line.Trim(), Severity.Low,
                    "In .NET 10, dotnet test in containers needs a writable VSTest artifacts directory."));
            }
        }

        // .NET 8+ images listen on 8080; an app built on a 6/7 image that exposes 80 stops answering after the move.
        if (oldAspNetImage && !lines.Any(l => PortSettingRegex().IsMatch(l)))
        {
            for (var i = 0; i < lines.Length; i++)
            {
                if (Expose80Regex().IsMatch(lines[i]))
                {
                    items.Add(new InfraItem("Docker", rel, i + 1, lines[i].Trim(), Severity.High,
                        $"Since .NET 8 the ASP.NET Core image listens on port 8080, not 80. Set ASPNETCORE_HTTP_PORTS=80 or move the port mapping to 8080 ({PortDoc})."));
                }
            }
        }

        return items;
    }

    private static string ImageAdvice(string image, string tag)
    {
        var debian = tag.Contains("bookworm", StringComparison.OrdinalIgnoreCase)
                     || tag.Contains("bullseye", StringComparison.OrdinalIgnoreCase)
                     || tag.Contains("buster", StringComparison.OrdinalIgnoreCase);
        return debian
            ? $"Move to a 10.0 image. There are no Debian images for .NET 10: use {image}:10.0 (Ubuntu), -noble-chiseled, -alpine or -azurelinux ({UbuntuDoc})."
            : $"Move to the matching 10.0 image (e.g. {image}:10.0).";
    }

    internal static IEnumerable<InfraItem> ScanCiFile(string root, string file)
    {
        var rel = Path.GetRelativePath(root, file).Replace('\\', '/');
        var lines = File.ReadAllLines(file);
        var items = new List<InfraItem>();
        var mentionsDotnet = lines.Any(l => l.Contains("dotnet", StringComparison.OrdinalIgnoreCase) || l.Contains("UseDotNet", StringComparison.OrdinalIgnoreCase));
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            foreach (Match m in McrImageRegex().Matches(line))
            {
                var tag = m.Groups["tag"].Success ? m.Groups["tag"].Value : "latest";
                if (int.TryParse(tag.Split('.', '-')[0], out var v) && v < 10)
                {
                    items.Add(new InfraItem("CI", rel, i + 1, $"{m.Groups["image"].Value}:{tag}", Severity.High, "Use the 10.0 image."));
                }
            }

            if (!mentionsDotnet) continue;

            if (CiVersionBlockRegex().IsMatch(line))
            {
                // dotnet-version: |  followed by one version per indented line
                var indent = line.Length - line.TrimStart().Length;
                for (var j = i + 1; j < lines.Length; j++)
                {
                    if (lines[j].Trim().Length == 0) continue;
                    if (lines[j].Length - lines[j].TrimStart().Length <= indent) break;
                    var item = CiVersionItemRegex().Match(lines[j]);
                    if (item.Success && int.TryParse(item.Groups["v"].Value, out var bv) && bv < 10)
                        items.Add(new InfraItem("CI", rel, j + 1, lines[j].Trim(), Severity.High, "Install the 10.0.x SDK in CI."));
                }
                continue;
            }

            var variable = CiVersionVariableRegex().Match(line);
            if (variable.Success && int.TryParse(variable.Groups["v"].Value, out var vv) && vv < 10)
            {
                items.Add(new InfraItem("CI", rel, i + 1, line.Trim(), Severity.High, "Set this version variable to 10.0.x."));
                continue;
            }

            var cv = CiVersionRegex().Match(line);
            if (cv.Success && int.TryParse(cv.Groups["v"].Value, out var ver) && ver is >= 1 and < 10
                && (line.Contains("dotnet-version", StringComparison.OrdinalIgnoreCase) || NearUseDotNet(lines, i)))
            {
                items.Add(new InfraItem("CI", rel, i + 1, line.Trim(), Severity.High, "Install the 10.0.x SDK in CI."));
            }
        }
        return items;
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
