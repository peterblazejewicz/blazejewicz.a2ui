using System.Globalization;
using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Surfaces;

namespace Blazejewicz.A2Ui.Avalonia.Catalog.Entries;

/// <summary>Extracts a binding path from a <see cref="DynamicValue"/> using pattern matching.</summary>
internal static class DynamicValueExtensions
{
    public static string? GetBindingPath(this DynamicValue? value) =>
        value is DynamicValue.PathValue p ? p.DataPath : null;
}

/// <summary>A2UI "TextField" → TextBox with two-way data model binding.</summary>
public sealed class TextFieldCatalogEntry : ICatalogEntry
{
    private sealed class TextFieldBindingState(IRenderContext context, string? bindingPath, string componentId)
    {
        public IRenderContext Context { get; set; } = context;
        public string? BindingPath { get; set; } = bindingPath;
        public string ComponentId { get; set; } = componentId;
        public bool IsUpdating { get; set; }
        public bool IsNotifying { get; set; }
    }

    /// <inheritdoc />
    public string ComponentType => "TextField";

    /// <inheritdoc />
    public Control Create(A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (TextFieldComponent)component;
        var tb = new TextBox
        {
            Text = context.Resolve(typed.Value) ?? string.Empty,
            PlaceholderText = context.Resolve(typed.Placeholder),
            PasswordChar = typed.Variant is "obscured" ? '\u2022' : '\0',
            Tag = new TextFieldBindingState(context, typed.Value.GetBindingPath(), component.Id),
        };

        tb.PropertyChanged += (sender, args) =>
        {
            if (args.Property != TextBox.TextProperty)
            {
                return;
            }

            if (sender is TextBox box && box.Tag is TextFieldBindingState s)
            {
                if (s.IsUpdating)
                {
                    return;
                }

                s.IsNotifying = true;
                try
                {
                    InputHelper.NotifyValueChanged(s.Context, s.BindingPath, box.Text, s.ComponentId);
                }
                finally
                {
                    s.IsNotifying = false;
                }
            }
        };

        return CheckHelper.ApplyChecks(tb, component, context, label: context.Resolve(typed.Label));
    }

    /// <inheritdoc />
    public bool Update(Control existing, A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (TextFieldComponent)component;
        string? label = context.Resolve(typed.Label);
        bool needsWrapper = component.Checks is { Length: > 0 } || !string.IsNullOrEmpty(label);
        if (existing is not StackPanel && needsWrapper)
        {
            return false;
        }

        // Find the TextBox — either directly cached or inside a check/label wrapper StackPanel
        TextBox? tb = CheckHelper.FindInner<TextBox>(existing);
        if (tb is null)
        {
            return false;
        }

        if (tb.Tag is TextFieldBindingState state)
        {
            state.Context = context;
            state.BindingPath = typed.Value.GetBindingPath();
            state.ComponentId = component.Id;

            if (!tb.IsFocused && !state.IsNotifying)
            {
                state.IsUpdating = true;
                try
                {
                    tb.Text = context.Resolve(typed.Value) ?? string.Empty;
                }
                finally
                {
                    state.IsUpdating = false;
                }
            }
        }
        else if (!tb.IsFocused)
        {
            tb.Text = context.Resolve(typed.Value) ?? string.Empty;
        }

        tb.PlaceholderText = context.Resolve(typed.Placeholder);
        tb.PasswordChar = typed.Variant is "obscured" ? '\u2022' : '\0';

        if (existing is StackPanel wrapper)
        {
            CheckHelper.UpdateFieldLabel(wrapper, label);
            CheckHelper.UpdateChecks(wrapper, component, context, tb);
        }

        return true;
    }
}

/// <summary>
/// A2UI "DateTimeInput" → date picker, time picker, or both.
/// Respects <see cref="DateTimeInputComponent.EnableDate"/> (default false) and
/// <see cref="DateTimeInputComponent.EnableTime"/> (default false) to choose the control layout:
/// <list type="bullet">
///   <item>Both false → wrapper with optional label/validation only</item>
///   <item>Date only → <see cref="CalendarDatePicker"/>, output <c>yyyy-MM-dd</c></item>
///   <item>Date + time → 2-column <see cref="Grid"/> with CalendarDatePicker + TimePicker, output <c>yyyy-MM-ddTHH:mm:ss</c></item>
///   <item>Time only → <see cref="TimePicker"/>, output <c>HH:mm:ss</c></item>
/// </list>
/// </summary>
public sealed class DateTimeInputCatalogEntry : ICatalogEntry
{
    internal const string DateTimeTag = "__dateTime";

    private sealed class DateTimeBindingState(IRenderContext context, string? bindingPath, string componentId)
    {
        public IRenderContext Context { get; set; } = context;
        public string? BindingPath { get; set; } = bindingPath;
        public string ComponentId { get; set; } = componentId;
        public bool IsUpdating { get; set; }
        public bool IsNotifying { get; set; }
        public DateTime? LastSyncedDateTime { get; set; }
        public DateTime? LastSyncedDate { get; set; }
        public TimeSpan? LastSyncedTime { get; set; }
    }

    /// <inheritdoc />
    public string ComponentType => "DateTimeInput";

