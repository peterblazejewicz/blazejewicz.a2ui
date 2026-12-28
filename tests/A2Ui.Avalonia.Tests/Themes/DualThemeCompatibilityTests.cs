using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Themes.Fluent2;
using Avalonia.Threading;
using Blazejewicz.A2Ui.Avalonia.Controls;
using Blazejewicz.A2Ui.Avalonia.Tests.Integration;
using Blazejewicz.A2Ui.Avalonia.Themes;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.TestHelpers;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Blazejewicz.A2Ui.Avalonia.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class DualThemeCollection
{
    public const string Name = "DualTheme";
}

/// <summary>
/// Verifies all 18 Basic Catalog v1 controls, nested cards, button variants, ChoicePicker chips,
/// lazy v1.0 modal opening/closing, consumer overrides, and opt-out/Composer options under both
/// FluentTheme and Fluent2Theme in Light and Dark variants.
/// </summary>
[Collection(DualThemeCollection.Name)]
public sealed class DualThemeCompatibilityTests
{
    private const string All18ComponentsPayload = """
        {
          "version": "1.0",
          "updateComponents": {
            "surfaceId": "dual-theme-all18",
            "components": [
              { "id": "root", "component": "Column", "children": ["cardOuter", "row1", "list1", "tabs1", "modal1", "div1", "tf1", "cb1", "cp1", "cpChips", "dt1", "sl1", "btnRow"] },
              { "id": "cardOuter", "component": "Card", "child": "cardMiddle" },
              { "id": "cardMiddle", "component": "Card", "child": "cardInner" },
              { "id": "cardInner", "component": "Card", "child": "cardText" },
              { "id": "cardText", "component": "Text", "text": "Nested card content" },
              { "id": "row1", "component": "Row", "children": ["icon1", "img1", "vid1", "aud1"] },
              { "id": "icon1", "component": "Icon", "name": "star" },
              { "id": "img1", "component": "Image", "url": "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=", "description": "1px" },
              { "id": "vid1", "component": "Video", "url": "https://example.com/v.mp4" },
              { "id": "aud1", "component": "AudioPlayer", "url": "https://example.com/a.mp3" },
              { "id": "list1", "component": "List", "children": ["li1"] },
              { "id": "li1", "component": "Text", "text": "List item" },
              { "id": "tabs1", "component": "Tabs", "tabs": [
                { "title": "First", "child": "tabBody1" },
                { "title": "Second", "child": "tabBody2" }
              ] },
              { "id": "tabBody1", "component": "Text", "text": "Tab one body" },
              { "id": "tabBody2", "component": "Text", "text": "Tab two body" },
              { "id": "modal1", "component": "Modal", "trigger": "modalTrigger", "content": "modalContent" },
              { "id": "modalTrigger", "component": "Button", "child": "modalTrigLabel", "action": { "event": { "name": "open" } } },
              { "id": "modalTrigLabel", "component": "Text", "text": "Open Modal" },
              { "id": "modalContent", "component": "Text", "text": "Modal body" },
              { "id": "div1", "component": "Divider" },
              { "id": "tf1", "component": "TextField", "label": "Name", "value": { "@path": "/name" } },
              { "id": "cb1", "component": "CheckBox", "label": "Agree", "value": { "@path": "/checked" } },
              { "id": "cp1", "component": "ChoicePicker", "label": "Pick", "options": [{ "label": "A", "value": "a" }], "value": { "@path": "/choice" } },
              { "id": "cpChips", "component": "ChoicePicker", "label": "Tags", "variant": "multipleSelection", "displayStyle": "chips", "options": [{ "label": "One", "value": "one" }, { "label": "Two", "value": "two" }], "value": { "@path": "/tags" } },
              { "id": "dt1", "component": "DateTimeInput", "label": "Date", "value": { "@path": "/date" } },
              { "id": "sl1", "component": "Slider", "label": "Volume", "min": 0, "max": 100, "value": { "@path": "/slider" } },
              { "id": "btnRow", "component": "Row", "children": ["btnDefault", "btnPrimary", "btnBorderless", "btnDanger"] },
              { "id": "btnDefault", "component": "Button", "child": "lblDefault", "action": { "event": { "name": "d" } } },
              { "id": "lblDefault", "component": "Text", "text": "Default" },
              { "id": "btnPrimary", "component": "Button", "variant": "primary", "child": "lblPrimary", "action": { "event": { "name": "p" } } },
              { "id": "lblPrimary", "component": "Text", "text": "Primary" },
              { "id": "btnBorderless", "component": "Button", "variant": "borderless", "child": "lblBorderless", "action": { "event": { "name": "b" } } },
              { "id": "lblBorderless", "component": "Text", "text": "Borderless" },
              { "id": "btnDanger", "component": "Button", "variant": "danger", "child": "lblDanger", "action": { "event": { "name": "x" } } },
              { "id": "lblDanger", "component": "Text", "text": "Danger" }
            ]
          }
        }
        """;

