using System.Globalization;
using System.Text;

namespace Blazejewicz.A2Ui.VisualDiff;

/// <summary>
/// Command-line entry point for pure .NET pixel-by-pixel PNG diffing and self-contained HTML reporting.
/// </summary>
public static class Program
{
    private static readonly UTF8Encoding s_utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>Runs the visual diff CLI or the <c>frame</c> subcommand.</summary>
    /// <param name="args">CLI arguments for diff mode (<c>--before</c>, <c>--after</c>, <c>--out</c>, optional <c>--base-sha</c>, <c>--renderer</c>, <c>--filter</c>, <c>--fail-on-diff</c>) or <c>frame</c> mode (<c>--input</c>, <c>--output</c>, optional <c>--padding</c>, <c>--max-width</c>, <c>--max-bytes</c>, <c>--tolerance</c>).</param>
    /// <returns><c>0</c> on success, <c>1</c> when <c>--fail-on-diff</c> sees changed pixels or <c>frame</c> exceeds <c>--max-bytes</c>, <c>2</c> on usage/input/decode error.</returns>
    public static int Main(string[] args)
    {
        if (args.Length > 0 && string.Equals(args[0], "frame", StringComparison.Ordinal))
        {
            return RunFrame(args[1..]);
        }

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

    private static int RunFrame(string[] args)
    {
        string? inputPath = null;
        string? outputPath = null;
        int padding = 24;
        int maxWidth = 0;
        long maxBytes = 153600;
        int tolerance = 2;

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--input":
                    if (!TryReadOptionValue(args, ref i, "--input", out inputPath))
                    {
                        return 2;
                    }

                    break;
                case "--output":
                    if (!TryReadOptionValue(args, ref i, "--output", out outputPath))
                    {
                        return 2;
                    }

                    break;
                case "--padding":
                    if (!TryReadOptionValue(args, ref i, "--padding", out string? rawPadding)
                        || !int.TryParse(rawPadding, NumberStyles.Integer, CultureInfo.InvariantCulture, out padding)
                        || padding < 0)
                    {
                        Console.Error.WriteLine("visual-diff frame: --padding must be a non-negative integer");
                        return 2;
                    }

                    break;
                case "--max-width":
                    if (!TryReadOptionValue(args, ref i, "--max-width", out string? rawMaxWidth)
                        || !int.TryParse(rawMaxWidth, NumberStyles.Integer, CultureInfo.InvariantCulture, out maxWidth)
                        || maxWidth < 0)
                    {
                        Console.Error.WriteLine("visual-diff frame: --max-width must be a non-negative integer");
                        return 2;
                    }

                    break;
                case "--max-bytes":
                    if (!TryReadOptionValue(args, ref i, "--max-bytes", out string? rawMaxBytes)
                        || !long.TryParse(rawMaxBytes, NumberStyles.Integer, CultureInfo.InvariantCulture, out maxBytes)
                        || maxBytes <= 0)
                    {
                        Console.Error.WriteLine("visual-diff frame: --max-bytes must be a positive integer");
                        return 2;
                    }

                    break;
                case "--tolerance":
                    if (!TryReadOptionValue(args, ref i, "--tolerance", out string? rawTolerance)
                        || !int.TryParse(rawTolerance, NumberStyles.Integer, CultureInfo.InvariantCulture, out tolerance)
                        || tolerance is < 0 or > 255)
                    {
                        Console.Error.WriteLine("visual-diff frame: --tolerance must be an integer between 0 and 255");
                        return 2;
                    }

                    break;
                default:
                    Console.Error.WriteLine($"visual-diff frame: unknown argument '{args[i]}'");
                    return 2;
            }
        }

        if (string.IsNullOrWhiteSpace(inputPath) || string.IsNullOrWhiteSpace(outputPath))
        {
            Console.Error.WriteLine("visual-diff frame: --input and --output are required");
            return 2;
        }

        if (!File.Exists(inputPath))
        {
            Console.Error.WriteLine($"visual-diff frame: --input file not found: '{inputPath}'");
            return 2;
        }

        PngFramingResult result;
        try
        {
            result = PngFramingEngine.Frame(new PngFramingRequest(
                InputPath: inputPath,
                OutputPath: outputPath,
                Padding: padding,
                MaxWidth: maxWidth,
                MaxBytes: maxBytes,
                Tolerance: tolerance
            ));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Console.Error.WriteLine($"visual-diff frame: failed to frame '{inputPath}': {ex.Message}");
            return 2;
        }

        Console.WriteLine(
            string.Format(
                CultureInfo.InvariantCulture,
                "visual-diff frame: {0} ({1}x{2}, {3} bytes)",
                outputPath,
                result.OutputWidth,
                result.OutputHeight,
                result.ByteSize
            )
        );

        if (result.ByteSize > maxBytes)
        {
            Console.Error.WriteLine(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "visual-diff frame: output '{0}' ({1} bytes) exceeds --max-bytes ({2})",
                    outputPath,
                    result.ByteSize,
                    maxBytes
                )
            );
            return 1;
        }

        return 0;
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
