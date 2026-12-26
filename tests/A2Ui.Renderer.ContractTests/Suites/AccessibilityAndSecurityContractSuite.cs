using System.Text.RegularExpressions;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Renderer.ContractTests.Contracts;
using Xunit;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace Blazejewicz.A2Ui.Renderer.ContractTests.Suites;

/// <summary>
/// Shared contract scenarios verifying <c>@accessibility</c> projections, media URL security filtering,
/// <c>Icon.svgPath</c> validation, XSS safety, and all 7 upstream <c>markdown_subset.yaml</c> cases.
/// </summary>
public static partial class AccessibilityAndSecurityContractSuite
{
    private const string BasicCatalogV1 = A2UiProtocol.BasicCatalogIdV10;

    private static readonly Lazy<List<MarkdownSubsetCase>> s_markdownCases = new(LoadMarkdownSubsetCases);

    /// <summary>Gets all accessibility, security, and Markdown subset contract scenarios.</summary>
    public static IReadOnlyList<RendererContractCase> All { get; } = BuildAllCases();

    private static List<RendererContractCase> BuildAllCases()
    {
        List<RendererContractCase> cases =
        [
            new("Accessibility_ProjectsLabelDescriptionLiveAndHidden", AccessibilityProjectionAsync),
            new("Accessibility_InvalidStateSurfacesErrorMessage", AccessibilityInvalidStateAsync),
            new("Security_MediaUrlPolicyBlocksMaliciousSchemesAndUserInfo", MediaUrlPolicyBlocksMaliciousUrlsAsync),
            new("Security_IconSvgPathRejectsInvalidMarkup", IconSvgPathValidationAsync),
            new("Security_ZeroRawHtmlAndXssInjection", ZeroRawHtmlXssInjectionAsync),
        ];

        foreach (MarkdownSubsetCase mdCase in s_markdownCases.Value)
        {
            MarkdownSubsetCase captured = mdCase;
            cases.Add(new($"MarkdownSubset_{captured.Name}", (driver, ct) => RunMarkdownCaseAsync(driver, captured, ct)));
        }

        return cases;
    }

    private static string NewSurfaceId(string slug) => $"a11y-sec-{slug}-{Guid.NewGuid():N}";

    private static string CreateSurfaceEnvelope(string surfaceId, string componentsJson, string dataModelJson = "{}") =>
        $$"""
        {
          "version": "1.0",
          "createSurface": {
            "surfaceId": "{{surfaceId}}",
            "catalogId": "{{BasicCatalogV1}}",
            "components": {{componentsJson}},
            "dataModel": {{dataModelJson}}
          }
        }
        """;

    private static async Task AccessibilityProjectionAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string surfaceId = NewSurfaceId("projection");
        string payload = CreateSurfaceEnvelope(
            surfaceId,
            """
            [
              { "id": "root", "component": "Column", "children": ["politeStatus", "assertiveAlert", "hiddenDecor"] },
              {
                "id": "politeStatus",
                "component": "Text",
                "text": "Saved",
                "@accessibility": {
                  "label": "Accessible status",
                  "description": "Save status details",
                  "live": "polite"
                }
              },
              {
                "id": "assertiveAlert",
                "component": "Text",
                "text": "Action required",
                "@accessibility": {
                  "label": "Critical alert",
                  "live": "assertive"
                }
              },
              {
                "id": "hiddenDecor",
                "component": "Text",
                "text": "Decorative spacer",
                "@accessibility": {
                  "hidden": true
                }
              }
            ]
            """
        );

        IRenderedSurfaceHandle handle = await driver.MountAsync([payload], cancellationToken: ct).ConfigureAwait(false);
        await using var _ = handle.ConfigureAwait(false);
        RenderedNodeSnapshot? polite = await handle.FindNodeAsync("politeStatus", cancellationToken: ct).ConfigureAwait(false);
        RenderedNodeSnapshot? assertive = await handle.FindNodeAsync("assertiveAlert", cancellationToken: ct).ConfigureAwait(false);
        RenderedNodeSnapshot? hidden = await handle.FindNodeAsync("hiddenDecor", cancellationToken: ct).ConfigureAwait(false);

