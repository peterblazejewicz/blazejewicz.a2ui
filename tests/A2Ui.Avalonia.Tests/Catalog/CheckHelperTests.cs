using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Blazejewicz.A2Ui.Avalonia.Catalog;
using Blazejewicz.A2Ui.Avalonia.Catalog.Entries;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Core.Validation;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Blazejewicz.A2Ui.Avalonia.Tests.Catalog;

/// <summary>
/// Unit tests for <see cref="CheckHelper"/>.
/// </summary>
public sealed class CheckHelperTests
{
    // ── Helpers ──────────────────────────────────────────────────────────

    /// <summary>
    /// A render context that resolves <see cref="DynamicValue"/> string literals directly,
    /// letting tests control pass/fail by using "true" or any other string.
    /// </summary>
    private static MockRenderContext MakeCtx() => new(new DataModel());

    private static CheckRule PassingCheck(string message = "ok") =>
        new() { Condition = DynamicValue.FromString("true"), Message = message };

    private static CheckRule FailingCheck(string message = "Fail message") =>
        new() { Condition = DynamicValue.FromString("false"), Message = message };

    private static TextFieldComponent MakeComponent(CheckRule[]? checks) => new() { Id = "c1", Checks = checks };

    // ── ApplyChecks ───────────────────────────────────────────────────────

    [AvaloniaFact]
    public void ApplyChecks_NullChecks_ReturnsOriginalControl()
    {
        var control = new TextBox();
        var component = MakeComponent(null);
        var ctx = MakeCtx();

        Control result = CheckHelper.ApplyChecks(control, component, ctx);

        Assert.Same(control, result);
    }

    [AvaloniaFact]
    public void ApplyChecks_AllPassing_WrapsButHasNoErrors()
    {
        var control = new TextBox();
        var component = MakeComponent([PassingCheck("error1"), PassingCheck("error2")]);
        var ctx = MakeCtx();

        Control result = CheckHelper.ApplyChecks(control, component, ctx);

        // Always wraps in StackPanel when checks exist (for in-place UpdateChecks)
        Assert.IsType<StackPanel>(result);
        var panel = (StackPanel)result;
        Assert.Single(panel.Children);
        Assert.Same(control, panel.Children[0]);
    }

    [AvaloniaFact]
    public void ApplyChecks_MixedPassFail_AddsOnlyFailingMessages()
    {
        var control = new TextBox();
        var component = MakeComponent([
            PassingCheck("ShouldNotAppear"),
            FailingCheck("ErrorOne"),
            PassingCheck("AlsoShouldNotAppear"),
            FailingCheck("ErrorTwo"),
        ]);
        var ctx = MakeCtx();

        Control result = CheckHelper.ApplyChecks(control, component, ctx);

        // Result must be a StackPanel wrapping the original control + first failing error only
        var panel = Assert.IsType<StackPanel>(result);
        Assert.Equal(2, panel.Children.Count);
        Assert.Same(control, panel.Children[0]);

        var callout = Assert.IsType<Border>(panel.Children[1]);
        Assert.Contains("ValidationError", callout.Classes);
        var tb1 = Assert.IsType<TextBlock>(callout.Child);
        Assert.Equal("ErrorOne", tb1.Text);
        Assert.Contains("ValidationError", tb1.Classes);
    }

    // ── AllChecksPassing ──────────────────────────────────────────────────

    [AvaloniaFact]
    public void AllChecksPassing_EmptyChecks_ReturnsTrue()
    {
        var component = MakeComponent([]);
        var ctx = MakeCtx();

        bool result = CheckHelper.AllChecksPassing(component, ctx);

        Assert.True(result);
    }

    [AvaloniaFact]
    public void AllChecksPassing_OneFailing_ReturnsFalse()
    {
        var component = MakeComponent([PassingCheck(), FailingCheck("Must be valid"), PassingCheck()]);
        var ctx = MakeCtx();

        bool result = CheckHelper.AllChecksPassing(component, ctx);

        Assert.False(result);
    }

    // ── FirstFailingMessage ───────────────────────────────────────────────

    [AvaloniaFact]
    public void FirstFailingMessage_AllPass_ReturnsNull()
    {
        var component = MakeComponent([PassingCheck("pass1"), PassingCheck("pass2")]);
        var ctx = MakeCtx();

        string? result = CheckHelper.FirstFailingMessage(component, ctx);

        Assert.Null(result);
    }

    [AvaloniaFact]
    public void FirstFailingMessage_FirstFails_ReturnsItsMessage()
    {
        var component = MakeComponent([FailingCheck("FirstError"), FailingCheck("SecondError")]);
        var ctx = MakeCtx();

        string? result = CheckHelper.FirstFailingMessage(component, ctx);

        Assert.Equal("FirstError", result);
    }