    /// <inheritdoc />
    public Control Create(A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (DateTimeInputComponent)component;
        bool enableDate = typed.EnableDate ?? false;
        bool enableTime = typed.EnableTime ?? false;
        string? bindingPath = typed.Value.GetBindingPath();
        string componentId = component.Id;
        var raw = context.Resolve(typed.Value);
        string? label = context.Resolve(typed.Label);

        Control inner = (enableDate, enableTime) switch
        {
            (true, true) => CreateDateTimePicker(raw, bindingPath, componentId, context),
            (false, true) => CreateTimePicker(raw, bindingPath, componentId, context),
            (true, false) => CreateDatePicker(raw, bindingPath, componentId, context),
            (false, false) => new StackPanel { Classes = { "DateTimeEmpty" }, Tag = DateTimeEmptyTag },
        };

        Control result = CheckHelper.ApplyChecks(inner, component, context, label: label);
        if (!string.IsNullOrEmpty(label))
        {
            AutomationProperties.SetName(result, label);
        }

        return result;
    }

    internal const string DateTimeEmptyTag = "__dateTimeEmpty";

    /// <inheritdoc />
    public bool Update(Control existing, A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (DateTimeInputComponent)component;
        bool enableDate = typed.EnableDate ?? false;
        bool enableTime = typed.EnableTime ?? false;
        var raw = context.Resolve(typed.Value);
        string? label = context.Resolve(typed.Label);

        bool isComposite = CheckHelper.FindInner<Grid>(existing, DateTimeTag) is not null;
        bool isEmpty = !isComposite && CheckHelper.FindInner<StackPanel>(existing, DateTimeEmptyTag) is not null;
        bool isTimeOnly = !isComposite && !isEmpty && CheckHelper.FindInner<TimePicker>(existing) is not null;
        bool isDateOnly = !isComposite && !isEmpty && !isTimeOnly && CheckHelper.FindInner<CalendarDatePicker>(existing) is not null;

        // If the mode changed, signal recreate
        if ((enableDate, enableTime) switch
        {
            (true, true) => !isComposite,
            (false, true) => !isTimeOnly,
            (true, false) => !isDateOnly,
            (false, false) => !isEmpty,
        })
        {
            return false;
        }

        if (isEmpty)
        {
            bool needsWrapper = component.Checks is { Length: > 0 } || !string.IsNullOrEmpty(label);
            if (needsWrapper && (existing is not StackPanel existingPanel || !existingPanel.Classes.Contains("ValidationField")))
            {
                return false;
            }

            if (existing is StackPanel emptyWrapper && emptyWrapper.Classes.Contains("ValidationField"))
            {
                CheckHelper.UpdateFieldLabel(emptyWrapper, label);
                CheckHelper.UpdateChecks(emptyWrapper, component, context);
            }

            ApplyLabelName(existing, typed, context);
            return true;
        }

        // Date + time composite grid
        if (CheckHelper.FindInner<Grid>(existing, DateTimeTag) is { } grid)
        {
            if (existing is not StackPanel && (component.Checks is { Length: > 0 } || !string.IsNullOrEmpty(label)))
            {
                return false;
            }

            var datePicker = grid.Children.OfType<CalendarDatePicker>().FirstOrDefault();
            var timePicker = grid.Children.OfType<TimePicker>().FirstOrDefault();
            if (datePicker is null || timePicker is null)
            {
                return false;
            }

            var dateState = datePicker.Tag as DateTimeBindingState;
            if (dateState is not null)
            {
                dateState.Context = context;
                dateState.BindingPath = typed.Value.GetBindingPath();
                dateState.ComponentId = component.Id;
            }

            if (!datePicker.IsFocused && !timePicker.IsFocused && dateState?.IsNotifying != true)
            {
                if (string.IsNullOrWhiteSpace(raw))
                {
                    if (dateState is not null)
                    {
                        dateState.IsUpdating = true;
                    }

                    try
                    {
                        datePicker.SelectedDate = null;
                        timePicker.SelectedTime = null;
                        if (dateState is not null)
                        {
                            dateState.LastSyncedDateTime = null;
                        }
                    }
                    finally
                    {
                        if (dateState is not null)
                        {
                            dateState.IsUpdating = false;
                        }
                    }
                }
                else if (DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dto))
                {
                    if (dateState is not null)
                    {
                        dateState.IsUpdating = true;
                    }

                    try
                    {
                        DateTime syncedDate = dto.DateTime.Date;
                        TimeSpan syncedTime = dto.DateTime.TimeOfDay;
                        datePicker.SelectedDate = syncedDate;
                        timePicker.SelectedTime = syncedTime;
                        if (dateState is not null)
                        {
                            dateState.LastSyncedDateTime = new DateTime(syncedDate.Ticks + syncedTime.Ticks);
                        }
                    }
                    finally
                    {
                        if (dateState is not null)
                        {
                            dateState.IsUpdating = false;
                        }
                    }
                }
            }

            datePicker.PlaceholderText = "Select date";
            ApplyLabelName(existing, typed, context);

            if (existing is StackPanel compositeWrapper)
            {
                CheckHelper.UpdateFieldLabel(compositeWrapper, label);
                CheckHelper.UpdateChecks(compositeWrapper, component, context, grid);
            }

            return true;
        }

        if (existing is not StackPanel && (component.Checks is { Length: > 0 } || !string.IsNullOrEmpty(label)))
        {
            return false;
        }

