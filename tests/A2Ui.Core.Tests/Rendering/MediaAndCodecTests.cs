using System;
using System.Collections.Generic;
using System.Text.Json;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Rendering;

namespace Blazejewicz.A2Ui.Core.Tests.Rendering;

public sealed class MediaAndCodecTests
{
    [Theory]
    [InlineData("https://example.com/image.png")]
    [InlineData("http://example.com/image.png")]
    [InlineData("https://example.com/@user/avatar.png")]
    [InlineData("https://example.com/image.png?email=a@b.com")]
    [InlineData("HTTPS://EXAMPLE.COM/UPPER.PNG")]
    [InlineData("data:image/png;base64,iVBORw0KGgo=")]
    [InlineData("data:image/jpeg;base64,/9j/4AAQ")]
    [InlineData("data:image/gif;base64,R0lGODlh")]
    [InlineData("data:image/webp;base64,UklGR")]
    [InlineData("data:image/avif;base64,AAAA")]
    [InlineData("data:image/bmp;base64,Qk0=")]
    [InlineData("data:audio/mp3;base64,SUQz")]
    [InlineData("data:audio/x-wav;base64,UklGR")]
    [InlineData("data:video/mp4;base64,AAAA")]
    [InlineData("data:video/webm;base64,GkXf")]
    [InlineData("images/logo.png")]
    [InlineData("/images/logo.png")]
    [InlineData("/images/logo.png?v=1")]
    [InlineData("./logo.png")]
    [InlineData("../assets/logo.png")]
    [InlineData("logo.png?v=1&next=https://example.com")]
    public void MediaUrlPolicy_AllowsSafeUrls(string url)
    {
        bool allowed = MediaUrlPolicy.Default.IsAllowed(url, out Uri? safeUri);

        Assert.True(allowed);
        Assert.NotNull(safeUri);
        Assert.True(MediaUrlPolicy.Default.IsAllowed(url));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(" https://example.com/a.png")]
    [InlineData("https://example.com/a.png ")]
    [InlineData("\thttps://example.com/a.png")]
    [InlineData("https://example.com/a\n.png")]
    [InlineData("https://example.com/a\0.png")]
    [InlineData("https://example.com/\x1F.png")]
    [InlineData("javascript:alert(1)")]
    [InlineData("vbscript:msgbox(1)")]
    [InlineData("file:///etc/passwd")]
    [InlineData("blob:https://example.com/1234")]
    [InlineData("content://media/external/images/1")]
    [InlineData("data:image/svg+xml;base64,PHN2Zz4=")]
    [InlineData("data:image/svg+xml,<svg></svg>")]
    [InlineData("data:text/html,<script>alert(1)</script>")]
    [InlineData("data:text/html;charset=utf-8,<h1>hi</h1>")]
    [InlineData("data:image/png#fragment,abc")]
    [InlineData("data:image/png;charset=utf-8")]
    [InlineData("data:,hello")]
    [InlineData("data:audio/,abc")]
    [InlineData("data:audio/bad type;base64,AAAA")]
    [InlineData("https://user:pass@evil.com/a.png")]
    [InlineData("https://@evil.com/a.png")]
    [InlineData("//evil.com/a.png")]
    [InlineData("///evil.com/a.png")]
    [InlineData("/\\evil.com/x.png")]
    [InlineData("/foo\\bar.png")]
    [InlineData("\\evil.com\\a.png")]
    [InlineData("\\\\evil.com\\share\\a.png")]
    [InlineData("data:audio/svg+xml;base64,PHN2Zz4=")]
    [InlineData("data:video/svg+xml;base64,PHN2Zz4=")]
    [InlineData("/C:/Windows/System32/cmd.exe")]
    [InlineData("/c:")]
    [InlineData("http:example.com/a.png")]
    public void MediaUrlPolicy_RejectsUnsafeUrls(string? url)
    {
        bool allowed = MediaUrlPolicy.Default.IsAllowed(url, out Uri? safeUri);

        Assert.False(allowed);
        Assert.Null(safeUri);
        Assert.False(MediaUrlPolicy.Default.IsAllowed(url));
    }

