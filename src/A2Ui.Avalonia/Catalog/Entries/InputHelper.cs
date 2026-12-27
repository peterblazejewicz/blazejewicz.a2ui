using System.Text.Json;

namespace Blazejewicz.A2Ui.Avalonia.Catalog.Entries;

/// <summary>
/// Shared helper for input catalog entries that perform two-way data model binding.
/// Per A2UI protocol semantics, input edits mutate the surface data model (raising <c>DataModelChanged</c>)
/// and do not emit synthetic user actions.
/// </summary>
internal static class InputHelper
{
    /// <summary>
    /// Write a string value back to the data model (if bound).
    /// </summary>
    internal static void NotifyValueChanged(
        IRenderContext ctx,
        string? bindingPath,
        string? value,
        string? componentId = null
    )
    {
        if (bindingPath is not null)
        {
            ctx.UpdateDataModel(bindingPath, value, componentId);
        }
    }

    /// <summary>
    /// Write a typed JSON value back to the data model (if bound).
    /// </summary>
    internal static void NotifyValueChanged(
        IRenderContext ctx,
        string? bindingPath,
        JsonElement? jsonValue,
        string? componentId = null
    )
    {
        if (bindingPath is not null)
        {
            ctx.UpdateDataModel(bindingPath, jsonValue, componentId);
        }
    }
}
