using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Blazejewicz.A2Ui.Avalonia.Catalog;
using Blazejewicz.A2Ui.Avalonia.Catalog.Entries;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Children;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Core.Validation;
using Blazejewicz.A2Ui.Core.Versioning;
using Xunit;
using CoreUserActionEventArgs = Blazejewicz.A2Ui.Core.Actions.UserActionEventArgs;

namespace Blazejewicz.A2Ui.Avalonia.Tests.Catalog;

public sealed class V10ComponentUpdatesTests
{
    [AvaloniaFact]
    public void TextFieldCatalogEntry_Placeholder_SetsWatermarkOverLabel()
    {
        var dm = new DataModel();
        var ctx = new MockRenderContext(dm);
        var entry = new TextFieldCatalogEntry();

        var compWithPlaceholder = new TextFieldComponent
        {
            Id = "tf1",
            Label = DynamicValue.FromString("Default Label"),
            Placeholder = DynamicValue.FromString("Custom Watermark"),
        };

        var control = entry.Create(compWithPlaceholder, dm, ctx);
        var wrapper = Assert.IsType<StackPanel>(control);
        Assert.Equal("Default Label", Assert.IsType<TextBlock>(wrapper.Children[0]).Text);
        var tb = Assert.IsType<TextBox>(wrapper.Children[1]);
        Assert.Equal("Custom Watermark", tb.PlaceholderText);

        var compFallback = new TextFieldComponent { Id = "tf2", Label = DynamicValue.FromString("Only Label") };

        var controlFallback = entry.Create(compFallback, dm, ctx);
        var wrapperFallback = Assert.IsType<StackPanel>(controlFallback);
        Assert.Equal("Only Label", Assert.IsType<TextBlock>(wrapperFallback.Children[0]).Text);
        var tbFallback = Assert.IsType<TextBox>(wrapperFallback.Children[1]);
        Assert.Null(tbFallback.PlaceholderText);
    }

    [AvaloniaFact]
    public void TextFieldCatalogEntry_TwoWayBinding_CreatesMissingDataModelPath()
    {
        var dm = new DataModel();
        var ctx = new MockRenderContext(dm);
        var entry = new TextFieldCatalogEntry();

        var comp = new TextFieldComponent { Id = "tf", Value = DynamicValue.FromPath("/user/profile/name") };

        var control = entry.Create(comp, dm, ctx);
        var tb = Assert.IsType<TextBox>(control);

        tb.Text = "Alice";

        // Assert path was created and updated in data model
        Assert.Equal("Alice", dm.Resolve(DynamicValue.FromPath("/user/profile/name")));
    }

    [AvaloniaFact]
    public void SliderCatalogEntry_Steps_ConfiguresTickSnapping()
    {
        var dm = new DataModel();
        var ctx = new MockRenderContext(dm);
        var entry = new SliderCatalogEntry();

        var compWithSteps = new SliderComponent
        {
            Id = "sl1",
            Min = DynamicValue.FromNumber(0),
            Max = DynamicValue.FromNumber(100),
            Steps = DynamicValue.FromNumber(5),
        };

        var control = entry.Create(compWithSteps, dm, ctx);
        var wrapper = Assert.IsType<StackPanel>(control);
        var slider = Assert.IsType<Slider>(wrapper.Children[1]);

        Assert.True(slider.IsSnapToTickEnabled);
        Assert.Equal(20.0, slider.TickFrequency);

        var compNoSteps = new SliderComponent
        {
            Id = "sl2",
            Min = DynamicValue.FromNumber(0),
            Max = DynamicValue.FromNumber(100),
        };

        var controlNoSteps = entry.Create(compNoSteps, dm, ctx);
        var wrapperNoSteps = Assert.IsType<StackPanel>(controlNoSteps);
        var sliderNoSteps = Assert.IsType<Slider>(wrapperNoSteps.Children[1]);

        Assert.False(sliderNoSteps.IsSnapToTickEnabled);
    }