    [Fact]
    public void MediaUrlPolicy_CustomAllowlist_IsEnforcedAndPreserved()
    {
        HashSet<string> schemes = new(StringComparer.Ordinal) { "https", "custom" };
        HashSet<string> mediaTypes = new(StringComparer.Ordinal) { "image/png", "image/svg+xml", "text/html" };
        MediaUrlPolicy policy = new(schemes, mediaTypes);

        Assert.Contains("https", policy.AllowedSchemes);
        Assert.Contains("custom", policy.AllowedSchemes);
        Assert.True(policy.IsAllowed("https://example.com/a.png", out Uri? httpsUri));
        Assert.Equal("https", httpsUri.Scheme);
        Assert.True(policy.IsAllowed("custom://asset/item", out Uri? customUri));
        Assert.Equal("custom", customUri.Scheme);
        Assert.False(policy.IsAllowed("http://example.com/a.png"));
        Assert.False(policy.IsAllowed("data:image/png;base64,AAAA"));

        MediaUrlPolicy dataPolicy = new(new HashSet<string> { "data" }, mediaTypes);
        Assert.True(dataPolicy.IsAllowed("data:image/png;base64,AAAA"));
        Assert.False(dataPolicy.IsAllowed("data:image/jpeg;base64,/9j/"));
        Assert.False(dataPolicy.IsAllowed("data:image/svg+xml;base64,PHN2Zz4="));
        Assert.False(dataPolicy.IsAllowed("data:text/html,<b>hi</b>"));
        Assert.True(dataPolicy.IsAllowed("data:audio/ogg;base64,T2dn"));
        Assert.True(dataPolicy.IsAllowed("data:video/mp4;base64,AAAA"));
    }

    [Fact]
    public void MediaUrlPolicy_RelativeUri_PopulatesSafeUri()
    {
        bool allowed = MediaUrlPolicy.Default.IsAllowed("assets/icon.png", out Uri? safeUri);

        Assert.True(allowed);
        Assert.NotNull(safeUri);
        Assert.False(safeUri.IsAbsoluteUri);
        Assert.Equal("assets/icon.png", safeUri.OriginalString);
    }

    [Fact]
    public void MediaUrlPolicy_FormatSafeUrl_FormatsExpectedValues()
    {
        Assert.Equal("no url", MediaUrlPolicy.Default.FormatSafeUrl(null));
        Assert.Equal("https://example.com/a.png", MediaUrlPolicy.Default.FormatSafeUrl("https://example.com/a.png"));
        Assert.Equal("blocked unsafe url", MediaUrlPolicy.Default.FormatSafeUrl(""));
        Assert.Equal("blocked unsafe url", MediaUrlPolicy.Default.FormatSafeUrl("javascript:alert(1)"));
    }

    [Fact]
    public void MediaUrlPolicy_FormatSafeUrl_SummarizesAllowedDataUrlsAndBlocksUnsafeDataUrls()
    {
        string largeBase64 = new('A', 4096);
        string pngDataUrl = $"data:image/png;base64,{largeBase64}";
        string wavDataUrl = $"data:audio/wav;base64,{largeBase64}";
        string mp4DataUrl = $"data:video/mp4;base64,{largeBase64}";

        Assert.Equal("data:image/png (inline)", MediaUrlPolicy.Default.FormatSafeUrl(pngDataUrl));
        Assert.Equal("data:audio/wav (inline)", MediaUrlPolicy.Default.FormatSafeUrl(wavDataUrl));
        Assert.Equal("data:video/mp4 (inline)", MediaUrlPolicy.Default.FormatSafeUrl(mp4DataUrl));
        Assert.Equal("blocked unsafe url", MediaUrlPolicy.Default.FormatSafeUrl("data:image/svg+xml;base64,PHN2Zz4="));
        Assert.Equal("blocked unsafe url", MediaUrlPolicy.Default.FormatSafeUrl("data:text/html,<b>bad</b>"));

        var smallPolicy = new MediaUrlPolicy(maxDataUrlLength: 64);
        Assert.Equal("blocked unsafe url", smallPolicy.FormatSafeUrl(pngDataUrl));
        Assert.Equal("assets/clip.mp4", MediaUrlPolicy.Default.FormatSafeUrl("assets/clip.mp4"));

        Assert.True(MediaUrlPolicy.Default.IsAllowed(pngDataUrl, out Uri? safeUri));
        Assert.Equal(pngDataUrl, safeUri.OriginalString);
    }

