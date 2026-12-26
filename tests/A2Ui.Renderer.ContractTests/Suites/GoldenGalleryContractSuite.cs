using System.Runtime.CompilerServices;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Renderer.ContractTests.Contracts;
using Blazejewicz.A2Ui.TestHelpers;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Blazejewicz.A2Ui.Renderer.ContractTests.Suites;

/// <summary>
/// Cross-renderer contract replay suite covering all golden gallery specification examples
/// across v0.9 minimal, v0.9.1 basic, and v1.0 basic catalogs.
/// </summary>
public static class GoldenGalleryContractSuite
{
    /// <summary>
    /// All golden gallery contract cases loaded from <see cref="GalleryCorpusLoader.LoadAll()"/>.
    /// </summary>
    public static IReadOnlyList<RendererContractCase> All { get; } = BuildCases();

    private static List<RendererContractCase> BuildCases()
    {
        IReadOnlyList<GalleryCorpusEntry> entries = GalleryCorpusLoader.LoadAll();
        List<RendererContractCase> cases = new(entries.Count);

        foreach (GalleryCorpusEntry entry in entries)
        {
            cases.Add(new RendererContractCase(entry.Name, (driver, ct) => RunAsync(driver, entry, ct)));
        }

        return cases;
    }

    private static async Task RunAsync(
        IA2UiRendererTestDriver driver,
        GalleryCorpusEntry entry,
        CancellationToken ct
    )
    {
        // Legacy v0.9 minimal/6_capitalized_text.json invokes the non-Basic helper 'capitalize'.
        RendererDriverOptions options = new()
        {
            CaptureLogs = true,
            FunctionRegistry = entry.IsBasic
                ? null
                : new FunctionRegistryBuilder().RegisterExtendedHelpers().Build(),
        };

        IRenderedSurfaceHandle handle = await driver
            .MountAsync(entry.RawJsonMessages, options, ct)
            .ConfigureAwait(false);
        await using ConfiguredAsyncDisposable handleScope = handle.ConfigureAwait(false);

        List<TestLogEntry> warningsOrErrors = [.. handle.Logs.Where(static log => log.Level >= LogLevel.Warning)];
        Assert.True(
            warningsOrErrors.Count == 0,
            $"Expected zero Warning+ logs for '{entry.Name}', but captured {warningsOrErrors.Count}: "
                + string.Join("; ", warningsOrErrors.Select(static l => $"[{l.Level}] {l.CategoryName}: {l.Message}"))
        );

        if (handle.Surface is null)
        {
            return;
        }

        IReadOnlyList<RenderedNodeSnapshot> tree = await handle.InspectTreeAsync(ct).ConfigureAwait(false);
        Assert.NotEmpty(tree);

        if (!driver.SupportsNativeMediaElements)
        {
            return;
        }

        foreach (A2UiComponent component in handle.Surface.Components.Values)
        {
            if (component is not (VideoComponent or AudioPlayerComponent))
            {
                continue;
            }

            RenderedNodeSnapshot? mediaNode = tree.FirstOrDefault(node =>
                string.Equals(node.ComponentId, component.Id, StringComparison.Ordinal)
            );
            mediaNode ??= await handle
                .FindNodeAsync(component.Id, templateIndex: null, ct)
                .ConfigureAwait(false);

            Assert.True(
                mediaNode is not null,
                $"Expected native media component '{component.Id}' ({component.Component}) to be rendered for '{entry.Name}'."
            );
        }
    }
}
