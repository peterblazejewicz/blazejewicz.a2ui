using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Blazejewicz.A2Ui.Avalonia.Catalog.Entries;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Core.Validation;
using Xunit;

namespace Blazejewicz.A2Ui.Avalonia.Tests.Catalog;

public sealed class DateTimeInputCatalogEntryTests
{
    [AvaloniaFact]
    public void Create_BothFlagsOmitted_DefaultsFalseFalse_RendersNoPicker()
    {
        var entry = new DateTimeInputCatalogEntry();
        var dm = new DataModel();
        var ctx = new DataModelCapturingRenderContext(dm);

        var component = new DateTimeInputComponent { Id = "dt1", Label = DynamicValue.FromString("Pick a date") };

        var control = entry.Create(component, dm, ctx);
        var wrapper = Assert.IsType<StackPanel>(control);
        var label = Assert.IsType<TextBlock>(wrapper.Children[0]);
        Assert.Equal("Pick a date", label.Text);
        Assert.Contains("FieldLabel", label.Classes);
        var empty = Assert.IsType<StackPanel>(wrapper.Children[1]);
        Assert.Contains("DateTimeEmpty", empty.Classes);
        Assert.Empty(empty.Children.OfType<CalendarDatePicker>());
        Assert.Empty(empty.Children.OfType<TimePicker>());
    }

    [AvaloniaFact]
    public void Update_BothFlagsFalse_AddingLabelToUnwrappedControl_ReturnsFalseForRewrap()
    {
        var entry = new DateTimeInputCatalogEntry();
        var dm = new DataModel();
        var ctx = new DataModelCapturingRenderContext(dm);
        var unwrapped = new DateTimeInputComponent { Id = "dt_empty_unwrapped" };
        var initial = entry.Create(unwrapped, dm, ctx);
        var emptyPanel = Assert.IsType<StackPanel>(initial);
        Assert.Contains("DateTimeEmpty", emptyPanel.Classes);

        var withLabel = new DateTimeInputComponent
        {
            Id = "dt_empty_unwrapped",
            Label = DynamicValue.FromString("Now labeled"),
        };

        Assert.False(entry.Update(initial, withLabel, dm, ctx));
    }

    [AvaloniaFact]
    public void Create_DateOnly_ExplicitFlags_ReturnsCalendarDatePicker()
    {
        var entry = new DateTimeInputCatalogEntry();
        var dm = new DataModel();
        var ctx = new DataModelCapturingRenderContext(dm);

        var component = new DateTimeInputComponent
        {
            Id = "dt2",
            EnableDate = true,
            EnableTime = false,
        };

        var control = entry.Create(component, dm, ctx);
        Assert.IsType<CalendarDatePicker>(control);
    }

    [AvaloniaFact]
    public void Create_DateAndTime_ReturnsTwoColumnGridWithBothPickers()
    {
        var entry = new DateTimeInputCatalogEntry();
        var dm = new DataModel();
        var ctx = new DataModelCapturingRenderContext(dm);

        var component = new DateTimeInputComponent
        {
            Id = "dt3",
            EnableDate = true,
            EnableTime = true,
        };

        var control = entry.Create(component, dm, ctx);
        var grid = Assert.IsType<Grid>(control);
        Assert.Equal(2, grid.ColumnDefinitions.Count);
        Assert.True(grid.ColumnDefinitions[0].Width.IsStar);
        Assert.True(grid.ColumnDefinitions[1].Width.IsStar);
        Assert.Single(grid.Children.OfType<CalendarDatePicker>());
        Assert.Single(grid.Children.OfType<TimePicker>());
    }

    [AvaloniaFact]
    public void Create_TimeOnly_ReturnsTimePicker()
    {
        var entry = new DateTimeInputCatalogEntry();
        var dm = new DataModel();
        var ctx = new DataModelCapturingRenderContext(dm);

        var component = new DateTimeInputComponent
        {
            Id = "dt4",
            EnableDate = false,
            EnableTime = true,
        };

        var control = entry.Create(component, dm, ctx);
        var timePicker = Assert.IsType<TimePicker>(control);
        Assert.Equal(HorizontalAlignment.Stretch, timePicker.HorizontalAlignment);
    }

