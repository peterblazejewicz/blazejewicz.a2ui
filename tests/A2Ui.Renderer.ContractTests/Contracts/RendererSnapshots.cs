namespace Blazejewicz.A2Ui.Renderer.ContractTests.Contracts;

/// <summary>
/// Data-driven renderer contract test case executed by host test assemblies
/// (<c>[AvaloniaTheory]</c> for Avalonia, <c>[Theory]</c> for Blazor bUnit and Playwright).
/// </summary>
/// <param name="Name">Deterministic display name for test discovery and failure diagnostics.</param>
/// <param name="Run">Asynchronous scenario body exercising a renderer via <see cref="IA2UiRendererTestDriver"/>.</param>
public sealed record RendererContractCase(
    string Name,
    Func<IA2UiRendererTestDriver, CancellationToken, Task> Run
)
{
    /// <inheritdoc />
    public override string ToString() => this.Name;
}

/// <summary>
/// Accessibility state snapshot normalized across Avalonia headless and Blazor DOM/Playwright drivers.
/// </summary>
public sealed record AccessibilitySnapshot(
    string? Label,
    string? Description,
    string? Role,
    string? Live,
    bool IsHidden,
    bool IsDisabled,
    bool IsInvalid,
    string? DescribedByText
);

/// <summary>
/// Rendered component snapshot normalized across Avalonia headless and Blazor DOM/Playwright drivers.
/// </summary>
public sealed record RenderedNodeSnapshot(
    string ComponentId,
    string ComponentType,
    string? Text,
    string? Value,
    bool? IsChecked,
    bool IsVisible,
    bool IsEnabled,
    int? TemplateIndex,
    AccessibilitySnapshot Accessibility,
    IReadOnlyDictionary<string, string?> Attributes
);
