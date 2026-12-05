using System.Text.RegularExpressions;

namespace Net10Audit;

/// <summary>
/// Breaking-change hotspots that can be found by name. Each rule only flags a place to review;
/// whether it actually breaks depends on how the code uses the API.
/// Lists: https://learn.microsoft.com/dotnet/core/compatibility/9.0,
///        https://learn.microsoft.com/dotnet/core/compatibility/10.0,
///        https://learn.microsoft.com/aspnet/core/breaking-changes/10/overview
/// </summary>
internal static partial class CodeRules
{
    /// <param name="BeforeMajor">If set, the rule only applies to projects whose lowest .NET target is below this major version
    /// (a .NET 8 change is already behind an app that runs on .NET 8).</param>
    internal sealed record Rule(string Id, Severity Severity, string Title, string Introduced, string Kind, string DocUrl, Regex Pattern, string Scope, int? BeforeMajor = null);

    private const string Core = "https://learn.microsoft.com/dotnet/core/compatibility/";
    private const string AspNet = "https://learn.microsoft.com/aspnet/core/breaking-changes/";
    private const string Ef = "https://learn.microsoft.com/ef/core/what-is-new/";

    private static Regex R(string pattern) => new(pattern, RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static readonly IReadOnlyList<Rule> All =
    [
        // .NET 7 / 8 (only for projects still below .NET 8)
        new("A8-JWTTOKEN", Severity.Medium, "Security token events return a JsonWebToken, not a JwtSecurityToken", ".NET 8", "Behavioral", AspNet + "8/securitytoken-events", R(@"\bJwtSecurityToken\b|\bSecurityTokenValidators\b|\bDefaultInboundClaimTypeMap\b"), "code", 8),
        new("A8-ISYSTEMCLOCK", Severity.Low, "ISystemClock is obsolete", ".NET 8", "Source incompatible", AspNet + "8/isystemclock-obsolete", R(@"\bISystemClock\b"), "code", 8),
        new("A8-FWDHEADERS", Severity.Medium, "Forwarded headers from unknown proxies are ignored", ".NET 8", "Behavioral", AspNet + "8/forwarded-headers-unknown-proxies", R(@"\bUseForwardedHeaders\s*\(|\bForwardedHeadersOptions\b"), "code", 8),

        // .NET 9
        new("N9-BINFMT", Severity.High, "BinaryFormatter always throws", ".NET 9", "Behavioral", Core + "serialization/9.0/binaryformatter-removal", R(@"\bBinaryFormatter\b"), "code"),
        new("N9-X509CTOR", Severity.Low, "Some X509Certificate2/X509Certificate constructors are obsolete", ".NET 9", "Source incompatible", Core + "cryptography/9.0/x509-certificates", R(@"new\s+X509Certificate2?\s*\(|\bX509Certificate2Collection\b.*\.Import\s*\("), "code"),
        // Only casting the default handler breaks; an explicit ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler()) is the fix.
        new("N9-HTTPHANDLER", Severity.Medium, "HttpClientFactory uses SocketsHttpHandler as primary handler", ".NET 9", "Behavioral", Core + "networking/9.0/default-handler", R(@"\(HttpClientHandler\)|\bas\s+HttpClientHandler\b|ConfigurePrimaryHttpMessageHandler\s*\(\s*\(\s*\w+\s*,"), "code"),
        new("N9-KEYEDATTR", Severity.Low, "FromKeyedServicesAttribute no longer injects non-keyed parameter", ".NET 9", "Behavioral", Core + "core-libraries/9.0/non-keyed-params", R(@"\[FromKeyedServices"), "code"),
        // Clients that call RedactLoggedHeaders are configured already; the others now log redacted header values.
        new("N9-HTTPLOGREDACT", Severity.Low, "HttpClientFactory logging redacts header values by default", ".NET 9", "Behavioral", Core + "networking/9.0/redact-headers", R(@"\.AddHttpClient\b"), "code"),

        // ASP.NET Core 10
        new("A10-WEBHOST", Severity.Medium, "WebHostBuilder, IWebHost and WebHost are obsolete", ".NET 10", "Source incompatible", AspNet + "10/webhostbuilder-deprecated", R(@"\bWebHostBuilder\b|\bIWebHost\b|(?<!\.)\bWebHost\.\w+"), "code"),
        new("A10-WITHOPENAPI", Severity.Low, "WithOpenApi extension method is deprecated", ".NET 10", "Source incompatible", AspNet + "10/withopenapi-deprecated", R(@"\.WithOpenApi\s*\("), "code"),
        new("A10-ACTIONCTX", Severity.Medium, "IActionContextAccessor and ActionContextAccessor are obsolete", ".NET 10", "Source incompatible / behavioral", AspNet + "10/iactioncontextaccessor-obsolete", R(@"\bI?ActionContextAccessor\b"), "code"),
        new("A10-KNOWNNETWORKS", Severity.Medium, "IPNetwork and ForwardedHeadersOptions.KnownNetworks are obsolete", ".NET 10", "Source incompatible", AspNet + "10/ipnetwork-knownnetworks-obsolete", R(@"\bKnownNetworks\b|HttpOverrides\.IPNetwork"), "code"),
        new("A10-RAZORRUNTIME", Severity.Medium, "Razor runtime compilation is obsolete", ".NET 10", "Source incompatible", AspNet + "10/razor-runtime-compilation-obsolete", R(@"AddRazorRuntimeCompilation\s*\("), "code"),
        // ASP.NET Core Identity signs in through the same cookie handler.
        new("A10-COOKIEREDIRECT", Severity.Medium, "Cookie login redirects disabled for known API endpoints", ".NET 10", "Behavioral", AspNet + "10/cookie-authentication-api-endpoints", R(@"\.AddCookie\s*\(|\bConfigureApplicationCookie\b|\.Add(Default)?Identity\b"), "code"),
        new("A10-EXHANDLER", Severity.Low, "Exception diagnostics suppressed when TryHandleAsync returns true", ".NET 10", "Behavioral", AspNet + "10/exception-handler-diagnostics-suppressed", R(@"\bIExceptionHandler\b"), "code"),

        // .NET 10 libraries / extensions
        new("N10-BGSERVICE", Severity.Medium, "BackgroundService runs all of ExecuteAsync as a Task", ".NET 10", "Behavioral", Core + "extensions/10.0/backgroundservice-executeasync-task", R(@":\s*BackgroundService\b"), "code"),
        new("N10-PROVIDERALIAS", Severity.Low, "ProviderAliasAttribute moved to Microsoft.Extensions.Logging.Abstractions", ".NET 10", "Source incompatible", Core + "extensions/10.0/provideraliasattribute-moved-assembly", R(@"\bProviderAlias(Attribute)?\b"), "code"),
        new("N10-ANYKEY", Severity.Low, "Fixes in GetKeyedService()/GetKeyedServices() with AnyKey", ".NET 10", "Behavioral", Core + "extensions/10.0/getkeyedservice-anykey", R(@"KeyedService\.AnyKey"), "code"),
        new("N10-BUFFEREDSTREAM", Severity.Low, "BufferedStream.WriteByte no longer performs implicit flush", ".NET 10", "Behavioral", Core + "core-libraries/10.0/bufferedstream-writebyte-flush", R(@"\bBufferedStream\b"), "code"),
        new("N10-XMLOBSOLETE", Severity.Low, "XmlSerializer no longer ignores properties marked [Obsolete]", ".NET 10", "Behavioral", Core + "serialization/10/xmlserializer-obsolete-properties", R(@"\bXmlSerializer\b"), "code"),

        // EF Core
        new("EF9-MIGRATE", Severity.High, "Migrate() throws on pending model changes or inside an explicit transaction", "EF Core 9", "Behavioral", Ef + "ef-core-9.0/breaking-changes#pending-model-changes", R(@"\.Migrate(Async)?\s*\("), "code"),

        // Project-file rules
        new("A10-APIDESCCLIENT", Severity.Medium, "Microsoft.Extensions.ApiDescription.Client package is deprecated", ".NET 10", "Source incompatible", AspNet + "10/apidescription-client-deprecated", R(@"Include=""Microsoft\.Extensions\.ApiDescription\.Client"""), "project"),
        new("A10-RAZORPKG", Severity.Medium, "Razor runtime compilation package is obsolete", ".NET 10", "Source incompatible", AspNet + "10/razor-runtime-compilation-obsolete", R(@"Include=""Microsoft\.AspNetCore\.Mvc\.Razor\.RuntimeCompilation"""), "project"),
        new("A10-OPENAPIANALYZERS", Severity.Low, "IncludeOpenAPIAnalyzers and MVC API analyzers are deprecated", ".NET 10", "Source incompatible", AspNet + "10/openapi-analyzers-deprecated", R(@"<IncludeOpenAPIAnalyzers>"), "project"),
        new("N10-LINQASYNC", Severity.Medium, "System.Linq.AsyncEnumerable is now in the core libraries (conflicts with System.Linq.Async)", ".NET 10", "Source incompatible", Core + "core-libraries/10.0/asyncenumerable", R(@"Include=""System\.Linq\.Async"""), "project"),
        new("N9-BINFMTSWITCH", Severity.High, "EnableUnsafeBinaryFormatterSerialization no longer brings BinaryFormatter back", ".NET 9", "Behavioral", Core + "serialization/9.0/binaryformatter-removal", R(@"<EnableUnsafeBinaryFormatterSerialization>"), "project"),
        new("N8-RIDGRAPH", Severity.High, "Version-specific runtime identifiers (win10-x64, ubuntu.18.04-x64) are no longer recognized", ".NET 8", "Source incompatible", Core + "sdk/8.0/rid-graph", R(@"<RuntimeIdentifiers?>[^<]*\b(win(7|8|81|10)-|(ubuntu|debian|centos|rhel|fedora|alpine|osx)\.\d)"), "project"),
    ];

    private const string FunctionsDoc = "https://learn.microsoft.com/azure/azure-functions/migrate-dotnet-to-isolated-model";

    // Strings and char literals are blanked before matching, so text such as "BinaryFormatter" in a message or a URL's // is not a hit.
    // shortcut: verbatim (@"...\") and multi-line raw strings are not understood; a quote inside one can hide the rest of the line.
    [GeneratedRegex(@"""(?:[^""\\]|\\.)*""|'(?:[^'\\]|\\.)'")]
    private static partial Regex LiteralRegex();

    public static IReadOnlyList<Finding> Scan(string root, IReadOnlyList<ProjectInfo> projects, List<string>? notScanned = null)
    {
        var findings = new List<Finding>();
        var codeRules = All.Where(r => r.Scope == "code").ToList();
        var projectRules = All.Where(r => r.Scope == "project").ToList();

        if (projects.Count == 0)
        {
            foreach (var file in Discovery.EnumerateFiles(root, IsCs))
                ScanFile(root, file, codeRules, findings, skipComments: true, notScanned);
            return findings;
        }

        // Deepest project folder first, so a file belongs to the project nearest to it.
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var project in projects.OrderByDescending(p => Path.GetDirectoryName(p.Path)!.Length))
        {
            var lowest = project.TargetFrameworks.Select(Tfm.Major).Where(m => m is not null).Min();
            var rules = codeRules.Where(r => r.BeforeMajor is null || lowest is null || lowest < r.BeforeMajor).ToList();
            foreach (var file in Discovery.EnumerateFiles(Path.GetDirectoryName(project.Path)!, IsCs))
            {
                if (!seen.Add(file)) continue;
                // .NET Framework code is ported, not upgraded; these rules do not describe its work.
                if (!project.IsLegacyFramework) ScanFile(root, file, rules, findings, skipComments: true, notScanned);
            }
        }

        foreach (var project in projects)
        {
            ScanFile(root, project.Path, projectRules, findings, skipComments: false, notScanned);
            findings.AddRange(ProjectFileChecks(root, project));
        }

        return findings;
    }

    private static bool IsCs(string f) => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase);

    private static void ScanFile(string root, string file, IReadOnlyList<Rule> rules, List<Finding> findings, bool skipComments, List<string>? notScanned)
    {
        string[] lines;
        var rel = Path.GetRelativePath(root, file).Replace('\\', '/');
        try { lines = File.ReadAllLines(file); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            notScanned?.Add($"{rel}: {e.Message}");
            return;
        }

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
                line = LiteralRegex().Replace(line, "\"\"");
                var commentAt = line.IndexOf("//", StringComparison.Ordinal);
                if (commentAt >= 0) line = line[..commentAt];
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
        var rel = Path.GetRelativePath(root, project.Path).Replace('\\', '/');
        foreach (var pkg in project.Packages.Where(p => string.IsNullOrWhiteSpace(p.Version)))
        {
            yield return new Finding("N10-NU1015", Severity.High, "PackageReference without a version raises error NU1015", ".NET 10",
                "Behavioral", Core + "sdk/10.0/nu1015-packagereference-version", rel, 0, $"<PackageReference Include=\"{pkg.Id}\" /> (no Version and no central version)");
        }

        var hasToolName = project.RawProperties.Any(p => p.StartsWith("ToolCommandName=", StringComparison.Ordinal));
        var packAsTool = project.RawProperties.Any(p => p.Equals("PackAsTool=true", StringComparison.OrdinalIgnoreCase));
        if (hasToolName && !packAsTool)
        {
            yield return new Finding("N10-TOOLCMD", Severity.Low, "ToolCommandName not set for non-tool packages", ".NET 10",
                "Source incompatible", Core + "sdk/10.0/toolcommandname-not-set", rel, 0, "ToolCommandName without PackAsTool=true");
        }

        foreach (var pkg in project.Packages)
        {
            var major = PackageMajor(pkg.Version);
            if (pkg.Id.Equals("Microsoft.NET.Sdk.Functions", StringComparison.OrdinalIgnoreCase))
            {
                yield return new Finding("AF-INPROCESS", Severity.High, "Azure Functions in-process model reached end of support (no .NET 10 version); move to the isolated worker model", "Nov 10, 2026",
                    "Platform", FunctionsDoc, rel, 0, $"<PackageReference Include=\"{pkg.Id}\" Version=\"{pkg.Version}\" />");
            }

            // EF Core 7 turned on Encrypt=true through Microsoft.Data.SqlClient 4; EF Core 8 changed how Contains is translated.
            var efSqlServer = pkg.Id.Equals("Microsoft.EntityFrameworkCore.SqlServer", StringComparison.OrdinalIgnoreCase);
            if ((efSqlServer && major < 7) || (pkg.Id.Equals("Microsoft.Data.SqlClient", StringComparison.OrdinalIgnoreCase) && major < 4))
            {
                yield return new Finding("EF7-ENCRYPT", Severity.High, "SQL Server connections default to Encrypt=true", "EF Core 7",
                    "Behavioral", Ef + "ef-core-7.0/breaking-changes#encrypt-true", rel, 0, $"{pkg.Id} {pkg.Version}");
            }
            if (efSqlServer && major < 8)
            {
                yield return new Finding("EF8-SQLCONTAINS", Severity.Medium, "Contains over a collection uses OPENJSON (needs SQL Server 2016 / compatibility level 130)", "EF Core 8",
                    "Behavioral", Ef + "ef-core-8.0/breaking-changes#sqlserver-contains-compatibility", rel, 0, $"{pkg.Id} {pkg.Version}");
            }
        }
    }

    /// <summary>Major version of a package version string such as 6.0.36 or [6.0,7.0); null when it is a property or missing.</summary>
    internal static int? PackageMajor(string? version)
    {
        if (version is null) return null;
        var m = Regex.Match(version, @"^\s*[\[(]?\s*(\d+)\.");
        return m.Success ? int.Parse(m.Groups[1].Value) : null;
    }

    private static string Shorten(string s) => s.Length <= 110 ? s : s[..107] + "...";
}
