using System.Text.Json.Serialization;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Messages;

namespace Blazejewicz.A2Ui.Core.Actions;

/// <summary>Action: server event or client function call.</summary>
public sealed record ComponentAction
{
    /// <summary>Server-side event to fire when the action is triggered.</summary>
    [JsonPropertyName("event")]
    public ActionEvent? Event
    {
        get;
        init
        {
            if (value is not null && this.FunctionCall is not null)
            {
                throw new A2UiMessageValidationException(
                    "ComponentAction has both 'event' and 'functionCall' set — spec requires exactly one."
                );
            }

            field = value;
        }
    }

    /// <summary>Client-side function call to execute when the action is triggered.</summary>
    [JsonPropertyName("functionCall")]
    public FunctionCallValue? FunctionCall
    {
        get;
        init
        {
            if (value is not null && this.Event is not null)
            {
                throw new A2UiMessageValidationException(
                    "ComponentAction has both 'event' and 'functionCall' set — spec requires exactly one."
                );
            }

            field = value;
        }
    }

    /// <summary>Creates a <see cref="ComponentAction"/> that triggers a server-side event.</summary>
    /// <param name="actionEvent">The event payload to emit.</param>
    /// <returns>A new <see cref="ComponentAction"/> with <see cref="Event"/> set.</returns>
    public static ComponentAction FromEvent(ActionEvent actionEvent)
    {
        ArgumentNullException.ThrowIfNull(actionEvent);
        return new() { Event = actionEvent };
    }

    /// <summary>Creates a <see cref="ComponentAction"/> that executes a client-side function call.</summary>
    /// <param name="functionCall">The function call payload to execute.</param>
    /// <returns>A new <see cref="ComponentAction"/> with <see cref="FunctionCall"/> set.</returns>
    public static ComponentAction FromFunctionCall(FunctionCallValue functionCall)
    {
        ArgumentNullException.ThrowIfNull(functionCall);
        return new() { FunctionCall = functionCall };
    }

    /// <summary>
    /// Assert the spec's one-of constraint: an action MUST have exactly one of
    /// <see cref="Event"/> or <see cref="FunctionCall"/> set
    /// (<c>specification/v0_9/json/common_types.json §Action</c>).
    /// Mutual exclusion (both non-null) is enforced by the <c>init</c> setters.
    /// </summary>
    /// <exception cref="A2UiMessageValidationException">
    /// Thrown when neither <see cref="Event"/> nor <see cref="FunctionCall"/> is set.
    /// </exception>
    public void Validate()
    {
        if (this.Event is null && this.FunctionCall is null)
        {
            throw new A2UiMessageValidationException(
                "ComponentAction has neither 'event' nor 'functionCall' set — spec requires exactly one."
            );
        }
    }
}
