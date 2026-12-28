using Blazejewicz.A2Ui.Avalonia;
using Blazejewicz.A2Ui.Core;

namespace Blazejewicz.A2Ui.CustomCatalog.Sample.Avalonia;

/// <summary>Registration extensions for wiring the sample custom catalog into <see cref="A2UiAvaloniaOptions"/>.</summary>
public static class SampleCustomCatalogAvaloniaExtensions
{
    /// <summary>Registers <c>MetricCard</c> and <c>RatingBar</c> under <see cref="SampleCustomCatalog.CatalogId"/>.</summary>
    public static A2UiAvaloniaOptions AddSampleCustomCatalog(this A2UiAvaloniaOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return options.RegisterCatalog(
            SampleCustomCatalog.CatalogId,
            static sub => sub
                .Register(new MetricCardCatalogEntry())
                .Register(new RatingBarCatalogEntry()),
            A2UiProtocol.Version10
        );
    }
}
