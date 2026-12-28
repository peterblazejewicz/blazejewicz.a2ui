using System.Globalization;
using Blazejewicz.A2Ui.Blazor;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Rendering;
using Microsoft.AspNetCore.Components;

namespace Blazejewicz.A2Ui.CustomCatalog.Sample.Blazor;

/// <summary>Strict-CSP Blazor component rendering the interactive custom <c>RatingBar</c> catalog item.</summary>
public sealed partial class RatingBar : ComponentBase, IA2UiComponent
{
    /// <summary>Gets or sets the per-node A2UI rendering context.</summary>
    [Parameter]
    [EditorRequired]
    public A2UiComponentContext Context { get; set; } = default!;

    private RatingBarState? ResolveState()
    {
        if (this.Context.Component is not GenericComponent gc)
        {
            return null;
        }

        RatingBarModel model = SampleCustomCatalog.ParseRatingBar(gc, this.Context.Surface.Version);
        return new RatingBarState(gc, model);
    }

    private int GetCurrentValue(RatingBarModel model) =>
        int.TryParse(this.Context.Resolve(model.Value), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)
            ? parsed
            : 0;

    private bool ChecksPassing =>
        CheckEvaluator.AllChecksPassing(this.Context.Component, this.Context.EvaluationSession);

    private void SelectRating(int ratingValue)
    {
        if (!this.Context.IsInteractive || this.ResolveState() is not { } state || !this.ChecksPassing)
        {
            return;
        }

        if (state.Model.Value?.BindingPath is { } bindingPath)
        {
            this.Context.UpdateDataModel(bindingPath, InputValueCodec.SerializeNumber(ratingValue));
        }

        if (state.Model.Action is { } action)
        {
            this.Context.DispatchAction(action);
        }
    }

    private sealed record RatingBarState(GenericComponent Component, RatingBarModel Model);
}