    [AvaloniaFact]
    public void VideoCatalogEntry_PosterUrl_ValidatesAndFormats()
    {
        var dm = new DataModel();
        var ctx = new MockRenderContext(dm);
        var entry = new VideoCatalogEntry();

        var safeComp = new VideoComponent
        {
            Id = "v1",
            Url = DynamicValue.FromString("https://example.com/video.mp4"),
            PosterUrl = DynamicValue.FromString("https://example.com/poster.jpg"),
        };

        var control = entry.Create(safeComp, dm, ctx);
        var card = Assert.IsType<Border>(control);
        var tb = Assert.IsType<StackPanel>(card.Child).Children.OfType<TextBlock>().Single();
        Assert.Contains("Poster: https://example.com/poster.jpg", tb.Text);

        var unsafeComp = new VideoComponent
        {
            Id = "v2",
            Url = DynamicValue.FromString("https://example.com/video.mp4"),
            PosterUrl = DynamicValue.FromString("javascript:alert(1)"),
        };

        var unsafeControl = entry.Create(unsafeComp, dm, ctx);
        var unsafeCard = Assert.IsType<Border>(unsafeControl);
        var tbUnsafe = Assert.IsType<StackPanel>(unsafeCard.Child).Children.OfType<TextBlock>().Single();
        Assert.Contains("Poster: blocked unsafe url", tbUnsafe.Text);
    }