        // Time only
        if (CheckHelper.FindInner<TimePicker>(existing) is { } tp)
        {
            var tpState = tp.Tag as DateTimeBindingState;
            if (tpState is not null)
            {
                tpState.Context = context;
                tpState.BindingPath = typed.Value.GetBindingPath();
                tpState.ComponentId = component.Id;
            }

            if (!tp.IsFocused && tpState?.IsNotifying != true)
            {
                if (string.IsNullOrWhiteSpace(raw))
                {
                    if (tpState is not null)
                    {
                        tpState.IsUpdating = true;
                    }

                    try
                    {
                        tp.SelectedTime = null;
                        if (tpState is not null)
                        {
                            tpState.LastSyncedTime = null;
                        }
                    }
                    finally
                    {
                        if (tpState is not null)
                        {
                            tpState.IsUpdating = false;
                        }
                    }
                }
                else if (TimeSpan.TryParse(raw, CultureInfo.InvariantCulture, out var ts))
                {
                    if (tpState is not null)
                    {
                        tpState.IsUpdating = true;
                    }

                    try
                    {
                        tp.SelectedTime = ts;
                        if (tpState is not null)
                        {
                            tpState.LastSyncedTime = ts;
                        }
                    }
                    finally
                    {
                        if (tpState is not null)
                        {
                            tpState.IsUpdating = false;
                        }
                    }
                }
            }

            if (existing is StackPanel tpWrapper)
            {
                CheckHelper.UpdateFieldLabel(tpWrapper, label);
                CheckHelper.UpdateChecks(tpWrapper, component, context, tp);
            }

            ApplyLabelName(existing, typed, context);

            return true;
        }

        // Date only
        CalendarDatePicker? picker = CheckHelper.FindInner<CalendarDatePicker>(existing);
        if (picker is null)
        {
            return false;
        }

        var pickerState = picker.Tag as DateTimeBindingState;
        if (pickerState is not null)
        {
            pickerState.Context = context;
            pickerState.BindingPath = typed.Value.GetBindingPath();
            pickerState.ComponentId = component.Id;
        }

        if (!picker.IsFocused && pickerState?.IsNotifying != true)
        {
            if (pickerState is not null)
            {
                pickerState.IsUpdating = true;
            }

            try
            {
                DateTime? syncedDate =
                    raw is not null && DateOnly.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                        ? date.ToDateTime(TimeOnly.MinValue)
                        : null;
                picker.SelectedDate = syncedDate;
                if (pickerState is not null)
                {
                    pickerState.LastSyncedDate = syncedDate;
                }
            }
            finally
            {
                if (pickerState is not null)
                {
                    pickerState.IsUpdating = false;
                }
            }
        }

        picker.PlaceholderText = "Select date";
        ApplyLabelName(existing, typed, context);

        if (existing is StackPanel wrapper)
        {
            CheckHelper.UpdateFieldLabel(wrapper, label);
            CheckHelper.UpdateChecks(wrapper, component, context, picker);
        }

        return true;
    }

    private static void ApplyLabelName(Control control, DateTimeInputComponent typed, IRenderContext context)
    {
        string? explicitLabel = typed.Accessibility?.Label is not null
            ? context.Resolve(typed.Accessibility.Label)
            : null;
        if (!string.IsNullOrEmpty(explicitLabel))
        {
            return;
        }

        string? label = context.Resolve(typed.Label);
        AutomationProperties.SetName(control, string.IsNullOrEmpty(label) ? null : label);
    }

    private static CalendarDatePicker CreateDatePicker(
        string? raw,
        string? bindingPath,
        string componentId,
        IRenderContext ctx
    )
    {
        var state = new DateTimeBindingState(ctx, bindingPath, componentId);
        var picker = new CalendarDatePicker
        {
            PlaceholderText = "Select date",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Tag = state,
        };

        if (raw is not null && DateOnly.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            DateTime syncedDate = date.ToDateTime(TimeOnly.MinValue);
            picker.SelectedDate = syncedDate;
            state.LastSyncedDate = syncedDate;
        }

        picker.SelectedDateChanged += (_, _) =>
        {
            if (picker.Tag is DateTimeBindingState s && !s.IsUpdating)
            {
                if (s.LastSyncedDate == picker.SelectedDate)
                {
                    return;
                }

                s.LastSyncedDate = picker.SelectedDate;
                s.IsNotifying = true;
                try
                {
                    string? isoDate = picker.SelectedDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                    InputHelper.NotifyValueChanged(s.Context, s.BindingPath, isoDate, s.ComponentId);
                }
                finally
                {
                    s.IsNotifying = false;
                }
            }
        };

        return picker;
    }

    private static Grid CreateDateTimePicker(
        string? raw,
        string? bindingPath,
        string componentId,
        IRenderContext ctx
    )
    {
        var state = new DateTimeBindingState(ctx, bindingPath, componentId);
        var datePicker = new CalendarDatePicker
        {
            PlaceholderText = "Select date",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Tag = state,
        };
        var timePicker = new TimePicker
        {
            ClockIdentifier = "24HourClock",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };

        if (raw is not null && DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dto))
        {
            DateTime syncedDate = dto.DateTime.Date;
            TimeSpan syncedTime = dto.DateTime.TimeOfDay;
            datePicker.SelectedDate = syncedDate;
            timePicker.SelectedTime = syncedTime;
            state.LastSyncedDateTime = new DateTime(syncedDate.Ticks + syncedTime.Ticks);
        }

        void NotifyCombined()
        {
            if (datePicker.Tag is not DateTimeBindingState s || s.IsUpdating)
            {
                return;
            }

            var d = datePicker.SelectedDate;
            var t = timePicker.SelectedTime;
            if (d is null && t is null)
            {
                if (s.LastSyncedDateTime is null)
                {
                    return;
                }

                s.LastSyncedDateTime = null;
                s.IsNotifying = true;
                try
                {
                    InputHelper.NotifyValueChanged(s.Context, s.BindingPath, (string?)null, s.ComponentId);
                }
                finally
                {
                    s.IsNotifying = false;
                }

                return;
            }

            var dateVal = d?.Date ?? DateTime.Today;
            var timeVal = t ?? TimeSpan.Zero;
            DateTime combined = new(dateVal.Ticks + timeVal.Ticks);
            if (s.LastSyncedDateTime == combined)
            {
                return;
            }

            s.LastSyncedDateTime = combined;
            s.IsNotifying = true;
            try
            {
                string iso = combined.ToString(
                    "yyyy-MM-ddTHH:mm:ss",
                    CultureInfo.InvariantCulture
                );
                InputHelper.NotifyValueChanged(s.Context, s.BindingPath, iso, s.ComponentId);
            }
            finally
            {
                s.IsNotifying = false;
            }
        }

        datePicker.SelectedDateChanged += (_, _) => NotifyCombined();
        timePicker.SelectedTimeChanged += (_, _) => NotifyCombined();

        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            Classes = { "DateTimeComposite" },
            Tag = DateTimeTag,
        };
        Grid.SetColumn(datePicker, 0);
        Grid.SetColumn(timePicker, 1);
        grid.Children.Add(datePicker);
        grid.Children.Add(timePicker);
        return grid;
    }

    private static TimePicker CreateTimePicker(string? raw, string? bindingPath, string componentId, IRenderContext ctx)
    {
        var state = new DateTimeBindingState(ctx, bindingPath, componentId);
        var timePicker = new TimePicker
        {
            ClockIdentifier = "24HourClock",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Tag = state,
        };

        if (raw is not null && TimeSpan.TryParse(raw, CultureInfo.InvariantCulture, out var ts))
        {
            timePicker.SelectedTime = ts;
            state.LastSyncedTime = ts;
        }

        timePicker.SelectedTimeChanged += (_, _) =>
        {
            if (timePicker.Tag is DateTimeBindingState s && !s.IsUpdating)
            {
                if (s.LastSyncedTime == timePicker.SelectedTime)
                {
                    return;
                }

                s.LastSyncedTime = timePicker.SelectedTime;
                s.IsNotifying = true;
                try
                {
                    string? isoTime = timePicker.SelectedTime?.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture);
                    InputHelper.NotifyValueChanged(s.Context, s.BindingPath, isoTime, s.ComponentId);
                }
                finally
                {
                    s.IsNotifying = false;
                }
            }
        };

        return timePicker;
    }
}

