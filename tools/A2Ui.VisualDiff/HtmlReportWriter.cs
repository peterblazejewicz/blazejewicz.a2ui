using System.Globalization;
using System.Net;
using System.Text;

namespace Blazejewicz.A2Ui.VisualDiff;

/// <summary>
/// Emits a single self-contained UTF-8 HTML visual diff report with base64-embedded PNGs
/// and zero external network dependencies.
/// </summary>
internal static class HtmlReportWriter
{
    public static string BuildHtml(
        IReadOnlyList<VisualDiffEntry> entries,
        string? baseSha,
        string rendererScope,
        string? filter
    )
    {
        int changedCount = entries.Count(static e => e.ChangedPixels > 0);
        double maxPercent = entries.Count == 0 ? 0.0 : entries.Max(static e => e.ChangedPercent);

        var sb = new StringBuilder();
        sb.Append("""
            <!DOCTYPE html>
            <html lang="en">
            <head>
            <meta charset="utf-8" />
            <meta name="viewport" content="width=device-width, initial-scale=1" />
            <title>A2UI Visual Diff Report</title>
            <style>
              body { font-family: system-ui, -apple-system, sans-serif; margin: 24px; background: #f6f7f9; color: #1b1f23; }
              h1 { margin: 0 0 8px; font-size: 22px; }
              .summary { display: flex; flex-wrap: wrap; gap: 16px; margin-bottom: 20px; padding: 12px 16px; background: #fff; border: 1px solid #d0d7de; border-radius: 8px; font-size: 14px; }
              .badge { display: inline-block; padding: 2px 8px; border-radius: 999px; font-size: 12px; font-weight: 600; }
              .badge-ok { background: #dafbe1; color: #116329; }
              .badge-diff { background: #ffebe9; color: #a40e26; }
              .badge-dim { background: #fff8c5; color: #6f4e00; }
              .card { background: #fff; border: 1px solid #d0d7de; border-radius: 8px; padding: 16px; margin-bottom: 16px; }
              .card-header { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: center; gap: 8px; margin-bottom: 12px; }
              .scenario { font-family: ui-monospace, SFMono-Regular, monospace; font-size: 13px; font-weight: 600; }
              .meta { font-size: 12px; color: #57606a; }
              .grid { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 12px; }
              figure { margin: 0; }
              figcaption { font-size: 12px; color: #57606a; margin-bottom: 4px; }
              img { display: block; width: 100%; height: auto; border: 1px solid #d0d7de; border-radius: 4px; background: #fff; }
              .missing { padding: 24px; text-align: center; border: 1px dashed #d0d7de; border-radius: 4px; color: #57606a; font-size: 12px; }
            </style>
            </head>
            <body>
            <h1>A2UI Visual Diff Report</h1>
            <div class="summary">
            """);
        sb.Append(CultureInfo.InvariantCulture, $"  <span><strong>Base:</strong> {Escape(string.IsNullOrEmpty(baseSha) ? "(unspecified)" : baseSha)}</span>\n");
        sb.Append(CultureInfo.InvariantCulture, $"  <span><strong>Renderer:</strong> {Escape(rendererScope)}</span>\n");
        sb.Append(CultureInfo.InvariantCulture, $"  <span><strong>Filter:</strong> {Escape(string.IsNullOrEmpty(filter) ? "(none)" : filter)}</span>\n");
        sb.Append(CultureInfo.InvariantCulture, $"  <span><strong>Scenarios:</strong> {entries.Count}</span>\n");
        sb.Append(CultureInfo.InvariantCulture, $"  <span><strong>Changed:</strong> {changedCount}</span>\n");
        sb.Append(CultureInfo.InvariantCulture, $"  <span><strong>Max Diff:</strong> {maxPercent:F2}%</span>\n");
        sb.Append("</div>\n");

        foreach (VisualDiffEntry entry in entries)
        {
            string badgeClass = entry.ChangedPixels > 0 ? "badge-diff" : "badge-ok";
            string pctText = $"{entry.ChangedPercent.ToString("F2", CultureInfo.InvariantCulture)}%";

            sb.Append("<section class=\"card\">\n");
            sb.Append("  <div class=\"card-header\">\n");
            sb.Append(CultureInfo.InvariantCulture, $"    <span class=\"scenario\">{Escape(entry.ScenarioId)}</span>\n");
            sb.Append("    <div>\n");
            if (entry.DimensionMismatch)
            {
                sb.Append("      <span class=\"badge badge-dim\">SIZE MISMATCH</span>\n");
            }

            sb.Append(CultureInfo.InvariantCulture, $"      <span class=\"badge {badgeClass}\">{pctText} ({entry.ChangedPixels} px)</span>\n");
            sb.Append("    </div>\n");
            sb.Append("  </div>\n");
            sb.Append(
                CultureInfo.InvariantCulture,
                $"  <div class=\"meta\">Renderer: {Escape(entry.Renderer)} &middot; Before: {entry.BeforeWidth}&times;{entry.BeforeHeight} &middot; After: {entry.AfterWidth}&times;{entry.AfterHeight}</div>\n"
            );
            sb.Append("  <div class=\"grid\">\n");
            AppendImageFigure(sb, "Before", entry.ScenarioId, entry.BeforeDataUri);
            AppendImageFigure(sb, "After", entry.ScenarioId, entry.AfterDataUri);
            AppendImageFigure(sb, "Pixel-Diff Heatmap", entry.ScenarioId, entry.HeatmapDataUri);
            sb.Append("  </div>\n");
            sb.Append("</section>\n");
        }

        sb.Append("</body>\n</html>\n");
        return sb.ToString();
    }

    private static void AppendImageFigure(StringBuilder sb, string label, string scenarioId, string dataUri)
    {
        sb.Append("    <figure>\n");
        sb.Append(CultureInfo.InvariantCulture, $"      <figcaption>{Escape(label)}</figcaption>\n");
        if (string.IsNullOrEmpty(dataUri))
        {
            sb.Append("      <div class=\"missing\">Missing image</div>\n");
        }
        else
        {
            sb.Append(CultureInfo.InvariantCulture, $"      <img alt=\"{Escape(label)} - {Escape(scenarioId)}\" src=\"{Escape(dataUri)}\" />\n");
        }

        sb.Append("    </figure>\n");
    }

    private static string Escape(string value) => WebUtility.HtmlEncode(value);
}