    [AvaloniaFact]
    public void VideoAndAudioPlayerCatalogEntries_SummarizeInlineDataUrlsAndRenderAudioDescription()
    {
        var dm = new DataModel();
        var ctx = new MockRenderContext(dm);
        string largePoster = $"data:image/png;base64,{new string('A', 50_000)}";
        string largeVideo = $"data:video/mp4;base64,{new string('A', 4_096)}";
        string largeAudio = $"data:audio/wav;base64,{new string('A', 4_096)}";

        var videoEntry = new VideoCatalogEntry();
        var videoComp = new VideoComponent
        {
            Id = "v-inline",
            Url = DynamicValue.FromString("https://example.com/clip.mp4"),
            PosterUrl = DynamicValue.FromString(largePoster),
        };
        var videoCard = Assert.IsType<Border>(videoEntry.Create(videoComp, dm, ctx));
        var videoContent = Assert.IsType<StackPanel>(videoCard.Child);
        var videoTb = videoContent.Children.OfType<TextBlock>().Single();
        Assert.Contains("Poster: data:image/png (inline)", videoTb.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("AAAA", videoTb.Text, StringComparison.Ordinal);
        Assert.True(videoTb.Text!.Length < 120, $"Expected compact Video placeholder (< 120 chars), got {videoTb.Text.Length}.");

        var window = new Window { Width = 760, Height = 600, Content = new StackPanel { Children = { videoCard } } };
        window.Show();
        try
        {
            window.UpdateLayout();
            Assert.True(videoCard.DesiredSize.Height < 500, $"Expected compact Video desired height (< 500px), got {videoCard.DesiredSize.Height}.");
            Assert.True(videoCard.Bounds.Height < 500, $"Expected compact Video height (< 500px), got {videoCard.Bounds.Height}.");
        }
        finally
        {
            window.Close();
        }

        var updatedVideoComp = new VideoComponent
        {
            Id = "v-inline",
            Url = DynamicValue.FromString(largeVideo),
            PosterUrl = null,
        };
        Assert.True(videoEntry.Update(videoCard, updatedVideoComp, dm, ctx));
        Assert.Equal("[Video: data:video/mp4 (inline)]", videoTb.Text);

        var audioEntry = new AudioPlayerCatalogEntry();
        var audioComp = new AudioPlayerComponent
        {
            Id = "a-inline",
            Url = DynamicValue.FromString(largeAudio),
            Description = DynamicValue.FromString("Episode 1 Intro"),
        };
        var audioCard = Assert.IsType<Border>(audioEntry.Create(audioComp, dm, ctx));
        var audioContent = Assert.IsType<StackPanel>(audioCard.Child);
        var audioSummary = audioContent.Children.OfType<TextBlock>().Last();
        Assert.Equal("Episode 1 Intro", audioContent.Children.OfType<TextBlock>().First().Text);
        Assert.Equal("[AudioPlayer: Episode 1 Intro (data:audio/wav (inline))]", audioSummary.Text);
        Assert.DoesNotContain("AAAA", audioSummary.Text, StringComparison.Ordinal);

        Assert.True(audioEntry.Update(audioCard, new AudioPlayerComponent
        {
            Id = "a-inline",
            Url = DynamicValue.FromString("https://example.com/track.mp3"),
            Description = null,
        }, dm, ctx));
        Assert.Equal("[AudioPlayer: https://example.com/track.mp3]", audioContent.Children.OfType<TextBlock>().Single().Text);

        Assert.True(audioEntry.Update(audioCard, new AudioPlayerComponent
        {
            Id = "a-inline",
            Url = DynamicValue.FromString("data:text/html,<b>bad</b>"),
            Description = DynamicValue.FromString("Blocked"),
        }, dm, ctx));
        Assert.Equal("[AudioPlayer: Blocked (blocked unsafe url)]", audioContent.Children.OfType<TextBlock>().Last().Text);
    }

    [AvaloniaFact]
    public void IconCatalogEntry_SvgPath_CreatesAndUpdatesPathIcon()
    {
        var dm = new DataModel();
        var ctx = new MockRenderContext(dm);
        var entry = new IconCatalogEntry();

        var svgObj = DynamicValue.FromObject(
            new Dictionary<string, object?> { ["svgPath"] = "M10 20v-6h4v6h5v-8h3L12 3 2 12h3v8z" }
        );

        var comp = new IconComponent { Id = "ico1", Name = svgObj };

        var control = entry.Create(comp, dm, ctx);
        var pathIcon = Assert.IsType<PathIcon>(control);
        Assert.NotNull(pathIcon.Data);

        // Update with new svgPath
        var updatedSvgObj = DynamicValue.FromObject(new Dictionary<string, object?> { ["svgPath"] = "M0 0h24v24H0z" });
        var updatedComp = new IconComponent { Id = "ico1", Name = updatedSvgObj };

        bool updated = entry.Update(pathIcon, updatedComp, dm, ctx);
        Assert.True(updated);
        Assert.NotNull(pathIcon.Data);

        // Built-in Basic Catalog icon names render as trim-safe PathIcon SVG geometry.
        var textComp = new IconComponent { Id = "ico2", Name = DynamicValue.FromString("home") };
        var homeControl = entry.Create(textComp, dm, ctx);
        var homeIcon = Assert.IsType<PathIcon>(homeControl);
        Assert.NotNull(homeIcon.Data);

        // Unknown icon names fall back to TextBlock with Unicode glyph.
        var unknownComp = new IconComponent { Id = "ico3", Name = DynamicValue.FromString("customUnknownIcon") };
        var unknownControl = entry.Create(unknownComp, dm, ctx);
        Assert.IsType<TextBlock>(unknownControl);
    }

    private static (SurfaceManager Manager, Surface Surface) CreateSurface(
        string surfaceId,
        string? catalogId,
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

    [AvaloniaFact]
    public void ButtonCatalogEntry_UserMessage_ForwardsInUserActionEventArgs()
    {
        var dm = new DataModel();
        var (manager, surface) = CreateSurface(
            "btn-surface",
            "https://a2ui.org/specification/v0_9/basic_catalog.json",
            A2UiProtocolVersion.V10
        );
        var catalog = CatalogRegistry.CreateDefault();
        var renderer = new A2UiRenderer(catalog);

        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = surface.SurfaceId,
                Components =
                [
                    new ButtonComponent
                    {
                        Id = "btn1",
                        Text = DynamicValue.FromString("Submit"),
                        Action = new ComponentAction
                        {
                            Event = new ActionEvent
                            {
                                Name = "submitForm",
                                UserMessage = DynamicValue.FromString("User clicked submit button"),
                            },
                        },
                    },
                ],
            }
        );

        CoreUserActionEventArgs? fired = null;
        renderer.UserAction += (_, e) => fired = e;

        var control = renderer.Render(surface);
        var btn = Assert.IsType<Button>(control);

        btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        Assert.NotNull(fired);
        Assert.Equal("submitForm", fired.ActionName);
        Assert.Equal("btn1", fired.ComponentId);
        Assert.Equal("User clicked submit button", fired.UserMessage);
    }