/// <summary>
/// A2UI "ChoicePicker" → orthogonal variant/displayStyle/filterable control matrix.
/// - mutuallyExclusive (default) + checkbox (default): StackPanel of RadioButton.
/// - multipleSelection + checkbox (default): StackPanel of plain CheckBox.
/// - mutuallyExclusive / multipleSelection + chips: WrapPanel of ToggleButton.chip.
/// - filterable = true: prepends a case-insensitive substring filter TextBox.
/// Value is always a DynamicStringList (array of selected values).
/// </summary>
public sealed class ChoicePickerCatalogEntry : ICatalogEntry
{
    private const string FilterBoxTag = "__choiceFilter";
    private const string FilterPlaceholder = "Filter options...";

    private static int s_groupCounter;

    private sealed class ChoicePickerBindingState(
        IRenderContext context,
        string? bindingPath,
        string componentId,
        bool isMultiple,
        bool isChips,
        bool isFilterable
    )
    {
        public IRenderContext Context { get; set; } = context;
        public string? BindingPath { get; set; } = bindingPath;
        public string ComponentId { get; set; } = componentId;
        public bool IsMultiple { get; } = isMultiple;
        public bool IsChips { get; } = isChips;
        public bool IsFilterable { get; } = isFilterable;
        public string GroupName { get; } =
            $"a2ui-cp-{componentId}-{Interlocked.Increment(ref s_groupCounter).ToString(CultureInfo.InvariantCulture)}";
        public (string? Label, string Value)[] ResolvedOptions { get; set; } = [];
        public HashSet<string> SelectedValues { get; set; } = new(StringComparer.Ordinal);
        public string FilterText { get; set; } = string.Empty;
        public bool IsUpdating { get; set; }
        public bool IsNotifying { get; set; }
    }

    /// <inheritdoc />
    public string ComponentType => "ChoicePicker";

