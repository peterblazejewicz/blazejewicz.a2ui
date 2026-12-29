using AngleSharp.Dom;
using Blazejewicz.A2Ui.Blazor.Components;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Surfaces;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Blazejewicz.A2Ui.Blazor.Tests;

/// <summary>
/// bUnit component tests verifying Blazor control composition, DateTimeInput 4-state defaults,
/// AudioPlayer description order, vertical validation wrappers, Image default variant,
/// custom button variant passthrough, and Slider live output readout.
/// </summary>
public sealed class BlazorControlCompositionTests : BunitContext
{
    public BlazorControlCompositionTests()
    {
        this.Services.AddA2UiBlazor();
        this.Renderer.SetRendererInfo(new Microsoft.AspNetCore.Components.RendererInfo("Server", isInteractive: true));
        this.JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Theory]
    [InlineData(null, null, 0, false, false)]
    [InlineData(false, false, 0, false, false)]
    [InlineData(true, false, 1, true, false)]
    [InlineData(false, true, 1, false, true)]
    [InlineData(true, true, 2, true, true)]
    public void DateTimeInput_FlagMatrix_RendersExpectedControls(
        bool? enableDate,
        bool? enableTime,
        int expectedInputCount,
        bool expectDate,
        bool expectTime
    )
    {
        string flags = (enableDate, enableTime) switch
        {
            (null, null) => string.Empty,
            (bool d, bool t) => $"""
                , "enableDate": {(d ? "true" : "false")}, "enableTime": {(t ? "true" : "false")}
                """,
            _ => string.Empty,
        };

        var manager = new SurfaceManager();
        manager.Process(CreateSurfaceEnvelope("dt-matrix"));
        manager.Process("""{"version":"1.0","updateDataModel":{"surfaceId":"dt-matrix","path":"/","value":{"when":"2026-06-15T14:30:00"}}}""");
        manager.Process(
            $$$"""
            {"version":"1.0","updateComponents":{"surfaceId":"dt-matrix","components":[
              {"id":"root","component":"DateTimeInput","label":"Schedule","value":{"@path":"/when"}{{{flags}}}}
            ]}}
            """
        );

        IRenderedComponent<A2UiSurface> cut = this.Render<A2UiSurface>(p => p.Add(s => s.Surface, manager.GetSurface("dt-matrix")));

        IReadOnlyList<IElement> inputs = cut.FindAll("input");
        Assert.Equal(expectedInputCount, inputs.Count);
        Assert.Equal(expectDate, cut.FindAll("input[type='date']").Count == 1);
        Assert.Equal(expectTime, cut.FindAll("input[type='time']").Count == 1);

        if (expectDate && expectTime)
        {
            IElement pair = cut.Find(".a2ui-datetime-pair");
            Assert.Equal("group", pair.GetAttribute("role"));
            Assert.False(string.IsNullOrEmpty(pair.GetAttribute("aria-labelledby")));
            Assert.Equal("Date", cut.Find("input[type='date']").GetAttribute("aria-label"));
            Assert.Equal("Time", cut.Find("input[type='time']").GetAttribute("aria-label"));
        }
    }

