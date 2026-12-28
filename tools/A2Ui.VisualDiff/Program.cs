using System.Globalization;
using System.Text;

namespace Blazejewicz.A2Ui.VisualDiff;

/// <summary>
/// Command-line entry point for pure .NET pixel-by-pixel PNG diffing and self-contained HTML reporting.
/// </summary>
public static class Program
{
    private static readonly UTF8Encoding s_utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>Runs the visual diff CLI.</summary>
    /// <param name="args">CLI arguments (<c>--before</c>, <c>--after</c>, <c>--out</c>, optional <c>--base-sha</c>, <c>--renderer</c>, <c>--filter</c>, <c>--fail-on-diff</c>).</param>
    /// <returns><c>0</c> on success, <c>1</c> when <c>--fail-on-diff</c> sees changed pixels, <c>2</c> on usage/input/zero-match error.</returns>
    public static int Main(string[] args)
    {
        string? beforeDir = null;
        string? afterDir = null;
        string? outPath = null;
        string? baseSha = null;
        string rendererScope = "all";
        string? filter = null;
        bool failOnDiff = false;

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--before":
                    if (!TryReadOptionValue(args, ref i, "--before", out beforeDir))
                    {
                        return 2;
                    }

                    break;
                case "--after":
                    if (!TryReadOptionValue(args, ref i, "--after", out afterDir))
                    {
                        return 2;
                    }

                    break;
                case "--out":
                    if (!TryReadOptionValue(args, ref i, "--out", out outPath))
                    {
                        return 2;
                    }

                    break;
                case "--base-sha":
                    if (!TryReadOptionValue(args, ref i, "--base-sha", out baseSha))
                    {
                        return 2;
                    }

                    break;
                case "--renderer":
                    if (!TryReadOptionValue(args, ref i, "--renderer", out string? rawRenderer))
                    {
                        return 2;
                    }

                    rendererScope = rawRenderer.ToLowerInvariant();
                    if (rendererScope is not ("avalonia" or "blazor" or "all"))
                    {
                        Console.Error.WriteLine($"visual-diff: invalid --renderer value '{rawRenderer}' (expected avalonia, blazor, or all)");
                        return 2;
                    }

                    break;
                case "--filter":
                    if (!TryReadOptionValue(args, ref i, "--filter", out filter))
                    {
                        return 2;
                    }

                    break;
                case "--fail-on-diff":
                    failOnDiff = true;
                    break;
                default:
                    Console.Error.WriteLine($"visual-diff: unknown argument '{args[i]}'");
                    return 2;
            }
        }

        if (string.IsNullOrWhiteSpace(beforeDir) || string.IsNullOrWhiteSpace(afterDir) || string.IsNullOrWhiteSpace(outPath))
        {
            Console.Error.WriteLine("visual-diff: --before, --after, and --out are required");
            return 2;
        }

        if (!Directory.Exists(beforeDir))
        {
            Console.Error.WriteLine($"visual-diff: --before directory not found: '{beforeDir}'");
            return 2;
        }

        if (!Directory.Exists(afterDir))
        {
            Console.Error.WriteLine($"visual-diff: --after directory not found: '{afterDir}'");
            return 2;
        }

        if (!TryDiscoverPngs(beforeDir, rendererScope, filter, out Dictionary<string, string> beforeFiles)
            || !TryDiscoverPngs(afterDir, rendererScope, filter, out Dictionary<string, string> afterFiles))
        {
            return 2;
        }
        List<string> scenarioIds = [.. beforeFiles.Keys.Union(afterFiles.Keys, StringComparer.Ordinal).OrderBy(static k => k, StringComparer.Ordinal)];

        if (scenarioIds.Count == 0)
        {
            Console.Error.WriteLine(
                $"visual-diff: 0 scenarios matched renderer='{rendererScope}' filter='{filter ?? string.Empty}'"
            );
            return 2;
        }

        List<VisualDiffEntry> entries = new(scenarioIds.Count);
        foreach (string scenarioId in scenarioIds)
        {
            string renderer = InferRenderer(scenarioId);
            beforeFiles.TryGetValue(scenarioId, out string? beforePath);
            afterFiles.TryGetValue(scenarioId, out string? afterPath);
            entries.Add(PngDiffEngine.Compare(scenarioId, renderer, beforePath, afterPath));
        }

        string html = HtmlReportWriter.BuildHtml(entries, baseSha, rendererScope, filter);
        string? outDirectory = Path.GetDirectoryName(Path.GetFullPath(outPath));
        if (!string.IsNullOrEmpty(outDirectory))
        {
            Directory.CreateDirectory(outDirectory);
        }

        File.WriteAllText(outPath, html, s_utf8NoBom);

        int changedCount = entries.Count(static e => e.ChangedPixels > 0);
        double maxPercent = entries.Max(static e => e.ChangedPercent);
        Console.WriteLine(
            string.Format(
                CultureInfo.InvariantCulture,
                "visual-diff: compared {0} scenarios ({1} changed, max {2:F2}%) -> {3}",
                entries.Count,
                changedCount,
                maxPercent,
                outPath
            )
        );

        return failOnDiff && changedCount > 0 ? 1 : 0;
    }

    private static bool TryReadOptionValue(string[] args, ref int index, string option, out string value)
    {
        if (index + 1 >= args.Length)
        {
            Console.Error.WriteLine($"visual-diff: missing value for {option}");
            value = string.Empty;
            return false;
        }

        value = args[++index];
        return true;
    }

    private static bool TryDiscoverPngs(
        string rootDir,
        string rendererScope,
        string? filter,
        out Dictionary<string, string> result
    )
    {
        result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string file in Directory.EnumerateFiles(rootDir, "*.png", SearchOption.AllDirectories))
        {
            string scenarioId = Path.GetFileNameWithoutExtension(file);
            string renderer = InferRenderer(scenarioId);
            if (rendererScope != "all" && !string.Equals(renderer, rendererScope, StringComparison.Ordinal))
            {
                continue;
            }

            if (!string.IsNullOrEmpty(filter) && !scenarioId.Contains(filter, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!result.TryAdd(scenarioId, file))
            {
                Console.Error.WriteLine($"visual-diff: duplicate scenario PNG '{scenarioId}.png' found under '{rootDir}'");
                return false;
            }
        }

        return true;
    }

    private static string InferRenderer(string scenarioId)
    {
        if (scenarioId.StartsWith("avalonia-", StringComparison.OrdinalIgnoreCase))
        {
            return "avalonia";
        }

        if (scenarioId.StartsWith("blazor-", StringComparison.OrdinalIgnoreCase))
        {
            return "blazor";
        }

        return "unknown";
    }
}