    [AvaloniaTheory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-time")]
    public void Update_TimeOnly_NullEmptyOrInvalid_ClearsSelectedTime(string? clearedValue)
    {
        var entry = new DateTimeInputCatalogEntry();
        var dm = new DataModel();
        var ctx = new DataModelCapturingRenderContext(dm);
        DynamicValue path = DynamicValue.FromPath("/time");
        ctx.UpdateDataModel("/time", "14:30:00");
        var component = new DateTimeInputComponent
        {
            Id = "dt_time_clear",
            EnableDate = false,
            EnableTime = true,
            Value = path,
        };

        var picker = Assert.IsType<TimePicker>(entry.Create(component, dm, ctx));
        Assert.Equal(new TimeSpan(14, 30, 0), picker.SelectedTime);

        ctx.UpdateDataModel("/time", clearedValue);
        Assert.True(entry.Update(picker, component, dm, ctx));
        Assert.Null(picker.SelectedTime);

        // Re-selecting the previous value must write back to the data model.
        picker.SelectedTime = new TimeSpan(14, 30, 0);
        Assert.Equal("14:30:00", dm.Resolve(path));
    }

    [AvaloniaTheory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-date")]
    public void Update_DateAndTime_NullEmptyOrInvalid_ClearsBothPickers(string? clearedValue)
    {
        var entry = new DateTimeInputCatalogEntry();
        var dm = new DataModel();
        var ctx = new DataModelCapturingRenderContext(dm);
        DynamicValue path = DynamicValue.FromPath("/dt");
        ctx.UpdateDataModel("/dt", "2026-04-10T19:30:00");
        var component = new DateTimeInputComponent
        {
            Id = "dt_both_clear",
            EnableDate = true,
            EnableTime = true,
            Value = path,
        };

        var grid = Assert.IsType<Grid>(entry.Create(component, dm, ctx));
        var datePicker = grid.Children.OfType<CalendarDatePicker>().Single();
        var timePicker = grid.Children.OfType<TimePicker>().Single();
        Assert.NotNull(datePicker.SelectedDate);
        Assert.NotNull(timePicker.SelectedTime);

        ctx.UpdateDataModel("/dt", clearedValue);
        Assert.True(entry.Update(grid, component, dm, ctx));
        Assert.Null(datePicker.SelectedDate);
        Assert.Null(timePicker.SelectedTime);

        // Re-selecting the previous date and time must write back to the data model.
        datePicker.SelectedDate = new DateTime(2026, 4, 10);
        timePicker.SelectedTime = new TimeSpan(19, 30, 0);
        Assert.StartsWith("2026-04-10T19:30:00", dm.Resolve(path), StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public void Create_DateAndTime_WithInitialValue_SetsBothControls()
    {
        var entry = new DateTimeInputCatalogEntry();
        var dm = new DataModel();
        var ctx = new DataModelCapturingRenderContext(dm);

        var component = new DateTimeInputComponent
        {
            Id = "dt5",
            EnableDate = true,
            EnableTime = true,
            Value = DynamicValue.FromString("2026-04-10T19:30:00"),
        };

        var control = entry.Create(component, dm, ctx);
        var grid = Assert.IsType<Grid>(control);
        var datePicker = grid.Children.OfType<CalendarDatePicker>().Single();
        var timePicker = grid.Children.OfType<TimePicker>().Single();

        Assert.NotNull(datePicker.SelectedDate);
        Assert.Equal(new DateTime(2026, 4, 10), datePicker.SelectedDate!.Value.Date);
        Assert.Equal(new TimeSpan(19, 30, 0), timePicker.SelectedTime);
    }

    [AvaloniaFact]
    public void Update_DateOnly_UpdatesSelectedDate()
    {
        var entry = new DateTimeInputCatalogEntry();
        var dm = new DataModel();
        var ctx = new DataModelCapturingRenderContext(dm);

        var comp = new DateTimeInputComponent
        {
            Id = "dt6",
            EnableDate = true,
            Value = DynamicValue.FromString("2026-01-01"),
        };

        var control = entry.Create(comp, dm, ctx);

        var comp2 = new DateTimeInputComponent
        {
            Id = "dt6",
            EnableDate = true,
            Value = DynamicValue.FromString("2026-12-25"),
        };

        bool updated = entry.Update(control, comp2, dm, ctx);
        Assert.True(updated);

        var picker = Assert.IsType<CalendarDatePicker>(control);
        Assert.Equal(new DateTime(2026, 12, 25), picker.SelectedDate!.Value.Date);
    }

    [AvaloniaFact]
    public void Update_DateAndTime_WithChecks_UpdatesInPlace()
    {
        // Arrange — composite DateTimeInput wrapped in a check panel.
        var entry = new DateTimeInputCatalogEntry();
        var dm = new DataModel();
        var ctx = new DataModelCapturingRenderContext(dm);
        CheckRule[] checks = [new CheckRule { Condition = DynamicValue.FromBool(true), Message = "Required" }];
        var comp = new DateTimeInputComponent
        {
            Id = "dt_composite_checks",
            EnableDate = true,
            EnableTime = true,
            Value = DynamicValue.FromString("2026-01-01T08:00:00"),
            Checks = checks,
        };

        var control = entry.Create(comp, dm, ctx);
        var outerWrapper = Assert.IsType<StackPanel>(control);
        var innerGrid = Assert.IsType<Grid>(outerWrapper.Children[0]);
        var datePicker = innerGrid.Children.OfType<CalendarDatePicker>().Single();
        var timePicker = innerGrid.Children.OfType<TimePicker>().Single();

        // Act — update to a new date/time value.
        var comp2 = new DateTimeInputComponent
        {
            Id = "dt_composite_checks",
            EnableDate = true,
            EnableTime = true,
            Value = DynamicValue.FromString("2026-12-25T19:30:00"),
            Checks = checks,
        };
        bool updated = entry.Update(control, comp2, dm, ctx);

        // Assert — Update hits the composite branch and mutates inner pickers in place.
        Assert.True(updated);
        Assert.Equal(new DateTime(2026, 12, 25), datePicker.SelectedDate!.Value.Date);
        Assert.Equal(new TimeSpan(19, 30, 0), timePicker.SelectedTime);
    }

    [AvaloniaFact]
    public void Update_DateAndTime_WithFailingCheck_RefreshesErrorMessage()
    {
        // Arrange — composite DateTimeInput with a failing check on initial render.
        var entry = new DateTimeInputCatalogEntry();
        var dm = new DataModel();
        var ctx = new DataModelCapturingRenderContext(dm);
        var comp = new DateTimeInputComponent
        {
            Id = "dt_composite_errors",
            EnableDate = true,
            EnableTime = true,
            Checks = [new CheckRule { Condition = DynamicValue.FromBool(false), Message = "Initial error" }],
        };

        var control = entry.Create(comp, dm, ctx);
        var outerWrapper = Assert.IsType<StackPanel>(control);
        var initialCallout = Assert.IsType<Border>(outerWrapper.Children[1]);
        Assert.Equal("Initial error", Assert.IsType<TextBlock>(initialCallout.Child).Text);

        // Act — update swaps the check message.
        var comp2 = new DateTimeInputComponent
        {
            Id = "dt_composite_errors",
            EnableDate = true,
            EnableTime = true,
            Checks = [new CheckRule { Condition = DynamicValue.FromBool(false), Message = "Updated error" }],
        };
        bool updated = entry.Update(control, comp2, dm, ctx);

        // Assert — Update returned true and the visible error message reflects the new check.
        Assert.True(updated);
        var updatedCallout = Assert.IsType<Border>(outerWrapper.Children[1]);
        Assert.Equal("Updated error", Assert.IsType<TextBlock>(updatedCallout.Child).Text);
    }
}
