using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Blazejewicz.A2Ui.Avalonia.Catalog.Entries;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Surfaces;
using Xunit;

namespace Blazejewicz.A2Ui.Avalonia.Tests.Catalog;

public sealed class NewCatalogEntryTests
{
    private static (DataModel dm, MockRenderContext ctx) Setup()
    {
        var dm = new DataModel();
        return (dm, new MockRenderContext(dm));
    }

    // ── Icon ──────────────────────────────────────────────────────────────

    [AvaloniaFact]
    public void IconCatalogEntry_Create_RendersKnownIcon()
    {
        var (dm, ctx) = Setup();
        var entry = new IconCatalogEntry();
        var c = new IconComponent { Id = "i1", Name = DynamicValue.FromString("send") };

        var control = entry.Create(c, dm, ctx);

        var pathIcon = Assert.IsType<PathIcon>(control);
        Assert.NotNull(pathIcon.Data);
    }

    [AvaloniaFact]
    public void IconCatalogEntry_Create_UnknownIcon_ShowsDefault()
    {
        var (dm, ctx) = Setup();
        var entry = new IconCatalogEntry();
        var c = new IconComponent { Id = "i2", Name = DynamicValue.FromString("unknownIcon") };

        var control = entry.Create(c, dm, ctx);

        Assert.Equal("\u25A0", ((TextBlock)control).Text);
    }

    // ── Divider ───────────────────────────────────────────────────────────

    [AvaloniaFact]
    public void DividerCatalogEntry_Create_ReturnsSeparator()
    {
        var (dm, ctx) = Setup();
        var entry = new DividerCatalogEntry();
        var c = new DividerComponent { Id = "d1" };

        var control = entry.Create(c, dm, ctx);

        Assert.IsType<Separator>(control);
    }

    [AvaloniaFact]
    public void DividerCatalogEntry_Create_VerticalAxis_SetsWidthAndAlignment()
    {
        var (dm, ctx) = Setup();
        var entry = new DividerCatalogEntry();
        var c = new DividerComponent { Id = "d2", Axis = "vertical" };

        var control = entry.Create(c, dm, ctx);

        Assert.IsType<Separator>(control);
        var sep = (Separator)control;
        Assert.Equal(1, sep.Width);
        Assert.Equal(VerticalAlignment.Stretch, sep.VerticalAlignment);
        Assert.Equal(HorizontalAlignment.Center, sep.HorizontalAlignment);
    }

    // ── Video ─────────────────────────────────────────────────────────────

    [AvaloniaFact]
    public void VideoCatalogEntry_Create_ShowsPlaceholder()
    {
        var (dm, ctx) = Setup();
        var entry = new VideoCatalogEntry();
        var c = new VideoComponent { Id = "v1", Url = DynamicValue.FromString("https://example.com/video.mp4") };

        var control = entry.Create(c, dm, ctx);

        var card = Assert.IsType<Border>(control);
        var content = Assert.IsType<StackPanel>(card.Child);
        var tb = content.Children.OfType<TextBlock>().Single();
        Assert.Contains("Video", tb.Text);
        Assert.Contains("video.mp4", tb.Text);
    }

    // ── AudioPlayer ───────────────────────────────────────────────────────

    [AvaloniaFact]
    public void AudioPlayerCatalogEntry_Create_ShowsPlaceholder()
    {
        var (dm, ctx) = Setup();
        var entry = new AudioPlayerCatalogEntry();
        var c = new AudioPlayerComponent { Id = "a1", Url = DynamicValue.FromString("https://example.com/audio.mp3") };

        var control = entry.Create(c, dm, ctx);

        var card = Assert.IsType<Border>(control);
        var content = Assert.IsType<StackPanel>(card.Child);
        var tb = content.Children.OfType<TextBlock>().Single();
        Assert.Contains("AudioPlayer", tb.Text);
    }

    // ── List ──────────────────────────────────────────────────────────────

    [AvaloniaFact]
    public void ListCatalogEntry_Create_ReturnsScrollViewer()
    {
        var (dm, ctx) = Setup();
        var entry = new ListCatalogEntry();
        var c = new ListComponent { Id = "l1" };

        var control = entry.Create(c, dm, ctx);

        Assert.IsType<ScrollViewer>(control);
    }

    // ── Tabs ──────────────────────────────────────────────────────────────

