using System;
using System.Collections.Generic;
using System.Text.Json;
using Blazejewicz.A2Ui.Core.Capabilities;
using Blazejewicz.A2Ui.Core.Surfaces;

namespace Blazejewicz.A2Ui.Core.Tests;

public sealed class ProtocolContractsTests
{
    private static readonly JsonSerializerOptions s_opts = new(JsonSerializerDefaults.Web);

    [Fact]
    public void ServerCapabilities_RoundTrip()
    {
        const string Json = """{"v0.9":{"supportedCatalogIds":["https://a2ui.org/basic"],"acceptsInlineCatalogs":true}}""";

        var caps = JsonSerializer.Deserialize<ServerCapabilities>(Json, s_opts)!;

        var single = Assert.Single(caps.V09.SupportedCatalogIds!);
        Assert.Equal("https://a2ui.org/basic", single);
        Assert.True(caps.V09.AcceptsInlineCatalogs);

        string roundTrip = JsonSerializer.Serialize(caps, s_opts);
        Assert.Contains("supportedCatalogIds", roundTrip);
    }

    [Fact]
    public void ServerCapabilities_AcceptsInlineCatalogs_DefaultsFalse()
    {
        const string Json = """{"v0.9":{"supportedCatalogIds":["test"]}}""";

        var caps = JsonSerializer.Deserialize<ServerCapabilities>(Json, s_opts)!;

        Assert.False(caps.V09.AcceptsInlineCatalogs);
    }

    [Fact]
    public void ClientCapabilities_RoundTrip()
    {
        const string Json = """{"v0.9":{"supportedCatalogIds":["https://a2ui.org/basic","custom:my-catalog"]}}""";

        var caps = JsonSerializer.Deserialize<ClientCapabilities>(Json, s_opts)!;

        Assert.Equal(2, caps.V09.SupportedCatalogIds.Length);
        Assert.Null(caps.V09.InlineCatalogs);
    }

    [Fact]
    public void ClientCapabilities_WithInlineCatalogs_PreservesRawJson()
    {
        const string Json =
            """{"v0.9":{"supportedCatalogIds":["test"],"inlineCatalogs":[{"catalogId":"inline-1","components":{}}]}}""";

        var caps = JsonSerializer.Deserialize<ClientCapabilities>(Json, s_opts)!;

        Assert.Single(caps.V09.InlineCatalogs!);
        Assert.Equal("inline-1", caps.V09.InlineCatalogs![0].GetProperty("catalogId").GetString());
    }

    [Fact]
    public void ClientDataModel_RoundTrip()
    {
        const string Json = """{"version":"v0.9","surfaces":{"main":{"name":"Alice","count":42}}}""";

        var cdm = JsonSerializer.Deserialize<ClientDataModel>(Json, s_opts)!;

        Assert.Equal("v0.9", cdm.Version);
        Assert.Contains("main", (IDictionary<string, JsonElement>)cdm.Surfaces);
        Assert.Equal("Alice", cdm.Surfaces["main"].GetProperty("name").GetString());
        Assert.Equal(42, cdm.Surfaces["main"].GetProperty("count").GetInt32());
    }

    [Fact]
    public void ClientDataModel_MultipleSurfaces()
    {
        const string Json = """{"version":"v0.9","surfaces":{"s1":{"a":1},"s2":{"b":2}}}""";

        var cdm = JsonSerializer.Deserialize<ClientDataModel>(Json, s_opts)!;

        Assert.Equal(2, cdm.Surfaces.Count);
    }

    [Fact]
    public void ClientDataModel_DefaultVersion()
    {
        var cdm = new ClientDataModel { Surfaces = [] };

        Assert.Equal("v0.9", cdm.Version);
    }

    [Fact]
    public void A2UiEvaluationException_PropertiesAndConstructorOverload_SetExpectedDefaultsAndValues()
    {
        var defaultEx = new A2UiEvaluationException("boom");
        Assert.Null(defaultEx.FunctionCallId);
        Assert.Equal("EXECUTION_ERROR", defaultEx.ErrorCode);

        var inner = new InvalidOperationException("bad expr");
        var richEx = new A2UiEvaluationException("eval failed", "call_42", inner)
        {
            ErrorCode = "EXPRESSION_ERROR",
        };
        Assert.Equal("eval failed", richEx.Message);
        Assert.Equal("call_42", richEx.FunctionCallId);
        Assert.Same(inner, richEx.InnerException);
        Assert.Equal("EXPRESSION_ERROR", richEx.ErrorCode);
    }

    [Theory]
    [InlineData("v0.9", A2UiProtocolVersion.V09)]
    [InlineData("0.9", A2UiProtocolVersion.V09)]
    [InlineData("v0.9.1", A2UiProtocolVersion.V091)]
    [InlineData("0.9.1", A2UiProtocolVersion.V091)]
    [InlineData("1.0", A2UiProtocolVersion.V10)]
    [InlineData("v1.0", A2UiProtocolVersion.V10)]
    public void A2UiProtocolVersionExtensions_TryParse_AcceptsCanonicalAndAliasValues(
        string input,
        A2UiProtocolVersion expected)
    {
        Assert.True(A2UiProtocolVersionExtensions.TryParse(input, out A2UiProtocolVersion actual));
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("v0.8")]
    [InlineData("V0.9")]
    [InlineData("V1.0")]
    [InlineData("2.0")]
    [InlineData("invalid")]
    public void A2UiProtocolVersionExtensions_TryParse_RejectsInvalidValues(string? input)
    {
        Assert.False(A2UiProtocolVersionExtensions.TryParse(input, out A2UiProtocolVersion actual));
        Assert.Equal(default, actual);
    }

