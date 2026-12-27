using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Blazejewicz.A2Ui.Avalonia.Catalog.Entries;
using Blazejewicz.A2Ui.Avalonia.Controls;
using Blazejewicz.A2Ui.Avalonia.Themes;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Surfaces;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Blazejewicz.A2Ui.Avalonia.Tests.Catalog;

public sealed class DefaultStylesTests
{
    [AvaloniaFact]
    public void TextCatalogEntry_Heading1_HasCorrectClass()
    {
        var entry = new TextCatalogEntry();
        var dm = new DataModel();
        var ctx = new MockRenderContext(dm);
        var component = new TextComponent
        {
            Id = "h1",
            Text = DynamicValue.FromString("Title"),
            Variant = "h1",
        };

        var control = entry.Create(component, dm, ctx);

        Assert.IsType<TextBlock>(control);
        Assert.Contains("Heading1", control.Classes);
    }

    [AvaloniaFact]
    public void TextCatalogEntry_Caption_HasCorrectClass()
    {
        var entry = new TextCatalogEntry();
        var dm = new DataModel();
        var ctx = new MockRenderContext(dm);
        var component = new TextComponent
        {
            Id = "cap",
            Text = DynamicValue.FromString("Small"),
            Variant = "caption",
        };

        var control = entry.Create(component, dm, ctx);

        Assert.IsType<TextBlock>(control);
        Assert.Contains("Caption", control.Classes);
    }

    [AvaloniaFact]
    public void TextCatalogEntry_DefaultVariant_HasBodyClass()
    {
        var entry = new TextCatalogEntry();
        var dm = new DataModel();
        var ctx = new MockRenderContext(dm);
        var component = new TextComponent { Id = "t1", Text = DynamicValue.FromString("Body text") };

        var control = entry.Create(component, dm, ctx);

        Assert.IsType<TextBlock>(control);
        Assert.Contains("Body", control.Classes);
    }