    // ── CheckRule.message precedence & severity ──────────────────────────

    [AvaloniaFact]
    public void FunctionCallCheck_NonEmptyCheckMessage_OverridesResultMessageAndPreservesSeverity()
    {
        var component = MakeComponent([
            new CheckRule
            {
                Condition = DynamicValue.FromFunctionCall(new FunctionCallValue { Call = "validate" }),
                Message = "Override message",
            },
        ]);
        var ctx = new StubRenderContext(_ => """{"valid":false,"message":"Function message","severity":"warning"}""");

        Assert.True(CheckHelper.AllChecksPassing(component, ctx));
        Assert.Equal("Override message", CheckHelper.FirstFailingMessage(component, ctx));

        var panel = Assert.IsType<StackPanel>(CheckHelper.ApplyChecks(new TextBox(), component, ctx));
        var callout = Assert.IsType<Border>(panel.Children[1]);
        Assert.Contains("ValidationWarning", callout.Classes);
        var tb = Assert.IsType<TextBlock>(callout.Child);
        Assert.Equal("Override message", tb.Text);
        Assert.Contains("ValidationWarning", tb.Classes);
    }

    [AvaloniaTheory]
    [InlineData(null)]
    [InlineData("")]
    public void FunctionCallCheck_NullOrEmptyCheckMessage_FallsBackToResultMessage(string? checkMessage)
    {
        var component = MakeComponent([
            new CheckRule
            {
                Condition = DynamicValue.FromFunctionCall(new FunctionCallValue { Call = "validate" }),
                Message = checkMessage,
            },
        ]);
        var ctx = new StubRenderContext(_ => """{"valid":false,"message":"Function message","severity":"info"}""");

        Assert.True(CheckHelper.AllChecksPassing(component, ctx));
        Assert.Equal("Function message", CheckHelper.FirstFailingMessage(component, ctx));

        var panel = Assert.IsType<StackPanel>(CheckHelper.ApplyChecks(new TextBox(), component, ctx));
        var callout = Assert.IsType<Border>(panel.Children[1]);
        Assert.Contains("ValidationInfo", callout.Classes);
        var tb = Assert.IsType<TextBlock>(callout.Child);
        Assert.Equal("Function message", tb.Text);
        Assert.Contains("ValidationInfo", tb.Classes);
    }

    [AvaloniaFact]
    public void DataBindingCheck_ResultMessageTakesPrecedence_AndFallsBackToCheckMessage()
    {
        var dm = new DataModel();
        dm.SetSnapshot(
            JsonDocument
                .Parse("""{"withMsg":{"valid":false,"message":"Bound message","severity":"warning"},"noMsg":{"valid":false,"severity":"error"}}""")
                .RootElement
        );
        var ctx = new MockRenderContext(dm);

        var withMsgComponent = MakeComponent([
            new CheckRule { Condition = DynamicValue.FromPath("/withMsg"), Message = "Fallback message" },
        ]);
        Assert.Equal("Bound message", CheckHelper.FirstFailingMessage(withMsgComponent, ctx));
        var withMsgPanel = Assert.IsType<StackPanel>(CheckHelper.ApplyChecks(new TextBox(), withMsgComponent, ctx));
        var withMsgCallout = Assert.IsType<Border>(withMsgPanel.Children[1]);
        Assert.Contains("ValidationWarning", withMsgCallout.Classes);
        var withMsgTb = Assert.IsType<TextBlock>(withMsgCallout.Child);
        Assert.Contains("ValidationWarning", withMsgTb.Classes);

        var noMsgComponent = MakeComponent([
            new CheckRule { Condition = DynamicValue.FromPath("/noMsg"), Message = "Fallback message" },
        ]);
        Assert.False(CheckHelper.AllChecksPassing(noMsgComponent, ctx));
        Assert.Equal("Fallback message", CheckHelper.FirstFailingMessage(noMsgComponent, ctx));
        var noMsgPanel = Assert.IsType<StackPanel>(CheckHelper.ApplyChecks(new TextBox(), noMsgComponent, ctx));
        var noMsgCallout = Assert.IsType<Border>(noMsgPanel.Children[1]);
        Assert.Contains("ValidationError", noMsgCallout.Classes);
        var noMsgTb = Assert.IsType<TextBlock>(noMsgCallout.Child);
        Assert.Contains("ValidationError", noMsgTb.Classes);
    }

    // ── Field label click-to-focus & LabeledBy ────────────────────────────