    [AvaloniaFact]
    public void TabsCatalogEntry_Create_ReturnsTabControl()
    {
        var (dm, ctx) = Setup();
        var entry = new TabsCatalogEntry();
        var c = new TabsComponent
        {
            Id = "tabs1",
            Tabs =
            [
                new TabDefinition { Title = DynamicValue.FromString("Tab 1"), Child = "p1" },
                new TabDefinition { Title = DynamicValue.FromString("Tab 2"), Child = "p2" },
            ],
        };

        var control = entry.Create(c, dm, ctx);

        Assert.IsType<TabControl>(control);
        Assert.Equal(2, ((TabControl)control).Items.Count);
    }

    // ── Modal ─────────────────────────────────────────────────────────────

    [AvaloniaFact]
    public void ModalCatalogEntry_Create_ReturnsPanel()
    {
        var (dm, ctx) = Setup();
        var entry = new ModalCatalogEntry();
        var c = new ModalComponent
        {
            Id = "m1",
            Trigger = "btn1",
            Content = "panel1",
        };

        var control = entry.Create(c, dm, ctx);

        // Modal now returns a Panel containing the trigger + a Popup overlay
        Assert.IsType<Panel>(control);
    }

    // ── ChoicePicker ──────────────────────────────────────────────────────

    [AvaloniaFact]
    public void ChoicePickerCatalogEntry_Create_PopulatesOptions()
    {
        var (dm, ctx) = Setup();
        var entry = new ChoicePickerCatalogEntry();
        var c = new ChoicePickerComponent
        {
            Id = "cp1",
            Options =
            [
                new ChoiceOption { Label = DynamicValue.FromString("Red"), Value = "red" },
                new ChoiceOption { Label = DynamicValue.FromString("Blue"), Value = "blue" },
            ],
        };

        var control = entry.Create(c, dm, ctx);

        var stack = Assert.IsType<StackPanel>(control);
        Assert.Equal(2, stack.Children.Count);
        Assert.All(stack.Children, child => Assert.IsType<RadioButton>(child));
    }

    // ── CheckBox (renamed from Checkbox) ──────────────────────────────────

    [AvaloniaFact]
    public void CheckBoxCatalogEntry_Create_SetsLabel()
    {
        var (dm, ctx) = Setup();
        var entry = new CheckBoxCatalogEntry();
        var c = new CheckBoxComponent
        {
            Id = "cb1",
            Label = DynamicValue.FromString("Accept terms"),
            Value = DynamicValue.FromBool(true),
        };

        var control = entry.Create(c, dm, ctx);

        Assert.IsType<CheckBox>(control);
        var cb = (CheckBox)control;
        Assert.Equal("Accept terms", cb.Content);
        Assert.True(cb.IsChecked);
    }

    [AvaloniaFact]
    public void CheckBoxCatalogEntry_Toggle_WritesDataModelWithoutFiringUserAction()
    {
        // Arrange
        var entry = new CheckBoxCatalogEntry();
        var dm = new DataModel();
        var ctx = new DataModelCapturingRenderContext(dm);
        var c = new CheckBoxComponent
        {
            Id = "cb_bound",
            Label = DynamicValue.FromString("Agree"),
            Value = DynamicValue.FromPath("/agree"),
        };

        // Act
        var control = entry.Create(c, dm, ctx);
        var cb = (CheckBox)control;
        cb.IsChecked = true;

        // Assert — data model updated, zero synthetic valueChanged user actions emitted.
        Assert.Equal("true", dm.Resolve(DynamicValue.FromPath("/agree")));
        Assert.Empty(ctx.FiredActions);
    }

    // ── Slider with min/max ───────────────────────────────────────────────

    [AvaloniaFact]
    public void SliderCatalogEntry_Create_RespectsMinMax()
    {
        var (dm, ctx) = Setup();
        var entry = new SliderCatalogEntry();
        var c = new SliderComponent
        {
            Id = "s1",
            Label = DynamicValue.FromString("Volume"),
            Value = DynamicValue.FromNumber(50),
            Min = DynamicValue.FromNumber(10),
            Max = DynamicValue.FromNumber(200),
        };

        var control = entry.Create(c, dm, ctx);

        var wrapper = Assert.IsType<StackPanel>(control);
        var header = Assert.IsType<Grid>(wrapper.Children[0]);
        var label = header.Children.OfType<TextBlock>().Single(tb => tb.Classes.Contains("FieldLabel"));
        var readout = header.Children.OfType<TextBlock>().Single(tb => tb.Classes.Contains("SliderValue"));
        Assert.Equal("Volume", label.Text);
        Assert.Equal("50", readout.Text);

        var slider = Assert.IsType<Slider>(wrapper.Children[1]);
        Assert.Equal(10, slider.Minimum);
        Assert.Equal(200, slider.Maximum);

        slider.Value = 125;
        Assert.Equal("125", readout.Text);
    }

