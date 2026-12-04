using System.Text.RegularExpressions;

namespace Net10Audit;

/// <summary>
/// Breaking-change hotspots that can be found by name. Each rule only flags a place to review;
/// whether it actually breaks depends on how the code uses the API.
/// Lists: https://learn.microsoft.com/dotnet/core/compatibility/9.0,
///        https://learn.microsoft.com/dotnet/core/compatibility/10.0,
///        https://learn.microsoft.com/aspnet/core/breaking-changes/10/overview
/// </summary>
internal static class CodeRules
{
    internal sealed record Rule(string Id, Severity Severity, string Title, string Introduced, string Kind, string DocUrl, Regex Pattern, string Scope);

    private const string Net9 = "https://learn.microsoft.com/dotnet/core/compatibility/9.0";
    private const string Net10 = "https://learn.microsoft.com/dotnet/core/compatibility/10.0";
    private const string AspNet10 = "https://learn.microsoft.com/aspnet/core/breaking-changes/10/overview";

    private static Regex R(string pattern) => new(pattern, RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static readonly IReadOnlyList<Rule> All =
    [
        // .NET 9
        new("N9-BINFMT", Severity.High, "BinaryFormatter always throws", ".NET 9", "Behavioral", Net9, R(@"\bBinaryFormatter\b"), "code"),
        new("N9-X509CTOR", Severity.Low, "Some X509Certificate2/X509Certificate constructors are obsolete", ".NET 9", "Source incompatible", Net9, R(@"new\s+X509Certificate2?\s*\("), "code"),
        new("N9-HTTPHANDLER", Severity.Medium, "HttpClientFactory uses SocketsHttpHandler as primary handler", ".NET 9", "Behavioral", Net9, R(@"ConfigurePrimaryHttpMessageHandler|\(HttpClientHandler\)"), "code"),
        new("N9-KEYEDATTR", Severity.Low, "FromKeyedServicesAttribute no longer injects non-keyed parameter", ".NET 9", "Behavioral", Net9, R(@"\[FromKeyedServices"), "code"),
        new("N9-HTTPLOGREDACT", Severity.Low, "HttpClientFactory logging redacts header values by default", ".NET 9", "Behavioral", Net9, R(@"RedactLoggedHeaders"), "code"),

        // ASP.NET Core 10
        new("A10-WEBHOST", Severity.Medium, "WebHostBuilder, IWebHost and WebHost are obsolete", ".NET 10", "Source incompatible", AspNet10, R(@"\bWebHostBuilder\b|\bIWebHost\b|(?<!\.)\bWebHost\.\w+"), "code"),
        new("A10-WITHOPENAPI", Severity.Low, "WithOpenApi extension method is deprecated", ".NET 10", "Source incompatible", AspNet10, R(@"\.WithOpenApi\s*\("), "code"),
        new("A10-ACTIONCTX", Severity.Medium, "IActionContextAccessor and ActionContextAccessor are obsolete", ".NET 10", "Source incompatible / behavioral", AspNet10, R(@"\bI?ActionContextAccessor\b"), "code"),
        new("A10-KNOWNNETWORKS", Severity.Medium, "IPNetwork and ForwardedHeadersOptions.KnownNetworks are obsolete", ".NET 10", "Source incompatible", AspNet10, R(@"\bKnownNetworks\b|HttpOverrides\.IPNetwork"), "code"),
        new("A10-RAZORRUNTIME", Severity.Medium, "Razor runtime compilation is obsolete", ".NET 10", "Source incompatible", AspNet10, R(@"AddRazorRuntimeCompilation\s*\("), "code"),
        new("A10-COOKIEREDIRECT", Severity.Medium, "Cookie login redirects disabled for known API endpoints", ".NET 10", "Behavioral", AspNet10, R(@"\.AddCookie\s*\("), "code"),
        new("A10-EXHANDLER", Severity.Low, "Exception diagnostics suppressed when TryHandleAsync returns true", ".NET 10", "Behavioral", AspNet10, R(@"\bIExceptionHandler\b"), "code"),

        // .NET 10 libraries / extensions
        new("N10-BGSERVICE", Severity.Medium, "BackgroundService runs all of ExecuteAsync as a Task", ".NET 10", "Behavioral", Net10, R(@":\s*BackgroundService\b"), "code"),
        new("N10-PROVIDERALIAS", Severity.Low, "ProviderAliasAttribute moved to Microsoft.Extensions.Logging.Abstractions", ".NET 10", "Source incompatible", Net10, R(@"\bProviderAlias(Attribute)?\b"), "code"),
        new("N10-ANYKEY", Severity.Low, "Fixes in GetKeyedService()/GetKeyedServices() with AnyKey", ".NET 10", "Behavioral", Net10, R(@"KeyedService\.AnyKey"), "code"),
        new("N10-BUFFEREDSTREAM", Severity.Low, "BufferedStream.WriteByte no longer performs implicit flush", ".NET 10", "Behavioral", Net10, R(@"\bBufferedStream\b"), "code"),
        new("N10-XMLOBSOLETE", Severity.Low, "XmlSerializer no longer ignores properties marked [Obsolete]", ".NET 10", "Behavioral", Net10, R(@"\bXmlSerializer\b"), "code"),

        // Project-file rules
        new("A10-APIDESCCLIENT", Severity.Medium, "Microsoft.Extensions.ApiDescription.Client package is deprecated", ".NET 10", "Source incompatible", AspNet10, R(@"Include=""Microsoft\.Extensions\.ApiDescription\.Client"""), "project"),
        new("A10-RAZORPKG", Severity.Medium, "Razor runtime compilation package is obsolete", ".NET 10", "Source incompatible", AspNet10, R(@"Include=""Microsoft\.AspNetCore\.Mvc\.Razor\.RuntimeCompilation"""), "project"),
        new("A10-OPENAPIANALYZERS", Severity.Low, "IncludeOpenAPIAnalyzers and MVC API analyzers are deprecated", ".NET 10", "Source incompatible", AspNet10, R(@"<IncludeOpenAPIAnalyzers>"), "project"),
        new("N10-LINQASYNC", Severity.Medium, "System.Linq.AsyncEnumerable is now in the core libraries (conflicts with System.Linq.Async)", ".NET 10", "Source incompatible", Net10, R(@"Include=""System\.Linq\.Async"""), "project"),
    ];

    public static IReadOnlyList<Finding> Scan(string root, IReadOnlyList<ProjectInfo> projects)
    {
        var findings = new List<Finding>();
        var codeRules = All.Where(r => r.Scope == "code").ToList();
        var projectRules = All.Where(r => r.Scope == "project").ToList();

        var dirs = projects.Select(p => Path.GetDirectoryName(p.Path)!).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var csFiles = dirs.Count == 0
            ? Discovery.EnumerateFiles(root, f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            : dirs.SelectMany(d => Discovery.EnumerateFiles(d, f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)));

        foreach (var file in csFiles.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            ScanFile(root, file, codeRules, findings, skipComments: true);
        }

        foreach (var project in projects)
        {
            ScanFile(root, project.Path, projectRules, findings, skipComments: false);
            findings.AddRange(ProjectFileChecks(root, project));
        }

        return findings;
    }

    private static void ScanFile(string root, string file, IReadOnlyList<Rule> rules, List<Finding> findings, bool skipComments)
    {
        string[] lines;
        try { lines = File.ReadAllLines(file); }
        catch (IOException) { return; }

        var rel = Path.GetRelativePath(root, file);
        var inBlockComment = false;
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            if (skipComments)
            {
                var trimmed = line.TrimStart();
                if (inBlockComment)
                {
                    if (trimmed.Contains("*/")) inBlockComment = false;
                    continue;
                }
                if (trimmed.StartsWith("/*") && !trimmed.Contains("*/")) { inBlockComment = true; continue; }
                if (trimmed.StartsWith("//") || trimmed.StartsWith("*")) continue;
                var commentAt = line.IndexOf("//", StringComparison.Ordinal);
                if (commentAt >= 0 && !line[..commentAt].Contains('"')) line = line[..commentAt];
            }

            foreach (var rule in rules)
            {
                if (rule.Pattern.IsMatch(line))
                {
                    findings.Add(new Finding(rule.Id, rule.Severity, rule.Title, rule.Introduced, rule.Kind, rule.DocUrl, rel, i + 1, Shorten(lines[i].Trim())));
                }
            }
        }
    }

    /// <summary>Checks that need the parsed project rather than a text pattern.</summary>
    private static IEnumerable<Finding> ProjectFileChecks(string root, ProjectInfo project)
    {
        var rel = Path.GetRelativePath(root, project.Path);
        foreach (var pkg in project.Packages.Where(p => string.IsNullOrWhiteSpace(p.Version)))
        {
            yield return new Finding("N10-NU1015", Severity.High, "PackageReference without a version raises error NU1015", ".NET 10",
                "Behavioral", Net10, rel, 0, $"<PackageReference Include=\"{pkg.Id}\" /> (no Version and no central version)");
        }

        var hasToolName = project.RawProperties.Any(p => p.StartsWith("ToolCommandName=", StringComparison.Ordinal));
        var packAsTool = project.RawProperties.Any(p => p.Equals("PackAsTool=true", StringComparison.OrdinalIgnoreCase));
        if (hasToolName && !packAsTool)
        {
            yield return new Finding("N10-TOOLCMD", Severity.Low, "ToolCommandName not set for non-tool packages", ".NET 10",
                "Source incompatible", Net10, rel, 0, "ToolCommandName without PackAsTool=true");
        }
    }

    private static string Shorten(string s) => s.Length <= 110 ? s : s[..107] + "...";
}