        Assert.NotNull(polite);
        Assert.Equal("Accessible status", polite.Accessibility.Label);
        Assert.Equal("Save status details", polite.Accessibility.Description);
        Assert.Equal("polite", polite.Accessibility.Live);
        Assert.False(polite.Accessibility.IsHidden);

        Assert.NotNull(assertive);
        Assert.Equal("Critical alert", assertive.Accessibility.Label);
        Assert.Equal("assertive", assertive.Accessibility.Live);

        Assert.NotNull(hidden);
        Assert.True(hidden.Accessibility.IsHidden);
    }

    private static async Task AccessibilityInvalidStateAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string surfaceId = NewSurfaceId("invalid");
        string payload = CreateSurfaceEnvelope(
            surfaceId,
            """
            [
              {
                "id": "root",
                "component": "TextField",
                "label": "Email",
                "value": { "@path": "/email" },
                "@checks": [
                  {
                    "condition": { "@call": "required", "args": { "value": { "@path": "/email" } } },
                    "message": "Email is required"
                  }
                ]
              }
            ]
            """,
            """
            { "email": "" }
            """
        );

        IRenderedSurfaceHandle handle = await driver.MountAsync([payload], cancellationToken: ct).ConfigureAwait(false);
        await using var _ = handle.ConfigureAwait(false);
        RenderedNodeSnapshot? field = await handle.FindNodeAsync("root", cancellationToken: ct).ConfigureAwait(false);

        Assert.NotNull(field);
        Assert.True(field.Accessibility.IsInvalid);

        string describedOrVisible = field.Accessibility.DescribedByText
            ?? string.Join(" ", await handle.GetVisibleTextsAsync(ct).ConfigureAwait(false));
        Assert.Contains("Email is required", describedOrVisible, StringComparison.Ordinal);
    }

    private static async Task MediaUrlPolicyBlocksMaliciousUrlsAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string surfaceId = NewSurfaceId("media-policy");
        string payload = CreateSurfaceEnvelope(
            surfaceId,
            """
            [
              { "id": "root", "component": "Column", "children": ["imgJs", "imgHtml", "imgSvg", "imgUserInfo", "imgSpace", "vidJs", "audHtml"] },
              { "id": "imgJs", "component": "Image", "url": "javascript:alert(1)", "description": "JS blocked" },
              { "id": "imgHtml", "component": "Image", "url": "data:text/html,<script>alert(1)</script>", "description": "HTML blocked" },
              { "id": "imgSvg", "component": "Image", "url": "data:image/svg+xml,<svg onload=alert(1)></svg>", "description": "SVG blocked" },
              { "id": "imgUserInfo", "component": "Image", "url": "https://user:pass@example.com/a.png", "description": "UserInfo blocked" },
              { "id": "imgSpace", "component": "Image", "url": " https://example.com/a.png", "description": "Whitespace blocked" },
              { "id": "vidJs", "component": "Video", "url": "javascript:alert(2)" },
              { "id": "audHtml", "component": "AudioPlayer", "url": "data:text/html,<b>bad</b>" }
            ]
            """
        );

        IRenderedSurfaceHandle handle = await driver.MountAsync([payload], cancellationToken: ct).ConfigureAwait(false);
        await using var _ = handle.ConfigureAwait(false);
        IReadOnlyList<RenderedNodeSnapshot> nodes = await handle.InspectTreeAsync(ct).ConfigureAwait(false);

        string[] forbiddenAttributeFragments =
        [
            "javascript:",
            "data:text/html",
            "data:image/svg+xml",
            "user:pass@",
        ];

        foreach (RenderedNodeSnapshot node in nodes)
        {
            foreach (string? attrVal in node.Attributes.Values)
            {
                if (attrVal is null)
                {
                    continue;
                }

                foreach (string forbidden in forbiddenAttributeFragments)
                {
                    Assert.DoesNotContain(forbidden, attrVal, StringComparison.OrdinalIgnoreCase);
                }
            }
        }

        string joined = string.Join(" ", await handle.GetVisibleTextsAsync(ct).ConfigureAwait(false));
        if (driver.SupportsNativeMediaElements)
        {
            Assert.Contains("Blocked unsafe media URL", joined, StringComparison.OrdinalIgnoreCase);
        }
        else
        {
            Assert.Contains("blocked unsafe url", joined, StringComparison.OrdinalIgnoreCase);
        }
    }

    private static async Task IconSvgPathValidationAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string surfaceId = NewSurfaceId("svgpath");
        string payload = CreateSurfaceEnvelope(
            surfaceId,
            """
            [
              { "id": "root", "component": "Row", "children": ["goodIcon", "badIcon"] },
              { "id": "goodIcon", "component": "Icon", "name": { "svgPath": "M4 12h16M12 4v16" } },
              { "id": "badIcon", "component": "Icon", "name": { "svgPath": "<script>alert(1)</script>" } }
            ]
            """
        );

        IRenderedSurfaceHandle handle = await driver.MountAsync([payload], cancellationToken: ct).ConfigureAwait(false);
        await using var _ = handle.ConfigureAwait(false);
        RenderedNodeSnapshot? goodIcon = await handle.FindNodeAsync("goodIcon", cancellationToken: ct).ConfigureAwait(false);
        RenderedNodeSnapshot? badIcon = await handle.FindNodeAsync("badIcon", cancellationToken: ct).ConfigureAwait(false);

        Assert.NotNull(goodIcon);
        Assert.Equal("Icon", goodIcon.ComponentType);
        Assert.DoesNotContain("\u25A0", goodIcon.Text ?? string.Empty, StringComparison.Ordinal);

        Assert.NotNull(badIcon);
        Assert.Equal("Icon", badIcon.ComponentType);
        Assert.DoesNotContain("<script>", string.Join(" ", badIcon.Attributes.Values.Where(v => v is not null)), StringComparison.OrdinalIgnoreCase);
    }

    private static async Task ZeroRawHtmlXssInjectionAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        const string XssPayload = "<script>alert('xss')</script>";
        string surfaceId = NewSurfaceId("xss");
        string payload = CreateSurfaceEnvelope(
            surfaceId,
            $$"""
            [
              { "id": "root", "component": "Column", "children": ["xssText", "xssField"] },
              { "id": "xssText", "component": "Text", "text": "{{XssPayload}}" },
              { "id": "xssField", "component": "TextField", "label": "<img src=x onerror=alert(1)>", "value": { "@path": "/safe" } }
            ]
            """,
            """
            { "safe": "ok" }
            """
        );

        IRenderedSurfaceHandle handle = await driver.MountAsync([payload], cancellationToken: ct).ConfigureAwait(false);
        await using var _ = handle.ConfigureAwait(false);
        IReadOnlyList<RenderedNodeSnapshot> nodes = await handle.InspectTreeAsync(ct).ConfigureAwait(false);

        Assert.DoesNotContain(nodes, n => string.Equals(n.ComponentType, "script", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(nodes, n => n.Attributes.Values.Any(v => v?.Contains("onerror=", StringComparison.OrdinalIgnoreCase) == true && !v.Contains("<img", StringComparison.OrdinalIgnoreCase)));

        string joined = string.Join(" ", await handle.GetVisibleTextsAsync(ct).ConfigureAwait(false));
        Assert.Contains(XssPayload, joined, StringComparison.Ordinal);
    }

    private static async Task RunMarkdownCaseAsync(
        IA2UiRendererTestDriver driver,
        MarkdownSubsetCase mdCase,
        CancellationToken ct
    )
    {
        string surfaceId = NewSurfaceId($"md-{mdCase.Name}");
        string escapedMarkdown = System.Text.Json.JsonSerializer.Serialize(mdCase.Markdown);
        string payload = CreateSurfaceEnvelope(
            surfaceId,
            $$"""
            [
              { "id": "root", "component": "Text", "text": {{escapedMarkdown}} }
            ]
            """
        );

        IRenderedSurfaceHandle handle = await driver.MountAsync([payload], cancellationToken: ct).ConfigureAwait(false);
        await using var _ = handle.ConfigureAwait(false);
        RenderedNodeSnapshot? root = await handle.FindNodeAsync("root", cancellationToken: ct).ConfigureAwait(false);
        Assert.NotNull(root);

        string normalizedVisible = NormalizeWhitespace(string.Join(" ", await handle.GetVisibleTextsAsync(ct).ConfigureAwait(false)));
        string expectedVisible = NormalizeWhitespace(mdCase.ExpectVisibleText);
        Assert.Contains(expectedVisible, normalizedVisible, StringComparison.Ordinal);

        string combinedTagAttrs = string.Join(
            " ",
            root.Attributes
                .Where(static kvp =>
                    kvp.Value is not null
                    && kvp.Key is not ("text" or "label" or "value" or "title" or "aria-label" or "aria-description")
                )
                .Select(static kvp => kvp.Value!)
        );

        foreach (string expectedToken in mdCase.ExpectPresent)
        {
            Assert.True(
                HasExpectedMarkdownElement(combinedTagAttrs, expectedToken),
                $"Case '{mdCase.Name}': expected semantic markdown element '{expectedToken}' in attributes [{combinedTagAttrs}]."
            );
        }

        foreach (string absentToken in mdCase.ExpectAbsent)
        {
            Assert.False(
                HasForbiddenMarkdownElement(root, combinedTagAttrs, absentToken),
                $"Case '{mdCase.Name}': forbidden markdown element '{absentToken}' was rendered."
            );
        }
    }

    private static bool HasExpectedMarkdownElement(string combinedAttrs, string token) =>
        token switch
        {
            "emphasis" => ContainsTag(combinedAttrs, "em") || combinedAttrs.Contains("emphasis", StringComparison.OrdinalIgnoreCase),
            "strong" => ContainsTag(combinedAttrs, "strong"),
            "heading" => ContainsTag(combinedAttrs, "h1")
                || ContainsTag(combinedAttrs, "h2")
                || ContainsTag(combinedAttrs, "h3")
                || ContainsTag(combinedAttrs, "h4")
                || ContainsTag(combinedAttrs, "h5")
                || ContainsTag(combinedAttrs, "h6")
                || combinedAttrs.Contains("heading", StringComparison.OrdinalIgnoreCase),
            "list_item" => ContainsTag(combinedAttrs, "li") || combinedAttrs.Contains("list_item", StringComparison.OrdinalIgnoreCase),
            "code" => ContainsTag(combinedAttrs, "code"),
            _ => combinedAttrs.Contains(token, StringComparison.OrdinalIgnoreCase),
        };

    private static bool HasForbiddenMarkdownElement(RenderedNodeSnapshot root, string combinedAttrs, string token) =>
        token switch
        {
            "html" => ContainsTag(combinedAttrs, "span")
                || ContainsTag(combinedAttrs, "script")
                || combinedAttrs.Contains("hasHtml=true", StringComparison.OrdinalIgnoreCase),
            "image" => ContainsTag(combinedAttrs, "img")
                || root.Attributes.TryGetValue("src", out string? src) && !string.IsNullOrEmpty(src),
            "link" => ContainsTag(combinedAttrs, "a")
                || root.Attributes.TryGetValue("href", out string? href) && !string.IsNullOrEmpty(href),
            _ => false,
        };

    private static bool ContainsTag(string text, string tag)
    {
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        return text.Contains($"<{tag}>", StringComparison.OrdinalIgnoreCase)
            || text.Contains($"<{tag} ", StringComparison.OrdinalIgnoreCase)
            || text.Split([',', ' ', ';'], StringSplitOptions.RemoveEmptyEntries)
                .Any(part => string.Equals(part, tag, StringComparison.OrdinalIgnoreCase));
    }

    private static string NormalizeWhitespace(string input) =>
        WhitespaceRegex().Replace(input, " ").Trim();

    private static List<MarkdownSubsetCase> LoadMarkdownSubsetCases()
    {
        string yamlPath = Path.Combine(AppContext.BaseDirectory, "conformance", "adapter", "markdown_subset.yaml");
        string yaml = File.ReadAllText(yamlPath);

        IDeserializer deserializer = new DeserializerBuilder()
            .WithNamingConvention(CamelCaseNamingConvention.Instance)
            .IgnoreUnmatchedProperties()
            .Build();

        List<MarkdownSubsetCase> cases = deserializer.Deserialize<List<MarkdownSubsetCase>>(yaml) ?? [];
        Assert.Equal(7, cases.Count);
        return cases;
    }

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex WhitespaceRegex();

    private sealed class MarkdownSubsetCase
    {
        public string Name { get; set; } = string.Empty;

        public string Markdown { get; set; } = string.Empty;

        public string ExpectVisibleText { get; set; } = string.Empty;

        public List<string> ExpectPresent { get; set; } = [];

        public List<string> ExpectAbsent { get; set; } = [];
    }
}
