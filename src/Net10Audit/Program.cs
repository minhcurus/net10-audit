using System.Reflection;
using Net10Audit;

return Cli.Run(args, Console.Out, Console.Error);

internal static class Cli
{
    private const string Help = """
        net10-audit - find what has to change to move a .NET solution to .NET 10 LTS

        Usage:
          net10-audit <path> [options]

        <path>  A .sln, .slnx, .slnf, project file or folder (default: current folder)

        Options:
          -o, --output <file>    Write the report to a file (default: stdout)
              --format <md|json> Report format (default: md)
          -n, --name <text>      Name shown in the report title (default: folder name)
              --restore          Run 'dotnet restore' before the package scan
              --skip-packages    Do not run 'dotnet list package' (works offline)
              --max-locations <n> Locations listed per hotspot (default: 5)
              --ci               Exit with code 3 if any project targets an out-of-support .NET
          -v, --version          Show version
          -h, --help             Show this help

        Exit codes: 0 ok, 1 error, 3 out-of-support target found (with --ci)
        """;

    public static int Run(string[] args, TextWriter stdout, TextWriter stderr)
    {
        string? path = null, output = null, name = null;
        var json = false;
        bool restore = false, skipPackages = false, ci = false;
        var maxLocations = 5;

        for (var i = 0; i < args.Length; i++)
        {
            var a = args[i];
            switch (a)
            {
                case "-h" or "--help":
                    stdout.WriteLine(Help);
                    return 0;
                case "-v" or "--version":
                    stdout.WriteLine(Version);
                    return 0;
                case "-o" or "--output" when i + 1 < args.Length:
                    output = args[++i];
                    break;
                case "-n" or "--name" when i + 1 < args.Length:
                    name = args[++i];
                    break;
                case "--max-locations" when i + 1 < args.Length && int.TryParse(args[i + 1], out var n) && n > 0:
                    maxLocations = n;
                    i++;
                    break;
                case "--format" when i + 1 < args.Length && args[i + 1] is "md" or "json":
                    json = args[++i] == "json";
                    break;
                case "--restore":
                    restore = true;
                    break;
                case "--skip-packages":
                    skipPackages = true;
                    break;
                case "--ci":
                    ci = true;
                    break;
                default:
                    if (a.StartsWith('-'))
                    {
                        stderr.WriteLine($"Unknown or incomplete option: {a}\n");
                        stderr.WriteLine(Help);
                        return 1;
                    }
                    if (path is not null)
                    {
                        stderr.WriteLine($"Only one path is allowed (got '{path}' and '{a}').");
                        return 1;
                    }
                    path = a;
                    break;
            }
        }

        try
        {
            var log = output is null ? stderr : stdout;
            var result = Audit(path ?? ".", name, restore, skipPackages, log);
            var report = json
                ? ReportWriter.WriteJson(result, Version, DateTime.UtcNow)
                : ReportWriter.Write(result, Version, maxLocations, DateTime.UtcNow);

            if (output is null)
            {
                stdout.Write(report);
            }
            else
            {
                File.WriteAllText(output, report);
                stdout.WriteLine($"Report written to {Path.GetFullPath(output)}");
                stdout.WriteLine($"{result.Projects.Count(p => p.NeedsUpgrade)} project(s) to upgrade, size {result.Estimate.Size} ({result.Estimate.HoursLow}-{result.Estimate.HoursHigh} h).");
            }

            return ci && result.Projects.Any(p => p.NeedsUpgrade) ? 3 : 0;
        }
        catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException or System.Xml.XmlException or InvalidDataException or System.Text.Json.JsonException)
        {
            stderr.WriteLine($"error: {e.Message}");
            return 1;
        }
    }

    internal static AuditResult Audit(string path, string? name, bool restore, bool skipPackages, TextWriter log)
    {
        var (inputRoot, projectPaths) = Discovery.Find(path);
        // A solution or project file is usually one part of a repository whose global.json, Directory.*.props and CI live at the top.
        var repo = Discovery.RepoRoot(inputRoot);
        var root = File.Exists(Path.GetFullPath(path)) ? repo : inputRoot;
        log.WriteLine($"Scanning {projectPaths.Count} project(s) under {root}");

        var notScanned = new List<string>();
        var projects = new List<ProjectInfo>();
        foreach (var p in projectPaths)
        {
            var rel = Path.GetRelativePath(root, p).Replace('\\', '/');
            if (!File.Exists(p))
            {
                notScanned.Add($"{rel}: listed in the solution but not found");
                continue;
            }
            try
            {
                projects.Add(ProjectParser.Parse(p, root, repo));
            }
            catch (Exception e) when (e is System.Xml.XmlException or IOException or UnauthorizedAccessException or InvalidDataException)
            {
                notScanned.Add($"{rel}: {e.Message}");
                log.WriteLine($"  skipped {p}: {e.Message}");
            }
        }

        var infra = InfraScanner.Scan(root, inputRoot, repo, notScanned);
        var findings = CodeRules.Scan(root, projects, notScanned);
        var packages = skipPackages
            ? new PackageScanResult(false, [], [])
            : PackageScanner.Scan(projects, restore, log, TimeSpan.FromMinutes(3));
        var estimate = Estimator.Calculate(projects, infra, findings, packages);

        var display = name ?? new DirectoryInfo(root).Name;
        return new AuditResult(root, display, projects, infra, findings, packages, estimate, notScanned);
    }

    private static string Version =>
        typeof(Cli).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "0.0.0";
}
