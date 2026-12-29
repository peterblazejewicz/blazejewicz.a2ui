using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Blazejewicz.A2Ui.Avalonia.Catalog.Entries;
using Blazejewicz.A2Ui.Avalonia.Controls;
using Blazejewicz.A2Ui.Avalonia.Themes;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.TestHelpers;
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
    public void A2UiSurface_Constructor_LoadsDefaultStyles_AndAppliesCanvasAndPadding()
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
            DesignTokenTestHelper tokens = DesignTokenTestHelper.Default;
            Assert.NotEmpty(surface.Styles.OfType<A2UiDefaultStyles>());
            Assert.Empty(surface.Styles.OfType<A2UiComposerStyles>());
            Assert.Equal(Color.Parse(tokens.GetHexRgb("color.bg.canvas")), Assert.IsType<SolidColorBrush>(surface.Background).Color);
            Assert.Equal(new Thickness(tokens.GetDimensionPx("space.l")), surface.Padding);
            Assert.Equal(new CornerRadius(tokens.GetDimensionPx("radius.card")), card.CornerRadius);
            Assert.Equal(new Thickness(tokens.GetDimensionPx("control.card.padding")), card.Padding);
            Assert.Equal(new Thickness(tokens.GetDimensionPx("stroke.width-card")), card.BorderThickness);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void A2UiComposerStyles_OverridesCardButtonAndSurfaceThemeTokens(bool lightTheme)
    {
        DesignTokenTestHelper tokens = DesignTokenTestHelper.Default;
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
            Assert.Equal(new CornerRadius(tokens.GetDimensionPx("radius.card", composer: true)), card.CornerRadius);
            Assert.Equal(new Thickness(tokens.GetDimensionPx("control.card.padding", composer: true)), card.Padding);
            Assert.Equal(new Thickness(tokens.GetDimensionPx("stroke.width-card", composer: true)), card.BorderThickness);
            Assert.Equal(new CornerRadius(tokens.GetDimensionPx("radius.button", composer: true)), button.CornerRadius);
            Assert.Equal(new Thickness(tokens.GetDimensionPx("space.l", composer: true)), surface.Padding);

            var bg = Assert.IsType<SolidColorBrush>(surface.Background);
            Assert.Equal(Color.Parse(tokens.GetHexRgb("color.bg.canvas", dark: !lightTheme, composer: true)), bg.Color);
            var fg = Assert.IsType<SolidColorBrush>(surface.Foreground);
            Assert.Equal(Color.Parse(tokens.GetHexRgb("color.fg.default", dark: !lightTheme, composer: true)), fg.Color);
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
            Assert.Equal(new Thickness(DesignTokenTestHelper.Default.GetDimensionPx("space.xs", useComposerTheme)), closeButton.Padding);
            Assert.Equal(HorizontalAlignment.Center, closeButton.HorizontalContentAlignment);
            Assert.Equal(VerticalAlignment.Center, closeButton.VerticalContentAlignment);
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
            Assert.Equal(new CornerRadius(DesignTokenTestHelper.Default.GetDimensionPx("radius.card", composer: true)), card.CornerRadius);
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
            Assert.Equal(new CornerRadius(DesignTokenTestHelper.Default.GetDimensionPx("radius.card", composer: true)), card.CornerRadius);

            A2UiSurface.SetHostServices(surface, defaultSp);

            Assert.Empty(surface.Styles.OfType<A2UiComposerStyles>());
            Assert.Equal(new CornerRadius(DesignTokenTestHelper.Default.GetDimensionPx("radius.card")), card.CornerRadius);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void DefaultStyles_NestedCards_AlternateBackgroundAndBorderColors(bool lightTheme)
    {
        DesignTokenTestHelper tokens = DesignTokenTestHelper.Default;
        string expectedOuterBackground = tokens.GetHexRgb("color.bg.surface", dark: !lightTheme);
        string expectedOuterBorder = tokens.GetHexRgb("color.stroke.card", dark: !lightTheme);
        string expectedMiddleBackground = tokens.GetHexRgb("color.bg.surface-nested", dark: !lightTheme);
        string expectedMiddleBorder = tokens.GetHexRgb("color.stroke.card-nested", dark: !lightTheme);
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
    [InlineData(true)]
    [InlineData(false)]
    public void A2UiComposerStyles_NestedCards_ApplyNestedSurfaceBorderAndThickness(bool lightTheme)
    {
        DesignTokenTestHelper tokens = DesignTokenTestHelper.Default;
        string expectedMiddleBackground = tokens.GetHexRgb("color.bg.surface-nested", dark: !lightTheme, composer: true);
        string expectedMiddleBorder = tokens.GetHexRgb("color.stroke.card-nested", dark: !lightTheme, composer: true);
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
            Assert.Equal(new Thickness(tokens.GetDimensionPx("stroke.width-card", composer: true)), outer.BorderThickness);
            Assert.Equal(new Thickness(tokens.GetDimensionPx("stroke.width-card-nested", composer: true)), middle.BorderThickness);
            Assert.Equal(Color.Parse(expectedMiddleBackground), Assert.IsType<SolidColorBrush>(middle.Background).Color);
            Assert.Equal(Color.Parse(expectedMiddleBorder), Assert.IsType<SolidColorBrush>(middle.BorderBrush).Color);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void UseDefaultStyles_False_RemovesDiManagedDefaultStylesAndLeavesUnstyledControlsFunctional()
    {
        var services = new ServiceCollection();
        services.AddA2UiAvalonia(options => options.UseDefaultStyles = false);
        using ServiceProvider sp = services.BuildServiceProvider();

        var card = new Border { Classes = { "Card" } };
        var surface = new A2UiSurface { Content = card };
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
            Assert.Empty(surface.Styles.OfType<A2UiDefaultStyles>());
            Assert.Equal(new CornerRadius(0), card.CornerRadius);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void UseDefaultStyles_TogglingFalseThenTrue_ReinsertsDefaultStylesBelowComposerStyles()
    {
        var noDefaultServices = new ServiceCollection();
        noDefaultServices.AddA2UiAvalonia(options =>
        {
            options.UseDefaultStyles = false;
            options.UseComposerTheme = true;
        });
        using ServiceProvider noDefaultSp = noDefaultServices.BuildServiceProvider();

        var bothThemesServices = new ServiceCollection();
        bothThemesServices.AddA2UiAvalonia(options =>
        {
            options.UseDefaultStyles = true;
            options.UseComposerTheme = true;
        });
        using ServiceProvider bothThemesSp = bothThemesServices.BuildServiceProvider();

        var card = new Border { Classes = { "Card" } };
        var surface = new A2UiSurface { Content = card };
        A2UiSurface.SetHostServices(surface, noDefaultSp);

        var window = new Window
        {
            RequestedThemeVariant = ThemeVariant.Light,
            Content = surface,
        };
        window.Styles.Add(new FluentTheme());
        window.Show();
        try
        {
            Assert.Empty(surface.Styles.OfType<A2UiDefaultStyles>());
            Assert.Single(surface.Styles.OfType<A2UiComposerStyles>());

            A2UiSurface.SetHostServices(surface, bothThemesSp);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            A2UiDefaultStyles defaultStyle = Assert.Single(surface.Styles.OfType<A2UiDefaultStyles>());
            A2UiComposerStyles composerStyle = Assert.Single(surface.Styles.OfType<A2UiComposerStyles>());
            Assert.Equal(0, surface.Styles.IndexOf(defaultStyle));
            Assert.True(surface.Styles.IndexOf(defaultStyle) < surface.Styles.IndexOf(composerStyle));
            Assert.Equal(new CornerRadius(DesignTokenTestHelper.Default.GetDimensionPx("radius.card", composer: true)), card.CornerRadius);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void UseDefaultStyles_False_PreservesManuallyAddedDefaultStyles()
    {
        var services = new ServiceCollection();
        services.AddA2UiAvalonia(options => options.UseDefaultStyles = false);
        using ServiceProvider sp = services.BuildServiceProvider();

        var card = new Border { Classes = { "Card" } };
        var surface = new A2UiSurface { Content = card };
        var manualStyles = new A2UiDefaultStyles();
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
            Assert.Single(surface.Styles.OfType<A2UiDefaultStyles>());
            Assert.Equal(new CornerRadius(DesignTokenTestHelper.Default.GetDimensionPx("radius.card")), card.CornerRadius);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void SurfaceResources_OverridesDefaultBrandAndCardTokensWithoutLibraryEdits()
    {
        var accentButton = new Button { Content = "Submit", Classes = { "accent" } };
        var card = new Border { Classes = { "Card" }, Child = accentButton };
        var surface = new A2UiSurface { Content = card };
        surface.Resources["A2UiColorBrandBgBrush"] = new SolidColorBrush(Color.Parse("#123456"));
        surface.Resources["A2UiRadiusCard"] = new CornerRadius(12);

        var window = new Window
        {
            RequestedThemeVariant = ThemeVariant.Light,
            Content = surface,
        };
        window.Styles.Add(new FluentTheme());
        window.Show();
        try
        {
            var bg = Assert.IsType<SolidColorBrush>(accentButton.Background);
            Assert.Equal(Color.Parse("#123456"), bg.Color);
            Assert.Equal(new CornerRadius(12), card.CornerRadius);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ApplicationStyles_WithUseDefaultStylesFalse_AllowsWindowLevelResourceOverrides()
    {
        var services = new ServiceCollection();
        services.AddA2UiAvalonia(options => options.UseDefaultStyles = false);
        using ServiceProvider sp = services.BuildServiceProvider();

        var accentButton = new Button { Content = "Save", Classes = { "accent" } };
        var surface = new A2UiSurface { Content = accentButton };
        A2UiSurface.SetHostServices(surface, sp);

        var window = new Window
        {
            RequestedThemeVariant = ThemeVariant.Light,
            Content = surface,
        };
        window.Styles.Add(new FluentTheme());
        window.Styles.Add(new A2UiDefaultStyles());
        window.Resources["A2UiColorBrandBgBrush"] = new SolidColorBrush(Color.Parse("#654321"));
        window.Show();
        try
        {
            Assert.Empty(surface.Styles.OfType<A2UiDefaultStyles>());
            var bg = Assert.IsType<SolidColorBrush>(accentButton.Background);
            Assert.Equal(Color.Parse("#654321"), bg.Color);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void A2UiComposerStyles_ButtonOverrides_SetPaddingAndMediumFontWeight()
    {
        var services = new ServiceCollection();
        services.AddA2UiAvalonia(options => options.UseComposerTheme = true);
        using ServiceProvider sp = services.BuildServiceProvider();

        var button = new Button { Content = "Click" };
        var surface = new A2UiSurface { Content = button };
        A2UiSurface.SetHostServices(surface, sp);

        var window = new Window
        {
            RequestedThemeVariant = ThemeVariant.Light,
            Content = surface,
        };
        window.Styles.Add(new FluentTheme());
        window.Show();
        DesignTokenTestHelper tokens = DesignTokenTestHelper.Default;
        try
        {
            Assert.Equal(
                new Thickness(
                    tokens.GetDimensionPx("control.button.padding-x", composer: true),
                    tokens.GetDimensionPx("control.button.padding-y", composer: true)
                ),
                button.Padding
            );
            Assert.Equal((FontWeight)tokens.GetFontWeight("font.weight.button", composer: true), button.FontWeight);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DividerAndSpacingTokens_ReactToFluent2AndComposerPresets(bool useComposerTheme)
    {
        var services = new ServiceCollection();
        services.AddA2UiAvalonia(options => options.UseComposerTheme = useComposerTheme);
        using ServiceProvider sp = services.BuildServiceProvider();

        var hDivider = new Separator { Classes = { "DividerHorizontal" } };
        var vDivider = new Separator { Classes = { "DividerVertical" } };
        var column = new StackPanel { Classes = { "A2UiColumn" } };
        var listVertical = new StackPanel { Classes = { "A2UiListVertical" } };
        var validationField = new StackPanel { Classes = { "ValidationField" } };
        var closeBtn = new Button { Content = "×", Classes = { "ModalClose" } };
        var primaryBtn = new Button { Content = "Save" };
        var textBox = new TextBox();

        var host = new StackPanel
        {
            Children = { hDivider, vDivider, column, listVertical, validationField, closeBtn, primaryBtn, textBox },
        };
        var surface = new A2UiSurface { Content = host };
        A2UiSurface.SetHostServices(surface, sp);

        var window = new Window
        {
            RequestedThemeVariant = ThemeVariant.Light,
            Content = surface,
        };
        window.Styles.Add(new FluentTheme());
        window.Show();
        DesignTokenTestHelper tokens = DesignTokenTestHelper.Default;
        try
        {
            double expectedDivider = tokens.GetDimensionPx("control.divider.spacing", useComposerTheme);
            double expectedSpaceM = tokens.GetDimensionPx("space.m", useComposerTheme);
            Assert.Equal(new Thickness(0, expectedDivider), hDivider.Margin);
            Assert.Equal(new Thickness(expectedDivider, 0), vDivider.Margin);
            Assert.Equal(expectedSpaceM, column.Spacing);
            Assert.Equal(tokens.GetDimensionPx("space.s", useComposerTheme), listVertical.Spacing);
            Assert.Equal(tokens.GetDimensionPx("space.xs", useComposerTheme), validationField.Spacing);
            Assert.Equal(new Thickness(tokens.GetDimensionPx("space.xs", useComposerTheme)), closeBtn.Padding);
            Assert.Equal(30, closeBtn.MinHeight);
            Assert.Equal(new CornerRadius(tokens.GetDimensionPx("radius.control", useComposerTheme)), closeBtn.CornerRadius);
            Assert.Equal(tokens.GetDimensionPx("control.min-height", useComposerTheme), primaryBtn.MinHeight);
            Assert.Equal(tokens.GetDimensionPx("control.min-height", useComposerTheme), textBox.MinHeight);
            Assert.Equal(new Thickness(tokens.GetDimensionPx("space.l", useComposerTheme)), surface.Padding);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void DefaultStyles_WhenAddedToApplicationStyles_DoNotMutateHostControlsOutsideSurface()
    {
        var hostButton = new Button { Content = "Host" };
        var hostTextBox = new TextBox();
        var hostCheckBox = new CheckBox { Content = "Host Check" };
        var baselineWindow = new Window
        {
            RequestedThemeVariant = ThemeVariant.Light,
            Content = new StackPanel { Children = { hostButton, hostTextBox, hostCheckBox } },
        };
        baselineWindow.Styles.Add(new FluentTheme());
        baselineWindow.Show();
        Color? baselineBtnBg = (hostButton.Background as ISolidColorBrush)?.Color;
        Thickness baselineBtnPadding = hostButton.Padding;
        CornerRadius baselineBoxRadius = hostTextBox.CornerRadius;
        baselineWindow.Close();

        var isolatedHostButton = new Button { Content = "Host" };
        var isolatedHostTextBox = new TextBox();
        var surfaceButton = new Button { Content = "Surface", Classes = { "accent" } };
        var surface = new A2UiSurface { Content = surfaceButton };
        var styledWindow = new Window
        {
            RequestedThemeVariant = ThemeVariant.Light,
            Content = new StackPanel { Children = { isolatedHostButton, isolatedHostTextBox, surface } },
        };
        styledWindow.Styles.Add(new FluentTheme());
        styledWindow.Styles.Add(new A2UiDefaultStyles());
        styledWindow.Show();
        try
        {
            Assert.Equal(baselineBtnBg, (isolatedHostButton.Background as ISolidColorBrush)?.Color);
            Assert.Equal(baselineBtnPadding, isolatedHostButton.Padding);
            Assert.Equal(baselineBoxRadius, isolatedHostTextBox.CornerRadius);
            Assert.Equal(
                Color.Parse(DesignTokenTestHelper.Default.GetHexRgb("color.brand.bg")),
                Assert.IsType<SolidColorBrush>(surfaceButton.Background).Color
            );
        }
        finally
        {
            styledWindow.Close();
        }
    }

    [AvaloniaFact]
    public void WeightedGridAndSeparators_ApplyDynamicSpacingAndVisibleAxisSize()
    {
        var dm = new DataModel();
        var ctx = new MockRenderContext(dm);
        var divEntry = new DividerCatalogEntry();
        var hDiv = Assert.IsType<Separator>(divEntry.Create(new DividerComponent { Id = "hd", Axis = "horizontal" }, dm, ctx));
        var vDiv = Assert.IsType<Separator>(divEntry.Create(new DividerComponent { Id = "vd", Axis = "vertical" }, dm, ctx));
        var wRow = new Grid { Classes = { "A2UiWeightedRow" } };
        var wCol = new Grid { Classes = { "A2UiWeightedColumn" } };
        var borderlessDisabled = new Button { Content = "Off", IsEnabled = false, Classes = { "borderless" } };
        var surface = new A2UiSurface { Content = new StackPanel { Children = { hDiv, vDiv, wRow, wCol, borderlessDisabled } } };
        var window = new Window
        {
            RequestedThemeVariant = ThemeVariant.Light,
            Content = surface,
        };
        window.Styles.Add(new FluentTheme());
        window.Show();
        try
        {
            DesignTokenTestHelper tokens = DesignTokenTestHelper.Default;
            double expectedSpaceM = tokens.GetDimensionPx("space.m");
            Assert.Equal(1, hDiv.Height);
            Assert.Equal(1, vDiv.Width);
            Assert.True(double.IsNaN(vDiv.Height), $"Expected vertical divider Height to be NaN for stretch, got {vDiv.Height}.");
            Assert.True(vDiv.MinHeight >= 16, $"Expected vertical divider MinHeight >= 16, got {vDiv.MinHeight}.");
            Assert.Equal(expectedSpaceM, wRow.ColumnSpacing);
            Assert.Equal(expectedSpaceM, wCol.RowSpacing);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void CustomButtonVariantStyle_AppliesViaSurfaceResourcesAndStyleSelector()
    {
        var secondaryBtn = new Button { Content = "Secondary", Classes = { "secondary" } };
        var surface = new A2UiSurface { Content = secondaryBtn };
        surface.Resources["CustomSecondaryBg"] = new SolidColorBrush(Color.Parse("#722ED1"));
        surface.Resources["CustomSecondaryFg"] = new SolidColorBrush(Color.Parse("#FFFFFF"));
        var customStyle = new Style(x => x.OfType<A2UiSurface>().Descendant().OfType<Button>().Class("secondary"));
        customStyle.Setters.Add(new Setter(global::Avalonia.Controls.Primitives.TemplatedControl.BackgroundProperty, new DynamicResourceExtension("CustomSecondaryBg")));
        customStyle.Setters.Add(new Setter(global::Avalonia.Controls.Primitives.TemplatedControl.ForegroundProperty, new DynamicResourceExtension("CustomSecondaryFg")));
        surface.Styles.Add(customStyle);

        var window = new Window
        {
            RequestedThemeVariant = ThemeVariant.Light,
            Content = surface,
        };
        window.Styles.Add(new FluentTheme());
        window.Show();
        try
        {
            Assert.Equal(Color.Parse("#722ED1"), Assert.IsType<SolidColorBrush>(secondaryBtn.Background).Color);
            Assert.Equal(Color.Parse("#FFFFFF"), Assert.IsType<SolidColorBrush>(secondaryBtn.Foreground).Color);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData("ValidationError", "color.danger.surface", "color.danger.border", false)]
    [InlineData("ValidationError", "color.danger.surface", "color.danger.border", true)]
    [InlineData("ValidationWarning", "color.warning.surface", "color.warning.border", false)]
    [InlineData("ValidationInfo", "color.info.surface", "color.info.border", false)]
    public void ValidationCalloutBorders_ApplySurfaceBorderRadiusAndPaddingTokens(
        string styleClass,
        string surfaceTokenPath,
        string borderTokenPath,
        bool useComposerTheme
    )
    {
        DesignTokenTestHelper tokens = DesignTokenTestHelper.Default;
        var services = new ServiceCollection();
        services.AddA2UiAvalonia(options => options.UseComposerTheme = useComposerTheme);
        using ServiceProvider sp = services.BuildServiceProvider();

        var text = new TextBlock { Text = "Message", Classes = { styleClass } };
        var callout = new Border { Classes = { styleClass }, Child = text };
        var surface = new A2UiSurface { Content = callout };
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
            Assert.Equal(Color.Parse(tokens.GetHexRgb(surfaceTokenPath, composer: useComposerTheme)), Assert.IsType<SolidColorBrush>(callout.Background).Color);
            Assert.Equal(Color.Parse(tokens.GetHexRgb(borderTokenPath, composer: useComposerTheme)), Assert.IsType<SolidColorBrush>(callout.BorderBrush).Color);
            Assert.Equal(new Thickness(tokens.GetDimensionPx("stroke.width", useComposerTheme)), callout.BorderThickness);
            Assert.Equal(new CornerRadius(tokens.GetDimensionPx("radius.control", useComposerTheme)), callout.CornerRadius);
            Assert.Equal(new Thickness(tokens.GetDimensionPx("space.xs", useComposerTheme)), callout.Padding);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void AttachedSpacingTokens_WithUseDefaultStylesFalse_HonorConsumerOverrides()
    {
        var services = new ServiceCollection();
        services.AddA2UiAvalonia(options => options.UseDefaultStyles = false);
        using ServiceProvider sp = services.BuildServiceProvider();

        var divider = new Separator { Classes = { "DividerHorizontal" } };
        var callout = new Border { Classes = { "ValidationError" }, Child = new TextBlock { Text = "Err" } };
        var surface = new A2UiSurface { Content = new StackPanel { Children = { divider, callout } } };
        A2UiSurface.SetHostServices(surface, sp);

        var window = new Window
        {
            RequestedThemeVariant = ThemeVariant.Light,
            Content = surface,
        };
        window.Styles.Add(new FluentTheme());
        window.Styles.Add(new A2UiDefaultStyles());
        window.Resources["A2UiControlDividerSpacing"] = 20.0;
        window.Resources["A2UiSpaceXs"] = 9.0;
        window.Show();
        try
        {
            Assert.Equal(new Thickness(0, 20), divider.Margin);
            Assert.Equal(new Thickness(9), callout.Padding);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void A2UiSpacing_ClearsStylePriorityValue_AndCoordinatesDividerAxisSwitches()
    {
        var services = new ServiceCollection();
        services.AddA2UiAvalonia(options => options.UseComposerTheme = true);
        using ServiceProvider sp = services.BuildServiceProvider();

        var localPadded = new Border { Padding = new Thickness(7) };
        var surface = new A2UiSurface { Content = localPadded };
        A2UiSurface.SetHostServices(surface, sp);

        var entry = new DividerCatalogEntry();
        var dm = new DataModel();
        var ctx = new MockRenderContext(dm);
        var separator = Assert.IsType<Separator>(
            entry.Create(new DividerComponent { Id = "div", Axis = "horizontal" }, dm, ctx)
        );
        var dividerSurface = new A2UiSurface { Content = separator };

        var window = new Window
        {
            RequestedThemeVariant = ThemeVariant.Light,
            Content = new StackPanel { Children = { surface, dividerSurface } },
        };
        window.Styles.Add(new FluentTheme());
        window.Show();
        DesignTokenTestHelper tokens = DesignTokenTestHelper.Default;
        try
        {
            double expectedComposerSpaceL = tokens.GetDimensionPx("space.l", composer: true);
            double expectedDivider = tokens.GetDimensionPx("control.divider.spacing");
            // Composer applied style-priority padding; explicit local padding stays intact.
            Assert.Equal(new Thickness(expectedComposerSpaceL), surface.Padding);
            Assert.Equal(new Thickness(7), localPadded.Padding);

            // Clearing UniformPadding removes only the style-priority thickness, preserving local values.
            A2UiSpacing.SetUniformPadding(localPadded, 12);
            Assert.Equal(new Thickness(7), localPadded.Padding);
            A2UiSpacing.SetUniformPadding(localPadded, double.NaN);
            Assert.Equal(new Thickness(7), localPadded.Padding);

            surface.Styles.Clear();
            surface.Styles.Add(new A2UiDefaultStyles());
            A2UiSpacing.SetUniformPadding(surface, double.NaN);
            Assert.Equal(new Thickness(0), surface.Padding);

            // Axis switches coordinate VerticalMargin and HorizontalMargin without wiping the active axis.
            Assert.Equal(new Thickness(0, expectedDivider), separator.Margin);
            Assert.True(entry.Update(separator, new DividerComponent { Id = "div", Axis = "vertical" }, dm, ctx));
            Assert.Equal(new Thickness(expectedDivider, 0), separator.Margin);
            Assert.True(entry.Update(separator, new DividerComponent { Id = "div", Axis = "horizontal" }, dm, ctx));
            Assert.Equal(new Thickness(0, expectedDivider), separator.Margin);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void AdditionalStyledControls_ApplyMinHeightSpacingAndValidationTextTokens()
    {
        var cardContent = new StackPanel { Classes = { "A2UiCardContent" } };
        var surfaceStack = new StackPanel { Classes = { "A2UiSurfaceStack" } };
        var listHorizontal = new StackPanel { Classes = { "A2UiListHorizontal" } };
        var dateTimeComposite = new Grid { Classes = { "DateTimeComposite" } };
        var combo = new ComboBox();
        var autoComplete = new AutoCompleteBox();
        var datePicker = new CalendarDatePicker();
        var timePicker = new TimePicker();
        var errText = new TextBlock { Text = "Error", Classes = { "ValidationError" } };
        var warnText = new TextBlock { Text = "Warn", Classes = { "ValidationWarning" } };
        var infoText = new TextBlock { Text = "Info", Classes = { "ValidationInfo" } };

        var host = new StackPanel
        {
            Children =
            {
                cardContent, surfaceStack, listHorizontal, dateTimeComposite,
                combo, autoComplete, datePicker, timePicker, errText, warnText, infoText,
            },
        };
        var surface = new A2UiSurface { Content = host };
        var window = new Window { RequestedThemeVariant = ThemeVariant.Light, Content = surface };
        window.Styles.Add(new FluentTheme());
        window.Show();
        DesignTokenTestHelper tokens = DesignTokenTestHelper.Default;
        try
        {
            double expectedSpaceM = tokens.GetDimensionPx("space.m");
            double expectedSpaceS = tokens.GetDimensionPx("space.s");
            double expectedMinHeight = tokens.GetDimensionPx("control.min-height");
            Assert.Equal(expectedSpaceM, cardContent.Spacing);
            Assert.Equal(expectedSpaceM, surfaceStack.Spacing);
            Assert.Equal(expectedSpaceM, listHorizontal.Spacing);
            Assert.Equal(expectedSpaceS, dateTimeComposite.ColumnSpacing);
            Assert.Equal(expectedMinHeight, combo.MinHeight);
            Assert.Equal(expectedMinHeight, autoComplete.MinHeight);
            Assert.Equal(expectedMinHeight, datePicker.MinHeight);
            Assert.Equal(expectedMinHeight, timePicker.MinHeight);
            Assert.Equal(Color.Parse(tokens.GetHexRgb("color.danger.text")), Assert.IsType<SolidColorBrush>(errText.Foreground).Color);
            Assert.Equal(Color.Parse(tokens.GetHexRgb("color.warning.text")), Assert.IsType<SolidColorBrush>(warnText.Foreground).Color);
            Assert.Equal(Color.Parse(tokens.GetHexRgb("color.info.text")), Assert.IsType<SolidColorBrush>(infoText.Foreground).Color);
            Assert.Equal(tokens.GetDimensionPx("font.size.xs"), errText.FontSize);
            Assert.Equal(tokens.GetDimensionPx("font.size.xs"), warnText.FontSize);
            Assert.Equal(tokens.GetDimensionPx("font.size.xs"), infoText.FontSize);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ComboBoxAndListBoxItem_InsideSurface_ApplyDtcgInputAndAccentTokens()
    {
        var combo = new ComboBox();
        var item = new ListBoxItem { Content = "Selected item", IsSelected = true };
        var listBox = new ListBox { Items = { item } };
        var surface = new A2UiSurface { Content = new StackPanel { Children = { combo, listBox } } };
        var window = new Window { RequestedThemeVariant = ThemeVariant.Light, Content = surface };
        window.Styles.Add(new FluentTheme());
        window.Show();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        DesignTokenTestHelper tokens = DesignTokenTestHelper.Default;
        try
        {
            Assert.Equal(Color.Parse(tokens.GetHexRgb("color.bg.input")), Assert.IsType<SolidColorBrush>(combo.Background).Color);
            Assert.Equal(Color.Parse(tokens.GetHexRgb("color.fg.input")), Assert.IsType<SolidColorBrush>(combo.Foreground).Color);
            Assert.Equal(Color.Parse(tokens.GetHexRgb("color.stroke.input")), Assert.IsType<SolidColorBrush>(combo.BorderBrush).Color);
            Assert.Equal(new Thickness(tokens.GetDimensionPx("stroke.width")), combo.BorderThickness);
            Assert.Equal(new CornerRadius(tokens.GetDimensionPx("radius.input")), combo.CornerRadius);
            Assert.Equal(
                new Thickness(
                    tokens.GetDimensionPx("control.input.padding-x"),
                    tokens.GetDimensionPx("control.input.padding-y")
                ),
                combo.Padding
            );

            var presenter = item.GetVisualDescendants()
                .OfType<global::Avalonia.Controls.Presenters.ContentPresenter>()
                .FirstOrDefault(cp => cp.Name == "PART_ContentPresenter");
            Assert.NotNull(presenter);
            Assert.Equal(
                Color.Parse(tokens.GetHexRgb("color.bg.subtle")),
                Assert.IsType<SolidColorBrush>(presenter.Background).Color
            );
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ChoicePickerChip_UsesStadiumCornerRadiusCap()
    {
        var chip = new global::Avalonia.Controls.Primitives.ToggleButton { Content = "Sunset Terrace", Classes = { "chip" } };
        var surface = new A2UiSurface { Content = chip };
        var window = new Window { RequestedThemeVariant = ThemeVariant.Light, Content = surface };
        window.Styles.Add(new FluentTheme());
        window.Show();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        try
        {
            Assert.Equal(new CornerRadius(16), chip.CornerRadius);
            Assert.Equal(HorizontalAlignment.Center, chip.HorizontalContentAlignment);
            Assert.Equal(VerticalAlignment.Center, chip.VerticalContentAlignment);
            Assert.Equal(32, chip.MinHeight);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ModalCatalogEntry_OverlaysCloseButtonBesideContentInGrid()
    {
        var dm = new DataModel();
        var trigger = new Button { Content = "Open" };
        var body = new TextBlock { Text = "Modal body text" };
        var ctx = new ChildReturningRenderContext(dm, trigger, body);
        var entry = new ModalCatalogEntry();
        var modal = new ModalComponent { Id = "m_grid", Trigger = "t", Content = "c" };

        var container = Assert.IsType<Panel>(entry.Create(modal, dm, ctx));
        var popup = container.Children.OfType<global::Avalonia.Controls.Primitives.Popup>().Single();
        var card = Assert.IsType<Border>(popup.Child);
        var host = Assert.IsType<Grid>(card.Child);
        Assert.Contains("ModalContent", host.Classes);
        Assert.Equal(2, host.ColumnDefinitions.Count);
        var closeBtn = host.Children.OfType<Button>().Single(b => b.Classes.Contains("ModalClose"));
        Assert.Equal(1, Grid.GetColumn(closeBtn));
        Assert.Equal(VerticalAlignment.Top, closeBtn.VerticalAlignment);
        Assert.Equal(HorizontalAlignment.Right, closeBtn.HorizontalAlignment);
        Assert.Equal(0, Grid.GetColumn(body));
    }

    [AvaloniaFact]
    public void ChoicePickerChips_UsesWrapPanelSpacingAndZeroChipMargin()
    {
        var dm = new DataModel();
        var ctx = new MockRenderContext(dm);
        var entry = new ChoicePickerCatalogEntry();
        var comp = new ChoicePickerComponent
        {
            Id = "cp_chips_spacing",
            Variant = "mutuallyExclusive",
            DisplayStyle = "chips",
            Options =
            [
                new ChoiceOption { Label = DynamicValue.FromString("Annual"), Value = "annual" },
                new ChoiceOption { Label = DynamicValue.FromString("Monthly"), Value = "monthly" },
            ],
            Value = DynamicValue.FromString("[\"annual\"]"),
        };

        var panel = Assert.IsType<WrapPanel>(entry.Create(comp, dm, ctx));
        Assert.Contains("ChoiceChips", panel.Classes);
        Assert.Equal(6, panel.ItemSpacing);
        Assert.Equal(6, panel.LineSpacing);
        Assert.All(
            panel.Children.OfType<global::Avalonia.Controls.Primitives.ToggleButton>(),
            chip => Assert.Equal(new Thickness(0), chip.Margin)
        );
    }

    [AvaloniaFact]
    public void TimePicker_InsideSurface_CentersDisplayTextBlocksWithZeroPadding()
    {
        var timePicker = new TimePicker { ClockIdentifier = "24HourClock", SelectedTime = new TimeSpan(19, 0, 0) };
        var surface = new A2UiSurface { Content = timePicker };
        var window = new Window { RequestedThemeVariant = ThemeVariant.Light, Content = surface };
        window.Styles.Add(new FluentTheme());
        window.Show();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        try
        {
            TextBlock hourText = timePicker.GetVisualDescendants().OfType<TextBlock>().Single(tb => tb.Name == "PART_HourTextBlock");
            TextBlock minuteText = timePicker.GetVisualDescendants().OfType<TextBlock>().Single(tb => tb.Name == "PART_MinuteTextBlock");
            Assert.Equal(VerticalAlignment.Center, hourText.VerticalAlignment);
            Assert.Equal(new Thickness(0), hourText.Padding);
            Assert.Equal(VerticalAlignment.Center, minuteText.VerticalAlignment);
            Assert.Equal(new Thickness(0), minuteText.Padding);
        }
        finally
        {
            window.Close();
        }
    }
}