    [Fact]
    public void A2UiProtocolVersionExtensions_Parse_ValidAndInvalid()
    {
        Assert.Equal(A2UiProtocolVersion.V09, A2UiProtocolVersionExtensions.Parse("0.9"));
        Assert.Equal(A2UiProtocolVersion.V091, A2UiProtocolVersionExtensions.Parse("v0.9.1"));
        Assert.Equal(A2UiProtocolVersion.V10, A2UiProtocolVersionExtensions.Parse("1.0"));
        Assert.Throws<ArgumentNullException>(() => A2UiProtocolVersionExtensions.Parse(null!));
        Assert.Throws<ArgumentException>(() => A2UiProtocolVersionExtensions.Parse("v0.8"));
    }

    [Theory]
    [InlineData(A2UiProtocolVersion.V09, A2UiProtocol.Version09)]
    [InlineData(A2UiProtocolVersion.V091, A2UiProtocol.Version091)]
    [InlineData(A2UiProtocolVersion.V10, A2UiProtocol.Version10)]
    public void A2UiProtocolVersionExtensions_ToWireString_ReturnsCanonicalValues(
        A2UiProtocolVersion version,
        string expected)
    {
        Assert.Equal(expected, version.ToWireString());
    }

    [Fact]
    public void A2UiProtocolVersionExtensions_ToWireString_UnknownValueThrows()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ((A2UiProtocolVersion)99).ToWireString());
    }

    [Theory]
    [InlineData(A2UiProtocolVersion.V09, true)]
    [InlineData(A2UiProtocolVersion.V091, true)]
    [InlineData(A2UiProtocolVersion.V10, false)]
    public void A2UiProtocolVersionExtensions_IsV09Family_MatchesOnlyV09AndV091(
        A2UiProtocolVersion version,
        bool expected)
    {
        Assert.Equal(expected, version.IsV09Family());
    }

    [Theory]
    [InlineData("v0.9", null, A2UiProtocolVersion.V09, "v0.9")]
    [InlineData("0.9", A2UiProtocol.BasicCatalogIdV10, A2UiProtocolVersion.V09, "v0.9")]
    [InlineData("0.9.1", A2UiProtocol.BasicCatalogIdV10, A2UiProtocolVersion.V091, "v0.9.1")]
    [InlineData("v1.0", A2UiProtocol.BasicCatalogIdV091, A2UiProtocolVersion.V10, "1.0")]
    [InlineData(null, A2UiProtocol.BasicCatalogIdV09, A2UiProtocolVersion.V091, "v0.9.1")]
    [InlineData(null, "https://example.org/0.9/catalog.json", A2UiProtocolVersion.V091, "v0.9.1")]
    [InlineData(null, "https://example.org/minimal/catalog.json", A2UiProtocolVersion.V091, "v0.9.1")]
    [InlineData(null, A2UiProtocol.BasicCatalogIdV10, A2UiProtocolVersion.V10, "1.0")]
    [InlineData(null, "https://example.org/1.0/catalog.json", A2UiProtocolVersion.V10, "1.0")]
    [InlineData(null, null, A2UiProtocolVersion.V091, "v0.9.1")]
    [InlineData(null, "https://example.org/custom/catalog.json", A2UiProtocolVersion.V091, "v0.9.1")]
    [InlineData("unknown", A2UiProtocol.BasicCatalogIdV10, A2UiProtocolVersion.V10, "1.0")]
    public void SurfaceVersionExtensions_GetVersionAndGetProtocolVersion_FollowHeuristics(
        string? protocolVersion,
        string? catalogId,
        A2UiProtocolVersion expectedVersion,
        string expectedWire)
    {
        var surface = new Surface("s1", catalogId);
        if (A2UiProtocolVersionExtensions.TryParse(protocolVersion, out A2UiProtocolVersion parsed))
        {
            surface.Version = parsed;
        }

        Assert.Equal(expectedVersion, surface.GetVersion());
        Assert.Equal(expectedWire, surface.GetProtocolVersion());
    }

    [Fact]
    public void SurfaceVersionExtensions_ThemePresent_DefaultsToV091WithoutExplicitVersion()
    {
        var surface = new Surface("s1", A2UiProtocol.BasicCatalogIdV10)
        {
            Theme = JsonSerializer.SerializeToElement(new { primaryColor = "#000000" }),
        };

        Assert.Equal(A2UiProtocolVersion.V091, surface.GetVersion());
        Assert.Equal(A2UiProtocol.Version091, surface.GetProtocolVersion());

        surface.Version = A2UiProtocolVersion.V10;
        Assert.Equal(A2UiProtocolVersion.V10, surface.GetVersion());
        Assert.Equal(A2UiProtocol.Version10, surface.GetProtocolVersion());
    }
}
