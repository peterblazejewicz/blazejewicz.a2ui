using System;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Messages;

namespace Blazejewicz.A2Ui.Core.Tests;

public sealed class ComponentActionValidateTests
{
    [Fact]
    public void Validate_EventOnly_Succeeds()
    {
        var action = new ComponentAction { Event = new ActionEvent { Name = "click" } };

        action.Validate();
    }

    [Fact]
    public void Validate_FunctionCallOnly_Succeeds()
    {
        var action = new ComponentAction { FunctionCall = new FunctionCallValue { Call = "echo" } };

        action.Validate();
    }

    [Fact]
    public void Validate_Empty_Throws()
    {
        var action = new ComponentAction();

        var ex = Assert.Throws<A2UiMessageValidationException>(() => action.Validate());

        Assert.Contains("neither", ex.Message);
    }

    [Fact]
    public void Init_Both_Throws()
    {
        Action act = () =>
            _ = new ComponentAction
            {
                Event = new ActionEvent { Name = "click" },
                FunctionCall = new FunctionCallValue { Call = "echo" },
            };

        var ex = Assert.Throws<A2UiMessageValidationException>(act);

        Assert.Contains("both", ex.Message);
    }

    [Fact]
    public void Init_BothReversedOrder_Throws()
    {
        Action act = () =>
            _ = new ComponentAction
            {
                FunctionCall = new FunctionCallValue { Call = "echo" },
                Event = new ActionEvent { Name = "click" },
            };

        var ex = Assert.Throws<A2UiMessageValidationException>(act);

        Assert.Contains("both", ex.Message);
    }

    [Fact]
    public void With_SettingSecondBranchWithoutClearingFirst_Throws()
    {
        ComponentAction action = ComponentAction.FromEvent(new ActionEvent { Name = "click" });
        Action act = () => _ = action with { FunctionCall = new FunctionCallValue { Call = "echo" } };

        var ex = Assert.Throws<A2UiMessageValidationException>(act);

        Assert.Contains("both", ex.Message);
    }

    [Fact]
    public void With_ClearingPreviousBranch_Succeeds()
    {
        ComponentAction action = ComponentAction.FromEvent(new ActionEvent { Name = "click" });

        ComponentAction updated = action with { Event = null, FunctionCall = new FunctionCallValue { Call = "echo" } };

        updated.Validate();
        Assert.Null(updated.Event);
        Assert.NotNull(updated.FunctionCall);
    }

    [Fact]
    public void FromFactories_NullArguments_ThrowArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => ComponentAction.FromEvent(null!));
        Assert.Throws<ArgumentNullException>(() => ComponentAction.FromFunctionCall(null!));
    }

    [Fact]
    public void FromFactories_ValidArguments_PassValidate()
    {
        ComponentAction eventAction = ComponentAction.FromEvent(new ActionEvent { Name = "click" });
        ComponentAction callAction = ComponentAction.FromFunctionCall(new FunctionCallValue { Call = "echo" });

        eventAction.Validate();
        callAction.Validate();
    }
}