    /// <inheritdoc />
    public Control Create(A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (ChoicePickerComponent)component;
        string? bindingPath = typed.Value.GetBindingPath();
        string componentId = component.Id;
        bool isMultiple = string.Equals(typed.Variant, "multipleSelection", StringComparison.OrdinalIgnoreCase);
        bool isChips = string.Equals(typed.DisplayStyle, "chips", StringComparison.OrdinalIgnoreCase);
        bool isFilterable = typed.Filterable is true;
        (string? Label, string Value)[] resolvedOptions = ResolveOptions(typed.Options, context);
        HashSet<string> currentValues = ResolveCurrentValues(typed.Value, context);
        string? label = context.Resolve(typed.Label);

        var state = new ChoicePickerBindingState(context, bindingPath, componentId, isMultiple, isChips, isFilterable)
        {
            ResolvedOptions = resolvedOptions,
            SelectedValues = currentValues,
        };

        Panel optionsHost = isChips
            ? CreateChipsHost(state)
            : CreateOptionsStackHost(state);

        PopulateOptionsHost(optionsHost, state);

        Control body;
        if (isFilterable)
        {
            var filterBox = new TextBox
            {
                PlaceholderText = FilterPlaceholder,
                Tag = FilterBoxTag,
                Classes = { "choice-filter" },
            };
            AutomationProperties.SetName(filterBox, "Filter options");

            filterBox.PropertyChanged += (_, args) =>
            {
                if (args.Property != TextBox.TextProperty || state.IsUpdating)
                {
                    return;
                }

                state.FilterText = filterBox.Text ?? string.Empty;
                state.IsUpdating = true;
                try
                {
                    PopulateOptionsHost(optionsHost, state);
                }
                finally
                {
                    state.IsUpdating = false;
                }
            };

            var bodyPanel = new StackPanel
            {
                Orientation = Orientation.Vertical,
                Classes = { "ChoicePickerBody" },
                Tag = state,
            };
            bodyPanel.Children.Add(filterBox);
            bodyPanel.Children.Add(optionsHost);
            body = bodyPanel;
        }
        else
        {
            optionsHost.Tag = state;
            body = optionsHost;
        }

        Control result = CheckHelper.ApplyChecks(body, component, context, label: label);
        if (!string.IsNullOrEmpty(label))
        {
            AutomationProperties.SetName(result, label);
        }

        return result;
    }

    /// <inheritdoc />
    public bool Update(Control existing, A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (ChoicePickerComponent)component;
        bool isMultiple = string.Equals(typed.Variant, "multipleSelection", StringComparison.OrdinalIgnoreCase);
        bool isChips = string.Equals(typed.DisplayStyle, "chips", StringComparison.OrdinalIgnoreCase);
        bool isFilterable = typed.Filterable is true;
        string? label = context.Resolve(typed.Label);
        bool needsWrapper = component.Checks is { Length: > 0 } || !string.IsNullOrEmpty(label);

        (Control? body, ChoicePickerBindingState? state) = FindBodyAndState(existing);
        if (body is null || state is null)
        {
            return false;
        }

        if (
            state.IsMultiple != isMultiple
            || state.IsChips != isChips
            || state.IsFilterable != isFilterable
            || (needsWrapper && ReferenceEquals(existing, body))
        )
        {
            return false;
        }

        (string? Label, string Value)[] desiredOptions = ResolveOptions(typed.Options, context);
        HashSet<string> currentValues = ResolveCurrentValues(typed.Value, context);

        state.Context = context;
        state.BindingPath = typed.Value.GetBindingPath();
        state.ComponentId = typed.Id;

        if (!state.IsNotifying)
        {
            state.IsUpdating = true;
            try
            {
                bool optionsChanged = !OptionsEqual(state.ResolvedOptions, desiredOptions);
                state.ResolvedOptions = desiredOptions;
                state.SelectedValues = currentValues;

                Panel? optionsHost = ResolveOptionsHost(body);
                if (optionsHost is null)
                {
                    return false;
                }

                if (optionsChanged)
                {
                    PopulateOptionsHost(optionsHost, state);
                }
                else
                {
                    SyncOptionSelection(optionsHost, state);
                }
            }
            finally
            {
                state.IsUpdating = false;
            }
        }

        if (existing is StackPanel wrapper && !ReferenceEquals(wrapper, body))
        {
            CheckHelper.UpdateFieldLabel(wrapper, label);
            CheckHelper.UpdateChecks(wrapper, component, context, body);
        }

        AutomationProperties.SetName(existing, string.IsNullOrEmpty(label) ? null : label);

        return true;
    }

    private static (Control? Body, ChoicePickerBindingState? State) FindBodyAndState(Control existing)
    {
        if (existing.Tag is ChoicePickerBindingState directState)
        {
            return (existing, directState);
        }

        if (existing is StackPanel outer)
        {
            foreach (Control child in outer.Children)
            {
                if (child.Tag is ChoicePickerBindingState childState)
                {
                    return (child, childState);
                }
            }
        }

        return (null, null);
    }

    private static Panel? ResolveOptionsHost(Control body) =>
        body switch
        {
            WrapPanel wrap => wrap,
            StackPanel stack when stack.Classes.Contains("ChoiceOptions") => stack,
            StackPanel bodyPanel => bodyPanel.Children.OfType<Panel>().FirstOrDefault(
                static p => p is WrapPanel || p.Classes.Contains("ChoiceOptions")
            ),
            _ => null,
        };

    private static WrapPanel CreateChipsHost(ChoicePickerBindingState state)
    {
        var panel = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            Classes = { "ChoiceChips" },
        };

        panel.AddHandler(
            ToggleButton.IsCheckedChangedEvent,
            (_, args) =>
            {
                if (state.IsUpdating || args.Source is not ToggleButton changed)
                {
                    return;
                }

                HandleOptionToggle(state, changed, panel.Children.OfType<ToggleButton>());
            },
            RoutingStrategies.Bubble
        );

