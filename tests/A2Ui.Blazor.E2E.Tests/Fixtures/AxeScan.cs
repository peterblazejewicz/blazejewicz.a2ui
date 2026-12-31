using System.Globalization;
using System.Text;
using Deque.AxeCore.Commons;
using Deque.AxeCore.Playwright;
using Microsoft.Playwright;
using Xunit;

namespace Blazejewicz.A2Ui.Blazor.E2E.Tests.Fixtures;

/// <summary>
/// The axe-core WCAG 2.2 AA scan shared by the browser test projects.
/// </summary>
internal static class AxeScan
{
    private static readonly AxeRunOptions s_wcag22Aa = new()
    {
        RunOnly = RunOnlyOptions.Tags("wcag2a", "wcag2aa", "wcag21aa", "wcag22aa"),
    };

    public static Task<AxeResult> RunWcag22AaScanAsync(IPage page) => page.RunAxe(s_wcag22Aa);

    public static Task<AxeResult> RunWcag22AaScanAsync(ILocator part) => part.RunAxe(s_wcag22Aa);

    public static void AssertNoAxeViolations(AxeResult result, string surfaceLabel)
    {
        if (result.Violations is not { Length: > 0 })
        {
            return;
        }

        StringBuilder sb = new();
        sb.Append(CultureInfo.InvariantCulture, $"WCAG 2.2 AA violations on '{surfaceLabel}' ({result.Violations.Length}):");
        foreach (AxeResultItem violation in result.Violations)
        {
            sb.AppendLine();
            sb.Append(CultureInfo.InvariantCulture, $"- [{violation.Impact ?? "unknown"}] {violation.Id}: {violation.Help}");
            foreach (AxeResultNode node in violation.Nodes)
            {
                string target = node.Target is not null ? node.Target.ToString() : "(unknown target)";
                sb.AppendLine();
                sb.Append(CultureInfo.InvariantCulture, $"    target: {target} | html: {node.Html}");
            }
        }

        Assert.Fail(sb.ToString());
    }
}
