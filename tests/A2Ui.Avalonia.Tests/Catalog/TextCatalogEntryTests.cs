using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Blazejewicz.A2Ui.Avalonia.Catalog;
using Blazejewicz.A2Ui.Avalonia.Catalog.Entries;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Core.Versioning;
using Xunit;

namespace Blazejewicz.A2Ui.Avalonia.Tests.Catalog;

public sealed class TextCatalogEntryTests
{
    [AvaloniaFact]
    public void TextCatalogEntry_Create_WithLiteralText_SetsTextBlockText()
    {
        // Arrange
        var entry = new TextCatalogEntry();
        var dm = new DataModel();
        var ctx = new MockRenderContext(dm);
        var component = new TextComponent { Id = "t1", Text = DynamicValue.FromString("Hello World") };

        // Act
        var control = entry.Create(component, dm, ctx);

        // Assert
        Assert.IsType<TextBlock>(control);
        Assert.Equal("Hello World", ((TextBlock)control).Text);
    }

    [AvaloniaFact]
    public void TextCatalogEntry_Create_WithH1Variant_HasHeading1Class()
    {
        // Arrange
        var entry = new TextCatalogEntry();
        var dm = new DataModel();
        var ctx = new MockRenderContext(dm);
        var component = new TextComponent
        {
            Id = "h1",
            Text = DynamicValue.FromString("Title"),
            Variant = "h1",
        };

        // Act
        var control = entry.Create(component, dm, ctx);

        // Assert
        Assert.Contains("Heading1", control.Classes);
    }

    [AvaloniaFact]
    public void TextCatalogEntry_Update_ChangesTextInPlace()
    {
        // Arrange
        var entry = new TextCatalogEntry();
        var dm = new DataModel();
        var ctx = new MockRenderContext(dm);
        var comp1 = new TextComponent { Id = "t1", Text = DynamicValue.FromString("Before") };
        var comp2 = new TextComponent { Id = "t1", Text = DynamicValue.FromString("After") };

        var control = entry.Create(comp1, dm, ctx);

        // Act
        bool updated = entry.Update(control, comp2, dm, ctx);

        // Assert
        Assert.True(updated);
        Assert.Equal("After", ((TextBlock)control).Text);
    }

    private static (SurfaceManager Manager, Surface Surface) CreateSurface(
        string surfaceId,
        string catalogId,
        A2UiProtocolVersion version
    )
    {
        var manager = new SurfaceManager(
            options: new SurfaceManagerOptions { ErrorHandlingMode = A2UiErrorHandlingMode.Lenient }
        );
        manager.Process(
            new A2UiOperation.CreateSurface
            {
                SurfaceId = surfaceId,
                CatalogId = catalogId,
                Version = version,
            }
        );
        return (manager, manager.GetSurface(surfaceId)!);
    }

    [AvaloniaTheory]
    [InlineData(A2UiProtocol.Version09, "h1", "Heading1")]
    [InlineData(A2UiProtocol.Version09, "h2", "Heading2")]
    [InlineData(A2UiProtocol.Version09, "h3", "Heading3")]
    [InlineData(A2UiProtocol.Version09, "h4", "Heading4")]
    [InlineData(A2UiProtocol.Version09, "h5", "Heading5")]
    [InlineData(A2UiProtocol.Version091, "h1", "Heading1")]
    [InlineData(A2UiProtocol.Version091, "h2", "Heading2")]
    [InlineData(A2UiProtocol.Version091, "h3", "Heading3")]
    [InlineData(A2UiProtocol.Version091, "h4", "Heading4")]
    [InlineData(A2UiProtocol.Version091, "h5", "Heading5")]
    public void TextCatalogEntry_V09AndV091_RendersHeadingVariants(
        string protocolVersion,
        string variant,
        string expectedClass
    )
    {
        string catalogId = protocolVersion == A2UiProtocol.Version09
            ? A2UiProtocol.BasicCatalogIdV09
            : A2UiProtocol.BasicCatalogIdV091;
        var renderer = new A2UiRenderer(CatalogRegistry.CreateDefault());
        var (manager, surface) = CreateSurface(
            "s_text_v09",
            catalogId,
            A2UiProtocolVersionExtensions.Parse(protocolVersion)
        );
        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = surface.SurfaceId,
                Components =
                [
                    new TextComponent
                    {
                        Id = "root",
                        Text = DynamicValue.FromString("Title"),
                        Variant = variant,
                    },
                ],
            }
        );

        var control = renderer.Render(surface);

        Assert.IsType<TextBlock>(control);
        Assert.Equal(expectedClass, Assert.Single(control.Classes));
    }

    [AvaloniaTheory]
    [InlineData("h1")]
    [InlineData("h2")]
    [InlineData("h3")]
    [InlineData("h4")]
    [InlineData("h5")]
    public void TextCatalogEntry_V10_RendersHeadingVariantsAsBodyOnCreateAndUpdate(string variant)
    {
        var renderer = new A2UiRenderer(CatalogRegistry.CreateDefault());
        var (manager, surface) = CreateSurface(
            "s_text_v10",
            A2UiProtocol.BasicCatalogIdV10,
            A2UiProtocolVersion.V10
        );
        var initial = new TextComponent
        {
            Id = "root",
            Text = DynamicValue.FromString("Title"),
            Variant = variant,
        };
        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = surface.SurfaceId,
                Components = [initial],
            }
        );

        var control = renderer.Render(surface);
        Assert.IsType<TextBlock>(control);
        Assert.Equal("Body", Assert.Single(control.Classes));

        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = surface.SurfaceId,
                Components = [initial with { Text = DynamicValue.FromString("Updated") }],
            }
        );
        var updated = renderer.Render(surface);
        Assert.Same(control, updated);
        Assert.Equal("Updated", ((TextBlock)updated).Text);
        Assert.Equal("Body", Assert.Single(updated.Classes));
    }

    [AvaloniaFact]
    public void TextCatalogEntry_V10_PreservesCaptionVariant()
    {
        var renderer = new A2UiRenderer(CatalogRegistry.CreateDefault());
        var (manager, surface) = CreateSurface(
            "s_text_v10_caption",
            A2UiProtocol.BasicCatalogIdV10,
            A2UiProtocolVersion.V10
        );
        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = surface.SurfaceId,
                Components =
                [
                    new TextComponent
                    {
                        Id = "root",
                        Text = DynamicValue.FromString("Note"),
                        Variant = "caption",
                    },
                ],
            }
        );

        var control = renderer.Render(surface);

        Assert.IsType<TextBlock>(control);
        Assert.Equal("Caption", Assert.Single(control.Classes));
    }
}