    [Theory]
    [InlineData("M0 0 L10 10 Z")]
    [InlineData("m 1,2 c 3,4 5,6 7,8 z")]
    [InlineData("  M 1e-2 +3.5 H 10 V 20 Q 1 2 3 4 T 5 6 S 7 8 9 10 A 1 2 0 0 1 3 4 Z\n")]
    public void IconResolver_IsValidSvgPath_AcceptsValidPaths(string path)
    {
        Assert.True(IconResolver.IsValidSvgPath(path));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("L0 0 10 10")]
    [InlineData("Z")]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("M0 0\" onclick=\"alert(1)")]
    [InlineData("M0 0 X 10 10")]
    [InlineData("M0 0;alert(1)")]
    [InlineData("M0\0 0")]
    [InlineData("M0 0\n\x01")]
    public void IconResolver_IsValidSvgPath_RejectsInvalidPaths(string? path)
    {
        Assert.False(IconResolver.IsValidSvgPath(path));
    }

    [Fact]
    public void IconResolver_IsValidSvgPath_EnforcesMaxLength()
    {
        string atLimit = new('M', IconResolver.MaxSvgPathLength);
        string overLimit = new('M', IconResolver.MaxSvgPathLength + 1);

        Assert.True(IconResolver.IsValidSvgPath(atLimit));
        Assert.False(IconResolver.IsValidSvgPath(overLimit));
    }

    [Fact]
    public void IconResolver_TryExtractSvgPath_ExtractsAndValidates()
    {
        const string ValidPath = "M2 2 L12 12 Z";
        DynamicValue.ObjectValue fromString = new(new Dictionary<string, object?> { ["svgPath"] = ValidPath });
        Assert.True(IconResolver.TryExtractSvgPath(fromString, null, out string? extractedFromString));
        Assert.Equal(ValidPath, extractedFromString);

        using JsonDocument doc = JsonDocument.Parse($"\"{ValidPath}\"");
        DynamicValue.ObjectValue fromElement = new(
            new Dictionary<string, object?> { ["svgPath"] = doc.RootElement.Clone() }
        );
        Assert.True(IconResolver.TryExtractSvgPath(fromElement, null, out string? extractedFromElement));
        Assert.Equal(ValidPath, extractedFromElement);

        DynamicValue.ObjectValue invalidObj = new(
            new Dictionary<string, object?> { ["svgPath"] = "<script>alert(1)</script>" }
        );
        Assert.False(IconResolver.TryExtractSvgPath(invalidObj, $"{{\"svgPath\":\"{ValidPath}\"}}", out string? rejected));
        Assert.Null(rejected);

        const string ResolvedJson = $"{{\"svgPath\":\"{ValidPath}\"}}";
        Assert.True(IconResolver.TryExtractSvgPath(DynamicValue.FromPath("/icon"), ResolvedJson, out string? fromJson));
        Assert.Equal(ValidPath, fromJson);

        Assert.False(IconResolver.TryExtractSvgPath(null, "{\"svgPath\":\"L0 0\"}", out _));
        Assert.False(IconResolver.TryExtractSvgPath(null, "{not-json", out _));
        Assert.False(IconResolver.TryExtractSvgPath(null, "home", out _));
    }

    [Theory]
    [InlineData("add", "\u2795")]
    [InlineData("check", "\u2714")]
    [InlineData("close", "\u2716")]
    [InlineData("delete", "\uD83D\uDDD1")]
    [InlineData("edit", "\u270F")]
    [InlineData("error", "\u26A0")]
    [InlineData("favorite", "\u2764")]
    [InlineData("home", "\uD83C\uDFE0")]
    [InlineData("info", "\u2139")]
    [InlineData("mail", "\u2709")]
    [InlineData("menu", "\u2630")]
    [InlineData("pause", "\u23F8")]
    [InlineData("play", "\u25B6")]
    [InlineData("search", "\uD83D\uDD0D")]
    [InlineData("send", "\u27A4")]
    [InlineData("settings", "\u2699")]
    [InlineData("star", "\u2B50")]
    [InlineData("warning", "\u26A0")]
    [InlineData("arrowBack", "\u2190")]
    [InlineData("arrowForward", "\u2192")]
    [InlineData("refresh", "\u21BB")]
    [InlineData("download", "\u2B07")]
    [InlineData("upload", "\u2B06")]
    [InlineData("visibility", "\uD83D\uDC41")]
    [InlineData("visibilityOff", "\uD83D\uDE48")]
    [InlineData("lock", "\uD83D\uDD12")]
    [InlineData("lockOpen", "\uD83D\uDD13")]
    [InlineData("person", "\uD83D\uDC64")]
    [InlineData("notifications", "\uD83D\uDD14")]
    [InlineData("unknownIcon", "\u25A0")]
    [InlineData(null, "\u25A0")]
    public void IconResolver_ResolveGlyph_MatchesBasicCatalog(string? name, string expected)
    {
        Assert.Equal(expected, IconResolver.ResolveGlyph(name));
    }

    [Fact]
    public void InputValueCodec_String_RoundTripsAndRejectsNonStrings()
    {
        Assert.Null(InputValueCodec.EncodeString(null));

        JsonElement? encoded = InputValueCodec.EncodeString("hello world");
        Assert.True(InputValueCodec.TryDecodeString(encoded, out string? decoded));
        Assert.Equal("hello world", decoded);

        Assert.False(InputValueCodec.TryDecodeString(null, out string? nullResult));
        Assert.Null(nullResult);
        Assert.False(InputValueCodec.TryDecodeString(default(JsonElement), out _));

        using JsonDocument nullDoc = JsonDocument.Parse("null");
        Assert.False(InputValueCodec.TryDecodeString(nullDoc.RootElement, out _));

        using JsonDocument numDoc = JsonDocument.Parse("123");
        Assert.False(InputValueCodec.TryDecodeString(numDoc.RootElement, out _));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void InputValueCodec_Boolean_RoundTrips(bool input)
    {
        JsonElement encoded = InputValueCodec.EncodeBoolean(input);
        Assert.True(InputValueCodec.TryDecodeBoolean(encoded, out bool decoded));
        Assert.Equal(input, decoded);
    }

    [Fact]
    public void InputValueCodec_Boolean_RejectsInvalidElements()
    {
        Assert.False(InputValueCodec.TryDecodeBoolean(null, out bool val));
        Assert.False(val);
        Assert.False(InputValueCodec.TryDecodeBoolean(default(JsonElement), out _));

        using JsonDocument strDoc = JsonDocument.Parse("\"true\"");
        Assert.False(InputValueCodec.TryDecodeBoolean(strDoc.RootElement, out _));
    }

    [Fact]
    public void InputValueCodec_Number_PreservesIntegersAndFloatsAndRejectsNonFinite()
    {
        JsonElement whole = InputValueCodec.EncodeNumber(42);
        Assert.Equal("42", whole.GetRawText());
        Assert.True(whole.TryGetInt64(out long wholeInt));
        Assert.Equal(42L, wholeInt);
        Assert.True(InputValueCodec.TryDecodeDouble(whole, out double decodedWhole));
        Assert.Equal(42d, decodedWhole);

        JsonElement negative = InputValueCodec.SerializeNumber(-1_000_000_000_000);
        Assert.Equal("-1000000000000", negative.GetRawText());
        Assert.True(InputValueCodec.TryDecodeDouble(negative, out double decodedNegative));
        Assert.Equal(-1_000_000_000_000d, decodedNegative);

        JsonElement fractional = InputValueCodec.EncodeNumber(3.14);
        Assert.True(InputValueCodec.TryDecodeDouble(fractional, out double decodedFraction));
        Assert.Equal(3.14, decodedFraction);

        Assert.False(InputValueCodec.TryDecodeDouble(null, out double missing));
        Assert.Equal(0d, missing);
        Assert.False(InputValueCodec.TryDecodeDouble(default(JsonElement), out _));

        using JsonDocument overflowDoc = JsonDocument.Parse("1e400");
        Assert.False(InputValueCodec.TryDecodeDouble(overflowDoc.RootElement, out double overflow));
        Assert.Equal(0d, overflow);

        using JsonDocument strDoc = JsonDocument.Parse("\"42\"");
        Assert.False(InputValueCodec.TryDecodeDouble(strDoc.RootElement, out _));
    }

    [Fact]
    public void InputValueCodec_StringArray_RoundTripsAndRejectsInvalidElements()
    {
        string[] input = ["alpha", "beta", "gamma"];
        JsonElement encoded = InputValueCodec.EncodeStringArray(input);
        Assert.True(InputValueCodec.TryDecodeStringArray(encoded, out string[] decoded));
        Assert.Equal(input, decoded);

        JsonElement emptyEncoded = InputValueCodec.EncodeStringArray([]);
        Assert.True(InputValueCodec.TryDecodeStringArray(emptyEncoded, out string[] emptyDecoded));
        Assert.Empty(emptyDecoded);

        Assert.False(InputValueCodec.TryDecodeStringArray(null, out string[] nullDecoded));
        Assert.Empty(nullDecoded);
        Assert.False(InputValueCodec.TryDecodeStringArray(default(JsonElement), out _));

        using JsonDocument mixedDoc = JsonDocument.Parse("[\"alpha\", 2]");
        Assert.False(InputValueCodec.TryDecodeStringArray(mixedDoc.RootElement, out string[] mixedDecoded));
        Assert.Empty(mixedDecoded);

        using JsonDocument objDoc = JsonDocument.Parse("{}");
        Assert.False(InputValueCodec.TryDecodeStringArray(objDoc.RootElement, out _));

        Assert.Throws<ArgumentNullException>(() => InputValueCodec.EncodeStringArray(null!));
    }

    [Theory]
    [InlineData(0.485840707964602, "0.49")]
    [InlineData(0.45, "0.45")]
    [InlineData(65d, "65")]
    [InlineData(1e-12, "0")]
    [InlineData(-0.001, "0")]
    [InlineData(-0.0, "0")]
    [InlineData(1234.56789, "1234.57")]
    [InlineData(1000.0, "1000")]
    [InlineData(999_999_999_999_999d, "999999999999999")]
    [InlineData(1e15, "1000000000000000")]
    [InlineData(-1e15, "-1000000000000000")]
    [InlineData(1e20, "1E+20")]
    [InlineData(double.NaN, "NaN")]
    [InlineData(double.PositiveInfinity, "Infinity")]
    public void InputValueCodec_FormatSliderValue_RoundsFiniteValuesConsistently(double value, string expected)
    {
        Assert.Equal(expected, InputValueCodec.FormatSliderValue(value));
    }
}
