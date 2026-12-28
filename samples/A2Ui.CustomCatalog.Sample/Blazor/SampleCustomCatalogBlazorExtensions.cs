using Blazejewicz.A2Ui.Blazor;
using Blazejewicz.A2Ui.Blazor.Catalog;
using Blazejewicz.A2Ui.Core;

namespace Blazejewicz.A2Ui.CustomCatalog.Sample.Blazor;

/// <summary>Registration extensions for wiring the sample custom catalog into <see cref="A2UiBlazorOptions"/>.</summary>
public static class SampleCustomCatalogBlazorExtensions
{
    /// <summary>Registers <c>MetricCard</c> and <c>RatingBar</c> under <see cref="SampleCustomCatalog.CatalogId"/>.</summary>
    public static A2UiBlazorOptions AddSampleCustomCatalog(this A2UiBlazorOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return options.RegisterCatalog(
            SampleCustomCatalog.CatalogId,
            static sub => sub
                .Register(A2UiBlazorCatalogEntry.ForComponent<MetricCard>(SampleCustomCatalog.MetricCardType))
                .Register(A2UiBlazorCatalogEntry.ForComponent<RatingBar>(SampleCustomCatalog.RatingBarType)),
            A2UiProtocol.Version10
        );
    }
}
