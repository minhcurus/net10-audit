using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Net10Audit;

/// <summary>Finds project files from a .sln, .slnx, a project file or a folder.</summary>
internal static partial class Discovery
{
    private static readonly HashSet<string> SkippedDirs = new(StringComparer.OrdinalIgnoreCase)
    {
        "bin", "obj", ".git", ".vs", ".idea", "node_modules", "packages", "artifacts", ".vscode", "TestResults",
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
                _ when ProjectExtensions.Contains(ext) => (dir, [full]),
                _ => throw new ArgumentException($"Unsupported file type: {ext}. Pass a .sln, .slnx, project file or folder."),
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
            .Where(File.Exists)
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
            .Where(File.Exists)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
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
                if (!SkippedDirs.Contains(Path.GetFileName(d))) stack.Push(d);
            }
        }
    }

    private static string Normalize(string p) => p.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
}
