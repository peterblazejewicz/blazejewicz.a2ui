using Blazejewicz.A2Ui.Blazor.Components.Catalog;
using Blazejewicz.A2Ui.Core.Rendering;
using Microsoft.Extensions.Logging;

namespace Blazejewicz.A2Ui.Blazor.Catalog;

/// <summary>
/// Builds the default <see cref="CatalogRegistry{TEntry}"/> for <c>Blazejewicz.A2Ui.Blazor</c>
/// containing strictly the 18 Basic Catalog v1 components.
/// </summary>
public static class A2UiBlazorCatalog
{
    /// <summary>
    /// Creates a frozen catalog registry with all 18 Basic Catalog v1 Blazor components
    /// and applies any custom registrations or overrides from <paramref name="options"/>.
    /// </summary>
    /// <param name="loggerFactory">Optional logger factory for catalog registration and lookup diagnostics.</param>
    /// <param name="options">Optional configuration specifying custom components, overrides, or sub-catalogs.</param>
    /// <returns>A frozen <see cref="CatalogRegistry{TEntry}"/> instance.</returns>
    public static CatalogRegistry<A2UiBlazorCatalogEntry> CreateDefault(
        ILoggerFactory? loggerFactory = null,
        A2UiBlazorOptions? options = null
    )
    {
        CatalogRegistryBuilder<A2UiBlazorCatalogEntry> builder = new(
            loggerFactory?.CreateLogger<CatalogRegistry<A2UiBlazorCatalogEntry>>()
        );

        // Display (6)
        builder
            .Register(A2UiBlazorCatalogEntry.ForComponent<A2UiText>("Text"))
            .Register(A2UiBlazorCatalogEntry.ForComponent<A2UiImage>("Image"))
            .Register(A2UiBlazorCatalogEntry.ForComponent<A2UiIcon>("Icon"))
            .Register(A2UiBlazorCatalogEntry.ForComponent<A2UiVideo>("Video"))
            .Register(A2UiBlazorCatalogEntry.ForComponent<A2UiAudioPlayer>("AudioPlayer"))
            .Register(A2UiBlazorCatalogEntry.ForComponent<A2UiDivider>("Divider"))
            // Layout (6)
            .Register(A2UiBlazorCatalogEntry.ForComponent<A2UiRow>("Row"))
            .Register(A2UiBlazorCatalogEntry.ForComponent<A2UiColumn>("Column"))
            .Register(A2UiBlazorCatalogEntry.ForComponent<A2UiList>("List"))
            .Register(A2UiBlazorCatalogEntry.ForComponent<A2UiCard>("Card"))
            .Register(A2UiBlazorCatalogEntry.ForComponent<A2UiTabs>("Tabs"))
            .Register(A2UiBlazorCatalogEntry.ForComponent<A2UiModal>("Modal"))
            // Interactive (6)
            .Register(A2UiBlazorCatalogEntry.ForComponent<A2UiButton>("Button"))
            .Register(A2UiBlazorCatalogEntry.ForComponent<A2UiTextField>("TextField"))
            .Register(A2UiBlazorCatalogEntry.ForComponent<A2UiCheckBox>("CheckBox"))
            .Register(A2UiBlazorCatalogEntry.ForComponent<A2UiChoicePicker>("ChoicePicker"))
            .Register(A2UiBlazorCatalogEntry.ForComponent<A2UiDateTimeInput>("DateTimeInput"))
            .Register(A2UiBlazorCatalogEntry.ForComponent<A2UiSlider>("Slider"));

        options?.ApplyTo(builder);

        return builder.Build();
    }
}
