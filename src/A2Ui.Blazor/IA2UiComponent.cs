namespace Blazejewicz.A2Ui.Blazor;

/// <summary>
/// Contract implemented by Blazor Razor components registered in <see cref="Catalog.A2UiBlazorCatalogEntry"/>.
/// </summary>
public interface IA2UiComponent
{
    /// <summary>Gets or sets the per-node A2UI rendering context.</summary>
    A2UiComponentContext Context { get; set; }
}