    [AvaloniaTheory]
    [InlineData(false, true)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(true, false)]
    public void All18BasicCatalogControls_RenderCleanly_UnderFluentAndFluent2Themes(
        bool useFluent2,
        bool lightTheme
    )
    {
        RunWithHostTheme(useFluent2, lightTheme, app =>
        {
            Assert.Equal(useFluent2, app.Styles.OfType<Fluent2Theme>().Any());
            Assert.Equal(!useFluent2, app.Styles.OfType<FluentTheme>().Any());

            var manager = new SurfaceManager();
            manager.Process(
                $$"""
                {
                  "version": "1.0",
                  "createSurface": {
                    "surfaceId": "dual-theme-all18",
                    "catalogId": "{{A2UiProtocol.BasicCatalogIdV10}}"
                  }
                }
                """
            );
            manager.Process(
                """
                {
                  "version": "1.0",
                  "updateDataModel": {
                    "surfaceId": "dual-theme-all18",
                    "path": "/",
                    "value": { "name": "Ada", "checked": true, "choice": ["a"], "tags": ["one"], "date": "2026-12-27", "slider": 50 }
                  }
                }
                """
            );
            manager.Process(All18ComponentsPayload);

            using var surface = new A2UiSurface { Surface = manager.GetSurface("dual-theme-all18") };
            var window = new Window
            {
                Width = 1024,
                Height = 900,
                RequestedThemeVariant = lightTheme ? ThemeVariant.Light : ThemeVariant.Dark,
                Content = surface,
            };
            window.Show();
            try
            {
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();

                Assert.NotNull(surface.Content);
                var root = (Control)surface.Content;

                // Nested Card hierarchy (3 levels deep) retains distinct surface and border colors.
                List<Border> cards = [.. GalleryTestHelper.FindAll<Border>(root).Where(b => b.Classes.Contains("Card"))];
                Assert.Equal(3, cards.Count);

                DesignTokenTestHelper tokens = DesignTokenTestHelper.Default;
                Color expectedOuterBg = Color.Parse(tokens.GetHexRgb("color.bg.surface", dark: !lightTheme));
                Color expectedOuterBorder = Color.Parse(tokens.GetHexRgb("color.stroke.card", dark: !lightTheme));
                Color expectedMiddleBg = Color.Parse(tokens.GetHexRgb("color.bg.surface-nested", dark: !lightTheme));
                Color expectedMiddleBorder = Color.Parse(tokens.GetHexRgb("color.stroke.card-nested", dark: !lightTheme));

                Assert.Equal(expectedOuterBg, Assert.IsType<SolidColorBrush>(cards[0].Background).Color);
                Assert.Equal(expectedOuterBorder, Assert.IsType<SolidColorBrush>(cards[0].BorderBrush).Color);
                Assert.Equal(expectedMiddleBg, Assert.IsType<SolidColorBrush>(cards[1].Background).Color);
                Assert.Equal(expectedMiddleBorder, Assert.IsType<SolidColorBrush>(cards[1].BorderBrush).Color);
                Assert.Equal(expectedOuterBg, Assert.IsType<SolidColorBrush>(cards[2].Background).Color);
                Assert.Equal(expectedOuterBorder, Assert.IsType<SolidColorBrush>(cards[2].BorderBrush).Color);

                // Display and media controls: Icon, Image, Video, AudioPlayer, List, Divider.
                PathIcon icon = Assert.Single(GalleryTestHelper.FindAll<PathIcon>(root));
                Assert.NotNull(icon.Data);
                Assert.NotNull(icon.Foreground);

                Assert.Single(GalleryTestHelper.FindAll<Image>(root));

                List<TextBlock> captions = [.. GalleryTestHelper.FindAll<TextBlock>(root).Where(tb => tb.Classes.Contains("Caption"))];
                Assert.Contains(captions, tb => tb.Text?.Contains("v.mp4", StringComparison.Ordinal) == true && tb.Foreground is not null);
                Assert.Contains(captions, tb => tb.Text?.Contains("AudioPlayer", StringComparison.Ordinal) == true && tb.Foreground is not null);

                Assert.Contains(GalleryTestHelper.FindAll<TextBlock>(root), tb => tb.Text == "List item" && tb.Foreground is not null);

                Separator divider = Assert.Single(GalleryTestHelper.FindAll<Separator>(root));
                Assert.NotNull(divider.Background);

                // Tabs: switching tabs renders the second tab body and resolves TabItem brushes.
                TabControl tabs = Assert.Single(GalleryTestHelper.FindAll<TabControl>(root));
                Assert.Equal(2, tabs.Items.Count);
                tabs.SelectedIndex = 1;
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                TabItem? selectedTab = tabs.Items[1] as TabItem;
                Assert.NotNull(selectedTab);
                Assert.NotNull(selectedTab.Foreground);
                Assert.Same(selectedTab, tabs.SelectedItem);
                var tabContentControl = Assert.IsAssignableFrom<Control>(tabs.SelectedContent);
                Assert.Contains(GalleryTestHelper.FindAll<TextBlock>(tabContentControl), tb => GalleryTestHelper.GetText(tb) == "Tab two body");

                // Input controls: TextField, CheckBox, ChoicePicker (ComboBox + chips), DateTimeInput, Slider.
                TextBox textBox = Assert.Single(GalleryTestHelper.FindAll<TextBox>(root));
                Assert.Equal("Ada", textBox.Text);
                Assert.NotNull(textBox.Background);
                Assert.NotNull(textBox.Foreground);
                Assert.NotNull(textBox.BorderBrush);

                CheckBox checkBox = Assert.Single(GalleryTestHelper.FindAll<CheckBox>(root));
                Assert.True(checkBox.IsChecked);
                Assert.NotNull(checkBox.Foreground);

                ComboBox comboBox = Assert.Single(GalleryTestHelper.FindAll<ComboBox>(root));
                Assert.Single(comboBox.Items);
                Assert.NotNull(comboBox.Background);
                Assert.NotNull(comboBox.Foreground);
                Assert.NotNull(comboBox.BorderBrush);

                List<ToggleButton> chips = [.. GalleryTestHelper.FindAll<ToggleButton>(root).Where(tb => tb.Classes.Contains("chip"))];
                Assert.Equal(2, chips.Count);
                Assert.True(chips[0].IsChecked);
                Assert.NotNull(chips[0].Background);
                Assert.NotNull(chips[0].Foreground);

                CalendarDatePicker datePicker = Assert.Single(GalleryTestHelper.FindAll<CalendarDatePicker>(root));
                Assert.NotNull(datePicker.Background);
                Assert.NotNull(datePicker.Foreground);
                Assert.NotNull(datePicker.BorderBrush);

                Slider slider = Assert.Single(GalleryTestHelper.FindAll<Slider>(root));
                Assert.Equal(50d, slider.Value);
                Assert.NotNull(slider.Foreground);

                // Button variants (default, primary, borderless + local danger extension).
                List<Button> buttons = GalleryTestHelper.FindAll<Button>(root);
                Button primaryBtn = Assert.Single(buttons, b => b.Classes.Contains("accent"));
                Button borderlessBtn = Assert.Single(buttons, b => b.Classes.Contains("borderless"));
                Button dangerBtn = Assert.Single(buttons, b => b.Classes.Contains("danger"));
                Button defaultBtn = Assert.Single(
                    buttons,
                    b => !b.Classes.Contains("accent")
                        && !b.Classes.Contains("borderless")
                        && !b.Classes.Contains("danger")
                        && GalleryTestHelper.FindAll<TextBlock>(b).Any(tb => tb.Text == "Default")
                );

                Assert.Equal(Color.Parse(tokens.GetHexRgb("color.brand.bg", dark: !lightTheme)), Assert.IsType<SolidColorBrush>(primaryBtn.Background).Color);
                Assert.Equal(Brushes.Transparent, borderlessBtn.Background);
                Assert.Equal(Color.Parse(tokens.GetHexRgb("color.danger.bg", dark: !lightTheme)), Assert.IsType<SolidColorBrush>(dangerBtn.Background).Color);
                Assert.Equal(expectedOuterBg, Assert.IsType<SolidColorBrush>(defaultBtn.Background).Color);

                // Modal (lazy under v1.0): opening renders ModalCard + ModalClose + content; close dismisses.
                Popup popup = Assert.Single(GalleryTestHelper.FindAll<Popup>(root));
                Assert.False(popup.IsOpen);

                Button triggerBtn = Assert.Single(
                    buttons,
                    b => GalleryTestHelper.FindAll<TextBlock>(b).Any(tb => tb.Text == "Open Modal")
                );
                GalleryTestHelper.ClickButton(triggerBtn);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();

                Assert.True(popup.IsOpen);
                var modalCard = Assert.IsType<Border>(popup.Child);
                Assert.Contains("ModalCard", modalCard.Classes);
                Assert.Equal(expectedOuterBg, Assert.IsType<SolidColorBrush>(modalCard.Background).Color);
                Assert.NotNull(modalCard.BorderBrush);

                Button closeBtn = Assert.Single(GalleryTestHelper.FindAll<Button>(modalCard), b => b.Classes.Contains("ModalClose"));
                Assert.Equal(Brushes.Transparent, closeBtn.Background);
                Assert.NotNull(closeBtn.Foreground);
                Assert.Contains(GalleryTestHelper.FindAll<TextBlock>(modalCard), tb => tb.Text == "Modal body");

                GalleryTestHelper.ClickButton(closeBtn);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.False(popup.IsOpen);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void Fluent2Theme_ConsumerOverrides_WinOverDefaultStyles(bool lightTheme)
    {
        RunWithHostTheme(useFluent2: true, lightTheme, app =>
        {
            Assert.Contains(app.Styles, s => s is Fluent2Theme);
            Assert.DoesNotContain(app.Styles, s => s is FluentTheme);

            var accentButton = new Button { Content = "Submit", Classes = { "accent" } };
            var card = new Border { Classes = { "Card" }, Child = accentButton };
            using var surface = new A2UiSurface { Content = card };
            surface.Resources["A2UiColorBrandBgBrush"] = new SolidColorBrush(Color.Parse("#123456"));
            surface.Resources["A2UiRadiusCard"] = new CornerRadius(14);

            var window = new Window
            {
                RequestedThemeVariant = lightTheme ? ThemeVariant.Light : ThemeVariant.Dark,
                Content = surface,
            };
            window.Show();
            try
            {
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();

                Assert.Equal(Color.Parse("#123456"), Assert.IsType<SolidColorBrush>(accentButton.Background).Color);
                Assert.Equal(new CornerRadius(14), card.CornerRadius);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void Fluent2Theme_UseDefaultStylesFalseAndComposerTheme_WorkCleanly(bool lightTheme)
    {
        RunWithHostTheme(useFluent2: true, lightTheme, app =>
        {
            Assert.Contains(app.Styles, s => s is Fluent2Theme);
            Assert.DoesNotContain(app.Styles, s => s is FluentTheme);

            var manager = new SurfaceManager();
            manager.Process(
                $$"""
                {
                  "version": "1.0",
                  "createSurface": {
                    "surfaceId": "opt-out-check",
                    "catalogId": "{{A2UiProtocol.BasicCatalogIdV10}}"
                  }
                }
                """
            );
            manager.Process(
                """
                {
                  "version": "1.0",
                  "updateDataModel": {
                    "surfaceId": "opt-out-check",
                    "path": "/",
                    "value": { "label": "Hello Fluent2" }
                  }
                }
                """
            );
            manager.Process(
                """
                {
                  "version": "1.0",
                  "updateComponents": {
                    "surfaceId": "opt-out-check",
                    "components": [
                      { "id": "root", "component": "Card", "child": "txt" },
                      { "id": "txt", "component": "Text", "text": { "@path": "/label" } }
                    ]
                  }
                }
                """
            );

            var optOutServices = new ServiceCollection();
            optOutServices.AddA2UiAvalonia(options => options.UseDefaultStyles = false);
            using ServiceProvider optOutSp = optOutServices.BuildServiceProvider();

            using var unstyledSurface = new A2UiSurface();
            A2UiSurface.SetHostServices(unstyledSurface, optOutSp);
            unstyledSurface.Surface = manager.GetSurface("opt-out-check");

            var composerServices = new ServiceCollection();
            composerServices.AddA2UiAvalonia(options => options.UseComposerTheme = true);
            using ServiceProvider composerSp = composerServices.BuildServiceProvider();

            var composerCard = new Border { Classes = { "Card" } };
            using var composerSurface = new A2UiSurface { Content = composerCard };
            A2UiSurface.SetHostServices(composerSurface, composerSp);

            var window = new Window
            {
                RequestedThemeVariant = lightTheme ? ThemeVariant.Light : ThemeVariant.Dark,
                Content = new StackPanel { Children = { unstyledSurface, composerSurface } },
            };
            window.Show();
            try
            {
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();

                Assert.Empty(unstyledSurface.Styles.OfType<A2UiDefaultStyles>());
                Border unstyledCard = Assert.Single(GalleryTestHelper.FindAll<Border>((Control)unstyledSurface.Content!), b => b.Classes.Contains("Card"));
                Assert.Equal(new CornerRadius(0), unstyledCard.CornerRadius);
                Assert.Contains(GalleryTestHelper.FindAll<TextBlock>(unstyledCard), tb => tb.Text == "Hello Fluent2");

                DesignTokenTestHelper tokens = DesignTokenTestHelper.Default;
                Assert.Single(composerSurface.Styles.OfType<A2UiComposerStyles>());
                Assert.Equal(new CornerRadius(tokens.GetDimensionPx("radius.card", composer: true)), composerCard.CornerRadius);
                Assert.Equal(
                    Color.Parse(tokens.GetHexRgb("color.bg.canvas", dark: !lightTheme, composer: true)),
                    Assert.IsType<SolidColorBrush>(composerSurface.Background).Color
                );
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static void RunWithHostTheme(bool useFluent2, bool lightTheme, Action<Application> assertion)
    {
        Application app = Application.Current
            ?? throw new InvalidOperationException("Avalonia Application.Current must be initialized.");

        List<IStyle> originalStyles = [.. app.Styles];
        ThemeVariant? originalVariant = app.RequestedThemeVariant;

        try
        {
            app.Styles.Clear();
            foreach (IStyle style in originalStyles)
            {
                if (style is FluentTheme or Fluent2Theme)
                {
                    continue;
                }

                app.Styles.Add(style);
            }

            app.Styles.Add(useFluent2 ? new Fluent2Theme() : new FluentTheme());
            app.RequestedThemeVariant = lightTheme ? ThemeVariant.Light : ThemeVariant.Dark;

            assertion(app);
        }
        finally
        {
            app.Styles.Clear();
            foreach (IStyle style in originalStyles)
            {
                app.Styles.Add(style);
            }

            app.RequestedThemeVariant = originalVariant;
        }
    }
}
