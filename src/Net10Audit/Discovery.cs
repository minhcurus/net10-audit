using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Net10Audit;

/// <summary>Finds project files from a .sln, .slnx, a project file or a folder.</summary>
internal static partial class Discovery
{
    private static readonly HashSet<string> SkippedDirs = new(StringComparer.OrdinalIgnoreCase)
    {
        "bin", "obj", ".git", ".vs", ".idea", "node_modules", "artifacts", ".vscode", "TestResults",
    };

    private static readonly string[] ProjectExtensions = [".csproj", ".fsproj", ".vbproj"];

    [GeneratedRegex(@"^Project\(""\{[^}]+\}""\)\s*=\s*""[^""]*"",\s*""(?<path>[^""]+)""", RegexOptions.Multiline)]
    private static partial Regex SlnProjectRegex();

    /// <returns>Root directory used for scanning and the list of project paths.</returns>
    public static (string Root, IReadOnlyList<string> Projects) Find(string input)
    {
        var full = Path.GetFullPath(input);
        if (File.Exists(full))
        {
            var dir = Path.GetDirectoryName(full)!;
            var ext = Path.GetExtension(full).ToLowerInvariant();
            return ext switch
            {
                ".sln" => (dir, FromSln(full)),
                ".slnx" => (dir, FromSlnx(full)),
                ".slnf" => (dir, FromSlnf(full)),
                _ when ProjectExtensions.Contains(ext) => (dir, [full]),
                _ => throw new ArgumentException($"Unsupported file type: {ext}. Pass a .sln, .slnx, .slnf, project file or folder."),
            };
        }

        if (Directory.Exists(full))
        {
            return (full, EnumerateFiles(full, f => ProjectExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                .ToList());
        }

        throw new FileNotFoundException($"Path not found: {input}");
    }

    internal static IReadOnlyList<string> FromSln(string slnPath)
    {
        var dir = Path.GetDirectoryName(slnPath)!;
        var text = File.ReadAllText(slnPath);
        return SlnProjectRegex().Matches(text)
            .Select(m => m.Groups["path"].Value)
            .Where(p => ProjectExtensions.Contains(Path.GetExtension(p).ToLowerInvariant()))
            .Select(p => Path.GetFullPath(Path.Combine(dir, Normalize(p))))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    internal static IReadOnlyList<string> FromSlnx(string slnxPath)
    {
        var dir = Path.GetDirectoryName(slnxPath)!;
        var doc = XDocument.Load(slnxPath);
        return doc.Descendants()
            .Where(e => e.Name.LocalName == "Project")
            .Select(e => (string?)e.Attribute("Path"))
            .OfType<string>()
            .Where(p => ProjectExtensions.Contains(Path.GetExtension(p).ToLowerInvariant()))
            .Select(p => Path.GetFullPath(Path.Combine(dir, Normalize(p))))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>A solution filter: JSON naming the solution and the projects to load, relative to the solution's folder.</summary>
    internal static IReadOnlyList<string> FromSlnf(string slnfPath)
    {
        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(slnfPath), new System.Text.Json.JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = System.Text.Json.JsonCommentHandling.Skip });
        var root = doc.RootElement;
        if (root.ValueKind != System.Text.Json.JsonValueKind.Object
            || !root.TryGetProperty("solution", out var solution) || solution.ValueKind != System.Text.Json.JsonValueKind.Object
            || !solution.TryGetProperty("projects", out var projects) || projects.ValueKind != System.Text.Json.JsonValueKind.Array)
            throw new InvalidDataException($"Not a solution filter (expected solution.projects): {slnfPath}");
        var slnfDir = Path.GetDirectoryName(slnfPath)!;
        var dir = solution.TryGetProperty("path", out var sp) && sp.ValueKind == System.Text.Json.JsonValueKind.String && !string.IsNullOrWhiteSpace(sp.GetString())
            ? Path.GetDirectoryName(Path.GetFullPath(Path.Combine(slnfDir, Normalize(sp.GetString()!))))!
            : slnfDir;
        return projects.EnumerateArray()
            .Where(e => e.ValueKind == System.Text.Json.JsonValueKind.String)
            .Select(e => Path.GetFullPath(Path.Combine(dir, Normalize(e.GetString()!))))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// The repository root: the nearest folder at or above <paramref name="start"/> that holds .git.
    /// global.json, Directory.*.props and CI files usually live there even when the solution sits in src/.
    /// Without a .git folder the start folder is used.
    /// </summary>
    public static string RepoRoot(string start)
    {
        for (var dir = new DirectoryInfo(Path.GetFullPath(start)); dir is not null; dir = dir.Parent)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, ".git")) || File.Exists(Path.Combine(dir.FullName, ".git"))) return dir.FullName;
        }
        return Path.GetFullPath(start);
    }

    /// <summary>Recursively enumerates files, skipping build output and tooling folders.</summary>
    public static IEnumerable<string> EnumerateFiles(string root, Func<string, bool> predicate)
    {
        var stack = new Stack<string>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var dir = stack.Pop();
            IEnumerable<string> files, dirs;
            try
            {
                files = Directory.EnumerateFiles(dir);
                dirs = Directory.EnumerateDirectories(dir);
            }
            catch (Exception e) when (e is UnauthorizedAccessException or IOException)
            {
                continue;
            }

            foreach (var f in files)
            {
                if (predicate(f)) yield return f;
            }

            foreach (var d in dirs)
            {
                if (SkippedDirs.Contains(Path.GetFileName(d)) || IsLink(d) || IsNuGetPackagesFolder(d)) continue;
                stack.Push(d);
            }
        }
    }

    // Junctions and symlinks can point back up the tree and make the walk count the same projects many times.
    private static bool IsLink(string dir)
    {
        try { return File.GetAttributes(dir).HasFlag(FileAttributes.ReparsePoint); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return true; }
    }

    /// <summary>A packages.config restore folder (packages/Name.1.0.0/Name.1.0.0.nupkg), as opposed to a monorepo packages/ folder with source.</summary>
    private static bool IsNuGetPackagesFolder(string dir)
    {
        if (!Path.GetFileName(dir).Equals("packages", StringComparison.OrdinalIgnoreCase)) return false;
        try
        {
            return Directory.EnumerateFiles(dir, "*.nupkg").Any()
                   || Directory.EnumerateDirectories(dir).Take(20).Any(sub => Directory.EnumerateFiles(sub, "*.nupkg").Any());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return true; }
    }

    private static string Normalize(string p) => p.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
}
