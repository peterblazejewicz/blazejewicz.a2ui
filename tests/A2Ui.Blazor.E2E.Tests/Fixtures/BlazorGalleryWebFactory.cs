using System.Collections.Concurrent;
using Blazejewicz.A2Ui.Blazor.Gallery.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Blazejewicz.A2Ui.Blazor.E2E.Tests.Fixtures;

/// <summary>
/// Hosts <c>A2Ui.Blazor.Gallery</c> on a real ephemeral Kestrel loopback port (<c>UseKestrel(0)</c>)
/// so Playwright Chromium exercises live HTTP, SignalR, Blazor WebAssembly, CSP, and SSE endpoints.
/// </summary>
public sealed class BlazorGalleryWebFactory : WebApplicationFactory<Program>
{
    /// <summary>Gets the in-memory harness store backing <c>/test-harness/{{sessionId}}</c>.</summary>
    public InMemoryE2eHarnessStore HarnessStore { get; } = new();

    /// <summary>Gets the stream/action hook backing <c>/agui/sse</c> and <c>/a2a</c>.</summary>
    public E2eStreamHook StreamHook { get; } = new();

    /// <summary>Gets the live loopback base URI bound by Kestrel (e.g. <c>http://127.0.0.1:54321/</c>).</summary>
    public Uri ServerAddress
    {
        get
        {
            this.EnsureServerStarted();
            return this.ClientOptions.BaseAddress;
        }
    }

    /// <summary>Ensures the Kestrel server is running before Playwright navigates.</summary>
    public void EnsureServerStarted()
    {
        _ = this.Services;
    }

    /// <inheritdoc />
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseEnvironment("Development");
        builder.ConfigureServices(services =>
        {
            services.AddSingleton<IE2eHarnessStore>(this.HarnessStore);
            services.AddSingleton<IE2eStreamHook>(this.StreamHook);
        });
    }

    /// <inheritdoc />
    protected override IHost CreateHost(IHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // Build and start a real Kestrel host on an ephemeral loopback port while returning
        // the TestServer host required by WebApplicationFactory's disposal contract.
        IHost testHost = builder.Build();
        builder.ConfigureWebHost(webHostBuilder =>
            webHostBuilder.UseKestrel(options => options.Listen(System.Net.IPAddress.Loopback, 0))
        );

        IHost kestrelHost = builder.Build();
        kestrelHost.Start();

        Microsoft.AspNetCore.Hosting.Server.IServer server = kestrelHost.Services
            .GetRequiredService<Microsoft.AspNetCore.Hosting.Server.IServer>();
        Microsoft.AspNetCore.Hosting.Server.Features.IServerAddressesFeature addresses = server.Features
            .Get<Microsoft.AspNetCore.Hosting.Server.Features.IServerAddressesFeature>()
            ?? throw new InvalidOperationException("Kestrel server did not expose IServerAddressesFeature.");

        string rawAddress = addresses.Addresses.FirstOrDefault()
            ?? throw new InvalidOperationException("Kestrel server did not bind any listening address.");

        this._kestrelHost = kestrelHost;
        this.ClientOptions.BaseAddress = new Uri(rawAddress.TrimEnd('/') + "/", UriKind.Absolute);

        testHost.Start();
        return testHost;
    }

    private IHost? _kestrelHost;

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing && this._kestrelHost is not null)
        {
            try
            {
                this._kestrelHost.StopAsync().GetAwaiter().GetResult();
            }
            finally
            {
                this._kestrelHost.Dispose();
                this._kestrelHost = null;
            }
        }

        base.Dispose(disposing);
    }
}

/// <summary>
/// Deterministic E2E hook controlling progressive SSE chunk emission and capturing <c>/a2a</c> POSTs.
/// </summary>
public sealed class E2eStreamHook : IE2eStreamHook
{
    private readonly ConcurrentQueue<string> _capturedA2aBodies = new();
    private volatile TaskCompletionSource _secondChunkGate = CreateCompletedGate();
    private volatile TaskCompletionSource _firstChunkFlushed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Gets all POST request bodies received by <c>/a2a</c>.</summary>
    public IReadOnlyList<string> CapturedA2aBodies => [.. this._capturedA2aBodies];

    /// <summary>Arms a manual gate holding chunk 2 of <c>/agui/sse</c> until <see cref="ReleaseSecondChunk"/> is called.</summary>
    public void HoldSecondChunk()
    {
        this._firstChunkFlushed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        this._secondChunkGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    /// <summary>Completes once <c>/agui/sse</c> has flushed chunk 1 and reached the gate.</summary>
    public Task WaitForFirstChunkFlushedAsync(TimeSpan timeout) =>
        this._firstChunkFlushed.Task.WaitAsync(timeout);

    /// <summary>Releases chunk 2 of <c>/agui/sse</c>.</summary>
    public void ReleaseSecondChunk() => this._secondChunkGate.TrySetResult();

    /// <summary>Clears captured <c>/a2a</c> bodies and releases any active SSE gate.</summary>
    public void Reset()
    {
        while (this._capturedA2aBodies.TryDequeue(out _))
        {
        }

        this._secondChunkGate.TrySetResult();
        this._secondChunkGate = CreateCompletedGate();
        this._firstChunkFlushed.TrySetResult();
    }

    /// <inheritdoc />
    public async Task WaitBeforeSecondChunkAsync(CancellationToken cancellationToken)
    {
        TaskCompletionSource gate = this._secondChunkGate;
        this._firstChunkFlushed.TrySetResult();
        await gate.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task RecordA2aPostAsync(string body, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        this._capturedA2aBodies.Enqueue(body);
        return Task.CompletedTask;
    }

    private static TaskCompletionSource CreateCompletedGate()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        gate.SetResult();
        return gate;
    }
}
