using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Core.Rendering;

namespace Blazejewicz.A2Ui.Core.Tests.Rendering;

public sealed class UrlLauncherTests
{
    [Theory]
    [InlineData(FunctionCallerRole.RendererPropertyBinding)]
    [InlineData(FunctionCallerRole.RendererCheck)]
    [InlineData(FunctionCallerRole.AgentRpc)]
    public void OpenUrl_WithoutUserActivation_ThrowsAndDoesNotInvokeLauncher(FunctionCallerRole callerRole)
    {
        var launcher = new RecordingUrlLauncher();
        var args = CreateArgs("https://example.com/docs");
        var context = new FunctionEvaluationContext
        {
            CallerRole = callerRole,
            UrlLauncher = launcher,
        };

        var exception = Assert.Throws<A2UiEvaluationException>(() => BuiltInFunctions.OpenUrl(args, context));

        Assert.Contains("activation", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(launcher.Calls);
    }

    [Fact]
    public void OpenUrl_WithRendererAction_SucceedsAndPassesUserActivation()
    {
        var launcher = new RecordingUrlLauncher();
        var context = new FunctionEvaluationContext
        {
            CallerRole = FunctionCallerRole.RendererAction,
            UrlLauncher = launcher,
        };

        string? result = BuiltInFunctions.OpenUrl(CreateArgs("https://example.com/docs"), context);

        Assert.Null(result);
        var call = Assert.Single(launcher.Calls);
        Assert.Equal(new Uri("https://example.com/docs"), call.Url);
        Assert.True(call.HasUserActivation);
        Assert.Equal(CancellationToken.None, call.CancellationToken);
    }

    [Theory]
    [InlineData("http://example.com/page")]
    [InlineData("https://example.com/page")]
    [InlineData("mailto:user@example.com")]
    [InlineData("tel:+15551234567")]
    public void OpenUrl_AllowedSchemes_InvokeUrlLauncher(string url)
    {
        var launcher = new RecordingUrlLauncher();
        var context = new FunctionEvaluationContext
        {
            CallerRole = FunctionCallerRole.RendererAction,
            UrlLauncher = launcher,
        };

        string? result = BuiltInFunctions.OpenUrl(CreateArgs(url), context);

        Assert.Null(result);
        var call = Assert.Single(launcher.Calls);
        Assert.Equal(new Uri(url), call.Url);
        Assert.True(call.HasUserActivation);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("file:///etc/passwd")]
    [InlineData("data:text/html,<script>alert(1)</script>")]
    [InlineData("ftp://example.com/file.txt")]
    [InlineData("/relative/path")]
    [InlineData("docs/index.html")]
    public void OpenUrl_RejectedSchemesAndRelativePaths_ThrowWithoutInvokingLauncher(string url)
    {
        var launcher = new RecordingUrlLauncher();
        var context = new FunctionEvaluationContext
        {
            CallerRole = FunctionCallerRole.RendererAction,
            UrlLauncher = launcher,
        };

        Assert.Throws<A2UiEvaluationException>(() => BuiltInFunctions.OpenUrl(CreateArgs(url), context));

        Assert.Empty(launcher.Calls);
    }

    [Fact]
    public void OpenUrl_WhenLauncherReturnsFaultedValueTask_DoesNotThrowSynchronously()
    {
        var launcher = new RecordingUrlLauncher
        {
            ResultFactory = static () => ValueTask.FromException(new InvalidOperationException("launch failed")),
        };
        var context = new FunctionEvaluationContext
        {
            CallerRole = FunctionCallerRole.RendererAction,
            UrlLauncher = launcher,
        };

        string? result = BuiltInFunctions.OpenUrl(CreateArgs("https://example.com/fault"), context);

        Assert.Null(result);
        Assert.Single(launcher.Calls);
    }

    [Fact]
    public void OpenUrl_WhenLauncherReturnsPendingValueTaskThatLaterFaults_ReturnsWithoutBlockingOrThrowing()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var launcher = new RecordingUrlLauncher
        {
            ResultFactory = () => new ValueTask(completion.Task),
        };
        var context = new FunctionEvaluationContext
        {
            CallerRole = FunctionCallerRole.RendererAction,
            UrlLauncher = launcher,
        };

        string? result = BuiltInFunctions.OpenUrl(CreateArgs("https://example.com/pending"), context);

        Assert.Null(result);
        Assert.Single(launcher.Calls);
        Assert.False(completion.Task.IsCompleted);

        completion.SetException(new InvalidOperationException("delayed launch failed"));
        Assert.True(completion.Task.IsFaulted);
    }

    private static Dictionary<string, string?> CreateArgs(string url) =>
        new(StringComparer.Ordinal) { ["url"] = url };

    private sealed record LaunchCall(Uri Url, bool HasUserActivation, CancellationToken CancellationToken);

    private sealed class RecordingUrlLauncher : IUrlLauncher
    {
        public List<LaunchCall> Calls { get; } = [];

        public Func<ValueTask>? ResultFactory { get; init; }

        public ValueTask OpenAsync(Uri url, bool hasUserActivation, CancellationToken cancellationToken = default)
        {
            this.Calls.Add(new LaunchCall(url, hasUserActivation, cancellationToken));
            return this.ResultFactory is not null ? this.ResultFactory() : ValueTask.CompletedTask;
        }
    }
}
