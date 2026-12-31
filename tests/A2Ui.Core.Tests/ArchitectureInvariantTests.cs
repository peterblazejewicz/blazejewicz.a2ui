using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Blazejewicz.A2Ui.Core.Tests;

public sealed partial class ArchitectureInvariantTests
{
    private static readonly string s_repoRoot = FindRepoRoot();

    private static readonly string[] s_lockStepProjects =
    [
        "src/AgUi.Protocol/AgUi.Protocol.csproj",
        "src/A2Ui.Core/A2Ui.Core.csproj",
        "src/A2Ui.AgUi/A2Ui.AgUi.csproj",
        "src/A2Ui.Avalonia/A2Ui.Avalonia.csproj",
        "src/A2Ui.Blazor/A2Ui.Blazor.csproj",
    ];

    private static readonly string[] s_previewComposerProjects =
    [
        "src/A2Ui.Composer/A2Ui.Composer.csproj",
        "src/A2Ui.Composer.Blazor/A2Ui.Composer.Blazor.csproj",
        "src/A2Ui.Composer.Avalonia/A2Ui.Composer.Avalonia.csproj",
    ];

    [Fact]
    public void SourceComments_DoNotReferenceSpecKitPlanningIds()
    {
        List<string> violations = [];
        Regex pattern = PlanningIdRegex();

        foreach (string rootName in new[] { "src", "tests" })
        {
            string rootPath = Path.Combine(s_repoRoot, rootName);
            foreach (string file in EnumerateSourceFiles(rootPath, [".cs", ".razor", ".js"]))
            {
                if (file.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string content = File.ReadAllText(file);
                bool isRazor = file.EndsWith(".razor", StringComparison.OrdinalIgnoreCase);
                foreach ((int lineNumber, string comment) in ExtractComments(content, isRazor))
                {
                    Match match = pattern.Match(comment);
                    if (match.Success)
                    {
                        violations.Add($"{RelativePath(file)}:{lineNumber}: planning token '{match.Value}' in comment");
                    }
                }
            }
        }

        Assert.True(
            violations.Count == 0,
            "Source comments must not reference planning IDs or filenames:\n" + string.Join('\n', violations));
    }

    [Fact]
    public void BlazorLibrary_EnforcesStrictCsp_NoMarkupStringOrInlineStyle()
    {
        List<string> violations = [];
        Regex forbidden = BlazorCspForbiddenRegex();
        string blazorRoot = Path.Combine(s_repoRoot, "src", "A2Ui.Blazor");

        foreach (string file in EnumerateSourceFiles(blazorRoot, [".cs", ".razor"]))
        {
            string content = File.ReadAllText(file);
            bool isRazor = file.EndsWith(".razor", StringComparison.OrdinalIgnoreCase);
            string codeOnly = StripComments(content, isRazor);
            string[] lines = codeOnly.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                Match match = forbidden.Match(lines[i]);
                if (match.Success)
                {
                    violations.Add($"{RelativePath(file)}:{i + 1}: forbidden CSP construct '{match.Value}'");
                }
            }
        }

        Assert.True(
            violations.Count == 0,
            "A2Ui.Blazor must comply with strict CSP (no MarkupString or inline style=):\n" + string.Join('\n', violations));
    }

    [Fact]
    public void SharedRenderingLibraries_DoNotUseBrowserConditionalCompilation()
    {
        List<string> violations = [];
        Regex directive = BrowserDirectiveRegex();
        string[] roots =
        [
            Path.Combine(s_repoRoot, "src", "A2Ui.Core"),
            Path.Combine(s_repoRoot, "src", "A2Ui.Avalonia"),
            Path.Combine(s_repoRoot, "src", "A2Ui.Blazor"),
        ];

        foreach (string root in roots)
        {
            foreach (string file in EnumerateSourceFiles(root, [".cs", ".razor"]))
            {
                string[] lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    if (directive.IsMatch(lines[i]))
                    {
                        violations.Add($"{RelativePath(file)}:{i + 1}: '{lines[i].Trim()}'");
                    }
                }
            }
        }

