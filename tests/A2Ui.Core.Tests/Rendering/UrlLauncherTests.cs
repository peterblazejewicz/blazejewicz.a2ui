using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Blazejewicz.A2Ui.Core.Functions;
using IAsyncUrlLauncher = Blazejewicz.A2Ui.Core.Rendering.IUrlLauncher;
using ILegacyUrlLauncher = Blazejewicz.A2Ui.Core.Functions.IUrlLauncher;

namespace Blazejewicz.A2Ui.Core.Tests.Rendering;

public sealed class UrlLauncherTests
{
    [Theory]
    [InlineData(FunctionCallerRole.RendererPropertyBinding)]
    [InlineData(FunctionCallerRole.RendererCheck)]
    [InlineData(FunctionCallerRole.AgentRpc)]
    public void OpenUrl_WithoutUserActivation_ThrowsAndDoesNotInvokeLauncher(FunctionCallerRole callerRole)
    {
        var asyncLauncher = new RecordingAsyncUrlLauncher();
        var legacyLauncher = new RecordingLegacyUrlLauncher();
        var args = CreateArgs("https://example.com/docs");
        var context = new FunctionEvaluationContext
        {
            CallerRole = callerRole,
            AsyncUrlLauncher = asyncLauncher,
            UrlLauncher = legacyLauncher,
        };

        var exception = Assert.Throws<A2UiEvaluationException>(() => BuiltInFunctions.OpenUrl(args, context));

        Assert.Contains("activation", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(asyncLauncher.Calls);
        Assert.Empty(legacyLauncher.LaunchedUrls);
    }

    [Fact]
    public void OpenUrl_WithRendererAction_SucceedsAndPassesUserActivation()
    {
        var asyncLauncher = new RecordingAsyncUrlLauncher();
        var context = new FunctionEvaluationContext
        {
            CallerRole = FunctionCallerRole.RendererAction,
            AsyncUrlLauncher = asyncLauncher,
        };

        string? result = BuiltInFunctions.OpenUrl(CreateArgs("https://example.com/docs"), context);

        Assert.Null(result);
        var call = Assert.Single(asyncLauncher.Calls);
        Assert.Equal(new Uri("https://example.com/docs"), call.Url);
        Assert.True(call.HasUserActivation);
        Assert.Equal(CancellationToken.None, call.CancellationToken);
    }

    [Theory]
    [InlineData("http://example.com/page")]
    [InlineData("https://example.com/page")]
    [InlineData("mailto:user@example.com")]
    [InlineData("tel:+15551234567")]
    public void OpenUrl_AllowedSchemes_InvokeAsyncUrlLauncher(string url)
    {
        var asyncLauncher = new RecordingAsyncUrlLauncher();
        var context = new FunctionEvaluationContext
        {
            CallerRole = FunctionCallerRole.RendererAction,
            AsyncUrlLauncher = asyncLauncher,
        };

        string? result = BuiltInFunctions.OpenUrl(CreateArgs(url), context);

        Assert.Null(result);
        var call = Assert.Single(asyncLauncher.Calls);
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
    public void OpenUrl_RejectedSchemesAndRelativePaths_ThrowWithoutInvokingLaunchers(string url)
    {
        var asyncLauncher = new RecordingAsyncUrlLauncher();
        var legacyLauncher = new RecordingLegacyUrlLauncher();
        var context = new FunctionEvaluationContext
        {
            CallerRole = FunctionCallerRole.RendererAction,
            AsyncUrlLauncher = asyncLauncher,
            UrlLauncher = legacyLauncher,
        };

        Assert.Throws<A2UiEvaluationException>(() => BuiltInFunctions.OpenUrl(CreateArgs(url), context));

        Assert.Empty(asyncLauncher.Calls);
        Assert.Empty(legacyLauncher.LaunchedUrls);
    }

    [Fact]
    public void OpenUrl_WhenBothLaunchersConfigured_PrefersAsyncUrlLauncher()
    {
        var asyncLauncher = new RecordingAsyncUrlLauncher();
        var legacyLauncher = new RecordingLegacyUrlLauncher();
        var context = new FunctionEvaluationContext
        {
            CallerRole = FunctionCallerRole.RendererAction,
            AsyncUrlLauncher = asyncLauncher,
            UrlLauncher = legacyLauncher,
        };

        string? result = BuiltInFunctions.OpenUrl(CreateArgs("https://example.com/preferred"), context);

        Assert.Null(result);
        var call = Assert.Single(asyncLauncher.Calls);
        Assert.Equal(new Uri("https://example.com/preferred"), call.Url);
        Assert.True(call.HasUserActivation);
        Assert.Empty(legacyLauncher.LaunchedUrls);
    }

    [Fact]
    public void OpenUrl_WhenOnlyLegacyLauncherConfigured_FallsBackToLegacyLauncher()
    {
        var legacyLauncher = new RecordingLegacyUrlLauncher();
        var context = new FunctionEvaluationContext
        {
            CallerRole = FunctionCallerRole.RendererAction,
            UrlLauncher = legacyLauncher,
        };

        string? result = BuiltInFunctions.OpenUrl(CreateArgs("https://example.com/legacy"), context);

        Assert.Null(result);
        Assert.Equal("https://example.com/legacy", Assert.Single(legacyLauncher.LaunchedUrls));
    }

    [Fact]
    public void OpenUrl_WhenAsyncLauncherReturnsFaultedValueTask_DoesNotThrowSynchronously()
    {
        var asyncLauncher = new RecordingAsyncUrlLauncher
        {
            ResultFactory = static () => ValueTask.FromException(new InvalidOperationException("launch failed")),
        };
        var context = new FunctionEvaluationContext
        {
            CallerRole = FunctionCallerRole.RendererAction,
            AsyncUrlLauncher = asyncLauncher,
        };

        string? result = BuiltInFunctions.OpenUrl(CreateArgs("https://example.com/fault"), context);

        Assert.Null(result);
        Assert.Single(asyncLauncher.Calls);
    }

    [Fact]
    public void OpenUrl_WhenAsyncLauncherReturnsPendingValueTaskThatLaterFaults_ReturnsWithoutBlockingOrThrowing()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var asyncLauncher = new RecordingAsyncUrlLauncher
        {
            ResultFactory = () => new ValueTask(completion.Task),
        };
        var context = new FunctionEvaluationContext
        {
            CallerRole = FunctionCallerRole.RendererAction,
            AsyncUrlLauncher = asyncLauncher,
        };

        string? result = BuiltInFunctions.OpenUrl(CreateArgs("https://example.com/pending"), context);

        Assert.Null(result);
        Assert.Single(asyncLauncher.Calls);
        Assert.False(completion.Task.IsCompleted);

        completion.SetException(new InvalidOperationException("delayed launch failed"));
        Assert.True(completion.Task.IsFaulted);
    }

    private static Dictionary<string, string?> CreateArgs(string url) =>
        new(StringComparer.Ordinal) { ["url"] = url };

    private sealed record LaunchCall(Uri Url, bool HasUserActivation, CancellationToken CancellationToken);

    private sealed class RecordingAsyncUrlLauncher : IAsyncUrlLauncher
    {
        public List<LaunchCall> Calls { get; } = [];

        public Func<ValueTask>? ResultFactory { get; init; }

        public ValueTask OpenAsync(Uri url, bool hasUserActivation, CancellationToken cancellationToken = default)
        {
            this.Calls.Add(new LaunchCall(url, hasUserActivation, cancellationToken));
            return this.ResultFactory is not null ? this.ResultFactory() : ValueTask.CompletedTask;
        }
    }

    private sealed class RecordingLegacyUrlLauncher : ILegacyUrlLauncher
    {
        public List<string> LaunchedUrls { get; } = [];

        public bool TryLaunchUrl(string url)
        {
            this.LaunchedUrls.Add(url);
            return true;
        }
    }
}
