using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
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