    [AvaloniaFact]
    public void FieldLabel_LeftClick_FocusesTextFieldDateTimeSliderAndChoicePicker()
    {
        var dm = new DataModel();
        var ctx = new MockRenderContext(dm);

        Control tfControl = new TextFieldCatalogEntry().Create(
            new TextFieldComponent { Id = "tf_lbl", Label = DynamicValue.FromString("Email Address") },
            dm,
            ctx
        );
        Control dtControl = new DateTimeInputCatalogEntry().Create(
            new DateTimeInputComponent { Id = "dt_lbl", Label = DynamicValue.FromString("Event Date"), EnableDate = true, EnableTime = true },
            dm,
            ctx
        );
        Control dtTimeControl = new DateTimeInputCatalogEntry().Create(
            new DateTimeInputComponent { Id = "dt_time_lbl", Label = DynamicValue.FromString("Start Time"), EnableDate = false, EnableTime = true },
            dm,
            ctx
        );
        Control slControl = new SliderCatalogEntry().Create(
            new SliderComponent { Id = "sl_lbl", Label = DynamicValue.FromString("Volume"), Min = DynamicValue.FromNumber(0), Max = DynamicValue.FromNumber(100) },
            dm,
            ctx
        );
        Control cpFilterControl = new ChoicePickerCatalogEntry().Create(
            new ChoicePickerComponent
            {
                Id = "cp_lbl_filter",
                Label = DynamicValue.FromString("Filter Fruit"),
                Filterable = true,
                Options = [new ChoiceOption { Label = DynamicValue.FromString("Apple"), Value = "apple" }],
            },
            dm,
            ctx
        );
        Control cpOptionsControl = new ChoicePickerCatalogEntry().Create(
            new ChoicePickerComponent
            {
                Id = "cp_lbl_opts",
                Label = DynamicValue.FromString("Pick Plan"),
                DisplayStyle = "chips",
                Options = [new ChoiceOption { Label = DynamicValue.FromString("Annual"), Value = "annual" }],
            },
            dm,
            ctx
        );

        var stack = new StackPanel();
        stack.Children.Add(tfControl);
        stack.Children.Add(dtControl);
        stack.Children.Add(dtTimeControl);
        stack.Children.Add(slControl);
        stack.Children.Add(cpFilterControl);
        stack.Children.Add(cpOptionsControl);

        var window = new Window { Width = 600, Height = 600, Content = stack };
        window.Show();
        global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        try
        {
            TextBlock tfLabel = FindFieldLabel(tfControl);
            TextBox tfBox = tfControl.GetVisualDescendants().OfType<TextBox>().First();
            Assert.Same(tfLabel, AutomationProperties.GetLabeledBy(tfBox));
            RaiseLeftPointerPressed(tfLabel);
            Assert.True(tfBox.IsFocused);

            TextBlock dtLabel = FindFieldLabel(dtControl);
            Grid dtComposite = dtControl.GetVisualDescendants().OfType<Grid>().Single(static g => g.Classes.Contains("DateTimeComposite"));
            CalendarDatePicker datePicker = dtControl.GetVisualDescendants().OfType<CalendarDatePicker>().First();
            Assert.Same(dtLabel, AutomationProperties.GetLabeledBy(dtComposite));
            Assert.Null(AutomationProperties.GetLabeledBy(datePicker));
            RaiseLeftPointerPressed(dtLabel);
            Assert.True(datePicker.IsKeyboardFocusWithin);

            TextBlock dtTimeLabel = FindFieldLabel(dtTimeControl);
            TimePicker timePicker = dtTimeControl.GetVisualDescendants().OfType<TimePicker>().First();
            Assert.Same(dtTimeLabel, AutomationProperties.GetLabeledBy(timePicker));
            RaiseLeftPointerPressed(dtTimeLabel);
            Assert.True(timePicker.IsKeyboardFocusWithin);

            TextBlock slLabel = FindFieldLabel(slControl);
            Slider slider = slControl.GetVisualDescendants().OfType<Slider>().First();
            Assert.Same(slLabel, AutomationProperties.GetLabeledBy(slider));
            RaiseLeftPointerPressed(slLabel);
            Assert.True(slider.IsFocused);

            TextBlock cpFilterLabel = FindFieldLabel(cpFilterControl);
            Control cpFilterBody = Assert.IsType<StackPanel>(cpFilterControl).Children[1];
            TextBox filterBox = cpFilterControl.GetVisualDescendants().OfType<TextBox>().First();
            Assert.Same(cpFilterLabel, AutomationProperties.GetLabeledBy(cpFilterBody));
            Assert.Null(AutomationProperties.GetLabeledBy(filterBox));
            RaiseLeftPointerPressed(cpFilterLabel);
            Assert.True(filterBox.IsFocused);

            TextBlock cpOptLabel = FindFieldLabel(cpOptionsControl);
            WrapPanel chipsHost = cpOptionsControl.GetVisualDescendants().OfType<WrapPanel>().Single(static p => p.Classes.Contains("ChoiceChips"));
            ToggleButton firstChip = cpOptionsControl.GetVisualDescendants().OfType<ToggleButton>().First();
            Assert.Same(cpOptLabel, AutomationProperties.GetLabeledBy(chipsHost));
            Assert.Null(AutomationProperties.GetLabeledBy(firstChip));
            RaiseLeftPointerPressed(cpOptLabel);
            Assert.True(firstChip.IsFocused);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void FieldLabel_RemovalAndReaddition_UpdatesAutomationLabeledBy()
    {
        var dm = new DataModel();
        var ctx = new MockRenderContext(dm);

        var tfEntry = new TextFieldCatalogEntry();
        Control tfControl = tfEntry.Create(
            new TextFieldComponent { Id = "tf_rm", Label = DynamicValue.FromString("Name") },
            dm,
            ctx
        );
        TextBox tfBox = Assert.IsType<TextBox>(Assert.IsType<StackPanel>(tfControl).Children[1]);
        TextBlock initialTfLabel = Assert.IsType<TextBlock>(Assert.IsType<StackPanel>(tfControl).Children[0]);
        Assert.Same(initialTfLabel, AutomationProperties.GetLabeledBy(tfBox));

        Assert.True(tfEntry.Update(tfControl, new TextFieldComponent { Id = "tf_rm", Label = null }, dm, ctx));
        Assert.Null(AutomationProperties.GetLabeledBy(tfBox));

        Assert.True(tfEntry.Update(tfControl, new TextFieldComponent { Id = "tf_rm", Label = DynamicValue.FromString("Full Name") }, dm, ctx));
        TextBlock newTfLabel = Assert.IsType<TextBlock>(Assert.IsType<StackPanel>(tfControl).Children[0]);
        Assert.Equal("Full Name", newTfLabel.Text);
        Assert.Same(newTfLabel, AutomationProperties.GetLabeledBy(tfBox));

        var slEntry = new SliderCatalogEntry();
        Control slControl = slEntry.Create(
            new SliderComponent { Id = "sl_rm", Label = DynamicValue.FromString("Volume"), Min = DynamicValue.FromNumber(0), Max = DynamicValue.FromNumber(100) },
            dm,
            ctx
        );
        Slider slider = Assert.IsType<Slider>(Assert.IsType<StackPanel>(slControl).Children[1]);
        Grid slHeader = Assert.IsType<Grid>(Assert.IsType<StackPanel>(slControl).Children[0]);
        TextBlock initialSlLabel = slHeader.Children.OfType<TextBlock>().Single(static tb => tb.Classes.Contains(CheckHelper.LabelClass));
        Assert.Same(initialSlLabel, AutomationProperties.GetLabeledBy(slider));

        Assert.True(slEntry.Update(slControl, new SliderComponent { Id = "sl_rm", Label = null, Min = DynamicValue.FromNumber(0), Max = DynamicValue.FromNumber(100) }, dm, ctx));
        Assert.Null(AutomationProperties.GetLabeledBy(slider));

        Assert.True(slEntry.Update(slControl, new SliderComponent { Id = "sl_rm", Label = DynamicValue.FromString("Gain"), Min = DynamicValue.FromNumber(0), Max = DynamicValue.FromNumber(100) }, dm, ctx));
        TextBlock newSlLabel = slHeader.Children.OfType<TextBlock>().Single(static tb => tb.Classes.Contains(CheckHelper.LabelClass));
        Assert.Equal("Gain", newSlLabel.Text);
        Assert.Same(newSlLabel, AutomationProperties.GetLabeledBy(slider));
    }

    private static TextBlock FindFieldLabel(Control root) =>
        root.GetVisualDescendants().OfType<TextBlock>().Single(tb => tb.Classes.Contains(CheckHelper.LabelClass));

    private static void RaiseLeftPointerPressed(Control target)
    {
        var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, isPrimary: true);
        var props = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed);
        var args = new PointerPressedEventArgs(target, pointer, target, new Point(4, 4), 0, props, KeyModifiers.None);
        target.RaiseEvent(args);
    }

    private sealed class StubRenderContext(Func<DynamicValue?, string?> resolve) : IRenderContext
    {
        public Control? RenderChild(string? childId) => null;

        public IEnumerable<Control> RenderChildren(string parentId) => [];

        public void FireUserAction(string eventName, object? payload = null, string? componentId = null) { }

        public string? Resolve(DynamicValue? value) => resolve(value);

        public void UpdateDataModel(string path, string? value) { }

        public double? GetComponentWeight(string componentId) => null;

        public ILogger? Logger => null;

        public CancellationToken SurfaceCancellation => CancellationToken.None;
    }
}