    [Fact]
    public async Task DateTimeInput_DualInputs_RoundTripIsoDateTimeAndPreserveOffsetAsync()
    {
        var manager = new SurfaceManager();
        manager.Process(CreateSurfaceEnvelope("dt-iso"));
        manager.Process("""{"version":"1.0","updateDataModel":{"surfaceId":"dt-iso","path":"/","value":{"when":"2026-05-15T19:30:00Z"}}}""");
        manager.Process("""{"version":"1.0","updateComponents":{"surfaceId":"dt-iso","components":[{"id":"root","component":"DateTimeInput","label":"Booking","enableDate":true,"enableTime":true,"value":{"@path":"/when"}}]}}""");

        Surface surface = manager.GetSurface("dt-iso")!;
        IRenderedComponent<A2UiSurface> cut = this.Render<A2UiSurface>(p => p.Add(s => s.Surface, surface));

        Assert.Equal("2026-05-15", cut.Find("input[type='date']").GetAttribute("value"));
        Assert.Equal("19:30:00", cut.Find("input[type='time']").GetAttribute("value"));

        await cut.Find("input[type='date']").ChangeAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "2026-08-20" });
        Assert.True(surface.DataModel.TryGetValue("/when", out System.Text.Json.JsonElement afterDate));
        Assert.Equal("2026-08-20T19:30:00Z", afterDate.GetString());

        await cut.Find("input[type='time']").ChangeAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "09:15:00" });
        Assert.True(surface.DataModel.TryGetValue("/when", out System.Text.Json.JsonElement afterTime));
        Assert.Equal("2026-08-20T09:15:00Z", afterTime.GetString());
    }

    [Theory]
    [InlineData("2026-05-15", "2026-05-15", null)]
    [InlineData("14:30:00", null, "14:30:00")]
    [InlineData("", null, null)]
    [InlineData("2026-05-15T19:30:00+02:00", "2026-05-15", "19:30:00")]
    public void DateTimeInput_DualInputs_HandlePartialValuesAndNumericOffsets(
        string initialValue,
        string? expectedDate,
        string? expectedTime
    )
    {
        var manager = new SurfaceManager();
        manager.Process(CreateSurfaceEnvelope("dt-partial"));
        manager.Process("{\"version\":\"1.0\",\"updateDataModel\":{\"surfaceId\":\"dt-partial\",\"path\":\"/\",\"value\":{\"when\":\"" + initialValue + "\"}}}");
        manager.Process("""{"version":"1.0","updateComponents":{"surfaceId":"dt-partial","components":[{"id":"root","component":"DateTimeInput","label":"Partial","enableDate":true,"enableTime":true,"value":{"@path":"/when"}}]}}""");

        IRenderedComponent<A2UiSurface> cut = this.Render<A2UiSurface>(p => p.Add(s => s.Surface, manager.GetSurface("dt-partial")));

        Assert.Equal(expectedDate, cut.Find("input[type='date']").GetAttribute("value"));
        Assert.Equal(expectedTime, cut.Find("input[type='time']").GetAttribute("value"));
    }

    [Fact]
    public async Task DateTimeInput_DualInputs_PreservesNumericTimezoneOffsetAsync()
    {
        var manager = new SurfaceManager();
        manager.Process(CreateSurfaceEnvelope("dt-offset"));
        manager.Process("""{"version":"1.0","updateDataModel":{"surfaceId":"dt-offset","path":"/","value":{"when":"2026-05-15t19:30:00+02:00"}}}""");
        manager.Process("""{"version":"1.0","updateComponents":{"surfaceId":"dt-offset","components":[{"id":"root","component":"DateTimeInput","label":"Offset","enableDate":true,"enableTime":true,"value":{"@path":"/when"}}]}}""");

        Surface surface = manager.GetSurface("dt-offset")!;
        IRenderedComponent<A2UiSurface> cut = this.Render<A2UiSurface>(p => p.Add(s => s.Surface, surface));

        await cut.Find("input[type='date']").ChangeAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "2026-09-01" });
        Assert.True(surface.DataModel.TryGetValue("/when", out System.Text.Json.JsonElement updated));
        Assert.Equal("2026-09-01T19:30:00+02:00", updated.GetString());
    }

    [Fact]
    public void AudioPlayer_WithDescription_RendersFigcaptionBeforeAudio()
    {
        var manager = new SurfaceManager();
        manager.Process(CreateSurfaceEnvelope("aud-order"));
        manager.Process("""{"version":"1.0","updateComponents":{"surfaceId":"aud-order","components":[{"id":"root","component":"AudioPlayer","url":"https://example.com/a.mp3","description":"Track description"}]}}""");

        IRenderedComponent<A2UiSurface> cut = this.Render<A2UiSurface>(p => p.Add(s => s.Surface, manager.GetSurface("aud-order")));
        IElement figure = cut.Find("figure.a2ui-audio-player");
        Assert.Equal("FIGCAPTION", figure.Children[0].TagName);
        Assert.Contains("a2ui-audio-description", figure.Children[0].ClassList);
        Assert.Equal("Track description", figure.Children[0].TextContent);
        Assert.Equal("AUDIO", figure.Children[1].TagName);
    }

    [Fact]
    public void Button_WrapsValidationVertically_AndPassesThroughCustomVariant()
    {
        var manager = new SurfaceManager();
        manager.Process(CreateSurfaceEnvelope("btn-wrap"));
        manager.Process("""{"version":"1.0","updateDataModel":{"surfaceId":"btn-wrap","path":"/","value":{"ok":{"valid":false,"severity":"error","message":"Fix form first."}}}}""");
        manager.Process(
            """
            {"version":"1.0","updateComponents":{"surfaceId":"btn-wrap","components":[
              {"id":"root","component":"Button","variant":"secondary","child":"lbl","action":{"event":{"name":"go"}},"@checks":[{"condition":{"@path":"/ok"},"message":"Fix form first."}]},
              {"id":"lbl","component":"Text","text":"Secondary"}
            ]}}
            """
        );

        IRenderedComponent<A2UiSurface> cut = this.Render<A2UiSurface>(p => p.Add(s => s.Surface, manager.GetSurface("btn-wrap")));
        IElement wrapper = cut.Find("div.a2ui-button-wrapper");
        Assert.Equal("BUTTON", wrapper.Children[0].TagName);
        Assert.Equal("secondary", wrapper.Children[0].GetAttribute("data-variant"));
        Assert.True(wrapper.Children[0].HasAttribute("disabled"));
        Assert.Equal("SPAN", wrapper.Children[1].TagName);
        Assert.Contains("a2ui-validation-error", wrapper.Children[1].ClassList);
        Assert.Equal("Fix form first.", wrapper.Children[1].TextContent);
    }

    [Fact]
    public void CheckBox_WrapsValidationVertically_WithoutUsingFieldClass()
    {
        var manager = new SurfaceManager();
        manager.Process(CreateSurfaceEnvelope("cb-wrap"));
        manager.Process("""{"version":"1.0","updateDataModel":{"surfaceId":"cb-wrap","path":"/","value":{"accepted":false,"ok":{"valid":false,"severity":"error","message":"Required."}}}}""");
        manager.Process(
            """
            {"version":"1.0","updateComponents":{"surfaceId":"cb-wrap","components":[
              {"id":"root","component":"CheckBox","label":"I agree","value":{"@path":"/accepted"},"@checks":[{"condition":{"@path":"/ok"},"message":"Required."}]}
            ]}}
            """
        );

        IRenderedComponent<A2UiSurface> cut = this.Render<A2UiSurface>(p => p.Add(s => s.Surface, manager.GetSurface("cb-wrap")));
        IElement wrapper = cut.Find("div.a2ui-checkbox-wrapper");
        Assert.DoesNotContain("a2ui-field", wrapper.ClassList);
        Assert.Equal("LABEL", wrapper.Children[0].TagName);
        Assert.Equal("SPAN", wrapper.Children[1].TagName);
        Assert.Contains("a2ui-validation-error", wrapper.Children[1].ClassList);
    }

    [Theory]
    [InlineData(null, "mediumFeature")]
    [InlineData("", "mediumFeature")]
    [InlineData("unknownVariant", "mediumFeature")]
    [InlineData("avatar", "avatar")]
    public void Image_OmittedOrUnrecognizedVariant_DefaultsToMediumFeature(string? variant, string expectedVariant)
    {
        string variantJson = variant is null ? string.Empty : $$""", "variant": "{{variant}}" """;
        var manager = new SurfaceManager();
        manager.Process(CreateSurfaceEnvelope("img-var"));
        manager.Process(
            $$$"""
            {"version":"1.0","updateComponents":{"surfaceId":"img-var","components":[
              {"id":"root","component":"Image","url":"https://example.com/pic.png","description":"Pic"{{{variantJson}}}}
            ]}}
            """
        );

        IRenderedComponent<A2UiSurface> cut = this.Render<A2UiSurface>(p => p.Add(s => s.Surface, manager.GetSurface("img-var")));
        Assert.Equal(expectedVariant, cut.Find("img.a2ui-image").GetAttribute("data-variant"));
    }

    [Fact]
    public async Task Slider_RendersHeaderWithLiveNumericOutputAsync()
    {
        var manager = new SurfaceManager();
        manager.Process(CreateSurfaceEnvelope("sl-out"));
        manager.Process("""{"version":"1.0","updateDataModel":{"surfaceId":"sl-out","path":"/","value":{"vol":35}}}""");
        manager.Process("""{"version":"1.0","updateComponents":{"surfaceId":"sl-out","components":[{"id":"root","component":"Slider","label":"Volume","min":0,"max":100,"value":{"@path":"/vol"}}]}}""");

        IRenderedComponent<A2UiSurface> cut = this.Render<A2UiSurface>(p => p.Add(s => s.Surface, manager.GetSurface("sl-out")));
        IElement header = cut.Find(".a2ui-slider-header");
        IElement output = header.QuerySelector("output.a2ui-slider-value")!;
        Assert.NotNull(output);
        Assert.Equal("35", output.TextContent.Trim());

        await cut.Find("input[type='range']").InputAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "80" });
        Assert.Equal("80", cut.Find("output.a2ui-slider-value").TextContent.Trim());

        await cut.Find("input[type='range']").InputAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "0.485840707964602" });
        Assert.Equal("0.49", cut.Find("output.a2ui-slider-value").TextContent.Trim());

        await cut.Find("input[type='range']").InputAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "0.45" });
        Assert.Equal("0.45", cut.Find("output.a2ui-slider-value").TextContent.Trim());

        await cut.Find("input[type='range']").InputAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "10.000000000000002" });
        Assert.Equal("10", cut.Find("output.a2ui-slider-value").TextContent.Trim());

        await cut.Find("input[type='range']").InputAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "-0.001" });
        Assert.Equal("0", cut.Find("output.a2ui-slider-value").TextContent.Trim());

        await cut.Find("input[type='range']").InputAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "65" });
        Assert.Equal("65", cut.Find("output.a2ui-slider-value").TextContent.Trim());

        await cut.Find("input[type='range']").InputAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "1234.5678901234" });
        Assert.Equal("1234.57", cut.Find("output.a2ui-slider-value").TextContent.Trim());
    }

    private static string CreateSurfaceEnvelope(string surfaceId) =>
        $$$"""{"version":"1.0","createSurface":{"surfaceId":"{{{surfaceId}}}","catalogId":"{{{A2UiProtocol.BasicCatalogIdV10}}}"}}""";
}