    [AvaloniaFact]
    public void Accessibility_LiveAndHidden_AppliedCorrectly()
    {
        var (manager, surface) = CreateSurface(
            "acc-surface",
            "https://a2ui.org/specification/v0_9/basic_catalog.json",
            A2UiProtocolVersion.V10
        );
        var catalog = CatalogRegistry.CreateDefault();
        var renderer = new A2UiRenderer(catalog);

        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = surface.SurfaceId,
                Components =
                [
                    new TextComponent
                    {
                        Id = "t1",
                        Text = DynamicValue.FromString("Status update"),
                        Accessibility = new AccessibilityAttributes
                        {
                            Label = DynamicValue.FromString("Status"),
                            Description = DynamicValue.FromString("Current system status"),
                            Live = "polite",
                            Hidden = DynamicValue.FromBool(false),
                        },
                    },
                ],
            }
        );

        var control = renderer.Render(surface);
        Assert.Equal("Status", AutomationProperties.GetName(control));
        Assert.Equal("Current system status", AutomationProperties.GetHelpText(control));
        Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(control));
        Assert.True(control.IsVisible);

        // Hidden component
        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = surface.SurfaceId,
                Components =
                [
                    new TextComponent
                    {
                        Id = "t2",
                        Text = DynamicValue.FromString("Decorative"),
                        Accessibility = new AccessibilityAttributes { Hidden = DynamicValue.FromBool(true) },
                    },
                ],
            }
        );

        var hiddenControl = renderer.Render(surface);
        // t2 in StackPanel when multiple roots
        var panel = Assert.IsType<StackPanel>(hiddenControl);
        var t2Control = panel.Children[1];
        Assert.True(t2Control.IsVisible);
        Assert.Equal(AccessibilityView.Raw, AutomationProperties.GetAccessibilityView(t2Control));
    }

    [AvaloniaFact]
    public void Accessibility_HiddenSubtreeAndVersionScoping_ConformsToSpec()
    {
        var catalog = CatalogRegistry.CreateDefault();
        var renderer = new A2UiRenderer(catalog);
        var (manager, surface) = CreateSurface(
            "a11y-v10",
            "https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json",
            A2UiProtocolVersion.V10
        );
        surface.DataModel.Apply("/parentHidden", System.Text.Json.JsonDocument.Parse("true").RootElement);

        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = surface.SurfaceId,
                Components =
                [
                    new ColumnComponent
                    {
                        Id = "root",
                        Children = ChildList.FromIds("visible_text", "explicitly_hidden_child"),
                        Accessibility = new AccessibilityAttributes
                        {
                            Live = "POLITE", // Invalid uppercase must be ignored per spec
                            Hidden = DynamicValue.FromPath("/parentHidden"),
                        },
                    },
                    new TextComponent
                    {
                        Id = "visible_text",
                        Text = DynamicValue.FromString("Visible Content"),
                    },
                    new TextComponent
                    {
                        Id = "explicitly_hidden_child",
                        Text = DynamicValue.FromString("Child With Own Hidden"),
                        Accessibility = new AccessibilityAttributes
                        {
                            Hidden = DynamicValue.FromBool(true),
                        },
                    },
                ],
            }
        );

        var rootControl = Assert.IsType<StackPanel>(renderer.Render(surface));
        var child1 = rootControl.Children[0];
        var child2 = rootControl.Children[1];

        // 1. Visual visibility is unaffected; subtree is hidden from assistive tech; invalid live "POLITE" is Off
        Assert.True(rootControl.IsVisible);
        Assert.True(child1.IsVisible);
        Assert.True(child2.IsVisible);
        Assert.Equal(AutomationLiveSetting.Off, AutomationProperties.GetLiveSetting(rootControl));
        Assert.Equal(AccessibilityView.Raw, AutomationProperties.GetAccessibilityView(rootControl));
        Assert.Equal(AccessibilityView.Raw, AutomationProperties.GetAccessibilityView(child1));
        Assert.Equal(AccessibilityView.Raw, AutomationProperties.GetAccessibilityView(child2));

        // 2. Toggle parent hidden -> false: child1 restores Content while child2 stays Raw
        surface.DataModel.Apply("/parentHidden", System.Text.Json.JsonDocument.Parse("false").RootElement);
        renderer.Render(surface);

        Assert.Equal(AccessibilityView.Content, AutomationProperties.GetAccessibilityView(rootControl));
        Assert.Equal(AccessibilityView.Content, AutomationProperties.GetAccessibilityView(child1));
        Assert.Equal(AccessibilityView.Raw, AutomationProperties.GetAccessibilityView(child2));

        // 3. On v0.9/v0.9.1 surface, live and hidden are ignored
        manager.Process(
            new A2UiOperation.CreateSurface
            {
                SurfaceId = "a11y-v09",
                Version = A2UiProtocolVersion.V091,
            }
        );
        var v09Surface = manager.GetSurface("a11y-v09")!;
        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = v09Surface.SurfaceId,
                Components =
                [
                    new TextComponent
                    {
                        Id = "root",
                        Text = DynamicValue.FromString("v0.9 text"),
                        Accessibility = new AccessibilityAttributes
                        {
                            Label = DynamicValue.FromString("v0.9 label"),
                            Live = "polite",
                            Hidden = DynamicValue.FromBool(true),
                        },
                    },
                ],
            }
        );

        var v09Control = renderer.Render(v09Surface)!;
        Assert.Equal("v0.9 label", AutomationProperties.GetName(v09Control));
        Assert.Equal(AutomationLiveSetting.Off, AutomationProperties.GetLiveSetting(v09Control));
        Assert.Equal(AccessibilityView.Content, AutomationProperties.GetAccessibilityView(v09Control));
    }

    [AvaloniaFact]
    public void CheckHelper_DynamicValidationResult_SeveritiesHandled()
    {
        var dm = new DataModel();
        var ctx = new MockRenderContext(dm);

        // Error severity fails check and blocks validity
        var errorComp = new TextFieldComponent
        {
            Id = "f1",
            Checks =
            [
                new CheckRule
                {
                    Condition = DynamicValue.FromString(
                        "{\"valid\": false, \"message\": \"Required field\", \"severity\": \"error\"}"
                    ),
                },
            ],
        };

        Assert.False(CheckHelper.AllChecksPassing(errorComp, ctx));
        var errorWrapper = CheckHelper.ApplyChecks(new TextBox(), errorComp, ctx);
        var errorPanel = Assert.IsType<StackPanel>(errorWrapper);
        Assert.Equal(2, errorPanel.Children.Count);
        var errorCallout = Assert.IsType<Border>(errorPanel.Children[1]);
        Assert.Contains("ValidationError", errorCallout.Classes);
        var errorTb = Assert.IsType<TextBlock>(errorCallout.Child);
        Assert.Contains("ValidationError", errorTb.Classes);
        Assert.Equal("Required field", errorTb.Text);

        // Warning severity shows message but does NOT block validity
        var warningComp = new TextFieldComponent
        {
            Id = "f2",
            Checks =
            [
                new CheckRule
                {
                    Condition = DynamicValue.FromString(
                        "{\"valid\": false, \"message\": \"Password is weak\", \"severity\": \"warning\"}"
                    ),
                },
            ],
        };

        Assert.True(CheckHelper.AllChecksPassing(warningComp, ctx));
        var warnWrapper = CheckHelper.ApplyChecks(new TextBox(), warningComp, ctx);
        var warnPanel = Assert.IsType<StackPanel>(warnWrapper);
        var warnCallout = Assert.IsType<Border>(warnPanel.Children[1]);
        Assert.Contains("ValidationWarning", warnCallout.Classes);
        var warnTb = Assert.IsType<TextBlock>(warnCallout.Child);
        Assert.Contains("ValidationWarning", warnTb.Classes);
        Assert.Equal("Password is weak", warnTb.Text);

        // Info severity shows message and does NOT block validity
        var infoComp = new TextFieldComponent
        {
            Id = "f3",
            Checks =
            [
                new CheckRule
                {
                    Condition = DynamicValue.FromString(
                        "{\"valid\": false, \"message\": \"Format: YYYY-MM-DD\", \"severity\": \"info\"}"
                    ),
                },
            ],
        };

        Assert.True(CheckHelper.AllChecksPassing(infoComp, ctx));
        var infoWrapper = CheckHelper.ApplyChecks(new TextBox(), infoComp, ctx);
        var infoPanel = Assert.IsType<StackPanel>(infoWrapper);
        var infoCallout = Assert.IsType<Border>(infoPanel.Children[1]);
        Assert.Contains("ValidationInfo", infoCallout.Classes);
        var infoTb = Assert.IsType<TextBlock>(infoCallout.Child);
        Assert.Contains("ValidationInfo", infoTb.Classes);
        Assert.Equal("Format: YYYY-MM-DD", infoTb.Text);
    }

    [AvaloniaFact]
    public void Renderer_StampsAutomationId_OnStaticAndUpdatedComponents()
    {
        var (manager, surface) = CreateSurface(
            "aid-static",
            A2UiProtocol.BasicCatalogIdV10,
            A2UiProtocolVersion.V10
        );
        surface.DataModel.SetSnapshot(
            System.Text.Json.JsonDocument.Parse("""{"msg":"First"}""").RootElement
        );
        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = surface.SurfaceId,
                Components =
                [
                    new ColumnComponent
                    {
                        Id = "root_col",
                        Children = ChildList.FromIds("greeting_txt"),
                    },
                    new TextComponent
                    {
                        Id = "greeting_txt",
                        Text = DynamicValue.FromPath("/msg"),
                    },
                ],
            }
        );

        using var renderer = new A2UiRenderer(CatalogRegistry.CreateDefault());
        var root = Assert.IsType<StackPanel>(renderer.Render(surface));
        var child = Assert.IsType<TextBlock>(root.Children[0]);

        Assert.Equal("root_col", AutomationProperties.GetAutomationId(root));
        Assert.Equal("greeting_txt", AutomationProperties.GetAutomationId(child));
        Assert.Equal("First", child.Text);

        // Re-render in place and verify AutomationId is preserved
        surface.DataModel.Apply("/msg", System.Text.Json.JsonSerializer.SerializeToElement("Second"));
        var updatedRoot = Assert.IsType<StackPanel>(renderer.Render(surface));
        Assert.Same(root, updatedRoot);
        Assert.Equal("root_col", AutomationProperties.GetAutomationId(updatedRoot));
        Assert.Equal("greeting_txt", AutomationProperties.GetAutomationId(child));
        Assert.Equal("Second", child.Text);
    }

    [AvaloniaFact]
    public void Renderer_StampsScopedAutomationId_OnTemplateItemsAndNestedChildren()
    {
        var (manager, surface) = CreateSurface(
            "aid-template",
            A2UiProtocol.BasicCatalogIdV10,
            A2UiProtocolVersion.V10
        );
        surface.DataModel.SetSnapshot(
            System.Text.Json.JsonDocument.Parse("""{"items":[{"label":"Alpha"},{"label":"Beta"}]}""").RootElement
        );
        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = surface.SurfaceId,
                Components =
                [
                    new ListComponent
                    {
                        Id = "item_list",
                        Children = ChildList.FromTemplate("item_row", "/items"),
                    },
                    new RowComponent
                    {
                        Id = "item_row",
                        Children = ChildList.FromIds("item_label"),
                    },
                    new TextComponent
                    {
                        Id = "item_label",
                        Text = DynamicValue.FromPath("label"),
                    },
                ],
            }
        );

        using var renderer = new A2UiRenderer(CatalogRegistry.CreateDefault());
        var viewer = Assert.IsType<ScrollViewer>(renderer.Render(surface));
        var panel = Assert.IsType<StackPanel>(viewer.Content);

        Assert.Equal("item_list", AutomationProperties.GetAutomationId(viewer));
        Assert.Equal(2, panel.Children.Count);

        var row0 = Assert.IsAssignableFrom<StackPanel>(panel.Children[0]);
        var label0 = Assert.IsType<TextBlock>(row0.Children[0]);
        var row1 = Assert.IsAssignableFrom<StackPanel>(panel.Children[1]);
        var label1 = Assert.IsType<TextBlock>(row1.Children[0]);

        Assert.Equal("item_row[0]", AutomationProperties.GetAutomationId(row0));
        Assert.Equal("item_label[0]", AutomationProperties.GetAutomationId(label0));
        Assert.Equal("Alpha", label0.Text);

        Assert.Equal("item_row[1]", AutomationProperties.GetAutomationId(row1));
        Assert.Equal("item_label[1]", AutomationProperties.GetAutomationId(label1));
        Assert.Equal("Beta", label1.Text);
    }
}
