using Avalonia.Controls;
using Avalonia.Media;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Surfaces;

namespace Blazejewicz.A2Ui.Avalonia.Catalog.Entries;

/// <summary>
/// A2UI "Text" → Avalonia TextBlock (or stacked block container for multi-block Markdown).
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
        string variantClass = ResolveVariantClass(typed.Variant, AllowsLegacyHeadings(context));
        return AvaloniaMarkdownHelper.CreateControl(context.Resolve(component.Text) ?? string.Empty, variantClass, this._monoFont);
    }

    /// <inheritdoc />
    public bool Update(Control existing, A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (TextComponent)component;
        string rawText = context.Resolve(component.Text) ?? string.Empty;
        string variantClass = ResolveVariantClass(typed.Variant, AllowsLegacyHeadings(context));
        MarkdownDocument document = MarkdownSubsetParser.Parse(rawText);
        bool needsBlockContainer = AvaloniaMarkdownHelper.RequiresBlockContainer(document);

        if (needsBlockContainer)
        {
            if (existing is not StackPanel container || !container.Classes.Contains(AvaloniaMarkdownHelper.DocumentClass))
            {
                return false;
            }

            AvaloniaMarkdownHelper.PopulateBlockContainer(container, document, variantClass, this._monoFont);
            return true;
        }

        if (existing is not TextBlock tb)
        {
            return false;
        }

        AvaloniaMarkdownHelper.ApplyDocumentToTextBlock(tb, document, rawText, this._monoFont);
        tb.Classes.Clear();
        tb.Classes.Add(AvaloniaMarkdownHelper.ResolveEffectiveVariantClass(document, variantClass));
        return true;
    }

    private static bool AllowsLegacyHeadings(IRenderContext context) =>
        context is not RenderContext rc || A2UiProtocol.IsSupportedV09Version(rc.Surface.GetProtocolVersion());

    private static string ResolveVariantClass(string? variant, bool allowLegacyHeadings) =>
        variant switch
        {
            "h1" when allowLegacyHeadings => "Heading1",
            "h2" when allowLegacyHeadings => "Heading2",
            "h3" when allowLegacyHeadings => "Heading3",
            "h4" when allowLegacyHeadings => "Heading4",
            "h5" when allowLegacyHeadings => "Heading5",
            "caption" => "Caption",
            _ => "Body",
        };
}
