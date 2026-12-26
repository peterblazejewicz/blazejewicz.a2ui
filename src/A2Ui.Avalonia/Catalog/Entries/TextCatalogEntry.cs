using Avalonia.Controls;
using Avalonia.Media;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Surfaces;

namespace Blazejewicz.A2Ui.Avalonia.Catalog.Entries;

/// <summary>
/// A2UI "Text" → Avalonia TextBlock.
/// Variants: h1, h2, h3, h4, h5, body (default), caption.
/// </summary>
public sealed class TextCatalogEntry(A2UiAvaloniaOptions? options = null) : ICatalogEntry
{
    private readonly FontFamily? _monoFont = options?.MonospaceFontFamily;

    /// <inheritdoc />
    public string ComponentType => "Text";

    /// <inheritdoc />
    public Control Create(A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (TextComponent)component;
        var tb = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
        };

        AvaloniaMarkdownHelper.ApplyText(tb, context.Resolve(component.Text) ?? string.Empty, this._monoFont);
        ApplyVariant(tb, typed.Variant, AllowsLegacyHeadings(context));
        return tb;
    }

    /// <inheritdoc />
    public bool Update(Control existing, A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (TextComponent)component;
        if (existing is not TextBlock tb)
        {
            return false;
        }

        AvaloniaMarkdownHelper.ApplyText(tb, context.Resolve(component.Text) ?? string.Empty, this._monoFont);
        ApplyVariant(tb, typed.Variant, AllowsLegacyHeadings(context));
        return true;
    }

    private static bool AllowsLegacyHeadings(IRenderContext context) =>
        context is not RenderContext rc || A2UiProtocol.IsSupportedV09Version(rc.Surface.GetProtocolVersion());

    private static void ApplyVariant(TextBlock tb, string? variant, bool allowLegacyHeadings)
    {
        tb.Classes.Clear();
        tb.Classes.Add(
            variant switch
            {
                "h1" when allowLegacyHeadings => "Heading1",
                "h2" when allowLegacyHeadings => "Heading2",
                "h3" when allowLegacyHeadings => "Heading3",
                "h4" when allowLegacyHeadings => "Heading4",
                "h5" when allowLegacyHeadings => "Heading5",
                "caption" => "Caption",
                _ => "Body",
            }
        );
    }
}