        Assert.True(
            violations.Count == 0,
            "Shared rendering libraries must not use #if BROWSER conditional compilation:\n" + string.Join('\n', violations));
    }

    [Fact]
    public void ProjectFiles_EnforceAotBrowserCpmAndLockStepBoundaries()
    {
        List<string> violations = [];

        foreach (string relativeProject in s_lockStepProjects)
        {
            ValidateLibraryProject(relativeProject, expectLockStepTrain: true, violations);
        }

        foreach (string relativeProject in s_previewComposerProjects)
        {
            ValidateLibraryProject(relativeProject, expectLockStepTrain: false, violations);
        }

        string srcRoot = Path.Combine(s_repoRoot, "src");
        HashSet<string> knownProjects = new(StringComparer.OrdinalIgnoreCase);
        foreach (string p in s_lockStepProjects)
        {
            knownProjects.Add(NormalizePath(p));
        }

        foreach (string p in s_previewComposerProjects)
        {
            knownProjects.Add(NormalizePath(p));
        }

        foreach (string csproj in Directory.EnumerateFiles(srcRoot, "*.csproj", SearchOption.AllDirectories))
        {
            string rel = RelativePath(csproj);
            if (!knownProjects.Contains(rel))
            {
                violations.Add($"{rel}: unlisted library project in src/ (classify as lock-step:a2ui or preview)");
            }
        }

        foreach (string renderer in new[] { "src/A2Ui.Avalonia/A2Ui.Avalonia.csproj", "src/A2Ui.Blazor/A2Ui.Blazor.csproj" })
        {
            XDocument doc = XDocument.Load(Path.Combine(s_repoRoot, renderer));
            foreach (XElement reference in doc.Descendants("ProjectReference"))
            {
                string? include = reference.Attribute("Include")?.Value;
                if (include?.Contains("AgUi.Protocol", StringComparison.OrdinalIgnoreCase) == true)
                {
                    violations.Add($"{renderer}: must not reference AgUi.Protocol ('{include}')");
                }
            }
        }

        foreach (string rootName in new[] { "src", "tests", "samples" })
        {
            string rootPath = Path.Combine(s_repoRoot, rootName);
            foreach (string csproj in Directory.EnumerateFiles(rootPath, "*.csproj", SearchOption.AllDirectories))
            {
                XDocument doc = XDocument.Load(csproj);
                foreach (XElement pkgRef in doc.Descendants("PackageReference"))
                {
                    if (pkgRef.Attribute("Version") is not null || pkgRef.Element("Version") is not null)
                    {
                        string id = pkgRef.Attribute("Include")?.Value ?? pkgRef.Attribute("Update")?.Value ?? "<unknown>";
                        violations.Add($"{RelativePath(csproj)}: inline Version on PackageReference '{id}' (use Directory.Packages.props)");
                    }
                }
            }
        }

        Assert.True(
            violations.Count == 0,
            "Project metadata invariants violated:\n" + string.Join('\n', violations));
    }

    [Fact]
    public void ProjectFiles_NonPackableProjectsOmitCs1591AndLibrariesKeepXmlDocs()
    {
        List<string> violations = [];

        string srcBuildPropsPath = Path.Combine(s_repoRoot, "src", "Directory.Build.props");
        if (!File.Exists(srcBuildPropsPath))
        {
            violations.Add("src/Directory.Build.props: missing (must enable GenerateDocumentationFile=true for src/ libraries)");
        }
        else
        {
            XDocument srcPropsDoc = XDocument.Load(srcBuildPropsPath);
            bool importsRoot = srcPropsDoc.Descendants("Import").Any(
                static el => el.Attribute("Project")?.Value.Contains("Directory.Build.props", StringComparison.OrdinalIgnoreCase) == true);
            if (!importsRoot)
            {
                violations.Add("src/Directory.Build.props: must import root Directory.Build.props");
            }

            string? genDoc = GetSingleElementValue(srcPropsDoc, "GenerateDocumentationFile");
            if (!string.Equals(genDoc, "true", StringComparison.OrdinalIgnoreCase))
            {
                violations.Add($"src/Directory.Build.props: expected <GenerateDocumentationFile>true</GenerateDocumentationFile>, found '{genDoc ?? "<missing>"}'");
            }
        }

        foreach (string relativeBuildFile in new[] { "Directory.Build.props", "Directory.Build.targets", "src/Directory.Build.props" })
        {
            string fullBuildFile = Path.Combine(s_repoRoot, relativeBuildFile);
            if (!File.Exists(fullBuildFile))
            {
                continue;
            }

            CheckNoCs1591Suppression(XDocument.Load(fullBuildFile), relativeBuildFile, violations);
        }

        foreach (string relativeProject in s_lockStepProjects.Concat(s_previewComposerProjects))
        {
            XDocument doc = XDocument.Load(Path.Combine(s_repoRoot, relativeProject));
            foreach (XElement genDoc in doc.Descendants("GenerateDocumentationFile"))
            {
                if (string.Equals(genDoc.Value.Trim(), "false", StringComparison.OrdinalIgnoreCase))
                {
                    violations.Add($"{relativeProject}: shipped library must not disable GenerateDocumentationFile");
                }
            }

            CheckNoCs1591Suppression(doc, relativeProject, violations);
        }

        foreach (string rootName in new[] { "samples", "tests", "tools" })
        {
            string rootPath = Path.Combine(s_repoRoot, rootName);
            if (!Directory.Exists(rootPath))
            {
                continue;
            }

            foreach (string csproj in Directory.EnumerateFiles(rootPath, "*.csproj", SearchOption.AllDirectories))
            {
                CheckNoCs1591Suppression(XDocument.Load(csproj), RelativePath(csproj), violations);
            }
        }

        Assert.True(
            violations.Count == 0,
            "XML documentation metadata invariants violated:\n" + string.Join('\n', violations));
    }

    private static void CheckNoCs1591Suppression(XDocument doc, string relativePath, List<string> violations)
    {
        foreach (XElement noWarn in doc.Descendants("NoWarn"))
        {
            string[] tokens = noWarn.Value.Split([';', ',', ' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Any(static t =>
                string.Equals(t, "CS1591", StringComparison.OrdinalIgnoreCase)
                || string.Equals(t, "1591", StringComparison.Ordinal)))
            {
                violations.Add($"{relativePath}: unexpected CS1591 suppression in <NoWarn>");
            }
        }
    }

    [Fact]
    public void ProjectFiles_AvaloniaLibraries_DoNotReferenceAvaloniaThemes()
    {
        List<string> violations = [];
        string[] avaloniaLibraries =
        [
            "src/A2Ui.Avalonia/A2Ui.Avalonia.csproj",
            "src/A2Ui.Composer.Avalonia/A2Ui.Composer.Avalonia.csproj",
        ];

        foreach (string relativeProject in avaloniaLibraries)
        {
            XDocument doc = XDocument.Load(Path.Combine(s_repoRoot, relativeProject));
            foreach (XElement pkgRef in doc.Descendants("PackageReference"))
            {
                string? id = pkgRef.Attribute("Include")?.Value ?? pkgRef.Attribute("Update")?.Value;
                if (id?.StartsWith("Avalonia.Themes.", StringComparison.OrdinalIgnoreCase) == true)
                {
                    violations.Add($"{relativeProject}: shipped library must not reference theme package '{id}'");
                }
            }
        }

        Assert.True(
            violations.Count == 0,
            "Shipped Avalonia libraries must not force theme packages onto consumers:\n" + string.Join('\n', violations));
    }

    [Fact]
    public void ProjectFiles_TargetFrameworks_StayOnNet10()
    {
        List<string> violations = [];
        const string BrowserHostProject = "samples/A2Ui.Avalonia.Composer.Host/A2Ui.Avalonia.Composer.Host.csproj";

        foreach (string rootName in new[] { "src", "tests", "samples", "tools" })
        {
            string rootPath = Path.Combine(s_repoRoot, rootName);
            if (!Directory.Exists(rootPath))
            {
                continue;
            }

            foreach (string csproj in Directory.EnumerateFiles(rootPath, "*.csproj", SearchOption.AllDirectories))
            {
                string rel = RelativePath(csproj);
                XDocument doc = XDocument.Load(csproj);
                string expected = string.Equals(rel, BrowserHostProject, StringComparison.OrdinalIgnoreCase)
                    ? "net10.0-browser"
                    : "net10.0";

                List<XElement> tfmElements = [.. doc.Descendants("TargetFramework")];
                List<XElement> tfmsElements = [.. doc.Descendants("TargetFrameworks")];

                foreach (XElement tfms in tfmsElements)
                {
                    violations.Add($"{rel}: unexpected multi-targeting <TargetFrameworks>{tfms.Value.Trim()}</TargetFrameworks> (expected '{expected}')");
                }

                if (tfmElements.Count == 0 && tfmsElements.Count == 0)
                {
                    violations.Add($"{rel}: missing <TargetFramework>{expected}</TargetFramework>");
                }

                foreach (XElement tfm in tfmElements)
                {
                    string value = tfm.Value.Trim();
                    if (!string.Equals(value, expected, StringComparison.Ordinal))
                    {
                        violations.Add($"{rel}: expected <TargetFramework>{expected}</TargetFramework>, found '{value}'");
                    }
                }
            }
        }

        Assert.True(
            violations.Count == 0,
            "All repository projects must stay on net10.0 (or net10.0-browser for the Avalonia WASM host):\n" + string.Join('\n', violations));
    }

    [Fact]
    public void NodeToolingPin_MatchesNvmrcComposerPinAndWorkflows()
    {
        List<string> violations = [];

        string pinPath = Path.Combine(s_repoRoot, "tests", "composer-pin.json");
        Assert.True(File.Exists(pinPath), "Missing tests/composer-pin.json.");
        using JsonDocument pinDoc = JsonDocument.Parse(File.ReadAllText(pinPath));
        string? pinNodeVersion = pinDoc.RootElement.TryGetProperty("nodeVersion", out JsonElement nodeProp)
            ? nodeProp.GetString()?.Trim()
            : null;
        Assert.True(
            !string.IsNullOrEmpty(pinNodeVersion) && int.TryParse(pinNodeVersion, out int pinnedMajor) && pinnedMajor > 0,
            $"tests/composer-pin.json nodeVersion must be a positive integer major version (found '{pinNodeVersion ?? "<missing>"}').");

        string nvmrcPath = Path.Combine(s_repoRoot, ".nvmrc");
        if (!File.Exists(nvmrcPath))
        {
            violations.Add(".nvmrc: file missing at repository root");
        }
        else
        {
            string nvmrcText = File.ReadAllText(nvmrcPath).Trim();
            if (!string.Equals(nvmrcText, pinNodeVersion, StringComparison.Ordinal))
            {
                violations.Add($".nvmrc: expected '{pinNodeVersion}' matching tests/composer-pin.json, found '{nvmrcText}'");
            }
        }

        string workflowsDir = Path.Combine(s_repoRoot, ".github", "workflows");
        if (Directory.Exists(workflowsDir))
        {
            foreach (string workflowFile in Directory.EnumerateFiles(workflowsDir, "*.yml", SearchOption.TopDirectoryOnly)
                .Concat(Directory.EnumerateFiles(workflowsDir, "*.yaml", SearchOption.TopDirectoryOnly)))
            {
                string[] lines = File.ReadAllLines(workflowFile);
                string rel = RelativePath(workflowFile);
                for (int i = 0; i < lines.Length; i++)
                {
                    string stepLine = lines[i].Trim();
                    if (stepLine.StartsWith('#') || !SetupNodeUsesRegex().IsMatch(stepLine))
                    {
                        continue;
                    }

                    int stepIndent = CountLeadingSpaces(lines[i]);
                    bool foundVersionSpec = false;
                    for (int j = i + 1; j < lines.Length; j++)
                    {
                        string trimmed = lines[j].Trim();
                        if (string.IsNullOrEmpty(trimmed) || trimmed.StartsWith('#'))
                        {
                            continue;
                        }

                        int indent = CountLeadingSpaces(lines[j]);
                        if (indent <= stepIndent && (trimmed.StartsWith('-') || indent < stepIndent))
                        {
                            break;
                        }

                        if (trimmed.StartsWith("node-version-file:", StringComparison.Ordinal))
                        {
                            string value = trimmed["node-version-file:".Length..].Trim().Trim('\'', '"');
                            foundVersionSpec = true;
                            if (!string.Equals(value, ".nvmrc", StringComparison.Ordinal))
                            {
                                violations.Add($"{rel}:{j + 1}: setup-node must use 'node-version-file: .nvmrc' (found '{value}')");
                            }
                        }
                        else if (trimmed.StartsWith("node-version:", StringComparison.Ordinal))
                        {
                            string value = trimmed["node-version:".Length..].Trim().Trim('\'', '"');
                            foundVersionSpec = true;
                            if (!string.Equals(value, pinNodeVersion, StringComparison.Ordinal))
                            {
                                violations.Add($"{rel}:{j + 1}: setup-node node-version '{value}' drifts from pinned '{pinNodeVersion}' (prefer 'node-version-file: .nvmrc')");
                            }
                        }
                    }

                    if (!foundVersionSpec)
                    {
                        violations.Add($"{rel}:{i + 1}: actions/setup-node step missing 'node-version-file: .nvmrc'");
                    }
                }
            }
        }

        foreach (string packageJson in EnumerateRepoPackageJsonFiles())
        {
            string rel = RelativePath(packageJson);
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(packageJson));
            if (!doc.RootElement.TryGetProperty("engines", out JsonElement engines) || engines.ValueKind != JsonValueKind.Object)
            {
                violations.Add($"{rel}: repo-managed package.json must declare 'engines.node' and 'engines.npm'");
                continue;
            }

            if (!engines.TryGetProperty("node", out JsonElement engNode) || engNode.ValueKind != JsonValueKind.String)
            {
                violations.Add($"{rel}: engines.node missing");
            }
            else
            {
                string nodeRange = engNode.GetString()!.Trim();
                int nextMajor = int.Parse(pinNodeVersion!, System.Globalization.CultureInfo.InvariantCulture) + 1;
                string majorLockPattern = $@"^(?:>=)?{Regex.Escape(pinNodeVersion!)}(?:\.(?:\d+|x))*(?:\s+<{nextMajor}(?:\.0(?:\.0)?)?)?$";
                if (!Regex.IsMatch(nodeRange, majorLockPattern, RegexOptions.CultureInvariant))
                {
                    violations.Add($"{rel}: engines.node '{nodeRange}' must lock to major version '{pinNodeVersion}'");
                }
            }

            if (!engines.TryGetProperty("npm", out JsonElement engNpm) || engNpm.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(engNpm.GetString()))
            {
                violations.Add($"{rel}: engines.npm missing or empty");
            }
        }

        Assert.True(
            violations.Count == 0,
            "Node.js tooling pin invariants violated:\n" + string.Join('\n', violations));
    }

    [Fact]
    public void StaticHtmlPages_EnforceStrictMetaCspWithoutInlineScriptsOrStyles()
    {
        const string HostMetaCsp = "default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self'; img-src 'self' https: data:; media-src 'self' https: data:; connect-src 'self' https:";
        List<string> violations = [];
        (string Path, string ExpectedCsp, bool AllowExternalScripts)[] pages =
        [
            ("site/index.html", "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:", false),
            ("samples/A2Ui.Blazor.Composer.Host/wwwroot/index.html", HostMetaCsp, true),
            ("samples/A2Ui.Avalonia.Composer.Host/wwwroot/index.html", HostMetaCsp, true),
            ("samples/A2Ui.Blazor.Gallery.Client/wwwroot/playground.html", HostMetaCsp, true),
        ];

        foreach ((string relativePath, string expectedCsp, bool allowExternalScripts) in pages)
        {
            ValidateStaticHtmlCsp(relativePath, expectedCsp, allowExternalScripts, violations);
        }

        Assert.True(
            violations.Count == 0,
            "Static HTML pages must enforce strict meta CSP without inline scripts or styles:\n" + string.Join('\n', violations));
    }

    [Fact]
    public void SiteStylesheets_KeepColoursInSharedFileAndUseNoMotion()
    {
        List<string> violations =
        [
            .. FindSharedStylesheetViolations(ReadStylesheet("site/css/site-shared.css")),
            .. FindPageStylesheetViolations(ReadStylesheet("site/css/site.css")),
            .. FindPageStylesheetViolations(ReadStylesheet("site/css/composer.css")),
            .. FindPageStylesheetViolations(ReadStylesheet("site/css/host-page.css")),
            .. FindPageStylesheetViolations(ReadStylesheet("samples/A2Ui.Blazor.Gallery.Client/wwwroot/css/gallery.css")),
        ];

        Assert.True(
            violations.Count == 0,
            "Site stylesheets must keep colours in site-shared.css, stay free of motion, and not leak styles:\n" + string.Join('\n', violations));

        static string ReadStylesheet(string relativePath) => File.ReadAllText(Path.Combine(s_repoRoot, relativePath));
    }

    [Theory]
    [InlineData("a { color: #0b736d; }")]
    [InlineData("a { border: 1px solid rgb(0 0 0 / 50%); }")]
    [InlineData("a { color: light-dark(var(--a), var(--b)); }")]
    [InlineData("a { border: 1px solid White; }")]
    [InlineData("a { color: lightgrey }")]
    [InlineData("a { b { margin: 0; } color: red; }")]
    [InlineData("a { transition: color 1s; }")]
    [InlineData("a { b { margin: 0; } animation-name: fade; }")]
    [InlineData("html { scroll-behavior: smooth; }")]
    public void PageStylesheetCheck_FlagsColoursAndMotion(string css) =>
        Assert.Single(FindPageStylesheetViolations(css));

    [Theory]
    [InlineData("a { color: transparent; }")]
    [InlineData("a { fill: currentColor; }")]
    [InlineData("a { outline: 2px solid Highlight; }")]
    [InlineData("a { border: 1px solid var(--site-red); }")]
    [InlineData("a { padding: clamp(16px, 2.2vw, 32px); }")]
    [InlineData("/* color: red; */ a::before { content: \"color: red;\"; }")]
    public void PageStylesheetCheck_AllowsThemeColoursAndText(string css) =>
        Assert.Empty(FindPageStylesheetViolations(css));

    [Theory]
    [InlineData("body { margin: 0; }")]
    [InlineData(".site-nav, a { margin: 0; }")]
    [InlineData("@layer a, b; h1 { margin: 0; }")]
    [InlineData(":root { color-scheme: light dark; }")]
    [InlineData(".site-nav { transition: none; }")]
    public void SharedStylesheetCheck_FlagsLeaksAndMotion(string css) =>
        Assert.Single(FindSharedStylesheetViolations(css));

    [Fact]
    public void ComposerHostConfigs_RetainLocalLoopbackOrigins()
    {
        string[] requiredOrigins =
        [
            "https://a2ui-project.github.io",
            "http://localhost:4200",
            "http://127.0.0.1:4200",
        ];
        string[] configPaths =
        [
            "samples/A2Ui.Blazor.Composer.Host/wwwroot/composer-config.json",
            "samples/A2Ui.Avalonia.Composer.Host/wwwroot/composer-config.json",
        ];
        List<string> violations = [];

        foreach (string relativePath in configPaths)
        {
            string fullPath = Path.Combine(s_repoRoot, relativePath);
            if (!File.Exists(fullPath))
            {
                violations.Add($"{relativePath}: file not found");
                continue;
            }

            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(fullPath));
            if (!doc.RootElement.TryGetProperty("allowedOrigins", out JsonElement allowedElement)
                || allowedElement.ValueKind != JsonValueKind.Array)
            {
                violations.Add($"{relativePath}: missing allowedOrigins array");
                continue;
            }

            HashSet<string> origins = new(StringComparer.Ordinal);
            foreach (JsonElement item in allowedElement.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String && item.GetString() is string origin)
                {
                    origins.Add(origin);
                }
            }

            foreach (string required in requiredOrigins)
            {
                if (!origins.Contains(required))
                {
                    violations.Add($"{relativePath}: missing expected origin '{required}'");
                }
            }
        }

        Assert.True(
            violations.Count == 0,
            "Source Composer host configs must retain hosted and local loopback origins:\n" + string.Join('\n', violations));
    }

    [Fact]
    public void ConformanceCoreSuites_AllYamlFilesAreWiredToTestRunners()
    {
        string coreDir = Path.Combine(s_repoRoot, "conformance", "core");
        Assert.True(Directory.Exists(coreDir), "Missing conformance/core directory.");

        HashSet<string> diskSuites = Directory.EnumerateFiles(coreDir, "*.yaml", SearchOption.TopDirectoryOnly)
            .Select(Path.GetFileName)
            .Where(static name => !string.IsNullOrEmpty(name))
            .ToHashSet(StringComparer.Ordinal)!;

        Assert.NotEmpty(diskSuites);

        string coreTestsDir = Path.Combine(s_repoRoot, "tests", "A2Ui.Core.Tests");
        HashSet<string> wiredSuites = new(StringComparer.Ordinal);
        Regex loaderCallRegex = ConformanceYamlLoaderCallRegex();

        foreach (string testFile in Directory.EnumerateFiles(coreTestsDir, "*.cs", SearchOption.AllDirectories))
        {
            if (IsInsideBuildOutput(testFile) || testFile.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string codeOnly = StripComments(File.ReadAllText(testFile), isRazor: false);
            foreach (Match match in loaderCallRegex.Matches(codeOnly))
            {
                wiredSuites.Add(match.Groups[1].Value);
            }
        }

        List<string> unwired = [.. diskSuites.Except(wiredSuites, StringComparer.Ordinal).OrderBy(static s => s, StringComparer.Ordinal)];
        List<string> stale = [.. wiredSuites.Except(diskSuites, StringComparer.Ordinal).OrderBy(static s => s, StringComparer.Ordinal)];

        Assert.True(
            unwired.Count == 0 && stale.Count == 0,
            $"conformance/core/*.yaml wiring mismatch.\nUnwired on disk: [{string.Join(", ", unwired)}]\nStale in runners: [{string.Join(", ", stale)}]"
        );
    }

    [Fact]
    public void OwnedDocsAndComments_DoNotContainDecorativeEmojis()
    {
        List<string> violations = [];

        foreach (string fullPath in EnumerateOwnedHumanFacingFiles())
        {
            ScanTextForDecorativeEmojis(fullPath, File.ReadAllText(fullPath), baseLine: 1, violations);
        }

        foreach (string rootName in new[] { "src", "tests", "samples", "tools" })
        {
            string rootPath = Path.Combine(s_repoRoot, rootName);
            if (!Directory.Exists(rootPath))
            {
                continue;
            }

            foreach (string file in EnumerateSourceFiles(rootPath, [".cs", ".razor", ".js"]))
            {
                if (file.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string content = File.ReadAllText(file);
                bool isRazor = file.EndsWith(".razor", StringComparison.OrdinalIgnoreCase);
                foreach ((int lineNumber, string comment) in ExtractComments(content, isRazor))
                {
                    ScanTextForDecorativeEmojis(file, comment, lineNumber, violations);
                }
            }
        }

        Assert.True(
            violations.Count == 0,
            "Owned docs and source comments must not contain decorative emojis:\n" + string.Join('\n', violations));
    }

    [Fact]
    public void DecorativeEmojiClassifier_FlagsPictographsAndAllowsTechnicalUnicode()
    {
        foreach (int scalar in (int[])[0x1F300, 0x1F680, 0x1F389, 0x1FA70, 0x1FAFF, 0x1F1E6, 0x1F1FA, 0x1F1FF, 0xFE0F, 0x20E3, 0x2705, 0x274C, 0x2728, 0x26A0, 0x26A1, 0x2B50, 0x2757, 0x2753])
        {
            Assert.True(IsDecorativeEmoji(new Rune(scalar)), $"Expected U+{scalar:X4} to be flagged as a decorative emoji.");
        }

        foreach (int scalar in (int[])[0x1F2FF, 0x1FB00, 0x1F1E5, 0x1F200])
        {
            Assert.False(IsDecorativeEmoji(new Rune(scalar)), $"Expected boundary scalar U+{scalar:X4} to be allowed.");
        }

        foreach (Rune allowed in "—–→↔⇔×·§°∞€£¥¤─Błażejewicz".EnumerateRunes())
        {
            Assert.False(IsDecorativeEmoji(allowed), $"Expected U+{allowed.Value:X4} ('{allowed}') to be allowed.");
        }
    }

    [Fact]
    public void LivingDocs_MatchBuildVersionsAndUpstreamUrls()
    {
        List<string> violations = [];

        XDocument rootProps = XDocument.Load(Path.Combine(s_repoRoot, "Directory.Build.props"));
        string? lockStepVersion = GetSingleElementValue(rootProps, "VersionPrefix");
        Assert.False(string.IsNullOrWhiteSpace(lockStepVersion), "Directory.Build.props must declare <VersionPrefix>.");

        XDocument composerProj = XDocument.Load(Path.Combine(s_repoRoot, "src", "A2Ui.Composer", "A2Ui.Composer.csproj"));
        string? composerPrefix = GetSingleElementValue(composerProj, "VersionPrefix");
        string? composerSuffix = GetSingleElementValue(composerProj, "VersionSuffix");
        Assert.False(string.IsNullOrWhiteSpace(composerPrefix), "A2Ui.Composer.csproj must declare <VersionPrefix>.");
        string composerVersion = string.IsNullOrWhiteSpace(composerSuffix)
            ? composerPrefix
            : $"{composerPrefix}-{composerSuffix}";

        string[] lockStepPackages = ["Blazejewicz.A2Ui.Blazor", "Blazejewicz.A2Ui.Avalonia", "Blazejewicz.A2Ui.AgUi"];
        foreach (string relativeDoc in new[] { "README.md", "docs/getting-started.md" })
        {
            string fullPath = Path.Combine(s_repoRoot, relativeDoc);
            Assert.True(File.Exists(fullPath), $"Missing living doc '{relativeDoc}'.");
            string[] tableRows = [.. File.ReadAllLines(fullPath).Where(static l => l.TrimStart().StartsWith('|'))];

            foreach (string pkg in lockStepPackages)
            {
                string[] matchingRows = [.. tableRows.Where(r => r.Contains(pkg, StringComparison.Ordinal))];
                if (matchingRows.Length == 0)
                {
                    violations.Add($"{relativeDoc}: missing package table row for '{pkg}'");
                    continue;
                }

                if (!matchingRows.Any(r => r.Contains(lockStepVersion, StringComparison.Ordinal)))
                {
                    violations.Add($"{relativeDoc}: package table row for '{pkg}' does not contain live version '{lockStepVersion}'");
                }
            }

            string[] composerRows = [.. tableRows.Where(r => r.Contains("Blazejewicz.A2Ui.Composer", StringComparison.Ordinal))];
            if (composerRows.Length == 0)
            {
                violations.Add($"{relativeDoc}: missing package table row for 'Blazejewicz.A2Ui.Composer'");
            }
            else if (!composerRows.Any(r => r.Contains(composerVersion, StringComparison.Ordinal)))
            {
                violations.Add($"{relativeDoc}: package table row for 'Blazejewicz.A2Ui.Composer' does not contain live version '{composerVersion}'");
            }
        }

        foreach (string fullPath in EnumerateOwnedLivingDocs(includeHtml: true))
        {
            string[] lines = File.ReadAllLines(fullPath);
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].Contains("github.com/google/A2UI", StringComparison.OrdinalIgnoreCase))
                {
                    violations.Add($"{RelativePath(fullPath)}:{i + 1}: stale upstream URL 'github.com/google/A2UI' (use 'github.com/a2ui-project/a2ui')");
                }
            }
        }

        Assert.True(
            violations.Count == 0,
            "Living documentation version/URL freshness invariants violated:\n" + string.Join('\n', violations));
    }

    [Fact]
    public void OwnedMarkdownDocs_HaveValidRelativeLinks()
    {
        List<string> violations = [];

        foreach (string fullPath in EnumerateOwnedLivingDocs(includeHtml: false))
        {
            string content = File.ReadAllText(fullPath);
            string baseDir = Path.GetDirectoryName(fullPath)!;

            foreach (MarkdownLink link in ExtractMarkdownLinks(content))
            {
                string rawTarget = link.Target.Trim();
                if (string.IsNullOrEmpty(rawTarget) || rawTarget.StartsWith('#') || HasUriScheme(rawTarget))
                {
                    continue;
                }

                string pathPart = StripQueryAndFragment(rawTarget);
                if (string.IsNullOrEmpty(pathPart))
                {
                    continue;
                }

                string unescaped = Uri.UnescapeDataString(pathPart);
                string resolved = Path.GetFullPath(Path.Combine(baseDir, unescaped.Replace('/', Path.DirectorySeparatorChar)));
                if (!File.Exists(resolved) && !Directory.Exists(resolved))
                {
                    violations.Add($"{RelativePath(fullPath)}:{link.LineNumber}: broken relative link '{rawTarget}'");
                }
            }
        }

        Assert.True(
            violations.Count == 0,
            "Owned Markdown docs contain broken relative links:\n" + string.Join('\n', violations));
    }

    [Fact]
    public void MarkdownLinkExtractor_PreservesBacktickDisplayTextAndSkipsCodeSpans()
    {
        const string Sample = """
            See [`README.md`](../../README.md) and ![alt](https://raw.githubusercontent.com/org/repo/img.png).
            [![Badge](https://img.shields.io/badge/ci-ok-green)](https://github.com/org/repo)
            Ignore `[inline](missing-inline.md)` outside a real link.
            ```markdown
            [fenced](missing-fenced.md)
            ```
            ~~~md
            [tilde](missing-tilde.md)
            ~~~
            Also skip ``[double](missing-double.md)`` code spans.
            """;

        List<MarkdownLink> links = ExtractMarkdownLinks(Sample);

        Assert.Equal(4, links.Count);
        Assert.Equal((1, "../../README.md", false), (links[0].LineNumber, links[0].Target, links[0].IsImage));
        Assert.Equal((1, "https://raw.githubusercontent.com/org/repo/img.png", true), (links[1].LineNumber, links[1].Target, links[1].IsImage));
        Assert.Equal((2, "https://github.com/org/repo", false), (links[2].LineNumber, links[2].Target, links[2].IsImage));
        Assert.Equal((2, "https://img.shields.io/badge/ci-ok-green", true), (links[3].LineNumber, links[3].Target, links[3].IsImage));
    }

    [Fact]
    public void PackageReadme_IsNuGetCommonMarkSafe()
    {
        List<string> violations = [];

        XDocument rootProps = XDocument.Load(Path.Combine(s_repoRoot, "Directory.Build.props"));
        if (rootProps.Descendants("PackageReadmeFile").Any())
        {
            violations.Add("Directory.Build.props: must not declare <PackageReadmeFile> (scoped to src/Directory.Build.props)");
        }

        foreach (XElement none in rootProps.Descendants("None"))
        {
            string? pack = none.Attribute("Pack")?.Value;
            string? include = none.Attribute("Include")?.Value;
            string? packagePath = none.Attribute("PackagePath")?.Value?.Trim('\\', '/');
            if (string.Equals(pack, "true", StringComparison.OrdinalIgnoreCase)
                && (string.Equals(packagePath, "README.md", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(Path.GetFileName(include?.Replace('\\', '/')), "README.md", StringComparison.OrdinalIgnoreCase)))
            {
                violations.Add($"Directory.Build.props: must not pack root README.md ('{include}')");
            }
        }

        string srcDir = Path.Combine(s_repoRoot, "src");
        XDocument srcProps = XDocument.Load(Path.Combine(srcDir, "Directory.Build.props"));
        string? packageReadmeFile = GetSingleElementValue(srcProps, "PackageReadmeFile");
        Assert.Equal("README.md", packageReadmeFile);

        XElement? packedNone = srcProps.Descendants("None").FirstOrDefault(el =>
            string.Equals(el.Attribute("Pack")?.Value, "true", StringComparison.OrdinalIgnoreCase)
            && string.Equals(el.Attribute("PackagePath")?.Value?.Trim('\\', '/'), packageReadmeFile, StringComparison.OrdinalIgnoreCase));
        Assert.NotNull(packedNone);

        string? includeAttr = packedNone.Attribute("Include")?.Value;
        Assert.False(string.IsNullOrWhiteSpace(includeAttr), "src/Directory.Build.props packed README <None> must specify Include.");
        string resolvedPath = Path.GetFullPath(
            includeAttr.Replace("$(MSBuildThisFileDirectory)", srcDir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                .Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(resolvedPath), $"Packed package README source file not found: '{resolvedPath}'.");

        string content = File.ReadAllText(resolvedPath);
        string rel = RelativePath(resolvedPath);
        foreach (int mermaidLine in FindMermaidFenceLines(content))
        {
            violations.Add($"{rel}:{mermaidLine}: must not contain Mermaid fenced blocks (unsupported on NuGet.org)");
        }

        string withoutCode = StripFencedAndInlineCode(content);
        if (HtmlCommentRegex().IsMatch(withoutCode))
        {
            violations.Add($"{rel}: raw HTML comment is not allowed in NuGet CommonMark README");
        }

        foreach (Match htmlMatch in RawHtmlTagRegex().Matches(withoutCode))
        {
            violations.Add($"{rel}: raw HTML tag '{htmlMatch.Value}' is not allowed in NuGet CommonMark README");
        }

        const string TrustedImagePrefix = "https://raw.githubusercontent.com/peterblazejewicz/blazejewicz.a2ui/";
        foreach (MarkdownLink link in ExtractMarkdownLinks(content))
        {
            string target = link.Target.Trim();
            if (link.IsImage)
            {
                if (!target.StartsWith(TrustedImagePrefix, StringComparison.Ordinal))
                {
                    violations.Add($"{rel}:{link.LineNumber}: image URL '{target}' must start with '{TrustedImagePrefix}'");
                }
            }
            else if (!target.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                && !target.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                && !target.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
            {
                violations.Add($"{rel}:{link.LineNumber}: relative or non-absolute link '{target}' is not allowed in NuGet README");
            }
        }

        Assert.True(
            violations.Count == 0,
            "Package README NuGet CommonMark invariants violated:\n" + string.Join('\n', violations));
    }

    [Fact]
    public void Readme_DoesNotExceedMaximumLineCount()
    {
        const int MaxReadmeLines = 140;
        string readmePath = Path.Combine(s_repoRoot, "README.md");
        string[] lines = File.ReadAllLines(readmePath);

        Assert.True(
            lines.Length <= MaxReadmeLines,
            $"README.md must stay at or below {MaxReadmeLines} lines (found {lines.Length}).");
    }

    private sealed record MarkdownLink(int LineNumber, string Target, bool IsImage);

    private static bool IsDecorativeEmoji(Rune rune)
    {
        int value = rune.Value;
        return value is (>= 0x1F300 and <= 0x1FAFF)
            or (>= 0x1F1E6 and <= 0x1F1FF)
            or 0xFE0F
            or 0x20E3
            or 0x2705
            or 0x274C
            or 0x2728
            or 0x26A0
            or 0x26A1
            or 0x2B50
            or 0x2757
            or 0x2753;
    }

    private static void ScanTextForDecorativeEmojis(string fullPath, string text, int baseLine, List<string> violations)
    {
        int line = baseLine;
        foreach (Rune rune in text.EnumerateRunes())
        {
            if (rune.Value == '\n')
            {
                line++;
                continue;
            }

            if (IsDecorativeEmoji(rune))
            {
                violations.Add($"{RelativePath(fullPath)}:{line}: decorative emoji scalar U+{rune.Value:X4}");
            }
        }
    }

    private static IEnumerable<string> FindPageStylesheetViolations(string css) =>
        FindCssMotion(css).Concat(
            ReadCssDeclarations(css)
                .Where(static declaration => ContainsCssColour(declaration.Value))
                .Select(static declaration => $"colour outside site-shared.css: '{declaration.Property}: {declaration.Value}'"));

    private static IEnumerable<string> FindSharedStylesheetViolations(string css) =>
        FindCssMotion(css)
            .Concat(ReadCssDeclarations(css)
                .Where(static declaration => declaration.Property == "color-scheme")
                .Select(static declaration => $"each page sets color-scheme itself: '{declaration.Value}'"))
            .Concat(CssSelectorRegex().Matches(CssCommentOrStringRegex().Replace(css, string.Empty))
                .SelectMany(static match => match.Groups[1].Value.Split(','))
                .Select(static selector => selector.Trim())
                .Where(static selector => selector is not ("@font-face" or ":root") && !selector.StartsWith(".site-", StringComparison.Ordinal))
                .Select(static selector => $"selector in site-shared.css reaches other apps: '{selector}'"));

    private static IEnumerable<string> FindCssMotion(string css) =>
        ReadCssDeclarations(css)
            .Where(static declaration => declaration.Property == "scroll-behavior"
                || declaration.Property.Contains("transition", StringComparison.Ordinal)
                || declaration.Property.Contains("animation", StringComparison.Ordinal))
            .Select(static declaration => $"motion: '{declaration.Property}: {declaration.Value}'");

    private static IEnumerable<(string Property, string Value)> ReadCssDeclarations(string css) =>
        CssDeclarationRegex().Matches(CssCommentOrStringRegex().Replace(css, string.Empty))
            .Select(static match => (match.Groups[1].Value, match.Groups[2].Value));

    // .NET knows the CSS colour names, but only with the American spelling of gray.
    private static bool ContainsCssColour(string value) =>
        CssColourSyntaxRegex().IsMatch(value)
        || CssWordRegex().Matches(value).Any(static word =>
            Color.FromName(word.Value.Replace("grey", "gray", StringComparison.OrdinalIgnoreCase)) is { IsKnownColor: true, IsSystemColor: false } colour
            && colour != Color.Transparent);

    private static IEnumerable<string> EnumerateOwnedHumanFacingFiles()
    {
        foreach (string path in EnumerateOwnedLivingDocs(includeHtml: true))
        {
            yield return path;
        }

        foreach (string extra in new[] { "CHANGELOG.md", ".specify/memory/constitution.md" })
        {
            string full = Path.Combine(s_repoRoot, extra.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(full))
            {
                yield return full;
            }
        }
    }

    private static IEnumerable<string> EnumerateOwnedLivingDocs(bool includeHtml)
    {
        string[] fixedFiles =
        [
            "README.md",
            "CONTRIBUTING.md",
            "TELEMETRY.md",
            "AGENTS.md",
            "src/PackageReadme.md",
            ".github/PULL_REQUEST_TEMPLATE.md",
        ];

        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
        foreach (string relative in fixedFiles)
        {
            string full = Path.Combine(s_repoRoot, relative.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(full) && seen.Add(full))
            {
                yield return full;
            }
        }

        if (includeHtml)
        {
            foreach (string relative in new[] { "NOTICE", "site/index.html", "site/header.html", "site/composer-bar.html" })
            {
                string full = Path.Combine(s_repoRoot, relative.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(full) && seen.Add(full))
                {
                    yield return full;
                }
            }
        }

        string issueTemplateDir = Path.Combine(s_repoRoot, ".github", "ISSUE_TEMPLATE");
        if (Directory.Exists(issueTemplateDir))
        {
            foreach (string file in Directory.EnumerateFiles(issueTemplateDir, "*", SearchOption.AllDirectories))
            {
                if ((includeHtml || file.EndsWith(".md", StringComparison.OrdinalIgnoreCase)) && seen.Add(file))
                {
                    yield return file;
                }
            }
        }

        string docsDir = Path.Combine(s_repoRoot, "docs");
        if (Directory.Exists(docsDir))
        {
            foreach (string file in Directory.EnumerateFiles(docsDir, "*.md", SearchOption.AllDirectories))
            {
                string rel = RelativePath(file);
                if (rel.StartsWith("docs/ideas/", StringComparison.OrdinalIgnoreCase)
                    || rel.StartsWith("docs/assessment/", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (seen.Add(file))
                {
                    yield return file;
                }
            }
        }

        string samplesDir = Path.Combine(s_repoRoot, "samples");
        if (Directory.Exists(samplesDir))
        {
            foreach (string file in Directory.EnumerateFiles(samplesDir, "README.md", SearchOption.AllDirectories))
            {
                if (!IsInsideBuildOutput(file) && seen.Add(file))
                {
                    yield return file;
                }
            }
        }
    }

    private static List<MarkdownLink> ExtractMarkdownLinks(string markdown)
    {
        List<MarkdownLink> links = [];
        string[] lines = markdown.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        char activeFenceChar = '\0';
        int activeFenceLen = 0;

        for (int lineIndex = 0; lineIndex < lines.Length; lineIndex++)
        {
            string line = lines[lineIndex];
            if (TryMatchFenceMarker(line, out char fenceChar, out int fenceLen))
            {
                if (activeFenceChar == '\0')
                {
                    activeFenceChar = fenceChar;
                    activeFenceLen = fenceLen;
                    continue;
                }

                if (fenceChar == activeFenceChar && fenceLen >= activeFenceLen && line.TrimStart().TrimStart(fenceChar).Trim().Length == 0)
                {
                    activeFenceChar = '\0';
                    activeFenceLen = 0;
                    continue;
                }
            }

            if (activeFenceChar != '\0')
            {
                continue;
            }

            ExtractInlineMarkdownLinks(line, lineIndex + 1, links);
        }

        return links;
    }

    private static void ExtractInlineMarkdownLinks(string line, int lineNumber, List<MarkdownLink> links)
    {
        int i = 0;
        while (i < line.Length)
        {
            if (line[i] == '`')
            {
                int tickLen = CountRepeatedChar(line, i, '`');
                int close = FindMatchingBackticks(line, i + tickLen, tickLen);
                i = close >= 0 ? close + tickLen : i + tickLen;
                continue;
            }

            bool isImage = line[i] == '!' && i + 1 < line.Length && line[i + 1] == '[';
            if (isImage || line[i] == '[')
            {
                int labelStart = isImage ? i + 2 : i + 1;
                int labelEnd = FindClosingBracket(line, labelStart);
                if (labelEnd >= 0
                    && labelEnd + 1 < line.Length
                    && line[labelEnd + 1] == '('
                    && TryParseLinkDestination(line, labelEnd + 2, out string destination, out int afterDest))
                {
                    links.Add(new MarkdownLink(lineNumber, destination, isImage));
                    if (!isImage && labelEnd > labelStart)
                    {
                        ExtractInlineMarkdownLinks(line[labelStart..labelEnd], lineNumber, links);
                    }

                    i = afterDest;
                    continue;
                }
            }

            i++;
        }
    }

    private static List<int> FindMermaidFenceLines(string markdown)
    {
        List<int> mermaidLines = [];
        string[] lines = markdown.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        char activeFenceChar = '\0';
        int activeFenceLen = 0;

        for (int lineIndex = 0; lineIndex < lines.Length; lineIndex++)
        {
            string line = lines[lineIndex];
            if (TryMatchFenceMarker(line, out char fenceChar, out int fenceLen))
            {
                if (activeFenceChar == '\0')
                {
                    activeFenceChar = fenceChar;
                    activeFenceLen = fenceLen;
                    string infoString = line.TrimStart()[fenceLen..].Trim();
                    if (infoString.StartsWith("mermaid", StringComparison.OrdinalIgnoreCase)
                        && (infoString.Length == 7 || char.IsWhiteSpace(infoString[7])))
                    {
                        mermaidLines.Add(lineIndex + 1);
                    }

                    continue;
                }

                if (fenceChar == activeFenceChar && fenceLen >= activeFenceLen && line.TrimStart().TrimStart(fenceChar).Trim().Length == 0)
                {
                    activeFenceChar = '\0';
                    activeFenceLen = 0;
                }
            }
        }

        return mermaidLines;
    }

    private static string StripFencedAndInlineCode(string markdown)
    {
        StringBuilder sb = new(markdown.Length);
        string[] lines = markdown.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        char activeFenceChar = '\0';
        int activeFenceLen = 0;

        foreach (string line in lines)
        {
            if (TryMatchFenceMarker(line, out char fenceChar, out int fenceLen))
            {
                if (activeFenceChar == '\0')
                {
                    activeFenceChar = fenceChar;
                    activeFenceLen = fenceLen;
                    continue;
                }

                if (fenceChar == activeFenceChar && fenceLen >= activeFenceLen && line.TrimStart().TrimStart(fenceChar).Trim().Length == 0)
                {
                    activeFenceChar = '\0';
                    activeFenceLen = 0;
                    continue;
                }
            }

            if (activeFenceChar != '\0')
            {
                continue;
            }

            int i = 0;
            while (i < line.Length)
            {
                if (line[i] == '`')
                {
                    int tickLen = CountRepeatedChar(line, i, '`');
                    int close = FindMatchingBackticks(line, i + tickLen, tickLen);
                    i = close >= 0 ? close + tickLen : i + tickLen;
                    continue;
                }

                sb.Append(line[i]);
                i++;
            }

            sb.Append('\n');
        }

        return sb.ToString();
    }

    private static bool TryMatchFenceMarker(string line, out char fenceChar, out int fenceLen)
    {
        int i = 0;
        while (i < line.Length && i < 4 && line[i] == ' ')
        {
            i++;
        }

        if (i < line.Length && (line[i] is '`' or '~'))
        {
            char ch = line[i];
            int count = CountRepeatedChar(line, i, ch);
            if (count >= 3)
            {
                fenceChar = ch;
                fenceLen = count;
                return true;
            }
        }

        fenceChar = '\0';
        fenceLen = 0;
        return false;
    }

    private static int CountRepeatedChar(string text, int start, char ch)
    {
        int i = start;
        while (i < text.Length && text[i] == ch)
        {
            i++;
        }

        return i - start;
    }

    private static int FindMatchingBackticks(string text, int start, int tickLen)
    {
        int i = start;
        while (i < text.Length)
        {
            if (text[i] == '`')
            {
                int runLen = CountRepeatedChar(text, i, '`');
                if (runLen == tickLen)
                {
                    return i;
                }

                i += runLen;
                continue;
            }

            i++;
        }

        return -1;
    }

    private static int FindClosingBracket(string line, int start)
    {
        int depth = 1;
        int i = start;
        while (i < line.Length)
        {
            if (line[i] == '\\' && i + 1 < line.Length)
            {
                i += 2;
                continue;
            }

            if (line[i] == '`')
            {
                int tickLen = CountRepeatedChar(line, i, '`');
                int close = FindMatchingBackticks(line, i + tickLen, tickLen);
                i = close >= 0 ? close + tickLen : i + tickLen;
                continue;
            }

            if (line[i] == '[')
            {
                depth++;
            }
            else if (line[i] == ']')
            {
                depth--;
                if (depth == 0)
                {
                    return i;
                }
            }

            i++;
        }

        return -1;
    }

    private static bool TryParseLinkDestination(string line, int start, out string destination, out int nextIndex)
    {
        int i = start;
        while (i < line.Length && char.IsWhiteSpace(line[i]))
        {
            i++;
        }

        if (i < line.Length && line[i] == '<')
        {
            int endAngle = line.IndexOf('>', i + 1);
            if (endAngle < 0)
            {
                destination = string.Empty;
                nextIndex = start;
                return false;
            }

            int endParen = line.IndexOf(')', endAngle + 1);
            if (endParen < 0)
            {
                destination = string.Empty;
                nextIndex = start;
                return false;
            }

            destination = line[(i + 1)..endAngle];
            nextIndex = endParen + 1;
            return true;
        }

        int destStart = i;
        int parenDepth = 0;
        while (i < line.Length)
        {
            char c = line[i];
            if (c == '\\' && i + 1 < line.Length)
            {
                i += 2;
                continue;
            }

            if (c == '(')
            {
                parenDepth++;
            }
            else if (c == ')')
            {
                if (parenDepth == 0)
                {
                    destination = line[destStart..i];
                    nextIndex = i + 1;
                    return true;
                }

                parenDepth--;
            }
            else if (char.IsWhiteSpace(c))
            {
                int destEnd = i;
                int closeParen = line.IndexOf(')', i);
                if (closeParen >= 0)
                {
                    destination = line[destStart..destEnd];
                    nextIndex = closeParen + 1;
                    return true;
                }

                break;
            }

            i++;
        }

        destination = string.Empty;
        nextIndex = start;
        return false;
    }

    private static bool HasUriScheme(string target)
    {
        foreach (string scheme in new[] { "http:", "https:", "mailto:", "tel:", "data:" })
        {
            if (target.StartsWith(scheme, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static string StripQueryAndFragment(string target)
    {
        int cut = target.IndexOfAny(['#', '?']);
        return cut >= 0 ? target[..cut] : target;
    }

    private static void ValidateStaticHtmlCsp(
        string relativePath,
        string expectedCsp,
        bool allowExternalScripts,
        List<string> violations)
    {
        string fullPath = Path.Combine(s_repoRoot, relativePath);
        if (!File.Exists(fullPath))
        {
            violations.Add($"{relativePath}: file not found");
            return;
        }

        string html = File.ReadAllText(fullPath);
        string withoutComments = HtmlCommentRegex().Replace(html, string.Empty);

        MatchCollection cspMatches = MetaCspTagRegex().Matches(withoutComments);
        if (cspMatches.Count != 1)
        {
            violations.Add($"{relativePath}: expected exactly 1 <meta http-equiv=\"Content-Security-Policy\"> tag, found {cspMatches.Count}");
        }
        else
        {
            Match contentMatch = HtmlContentAttrRegex().Match(cspMatches[0].Value);
            if (!contentMatch.Success)
            {
                violations.Add($"{relativePath}: <meta http-equiv=\"Content-Security-Policy\"> missing content attribute");
            }
            else
            {
                string content = (contentMatch.Groups[1].Success
                    ? contentMatch.Groups[1].Value
                    : contentMatch.Groups[2].Value).Trim();
                if (content.Contains("frame-ancestors", StringComparison.OrdinalIgnoreCase))
                {
                    violations.Add($"{relativePath}: meta CSP must not contain frame-ancestors ('{content}')");
                }

                if (!string.Equals(content, expectedCsp, StringComparison.Ordinal))
                {
                    violations.Add($"{relativePath}: meta CSP mismatch; expected '{expectedCsp}', found '{content}'");
                }
            }
        }

        if (HtmlStyleTagRegex().IsMatch(withoutComments))
        {
            violations.Add($"{relativePath}: forbidden <style> tag");
        }

        if (HtmlInlineStyleAttrRegex().IsMatch(withoutComments))
        {
            violations.Add($"{relativePath}: forbidden inline style= attribute");
        }

        if (!allowExternalScripts)
        {
            foreach (Match scriptOpen in HtmlScriptOpenTagRegex().Matches(withoutComments))
            {
                violations.Add($"{relativePath}: forbidden <script> tag ('{scriptOpen.Value.Trim()}')");
            }

            return;
        }

        foreach (Match scriptMatch in HtmlScriptTagRegex().Matches(withoutComments))
        {
            string openTag = scriptMatch.Groups[1].Value;
            string body = scriptMatch.Groups[2].Value;
            if (!HtmlSrcAttrRegex().IsMatch(openTag))
            {
                violations.Add($"{relativePath}: inline <script> without src attribute ('{openTag.Trim()}')");
            }

            if (!string.IsNullOrWhiteSpace(body))
            {
                violations.Add($"{relativePath}: <script> element must have an empty body");
            }
        }

        if (HtmlScriptOpenTagRegex().Matches(withoutComments).Count != HtmlScriptTagRegex().Matches(withoutComments).Count)
        {
            violations.Add($"{relativePath}: unclosed or malformed <script> tag");
        }
    }

    private static int CountLeadingSpaces(string line)
    {
        int count = 0;
        while (count < line.Length && line[count] == ' ')
        {
            count++;
        }

        return count;
    }

    private static IEnumerable<string> EnumerateRepoPackageJsonFiles()
    {
        var pending = new Stack<string>();
        pending.Push(s_repoRoot);
        while (pending.Count > 0)
        {
            string dir = pending.Pop();
            foreach (string subDir in Directory.EnumerateDirectories(dir))
            {
                string name = Path.GetFileName(subDir);
                if (name is ".git" or "node_modules" or "bin" or "obj" or ".composer-src" or "artifacts" or ".visual-cache")
                {
                    continue;
                }

                // Upstream read-only reference trees are not repo-managed JS tooling.
                if (string.Equals(dir, s_repoRoot, StringComparison.OrdinalIgnoreCase)
                    && name is "specification" or "catalogs" or "conformance")
                {
                    continue;
                }

                pending.Push(subDir);
            }

            string candidate = Path.Combine(dir, "package.json");
            if (File.Exists(candidate))
            {
                yield return candidate;
            }
        }
    }

    private static void ValidateLibraryProject(string relativeProject, bool expectLockStepTrain, List<string> violations)
    {
        string fullPath = Path.Combine(s_repoRoot, relativeProject);
        XDocument doc = XDocument.Load(fullPath);

        string? aotValue = GetSingleElementValue(doc, "IsAotCompatible");
        if (!string.Equals(aotValue, "true", StringComparison.OrdinalIgnoreCase))
        {
            violations.Add($"{relativeProject}: expected <IsAotCompatible>true</IsAotCompatible>, found '{aotValue ?? "<missing>"}'");
        }

        bool hasBrowserPlatform = false;
        foreach (XElement platform in doc.Descendants("SupportedPlatform"))
        {
            if (string.Equals(platform.Attribute("Include")?.Value, "browser", StringComparison.OrdinalIgnoreCase))
            {
                hasBrowserPlatform = true;
                break;
            }
        }

        if (!hasBrowserPlatform)
        {
            violations.Add($"{relativeProject}: missing <SupportedPlatform Include=\"browser\" />");
        }

        string? train = GetSingleElementValue(doc, "LockStepTrain");
        if (expectLockStepTrain && !string.Equals(train, "a2ui", StringComparison.Ordinal))
        {
            violations.Add($"{relativeProject}: expected <LockStepTrain>a2ui</LockStepTrain>, found '{train ?? "<missing>"}'");
        }
        else if (!expectLockStepTrain && train is not null)
        {
            violations.Add($"{relativeProject}: preview Composer package must not declare <LockStepTrain> (found '{train}')");
        }
    }

    private static string? GetSingleElementValue(XDocument doc, string elementName)
    {
        foreach (XElement element in doc.Descendants(elementName))
        {
            return element.Value.Trim();
        }

        return null;
    }

    private static IEnumerable<string> EnumerateSourceFiles(string rootPath, string[] extensions)
    {
        HashSet<string> extSet = new(extensions, StringComparer.OrdinalIgnoreCase);
        foreach (string file in Directory.EnumerateFiles(rootPath, "*", SearchOption.AllDirectories))
        {
            if (!extSet.Contains(Path.GetExtension(file)))
            {
                continue;
            }

            if (IsInsideBuildOutput(file))
            {
                continue;
            }

            yield return file;
        }
    }

    private static bool IsInsideBuildOutput(string path)
    {
        string normalized = path.Replace('\\', '/');
        return normalized.Contains("/bin/", StringComparison.OrdinalIgnoreCase)
            || normalized.Contains("/obj/", StringComparison.OrdinalIgnoreCase);
    }

    private static string RelativePath(string fullPath)
    {
        return NormalizePath(Path.GetRelativePath(s_repoRoot, fullPath));
    }

    private static string NormalizePath(string path)
    {
        return path.Replace('\\', '/');
    }

    private static List<(int LineNumber, string Text)> ExtractComments(string content, bool isRazor)
    {
        List<(int LineNumber, string Text)> comments = [];
        int i = 0;
        int line = 1;
        int length = content.Length;

        while (i < length)
        {
            char c = content[i];
            if (c == '\n')
            {
                line++;
                i++;
                continue;
            }

            if (isRazor && c == '@' && i + 1 < length && content[i + 1] == '*')
            {
                int startLine = line;
                i += 2;
                int start = i;
                while (i + 1 < length && !(content[i] == '*' && content[i + 1] == '@'))
                {
                    if (content[i] == '\n')
                    {
                        line++;
                    }

                    i++;
                }

                comments.Add((startLine, content[start..Math.Min(i, length)]));
                i = Math.Min(i + 2, length);
                continue;
            }

            if (isRazor && c == '<' && i + 3 < length && content.AsSpan(i, 4).SequenceEqual("<!--"))
            {
                int startLine = line;
                i += 4;
                int start = i;
                while (i + 2 < length && !content.AsSpan(i, 3).SequenceEqual("-->"))
                {
                    if (content[i] == '\n')
                    {
                        line++;
                    }

                    i++;
                }

                comments.Add((startLine, content[start..Math.Min(i, length)]));
                i = Math.Min(i + 3, length);
                continue;
            }

            if (TrySkipStringOrChar(content, ref i, ref line))
            {
                continue;
            }

            if (c == '/' && i + 1 < length && content[i + 1] == '/')
            {
                int startLine = line;
                i += 2;
                int start = i;
                while (i < length && content[i] != '\n')
                {
                    i++;
                }

                comments.Add((startLine, content[start..i]));
                continue;
            }

            if (c == '/' && i + 1 < length && content[i + 1] == '*')
            {
                int startLine = line;
                i += 2;
                int start = i;
                while (i + 1 < length && !(content[i] == '*' && content[i + 1] == '/'))
                {
                    if (content[i] == '\n')
                    {
                        line++;
                    }

                    i++;
                }

                comments.Add((startLine, content[start..Math.Min(i, length)]));
                i = Math.Min(i + 2, length);
                continue;
            }

            i++;
        }

        return comments;
    }

    private static string StripComments(string content, bool isRazor)
    {
        StringBuilder sb = new(content.Length);
        int i = 0;
        int line = 1;
        int length = content.Length;

        while (i < length)
        {
            char c = content[i];
            if (isRazor && c == '@' && i + 1 < length && content[i + 1] == '*')
            {
                i += 2;
                while (i + 1 < length && !(content[i] == '*' && content[i + 1] == '@'))
                {
                    if (content[i] == '\n')
                    {
                        sb.Append('\n');
                        line++;
                    }

                    i++;
                }

                i = Math.Min(i + 2, length);
                continue;
            }

            if (isRazor && c == '<' && i + 3 < length && content.AsSpan(i, 4).SequenceEqual("<!--"))
            {
                i += 4;
                while (i + 2 < length && !content.AsSpan(i, 3).SequenceEqual("-->"))
                {
                    if (content[i] == '\n')
                    {
                        sb.Append('\n');
                        line++;
                    }

                    i++;
                }

                i = Math.Min(i + 3, length);
                continue;
            }

            int startIndex = i;
            if (TrySkipStringOrChar(content, ref i, ref line))
            {
                sb.Append(content, startIndex, i - startIndex);
                continue;
            }

            if (c == '/' && i + 1 < length && content[i + 1] == '/')
            {
                while (i < length && content[i] != '\n')
                {
                    i++;
                }

                continue;
            }

            if (c == '/' && i + 1 < length && content[i + 1] == '*')
            {
                i += 2;
                while (i + 1 < length && !(content[i] == '*' && content[i + 1] == '/'))
                {
                    if (content[i] == '\n')
                    {
                        sb.Append('\n');
                        line++;
                    }

                    i++;
                }

                i = Math.Min(i + 2, length);
                continue;
            }

            if (c == '\n')
            {
                line++;
            }

            sb.Append(c);
            i++;
        }

        return sb.ToString();
    }

    private static bool TrySkipStringOrChar(string content, ref int i, ref int line)
    {
        int length = content.Length;
        char c = content[i];

        if (c == '@' && i + 1 < length && content[i + 1] == '"')
        {
            i += 2;
            while (i < length)
            {
                if (content[i] == '\n')
                {
                    line++;
                }

                if (content[i] == '"')
                {
                    if (i + 1 < length && content[i + 1] == '"')
                    {
                        i += 2;
                        continue;
                    }

                    i++;
                    break;
                }

                i++;
            }

            return true;
        }

        if (c == '"' && i + 2 < length && content[i + 1] == '"' && content[i + 2] == '"')
        {
            int quoteCount = 0;
            while (i < length && content[i] == '"')
            {
                quoteCount++;
                i++;
            }

            int closingRun = 0;
            while (i < length)
            {
                if (content[i] == '\n')
                {
                    line++;
                }

                if (content[i] == '"')
                {
                    closingRun++;
                    if (closingRun == quoteCount)
                    {
                        i++;
                        break;
                    }
                }
                else
                {
                    closingRun = 0;
                }

                i++;
            }

            return true;
        }

        if (c is '"' or '\'')
        {
            char quote = c;
            i++;
            while (i < length)
            {
                if (content[i] == '\\')
                {
                    if (i + 1 < length && content[i + 1] == '\n')
                    {
                        line++;
                    }

                    i += 2;
                    continue;
                }

                if (content[i] == '\n')
                {
                    line++;
                    i++;
                    if (quote == '\'')
                    {
                        break;
                    }

                    continue;
                }

                if (content[i] == quote)
                {
                    i++;
                    break;
                }

                i++;
            }

            return true;
        }

        return false;
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "A2Ui.slnx")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Could not locate repository root containing A2Ui.slnx.");
    }

    [GeneratedRegex(@"\b(?:FR-\d{3}|SC-\d{3}|US[1-9]\d*|T\d{3}|(?:research|plan|tasks)\.md)\b")]
    private static partial Regex PlanningIdRegex();

    [GeneratedRegex(@"\b(?:MarkupString|style\s*=)")]
    private static partial Regex BlazorCspForbiddenRegex();

    [GeneratedRegex(@"^\s*#\s*(?:if|elif)\b.*\bBROWSER\b")]
    private static partial Regex BrowserDirectiveRegex();

    [GeneratedRegex(@"^(?:-\s*)?uses:\s*['""]?actions/setup-node(?:@|\s|$)", RegexOptions.IgnoreCase)]
    private static partial Regex SetupNodeUsesRegex();

    [GeneratedRegex(@"<!--[\s\S]*?-->")]
    private static partial Regex HtmlCommentRegex();

    [GeneratedRegex(@"<meta\b[^>]*\bhttp-equiv\s*=\s*(?:""Content-Security-Policy""|'Content-Security-Policy')[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex MetaCspTagRegex();

    [GeneratedRegex(@"(?<=\s)content\s*=\s*(?:""([^""]*)""|'([^']*)')", RegexOptions.IgnoreCase)]
    private static partial Regex HtmlContentAttrRegex();

    [GeneratedRegex(@"<style\b", RegexOptions.IgnoreCase)]
    private static partial Regex HtmlStyleTagRegex();

    [GeneratedRegex(@"(?<=[\s<""'/])style\s*=", RegexOptions.IgnoreCase)]
    private static partial Regex HtmlInlineStyleAttrRegex();

    [GeneratedRegex(@"<script\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex HtmlScriptOpenTagRegex();

    [GeneratedRegex(@"(<script\b[^>]*>)([\s\S]*?)</script\s*>", RegexOptions.IgnoreCase)]
    private static partial Regex HtmlScriptTagRegex();

    [GeneratedRegex(@"(?<=\s)src\s*=\s*(?:""[^""]+""|'[^']+')", RegexOptions.IgnoreCase)]
    private static partial Regex HtmlSrcAttrRegex();

    [GeneratedRegex(@"(?:LoadYamlTheoryData|LoadConformanceYamlCases|ConformanceYamlLoader\.(?:LoadCoreSuite|LoadCoreTheoryData))\s*\(\s*""([^""]+\.yaml)""")]
    private static partial Regex ConformanceYamlLoaderCallRegex();

    [GeneratedRegex(@"/\*[\s\S]*?\*/|""[^""]*""|'[^']*'")]
    private static partial Regex CssCommentOrStringRegex();

    [GeneratedRegex(@"(?<=[{};]\s*)([\w-]+)\s*:\s*([^;{}]+)(?=[;}])")]
    private static partial Regex CssDeclarationRegex();

    [GeneratedRegex(@"(?<=^|[{};])([^{};]+)(?=\{)")]
    private static partial Regex CssSelectorRegex();

    [GeneratedRegex(@"#[0-9a-f]{3,8}\b|\b(?:rgba?|hsla?|hwb|(?:ok)?lab|(?:ok)?lch|color|color-mix|light-dark)\(", RegexOptions.IgnoreCase)]
    private static partial Regex CssColourSyntaxRegex();

    [GeneratedRegex(@"(?<![\w-])[a-z]+(?![\w(-])", RegexOptions.IgnoreCase)]
    private static partial Regex CssWordRegex();

    [GeneratedRegex(@"</?[A-Za-z][A-Za-z0-9-]*(?:\s|>|/)", RegexOptions.CultureInvariant)]
    private static partial Regex RawHtmlTagRegex();
}
