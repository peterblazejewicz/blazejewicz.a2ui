using Avalonia.Interactivity;

namespace Blazejewicz.A2Ui.Avalonia.Controls;

/// <summary>
/// Provides data for the bubbling <see cref="A2UiSurface.UserActionEvent"/> routed event.
/// </summary>
public sealed class UserActionRoutedEventArgs(
    RoutedEvent routedEvent,
    Core.Actions.UserActionEventArgs action,
    object? source = null
) : RoutedEventArgs(routedEvent, source)
{
    /// <summary>
    /// Gets the user action event arguments emitted by the rendered A2UI component.
    /// </summary>
    public Core.Actions.UserActionEventArgs Action { get; } =
        action ?? throw new ArgumentNullException(nameof(action));
}