        return panel;
    }

    private static StackPanel CreateOptionsStackHost(ChoicePickerBindingState state)
    {
        var panel = new StackPanel
        {
            Orientation = Orientation.Vertical,
            Classes = { "ChoiceOptions" },
        };

        panel.AddHandler(
            ToggleButton.IsCheckedChangedEvent,
            (_, args) =>
            {
                if (state.IsUpdating || args.Source is not ToggleButton changed)
                {
                    return;
                }

                if (state.IsMultiple)
                {
                    HandleOptionToggle(state, changed, panel.Children.OfType<CheckBox>());
                }
                else if (changed is RadioButton rb && rb.IsChecked == true && rb.Tag is string selectedVal)
                {
                    state.SelectedValues = new HashSet<string>(StringComparer.Ordinal) { selectedVal };
                    NotifySelectionChanged(state, [selectedVal]);
                }
            },
            RoutingStrategies.Bubble
        );

        return panel;
    }

    private static void HandleOptionToggle(
        ChoicePickerBindingState state,
        ToggleButton changed,
        IEnumerable<ToggleButton> siblings
    )
    {
        if (changed.Tag is not string changedVal)
        {
            return;
        }

        if (state.IsMultiple)
        {
            if (changed.IsChecked == true)
            {
                state.SelectedValues.Add(changedVal);
            }
            else
            {
                state.SelectedValues.Remove(changedVal);
            }

            string[] ordered = GetOrderedSelection(state);
            NotifySelectionChanged(state, ordered);
            return;
        }

        // Single-select chips: checking a chip unchecks siblings; unchecking clears selection.
        if (changed.IsChecked == true)
        {
            state.IsUpdating = true;
            try
            {
                foreach (ToggleButton sibling in siblings)
                {
                    if (!ReferenceEquals(sibling, changed) && sibling.IsChecked == true)
                    {
                        sibling.IsChecked = false;
                    }
                }
            }
            finally
            {
                state.IsUpdating = false;
            }

            state.SelectedValues = new HashSet<string>(StringComparer.Ordinal) { changedVal };
            NotifySelectionChanged(state, [changedVal]);
        }
        else if (state.SelectedValues.Contains(changedVal))
        {
            state.SelectedValues.Remove(changedVal);
            NotifySelectionChanged(state, []);
        }
    }

    private static string[] GetOrderedSelection(ChoicePickerBindingState state)
    {
        List<string> ordered = [];
        HashSet<string> emitted = new(StringComparer.Ordinal);
        foreach ((_, string val) in state.ResolvedOptions)
        {
            if (state.SelectedValues.Contains(val) && emitted.Add(val))
            {
                ordered.Add(val);
            }
        }

        foreach (string val in state.SelectedValues)
        {
            if (emitted.Add(val))
            {
                ordered.Add(val);
            }
        }

        return [.. ordered];
    }

    private static void PopulateOptionsHost(Panel optionsHost, ChoicePickerBindingState state)
    {
        bool previousUpdating = state.IsUpdating;
        state.IsUpdating = true;
        try
        {
            optionsHost.Children.Clear();
            bool hasFilter = !string.IsNullOrWhiteSpace(state.FilterText);
            string trimmedFilter = hasFilter ? state.FilterText.Trim() : string.Empty;

            foreach ((string? label, string val) in state.ResolvedOptions)
            {
                string displayLabel = label ?? val;
                if (
                    hasFilter
                    && !displayLabel.Contains(trimmedFilter, StringComparison.OrdinalIgnoreCase)
                    && !val.Contains(trimmedFilter, StringComparison.OrdinalIgnoreCase)
                )
                {
                    continue;
                }

                bool isSelected = state.SelectedValues.Contains(val);
                if (state.IsChips)
                {
                    var chip = new ToggleButton
                    {
                        Content = displayLabel,
                        Tag = val,
                        IsChecked = isSelected,
                        Margin = new Thickness(2),
                    };
                    chip.Classes.Add("chip");
                    optionsHost.Children.Add(chip);
                }
                else if (state.IsMultiple)
                {
                    optionsHost.Children.Add(
                        new CheckBox
                        {
                            Content = displayLabel,
                            Tag = val,
                            IsChecked = isSelected,
                        }
                    );
                }
                else
                {
                    optionsHost.Children.Add(
                        new RadioButton
                        {
                            Content = displayLabel,
                            Tag = val,
                            GroupName = state.GroupName,
                            IsChecked = isSelected,
                        }
                    );
                }
            }
        }
        finally
        {
            state.IsUpdating = previousUpdating;
        }
    }

    private static void SyncOptionSelection(Panel optionsHost, ChoicePickerBindingState state)
    {
        foreach (ToggleButton toggle in optionsHost.Children.OfType<ToggleButton>())
        {
            bool shouldCheck = toggle.Tag is string val && state.SelectedValues.Contains(val);
            if (toggle.IsChecked != shouldCheck)
            {
                toggle.IsChecked = shouldCheck;
            }
        }
    }

    private static bool OptionsEqual((string? Label, string Value)[] left, (string? Label, string Value)[] right)
    {
        if (left.Length != right.Length)
        {
            return false;
        }

        for (int i = 0; i < left.Length; i++)
        {
            if (
                !string.Equals(left[i].Label, right[i].Label, StringComparison.Ordinal)
                || !string.Equals(left[i].Value, right[i].Value, StringComparison.Ordinal)
            )
            {
                return false;
            }
        }

        return true;
    }

    private static (string? Label, string Value)[] ResolveOptions(ChoiceOption[]? options, IRenderContext ctx) =>
        options is { } opts ? [.. opts.Select(o => (ctx.Resolve(o.Label), o.Value))] : [];

    private static void NotifySelectionChanged(ChoicePickerBindingState s, string[] selected)
    {
        if (s.IsUpdating)
        {
            return;
        }

        s.IsNotifying = true;
        try
        {
            JsonElement jsonArray = InputValueCodec.EncodeStringArray(selected);
            InputHelper.NotifyValueChanged(s.Context, s.BindingPath, jsonArray, s.ComponentId);
        }
        finally
        {
            s.IsNotifying = false;
        }
    }

    /// <summary>
    /// Resolve the current selected values from the data model.
    /// The value is a DynamicStringList — it may be a JSON array literal or a bound path.
    /// </summary>
    private static HashSet<string> ResolveCurrentValues(DynamicValue? value, IRenderContext ctx)
    {
        if (value is null)
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }

        if (value is DynamicValue.ArrayValue { Value: var arr })
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            foreach (JsonElement el in arr.EnumerateArray())
            {
                if (el.ValueKind == JsonValueKind.String && el.GetString() is { } str)
                {
                    set.Add(str);
                }
            }

            return set;
        }

        string? resolved = ctx.Resolve(value);
        if (resolved is null)
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }

        if (resolved.StartsWith('['))
        {
            try
            {
                string[]? items = JsonSerializer.Deserialize(
                    resolved,
                    A2UiJsonSerializerContext.Default.StringArray
                );
                return items is not null
                    ? new HashSet<string>(items, StringComparer.Ordinal)
                    : new HashSet<string>(StringComparer.Ordinal);
            }
            catch (JsonException)
            {
                return new HashSet<string>(StringComparer.Ordinal) { resolved };
            }
        }

        return new HashSet<string>(StringComparer.Ordinal) { resolved };
    }
}

