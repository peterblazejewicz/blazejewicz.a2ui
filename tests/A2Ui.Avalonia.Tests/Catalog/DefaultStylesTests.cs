using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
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
            Assert.Equal(new CornerRadius(24), card.CornerRadius);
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
            Assert.Equal(new CornerRadius(8), card.CornerRadius);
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
        try
        {
            Assert.Equal(new Thickness(18, 10), button.Padding);
            Assert.Equal(FontWeight.Medium, button.FontWeight);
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
        try
        {
            double expectedDivider = useComposerTheme ? 0 : 12;
            double expectedSpaceM = useComposerTheme ? 16 : 12;
            Assert.Equal(new Thickness(0, expectedDivider), hDivider.Margin);
            Assert.Equal(new Thickness(expectedDivider, 0), vDivider.Margin);
            Assert.Equal(expectedSpaceM, column.Spacing);
            Assert.Equal(8, listVertical.Spacing);
            Assert.Equal(4, validationField.Spacing);
            Assert.Equal(new Thickness(4), closeBtn.Padding);
            Assert.Equal(30, closeBtn.MinHeight);
            Assert.Equal(new CornerRadius(useComposerTheme ? 10 : 4), closeBtn.CornerRadius);
            Assert.Equal(32, primaryBtn.MinHeight);
            Assert.Equal(32, textBox.MinHeight);
            Assert.Equal(new Thickness(useComposerTheme ? 16 : 0), surface.Padding);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData("ValidationError", "#FDF3F4", "#C50F1F", false)]
    [InlineData("ValidationError", "#FDF3F4", "#D32F2F", true)]
    [InlineData("ValidationWarning", "#FFF9F0", "#9A5B00", false)]
    [InlineData("ValidationInfo", "#EFF6FC", "#0F6CBD", false)]
    public void ValidationCalloutBorders_ApplySurfaceBorderRadiusAndPaddingTokens(
        string styleClass,
        string expectedSurfaceHex,
        string expectedBorderHex,
        bool useComposerTheme
    )
    {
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
            Assert.Equal(Color.Parse(expectedSurfaceHex), Assert.IsType<SolidColorBrush>(callout.Background).Color);
            Assert.Equal(Color.Parse(expectedBorderHex), Assert.IsType<SolidColorBrush>(callout.BorderBrush).Color);
            Assert.Equal(new Thickness(1), callout.BorderThickness);
            Assert.Equal(new CornerRadius(useComposerTheme ? 10 : 4), callout.CornerRadius);
            Assert.Equal(new Thickness(4), callout.Padding);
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
        try
        {
            // Composer applied style-priority padding; explicit local padding stays intact.
            Assert.Equal(new Thickness(16), surface.Padding);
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
            Assert.Equal(new Thickness(0, 12), separator.Margin);
            Assert.True(entry.Update(separator, new DividerComponent { Id = "div", Axis = "vertical" }, dm, ctx));
            Assert.Equal(new Thickness(12, 0), separator.Margin);
            Assert.True(entry.Update(separator, new DividerComponent { Id = "div", Axis = "horizontal" }, dm, ctx));
            Assert.Equal(new Thickness(0, 12), separator.Margin);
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
        var modalContent = new StackPanel { Classes = { "ModalContent" } };
        var dateTimeComposite = new StackPanel { Classes = { "DateTimeComposite" } };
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
                cardContent, surfaceStack, listHorizontal, modalContent, dateTimeComposite,
                combo, autoComplete, datePicker, timePicker, errText, warnText, infoText,
            },
        };
        var surface = new A2UiSurface { Content = host };
        var window = new Window { RequestedThemeVariant = ThemeVariant.Light, Content = surface };
        window.Styles.Add(new FluentTheme());
        window.Show();
        try
        {
            Assert.Equal(12, cardContent.Spacing);
            Assert.Equal(12, surfaceStack.Spacing);
            Assert.Equal(12, listHorizontal.Spacing);
            Assert.Equal(8, modalContent.Spacing);
            Assert.Equal(8, dateTimeComposite.Spacing);
            Assert.Equal(32, combo.MinHeight);
            Assert.Equal(32, autoComplete.MinHeight);
            Assert.Equal(32, datePicker.MinHeight);
            Assert.Equal(32, timePicker.MinHeight);
            Assert.Equal(Color.Parse(DesignTokenTestHelper.Default.GetHexRgb("color.danger.text")), Assert.IsType<SolidColorBrush>(errText.Foreground).Color);
            Assert.Equal(Color.Parse(DesignTokenTestHelper.Default.GetHexRgb("color.warning.text")), Assert.IsType<SolidColorBrush>(warnText.Foreground).Color);
            Assert.Equal(Color.Parse(DesignTokenTestHelper.Default.GetHexRgb("color.info.text")), Assert.IsType<SolidColorBrush>(infoText.Foreground).Color);
            Assert.Equal(DesignTokenTestHelper.Default.GetDimensionPx("font.size.xs"), errText.FontSize);
            Assert.Equal(DesignTokenTestHelper.Default.GetDimensionPx("font.size.xs"), warnText.FontSize);
            Assert.Equal(DesignTokenTestHelper.Default.GetDimensionPx("font.size.xs"), infoText.FontSize);
        }
        finally
        {
            window.Close();
        }
    }
}
