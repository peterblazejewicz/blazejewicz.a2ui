using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Blazejewicz.A2Ui.Avalonia.Catalog.Entries;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Surfaces;
using Xunit;

namespace Blazejewicz.A2Ui.Avalonia.Tests.Catalog;

public sealed class InputWriteBackTests
{
    private static (DataModel dm, MockRenderContext ctx) Setup()
    {
        var dm = new DataModel();
        return (dm, new MockRenderContext(dm));
    }

    // ── TextField write-back ──────────────────────────────────────────────

    [AvaloniaFact]
    public void TextField_ValueChange_WritesBackToDataModel()
    {
        var (dm, ctx) = Setup();
        var entry = new TextFieldCatalogEntry();
        var component = new TextFieldComponent
        {
            Id = "tf1",
            Label = DynamicValue.FromString("Name"),
            Value = DynamicValue.FromPath("/name"),
        };

        var control = entry.Create(component, dm, ctx);
        TextBox? tb = CheckHelper.FindInner<TextBox>(control);
        Assert.NotNull(tb);

        tb.Text = "Alice";

        Assert.Contains(("/name", "Alice"), ctx.DataModelUpdates);
    }

    [AvaloniaFact]
    public void TextField_ValueChange_WritesDataModelWithoutFiringUserAction()
    {
        var (dm, ctx) = Setup();
        var entry = new TextFieldCatalogEntry();
        var component = new TextFieldComponent
        {
            Id = "tf2",
            Label = DynamicValue.FromString("Email"),
            Value = DynamicValue.FromPath("/email"),
        };

        var control = entry.Create(component, dm, ctx);
        TextBox? tb = CheckHelper.FindInner<TextBox>(control);
        Assert.NotNull(tb);

        tb.Text = "alice@example.com";

        Assert.Equal("alice@example.com", dm.Resolve(DynamicValue.FromPath("/email")));
        Assert.Empty(ctx.FiredActions);
    }

    // ── Slider write-back ─────────────────────────────────────────────────

    [AvaloniaFact]
    public void Slider_Create_WithBoundPath_HasCorrectValue()
    {
        var (dm, ctx) = Setup();
        var entry = new SliderCatalogEntry();
        var component = new SliderComponent
        {
            Id = "s1",
            Value = DynamicValue.FromNumber(75),
            Min = DynamicValue.FromNumber(0),
            Max = DynamicValue.FromNumber(100),
        };

        var control = entry.Create(component, dm, ctx);

        var wrapper = Assert.IsType<StackPanel>(control);
        var slider = Assert.IsType<Slider>(wrapper.Children[1]);
        Assert.Equal(75, slider.Value);
        Assert.Equal(0, slider.Minimum);
        Assert.Equal(100, slider.Maximum);
    }

    // ── DateTimeInput write-back ──────────────────────────────────────────

    [AvaloniaFact]
    public void DateTimeInput_Create_WithDateValue_ParsesDate()
    {
        var (dm, ctx) = Setup();
        var entry = new DateTimeInputCatalogEntry();
        var component = new DateTimeInputComponent
        {
            Id = "dt1",
            Label = DynamicValue.FromString("Birthday"),
            EnableDate = true,
            Value = DynamicValue.FromString("2024-06-15"),
        };

        var control = entry.Create(component, dm, ctx);

        var picker = CheckHelper.FindInner<CalendarDatePicker>(control);
        Assert.NotNull(picker);
        Assert.NotNull(picker.SelectedDate);
        Assert.Equal(2024, picker.SelectedDate!.Value.Year);
        Assert.Equal(6, picker.SelectedDate.Value.Month);
        Assert.Equal(15, picker.SelectedDate.Value.Day);
    }

    [AvaloniaFact]
    public void DateTimeInput_Create_WithBoundPath_SetsPlaceholder()
    {
        var (dm, ctx) = Setup();
        var entry = new DateTimeInputCatalogEntry();
        var component = new DateTimeInputComponent
        {
            Id = "dt2",
            Label = DynamicValue.FromString("Start date"),
            EnableDate = true,
            Value = DynamicValue.FromPath("/startDate"),
        };

        var control = entry.Create(component, dm, ctx);

        var picker = CheckHelper.FindInner<CalendarDatePicker>(control);
        Assert.NotNull(picker);
        Assert.Equal("Select date", picker.PlaceholderText);
        // No initial date value in data model, so SelectedDate should be null
        Assert.Null(picker.SelectedDate);
    }
}
