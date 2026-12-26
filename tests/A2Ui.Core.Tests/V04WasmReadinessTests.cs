using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Surfaces;
using Microsoft.Extensions.DependencyInjection;

namespace Blazejewicz.A2Ui.Core.Tests;

public sealed class V04WasmReadinessTests
{
    private sealed class StubIconPathProvider(IReadOnlyDictionary<string, string> paths) : IIconPathProvider
    {
        public bool TryGetSvgPath(string iconName, [NotNullWhen(true)] out string? svgPath) =>
            paths.TryGetValue(iconName, out svgPath);
    }

    [Fact]
    public void MediaUrlPolicy_RejectsOversizedDataUrl()
    {
        var policy = new MediaUrlPolicy(maxDataUrlLength: 64);
        const string Small = "data:image/png;base64,iVBORw0KGgo=";
        string oversized = "data:image/png;base64," + new string('A', 64);

        Assert.True(policy.IsAllowed(Small));
        Assert.False(policy.IsAllowed(oversized));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MediaUrlPolicy(maxDataUrlLength: 0));
    }

    [Theory]
    [InlineData("-5", "USD", 2, "-$5.00")]
    [InlineData("-12.5", "EUR", 2, "-\u20ac12.50")]
    [InlineData("-3", "GBP", 2, "-\u00a33.00")]
    [InlineData("-100", "JPY", 0, "-\u00a5100")]
    public void BuiltInFunctions_FormatCurrency_NegativeValuesUseLeadingMinusSign(
        string value,
        string currency,
        int decimals,
        string expected
    )
    {
        var args = new Dictionary<string, string?>
        {
            ["value"] = value,
            ["currency"] = currency,
            ["decimals"] = decimals.ToString(System.Globalization.CultureInfo.InvariantCulture),
        };

        string? result = BuiltInFunctions.FormatCurrency(args);
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("https://user:pass@evil.com/path")]
    [InlineData("https://example.com/\npath")]
    [InlineData("\nhttps://example.com")]
    [InlineData("https://example.com\r")]
    [InlineData("\thttps://example.com")]
    public void BuiltInFunctions_OpenUrl_RejectsUserInfoAndControlChars(string url)
    {
        var args = new Dictionary<string, string?> { ["url"] = url };
        Assert.Throws<A2UiEvaluationException>(() => BuiltInFunctions.OpenUrl(args));
    }

    [Fact]
    public void IconResolver_AllBasicCatalogIcons_ResolveToValidSvgPaths()
    {
        string[] expectedIcons =
        [
            "accountCircle", "add", "arrowBack", "arrowForward", "attachFile",
            "calendarToday", "call", "camera", "check", "close",
            "delete", "download", "edit", "event", "error",
            "fastForward", "favorite", "favoriteOff", "folder", "help",
            "home", "info", "locationOn", "lock", "lockOpen",
            "mail", "menu", "moreVert", "moreHoriz", "notificationsOff",
            "notifications", "pause", "payment", "person", "phone",
            "photo", "play", "print", "refresh", "rewind",
            "search", "send", "settings", "share", "shoppingCart",
            "skipNext", "skipPrevious", "star", "starHalf", "starOff",
            "stop", "upload", "visibility", "visibilityOff", "volumeDown",
            "volumeMute", "volumeOff", "volumeUp", "warning",
        ];

        Assert.Equal(59, IconResolver.BuiltInIconNames.Count);
        foreach (string icon in expectedIcons)
        {
            Assert.True(IconResolver.TryResolveBuiltInSvgPath(icon, out string? svgPath), $"Missing SVG path for '{icon}'.");
            Assert.True(IconResolver.IsValidSvgPath(svgPath), $"Invalid SVG path for '{icon}': {svgPath}");
        }
    }

    [Fact]
    public void IconResolver_TryResolveSvgPath_RespectsPrecedenceAndRejectsInvalidExplicitSvg()
    {
        var custom = new StubIconPathProvider(
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["home"] = "M0 0h10v10H0z",
                ["bad"] = "javascript:alert(1)",
            }
        );

        Assert.True(IconResolver.TryResolveSvgPath(DynamicValue.FromString("home"), "home", out string? customPath, custom));
        Assert.Equal("M0 0h10v10H0z", customPath);

        // Invalid custom path falls through to built-in path if available, or false otherwise.
        Assert.False(IconResolver.TryResolveSvgPath(DynamicValue.FromString("bad"), "bad", out _, custom));

        // Explicit invalid svgPath must fail closed without falling back.
        DynamicValue invalidExplicit = DynamicValue.FromObject(
            new Dictionary<string, object?> { ["svgPath"] = "<script>alert(1)</script>" }
        );
        Assert.False(IconResolver.TryResolveSvgPath(invalidExplicit, null, out _, custom));
    }

    [Fact]
    public void FunctionRegistryBuilder_CreateDefault_RetainsBasicCatalogWithExtendedHelpers()
    {
        FunctionRegistry registry = FunctionRegistryBuilder.CreateDefault()
            .RegisterExtendedHelpers()
            .Build();

        Assert.True(registry.IsRegistered("formatCurrency"));
        Assert.True(registry.IsRegistered("openUrl"));
        Assert.True(registry.IsRegistered("capitalize"));
        Assert.Equal(25, registry.RegisteredFunctions.Count);
    }

    [Fact]
    public void AddA2UiFunctions_ComposesWithDefaultFunctions()
    {
        var services = new ServiceCollection();
        services.AddA2UiCore();
        services.AddA2UiFunctions(b => b.Register("shout", args => (args["text"] ?? "").ToUpperInvariant()));
        using ServiceProvider sp = services.BuildServiceProvider();

        IFunctionRegistry registry = sp.GetRequiredService<IFunctionRegistry>();
        Assert.True(registry.IsRegistered("formatNumber"));
        Assert.Equal("HELLO", registry.Evaluate("shout", new Dictionary<string, string?> { ["text"] = "hello" }));
    }

    [Fact]
    public void CatalogRegistry_RegisteredCatalogIds_IncludesPrimaryAndSubCatalogs()
    {
        var primary = new CatalogRegistry<DummyEntry>();
        var sub = new CatalogRegistry<DummyEntry> { CatalogId = "custom:sub" };
        primary.RegisterCatalog("custom:sub", sub);

        Assert.Contains(primary.CatalogId, primary.RegisteredCatalogIds);
        Assert.Contains("custom:sub", primary.RegisteredCatalogIds);
    }

    [Fact]
    public void SurfaceManager_ProcessV09Message_ReportOnly_DoesNotThrowOnAdaptFailure()
    {
        var diagnostics = new List<A2UiDiagnostic>();
        var manager = new SurfaceManager(
            options: new SurfaceManagerOptions { ErrorHandlingMode = A2UiErrorHandlingMode.ReportOnly }
        );
        manager.DiagnosticReported += (_, d) => diagnostics.Add(d);

        // UpdateDataModel with malformed JSON triggers validation/adapt failure.
        var badMessage = new A2UiMessage
        {
            Version = A2UiProtocol.LatestV09,
            UpdateComponents = new UpdateComponents
            {
                SurfaceId = "s1",
                Components = [],
            },
        };

        manager.Process(badMessage);
        Assert.NotEmpty(diagnostics);
    }

    private sealed class DummyEntry : ICatalogEntry
    {
        public string ComponentType => "Dummy";
    }
}