/// <summary>A2UI "CheckBox" → CheckBox control.</summary>
public sealed class CheckBoxCatalogEntry : ICatalogEntry
{
    private sealed class CheckBoxBindingState(IRenderContext context, string? bindingPath, string componentId)
    {
        public IRenderContext Context { get; set; } = context;
        public string? BindingPath { get; set; } = bindingPath;
        public string ComponentId { get; set; } = componentId;
        public bool IsUpdating { get; set; }
        public bool IsNotifying { get; set; }
    }

    /// <inheritdoc />
    public string ComponentType => "CheckBox";

    /// <inheritdoc />
    public Control Create(A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (CheckBoxComponent)component;
        bool isChecked = BuiltInFunctions.CoerceDynamicBoolean(context.Resolve(typed.Value));
        var cb = new CheckBox
        {
            Content = context.Resolve(component.Label),
            IsChecked = isChecked,
            Tag = new CheckBoxBindingState(context, typed.Value.GetBindingPath(), component.Id),
        };

        cb.IsCheckedChanged += (sender, _) =>
        {
            if (sender is CheckBox box && box.Tag is CheckBoxBindingState s)
            {
                if (s.IsUpdating)
                {
                    return;
                }

                s.IsNotifying = true;
                try
                {
                    bool checkedVal = box.IsChecked == true;
                    JsonElement jsonBool = InputValueCodec.EncodeBoolean(checkedVal);
                    InputHelper.NotifyValueChanged(
                        s.Context,
                        s.BindingPath,
                        jsonBool,
                        s.ComponentId
                    );
                }
                finally
                {
                    s.IsNotifying = false;
                }
            }
        };

        return CheckHelper.ApplyChecks(cb, component, context);
    }

    /// <inheritdoc />
    public bool Update(Control existing, A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        if (existing is not StackPanel && component.Checks is { Length: > 0 })
        {
            return false;
        }

        var typed = (CheckBoxComponent)component;
        CheckBox? cb = CheckHelper.FindInner<CheckBox>(existing);
        if (cb is null)
        {
            return false;
        }

        if (cb.Tag is CheckBoxBindingState state)
        {
            state.Context = context;
            state.BindingPath = typed.Value.GetBindingPath();
            state.ComponentId = component.Id;

            if (!cb.IsFocused && !state.IsNotifying)
            {
                state.IsUpdating = true;
                try
                {
                    cb.IsChecked = BuiltInFunctions.CoerceDynamicBoolean(context.Resolve(typed.Value));
                }
                finally
                {
                    state.IsUpdating = false;
                }
            }
        }
        else if (!cb.IsFocused)
        {
            cb.IsChecked = BuiltInFunctions.CoerceDynamicBoolean(context.Resolve(typed.Value));
        }

        cb.Content = context.Resolve(component.Label);

        if (existing is StackPanel wrapper)
        {
            CheckHelper.UpdateChecks(wrapper, component, context);
        }

        return true;
    }
}

/// <summary>A2UI "Slider" → header row (label + live numeric readout) above Slider control.</summary>
public sealed class SliderCatalogEntry : ICatalogEntry
{
    internal const string HeaderTag = "__sliderHeader";
    private const string ValueReadoutTag = "__sliderValue";

    private sealed class SliderBindingState(
        IRenderContext context,
        string? bindingPath,
        string componentId,
        TextBlock valueReadout
    )
    {
        public IRenderContext Context { get; set; } = context;
        public string? BindingPath { get; set; } = bindingPath;
        public string ComponentId { get; set; } = componentId;
        public TextBlock ValueReadout { get; } = valueReadout;
        public bool IsUpdating { get; set; }
        public bool IsNotifying { get; set; }
    }

    /// <inheritdoc />
    public string ComponentType => "Slider";

