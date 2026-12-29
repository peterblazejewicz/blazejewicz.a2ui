# A2Ui.CustomCatalog.Sample

Non-packable, zero-`InternalsVisibleTo` custom `@catalogId` dogfood sample defining two custom components (`MetricCard` and `RatingBar`) split across renderer-agnostic, Avalonia, and Blazor projects.

Toggle **Custom Catalog** inside either `A2Ui.Avalonia.Gallery` or `A2Ui.Blazor.Gallery`, or pass `?catalog=sample` to the Composer preview hosts:

- Build: `dotnet build samples/A2Ui.CustomCatalog.Sample/A2Ui.CustomCatalog.Sample.csproj --configuration Release`
- Guide: [`../../docs/custom-catalogs.md`](../../docs/custom-catalogs.md)