    [AvaloniaTheory]
    [InlineData(0.485840707964602, "0.49")]
    [InlineData(0.45, "0.45")]
    [InlineData(1e-12, "0")]
    [InlineData(-0.001, "0")]
    [InlineData(65d, "65")]
    [InlineData(1234.567, "1234.567")]
    public void SliderCatalogEntry_ValueReadout_FormatsFractionalValuesCleanly(double value, string expected)
    {
        var (dm, ctx) = Setup();
        var entry = new SliderCatalogEntry();
        var c = new SliderComponent
        {
            Id = "s_fmt",
            Label = DynamicValue.FromString("Progress"),
            Value = DynamicValue.FromNumber(value),
            Min = DynamicValue.FromNumber(-10),
            Max = DynamicValue.FromNumber(2000),
        };

        var wrapper = Assert.IsType<StackPanel>(entry.Create(c, dm, ctx));
        var header = Assert.IsType<Grid>(wrapper.Children[0]);
        var readout = header.Children.OfType<TextBlock>().Single(tb => tb.Classes.Contains("SliderValue"));
        Assert.Equal(expected, readout.Text);
    }

    // ── Image description ─────────────────────────────────────────────────

    [AvaloniaFact]
    public void ImageCatalogEntry_CreateAndUpdate_AppliesDescriptionToAutomationName()
    {
        var (dm, ctx) = Setup();
        var entry = new ImageCatalogEntry();
        var initial = new ImageComponent
        {
            Id = "img1",
            Description = DynamicValue.FromString("A sunset over the ocean"),
        };

        var control = entry.Create(initial, dm, ctx);

        Assert.IsType<Image>(control);
        Assert.Equal("A sunset over the ocean", AutomationProperties.GetName(control));

        var updated = new ImageComponent
        {
            Id = "img1",
            Description = DynamicValue.FromString("A quiet beach"),
        };
        Assert.True(entry.Update(control, updated, dm, ctx));
        Assert.Equal("A quiet beach", AutomationProperties.GetName(control));

        var cleared = new ImageComponent { Id = "img1", Description = null };
        Assert.True(entry.Update(control, cleared, dm, ctx));
        Assert.Null(AutomationProperties.GetName(control));
    }

    [AvaloniaFact]
    public void ImageCatalogEntry_CreateAndUpdate_DoesNotOverwriteExplicitAccessibilityLabel()
    {
        var (dm, ctx) = Setup();
        var entry = new ImageCatalogEntry();
        var accessibility = new AccessibilityAttributes { Label = DynamicValue.FromString("Explicit label") };
        var initial = new ImageComponent
        {
            Id = "img2",
            Description = DynamicValue.FromString("Fallback description"),
            Accessibility = accessibility,
        };

        var control = entry.Create(initial, dm, ctx);

        Assert.Null(AutomationProperties.GetName(control));

        AutomationProperties.SetName(control, "Explicit label");
        var updated = new ImageComponent
        {
            Id = "img2",
            Description = DynamicValue.FromString("Updated fallback"),
            Accessibility = accessibility,
        };
        Assert.True(entry.Update(control, updated, dm, ctx));
        Assert.Equal("Explicit label", AutomationProperties.GetName(control));
    }

    // ── CheckBox boolean coercion ─────────────────────────────────────────

    [AvaloniaTheory]
    [InlineData("true", true)]
    [InlineData("TRUE", true)]
    [InlineData("1", true)]
    [InlineData("false", false)]
    [InlineData("0", false)]
    [InlineData("", false)]
    [InlineData("{\"valid\":true}", true)]
    [InlineData("{\"valid\":false}", false)]
    [InlineData("yes", false)]
    public void CheckBoxCatalogEntry_CreateAndUpdate_CoercesDynamicBoolean(string rawValue, bool expected)
    {
        var (dm, ctx) = Setup();
        var entry = new CheckBoxCatalogEntry();
        var component = new CheckBoxComponent
        {
            Id = "cb_coerce",
            Label = DynamicValue.FromString("Flag"),
            Value = DynamicValue.FromString(rawValue),
        };

        var cb = Assert.IsType<CheckBox>(entry.Create(component, dm, ctx));
        Assert.Equal(expected, cb.IsChecked);

        cb.IsChecked = !expected;
        Assert.True(entry.Update(cb, component, dm, ctx));
        Assert.Equal(expected, cb.IsChecked);
    }
}