    /// <inheritdoc />
    public Control Create(A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (SliderComponent)component;
        double.TryParse(
            context.Resolve(typed.Value),
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out double val
        );

        var valueReadout = new TextBlock
        {
            Text = FormatValue(val),
            Classes = { "SliderValue" },
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Tag = ValueReadoutTag,
        };

        var header = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            Tag = HeaderTag,
        };
        Grid.SetColumn(valueReadout, 1);
        header.Children.Add(valueReadout);

        string? label = context.Resolve(typed.Label);
        UpdateHeaderLabel(header, label);

        var state = new SliderBindingState(context, typed.Value.GetBindingPath(), component.Id, valueReadout);
        var slider = new Slider
        {
            Tag = state,
        };
        ApplySliderRangeAndTicks(slider, typed, context);
        slider.Value = val;
        valueReadout.Text = FormatValue(slider.Value);

        slider.ValueChanged += (_, args) => valueReadout.Text = FormatValue(args.NewValue);

        // Fire on thumb drag complete, not on every pixel move
        slider.AddHandler(
            Thumb.DragCompletedEvent,
            (_, _) =>
            {
                if (slider.Tag is SliderBindingState s && !s.IsUpdating)
                {
                    s.IsNotifying = true;
                    try
                    {
                        JsonElement jsonNum = InputValueCodec.EncodeNumber(slider.Value);
                        InputHelper.NotifyValueChanged(
                            s.Context,
                            s.BindingPath,
                            jsonNum,
                            s.ComponentId
                        );
                    }
                    finally
                    {
                        s.IsNotifying = false;
                    }
                }
            },
            RoutingStrategies.Bubble
        );

        Control result = CheckHelper.ApplyChecks(slider, component, context, headerControl: header);
        if (!string.IsNullOrEmpty(label))
        {
            AutomationProperties.SetName(result, label);
        }

        return result;
    }

    /// <inheritdoc />
    public bool Update(Control existing, A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        if (existing is not StackPanel)
        {
            return false;
        }

        var typed = (SliderComponent)component;
        Slider? s = CheckHelper.FindInner<Slider>(existing);
        if (s is null)
        {
            return false;
        }

        SliderBindingState? state = s.Tag as SliderBindingState;
        if (state is not null)
        {
            state.Context = context;
            state.BindingPath = typed.Value.GetBindingPath();
            state.ComponentId = component.Id;
        }

        if (state?.IsNotifying != true)
        {
            if (state is not null)
            {
                state.IsUpdating = true;
            }

            try
            {
                ApplySliderRangeAndTicks(s, typed, context);

                if (
                    !s.IsFocused
                    && double.TryParse(
                        context.Resolve(typed.Value),
                        NumberStyles.Float,
                        CultureInfo.InvariantCulture,
                        out double val
                    )
                )
                {
                    s.Value = val;
                }

                if (state is not null)
                {
                    state.ValueReadout.Text = FormatValue(s.Value);
                }
            }
            finally
            {
                if (state is not null)
                {
                    state.IsUpdating = false;
                }
            }
        }

        if (existing is StackPanel wrapper)
        {
            string? label = context.Resolve(typed.Label);
            if (CheckHelper.FindInner<Grid>(wrapper, HeaderTag) is { } header)
            {
                UpdateHeaderLabel(header, label);
            }

            AutomationProperties.SetName(wrapper, string.IsNullOrEmpty(label) ? null : label);

            CheckHelper.UpdateChecks(wrapper, component, context, s);
        }

        return true;
    }

    private static string FormatValue(double value)
    {
        if (Math.Abs(value) < 1000)
        {
            double rounded = Math.Round(value, 2, MidpointRounding.AwayFromZero);
            return (rounded == 0 ? 0 : rounded).ToString("0.##", CultureInfo.InvariantCulture);
        }

        return value.ToString("G", CultureInfo.InvariantCulture);
    }

    private static void UpdateHeaderLabel(Grid header, string? label)
    {
        TextBlock? existing = header.Children.OfType<TextBlock>().FirstOrDefault(
            static tb => tb.Classes.Contains("FieldLabel")
        );
        if (string.IsNullOrEmpty(label))
        {
            if (existing is not null)
            {
                header.Children.Remove(existing);
            }

            return;
        }

        if (existing is not null)
        {
            existing.Text = label;
        }
        else
        {
            var labelBlock = new TextBlock
            {
                Text = label,
                Classes = { "FieldLabel" },
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(labelBlock, 0);
            header.Children.Insert(0, labelBlock);
        }
    }

    private static void ApplySliderRangeAndTicks(Slider slider, SliderComponent typed, IRenderContext context)
    {
        double.TryParse(
            context.Resolve(typed.Min),
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out double min
        );
        double max = 100;
        if (context.Resolve(typed.Max) is { } maxStr)
        {
            double.TryParse(maxStr, NumberStyles.Float, CultureInfo.InvariantCulture, out max);
        }

        slider.Minimum = min;
        slider.Maximum = max;

        double? steps = null;
        if (
            context.Resolve(typed.Steps) is { } stepsStr
            && double.TryParse(stepsStr, NumberStyles.Float, CultureInfo.InvariantCulture, out double stepsVal)
        )
        {
            steps = stepsVal;
        }

        if (steps is > 0 && max > min)
        {
            slider.TickFrequency = (max - min) / steps.Value;
            slider.IsSnapToTickEnabled = true;
        }
        else
        {
            slider.IsSnapToTickEnabled = false;
        }
    }
}