    [AvaloniaFact]
    public void A2UiSurface_Constructor_LoadsDefaultStyles_AndLeavesBackgroundTransparent()
    {
        var card = new Border { Classes = { "Card" } };
        var surface = new A2UiSurface { Content = card };
        var window = new Window
        {
            RequestedThemeVariant = ThemeVariant.Light,
            Content = surface,
        };
        window.Styles.Add(new FluentTheme());
        window.Show();
        try
        {
            Assert.NotEmpty(surface.Styles.OfType<A2UiDefaultStyles>());
            Assert.Empty(surface.Styles.OfType<A2UiComposerStyles>());
            Assert.Null(surface.Background);
            Assert.Equal(new CornerRadius(8), card.CornerRadius);
            Assert.Equal(new Thickness(16), card.Padding);
            Assert.Equal(new Thickness(1), card.BorderThickness);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData(true, "#FFFFFF")]
    [InlineData(false, "#1C1E22")]
    public void A2UiComposerStyles_OverridesCardButtonAndSurfaceThemeTokens(bool lightTheme, string expectedBackground)
    {
        var services = new ServiceCollection();
        services.AddA2UiAvalonia(options => options.UseComposerTheme = true);
        using ServiceProvider sp = services.BuildServiceProvider();

        var card = new Border { Classes = { "Card" } };
        var button = new Button { Content = "Click" };
        var stack = new StackPanel { Children = { card, button } };
        var surface = new A2UiSurface { Content = stack };
        A2UiSurface.SetHostServices(surface, sp);

        var window = new Window
        {
            RequestedThemeVariant = lightTheme ? ThemeVariant.Light : ThemeVariant.Dark,
            Content = surface,
        };
        window.Styles.Add(new FluentTheme());
        window.Show();
        try
        {
            Assert.Single(surface.Styles.OfType<A2UiComposerStyles>());
            Assert.Equal(new CornerRadius(24), card.CornerRadius);
            Assert.Equal(new Thickness(24), card.Padding);
            Assert.Equal(new Thickness(0), card.BorderThickness);
            Assert.Equal(new CornerRadius(24), button.CornerRadius);
            Assert.Equal(new Thickness(16), surface.Padding);

            var bg = Assert.IsType<SolidColorBrush>(surface.Background);
            Assert.Equal(Color.Parse(expectedBackground), bg.Color);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ModalCloseButton_PreservesTransparentBackgroundAndZeroBorder(bool useComposerTheme)
    {
        var services = new ServiceCollection();
        services.AddA2UiAvalonia(options => options.UseComposerTheme = useComposerTheme);
        using ServiceProvider sp = services.BuildServiceProvider();

        var closeButton = new Button { Content = "×", Classes = { "ModalClose" } };
        var surface = new A2UiSurface { Content = closeButton };
        A2UiSurface.SetHostServices(surface, sp);

        var window = new Window
        {
            RequestedThemeVariant = ThemeVariant.Light,
            Content = surface,
        };
        window.Styles.Add(new FluentTheme());
        window.Show();
        try
        {
            Assert.Equal(Brushes.Transparent, closeButton.Background);
            Assert.Equal(new Thickness(0), closeButton.BorderThickness);
            Assert.Equal(new Thickness(4), closeButton.Padding);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ApplyHostServices_DefaultOptions_PreservesManuallyAddedComposerStyles()
    {
        var services = new ServiceCollection();
        services.AddA2UiAvalonia();
        using ServiceProvider sp = services.BuildServiceProvider();

        var card = new Border { Classes = { "Card" } };
        var surface = new A2UiSurface { Content = card };
        var manualStyles = new A2UiComposerStyles();
        surface.Styles.Add(manualStyles);
        A2UiSurface.SetHostServices(surface, sp);

        var window = new Window
        {
            RequestedThemeVariant = ThemeVariant.Light,
            Content = surface,
        };
        window.Styles.Add(new FluentTheme());
        window.Show();
        try
        {
            Assert.Contains(manualStyles, surface.Styles);
            Assert.Equal(new CornerRadius(24), card.CornerRadius);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ApplyHostServices_TogglingComposerThemeOff_RemovesDiManagedComposerStyles()
    {
        var composerServices = new ServiceCollection();
        composerServices.AddA2UiAvalonia(options => options.UseComposerTheme = true);
        using ServiceProvider composerSp = composerServices.BuildServiceProvider();

        var defaultServices = new ServiceCollection();
        defaultServices.AddA2UiAvalonia(options => options.UseComposerTheme = false);
        using ServiceProvider defaultSp = defaultServices.BuildServiceProvider();

        var card = new Border { Classes = { "Card" } };
        var surface = new A2UiSurface { Content = card };
        A2UiSurface.SetHostServices(surface, composerSp);

        var window = new Window
        {
            RequestedThemeVariant = ThemeVariant.Light,
            Content = surface,
        };
        window.Styles.Add(new FluentTheme());
        window.Show();
        try
        {
            Assert.Single(surface.Styles.OfType<A2UiComposerStyles>());
            Assert.Equal(new CornerRadius(24), card.CornerRadius);

            A2UiSurface.SetHostServices(surface, defaultSp);

            Assert.Empty(surface.Styles.OfType<A2UiComposerStyles>());
            Assert.Equal(new CornerRadius(8), card.CornerRadius);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData(true, "#FFFFFF", "#E0E0E0", "#F0F0F0", "#C7C7C7")]
    [InlineData(false, "#292929", "#474747", "#333333", "#5C5C5C")]
    public void DefaultStyles_NestedCards_AlternateBackgroundAndBorderColors(
        bool lightTheme,
        string expectedOuterBackground,
        string expectedOuterBorder,
        string expectedMiddleBackground,
        string expectedMiddleBorder
    )
    {
        var inner = new Border { Classes = { "Card" } };
        var middle = new Border { Classes = { "Card" }, Child = inner };
        var outer = new Border { Classes = { "Card" }, Child = middle };
        var surface = new A2UiSurface { Content = outer };

        var window = new Window
        {
            RequestedThemeVariant = lightTheme ? ThemeVariant.Light : ThemeVariant.Dark,
            Content = surface,
        };
        window.Styles.Add(new FluentTheme());
        window.Show();
        try
        {
            Assert.Equal(Color.Parse(expectedOuterBackground), Assert.IsType<SolidColorBrush>(outer.Background).Color);
            Assert.Equal(Color.Parse(expectedOuterBorder), Assert.IsType<SolidColorBrush>(outer.BorderBrush).Color);
            Assert.Equal(Color.Parse(expectedMiddleBackground), Assert.IsType<SolidColorBrush>(middle.Background).Color);
            Assert.Equal(Color.Parse(expectedMiddleBorder), Assert.IsType<SolidColorBrush>(middle.BorderBrush).Color);
            Assert.Equal(Color.Parse(expectedOuterBackground), Assert.IsType<SolidColorBrush>(inner.Background).Color);
            Assert.Equal(Color.Parse(expectedOuterBorder), Assert.IsType<SolidColorBrush>(inner.BorderBrush).Color);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData(true, "#F6F7F9", "#E4E4E7")]
    [InlineData(false, "#25282E", "#35383F")]
    public void A2UiComposerStyles_NestedCards_ApplyNestedSurfaceBorderAndThickness(
        bool lightTheme,
        string expectedMiddleBackground,
        string expectedMiddleBorder
    )
    {
        var services = new ServiceCollection();
        services.AddA2UiAvalonia(options => options.UseComposerTheme = true);
        using ServiceProvider sp = services.BuildServiceProvider();

        var middle = new Border { Classes = { "Card" } };
        var outer = new Border { Classes = { "Card" }, Child = middle };
        var surface = new A2UiSurface { Content = outer };
        A2UiSurface.SetHostServices(surface, sp);

        var window = new Window
        {
            RequestedThemeVariant = lightTheme ? ThemeVariant.Light : ThemeVariant.Dark,
            Content = surface,
        };
        window.Styles.Add(new FluentTheme());
        window.Show();
        try
        {
            Assert.Equal(new Thickness(0), outer.BorderThickness);
            Assert.Equal(new Thickness(1), middle.BorderThickness);
            Assert.Equal(Color.Parse(expectedMiddleBackground), Assert.IsType<SolidColorBrush>(middle.Background).Color);
            Assert.Equal(Color.Parse(expectedMiddleBorder), Assert.IsType<SolidColorBrush>(middle.BorderBrush).Color);
        }
        finally
        {
            window.Close();
        }
    }
}
