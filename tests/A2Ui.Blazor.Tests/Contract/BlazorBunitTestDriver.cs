using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using Blazejewicz.A2Ui.Blazor.Components;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Renderer.ContractTests.Contracts;
using Blazejewicz.A2Ui.TestHelpers;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Blazejewicz.A2Ui.Blazor.Tests.Contract;

/// <summary>
/// <see cref="IA2UiRendererTestDriver"/> implementation hosting <see cref="A2UiSurface"/>
/// inside <c>bUnit</c> v2 <see cref="BunitContext"/>.
/// </summary>
public sealed class BlazorBunitTestDriver(Action<A2UiBlazorOptions>? configureBlazor = null) : IA2UiRendererTestDriver
{
    private const string InteropModulePath = "./_content/Blazejewicz.A2Ui.Blazor/js/a2ui-interop.js";

    private static readonly string[] s_surfaceOperationKeys =
    [
        "createSurface",
        "updateComponents",
        "updateDataModel",
        "deleteSurface",
    ];

    /// <inheritdoc />
    public string RendererName => "Blazor (bUnit)";

    /// <inheritdoc />
    public string RendererActivitySourceName => A2UiBlazorTelemetry.ActivitySourceName;

    /// <inheritdoc />
    public bool SupportsNativeMediaElements => true;

    /// <inheritdoc />
    public async Task<IRenderedSurfaceHandle> MountAsync(
        IReadOnlyList<string> messageJsonPayloads,
        RendererDriverOptions? options = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(messageJsonPayloads);
        cancellationToken.ThrowIfCancellationRequested();

        options ??= new RendererDriverOptions();
        BunitContext bunitContext = new();
        bunitContext.JSInterop.Mode = JSRuntimeMode.Loose;

        ModalJsState modalState = ConfigureJsInterop(bunitContext);

        TestLoggerProvider? loggerProvider = options.CaptureLogs ? new TestLoggerProvider() : null;
        ILoggerFactory? loggerFactory = loggerProvider?.CreateFactory();
        TestActivityListener? activityListener = options.CaptureActivities
            ? new TestActivityListener(this.RendererActivitySourceName, A2UiTelemetry.ActivitySourceName)
            : null;

        try
        {
            if (loggerFactory is not null)
            {
                bunitContext.Services.AddSingleton(loggerFactory);
                bunitContext.Services.AddSingleton(typeof(ILogger<>), typeof(Logger<>));
            }

            if (options.SurfaceManagerOptions is not null)
            {
                bunitContext.Services.AddSingleton(Microsoft.Extensions.Options.Options.Create(options.SurfaceManagerOptions));
            }

            if (options.FunctionRegistry is not null)
            {
                bunitContext.Services.AddSingleton(options.FunctionRegistry);
            }

            if (options.RpcHandler is not null)
            {
                bunitContext.Services.AddSingleton(options.RpcHandler);
            }

            if (options.UrlLauncher is not null)
            {
                bunitContext.Services.AddSingleton(options.UrlLauncher);
            }

            bunitContext.Services.AddA2UiBlazor(blazorOptions =>
            {
                if (options.MediaUrlPolicy is not null)
                {
                    blazorOptions.MediaUrlPolicy = options.MediaUrlPolicy;
                }

                configureBlazor?.Invoke(blazorOptions);
            });

            SurfaceManager surfaceManager = bunitContext.Services.GetRequiredService<SurfaceManager>();
            List<UserActionEventArgs> actions = [];
            List<RendererToAgentMessage> errors = [];
            surfaceManager.ErrorReported += (_, message) => errors.Add(message);

            foreach (string payload in messageJsonPayloads)
            {
                surfaceManager.Process(payload);
            }

            string? targetSurfaceId = options.SurfaceId
                ?? ExtractFirstSurfaceId(messageJsonPayloads)
                ?? surfaceManager.GetSurfaces().FirstOrDefault()?.SurfaceId;

            bunitContext.Renderer.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
            object callbackReceiver = new();
            IRenderedComponent<A2UiSurface> rendered = bunitContext.Render<A2UiSurface>(parameters => parameters
                .Add(p => p.SurfaceId, targetSurfaceId)
                .Add(
                    p => p.OnUserAction,
                    EventCallback.Factory.Create<UserActionEventArgs>(callbackReceiver, args => actions.Add(args))
                )
                .Add(
                    p => p.OnErrorReported,
                    EventCallback.Factory.Create<RendererToAgentMessage>(callbackReceiver, msg => errors.Add(msg))
                )
            );

            await rendered.InvokeAsync(static () => { }).ConfigureAwait(false);

            return new BlazorBunitSurfaceHandle(
                bunitContext,
                rendered,
                surfaceManager,
                targetSurfaceId,
                modalState,
                actions,
                errors,
                loggerProvider,
                loggerFactory,
                activityListener
            );
        }
        catch
        {
            activityListener?.Dispose();
            loggerFactory?.Dispose();
            loggerProvider?.Dispose();
            await bunitContext.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    private static ModalJsState ConfigureJsInterop(BunitContext bunitContext)
    {
        ModalJsState state = new();
        BunitJSModuleInterop module = bunitContext.JSInterop.SetupModule(InteropModulePath);
        module.Mode = JSRuntimeMode.Loose;

        module.SetupVoid("showModal", invocation =>
        {
            state.RecordOpen(ExtractElementRefId(invocation));
            return true;
        }).SetVoidResult();

        module.SetupVoid("closeModal", invocation =>
        {
            state.RecordClose(ExtractElementRefId(invocation));
            return true;
        }).SetVoidResult();

        module.SetupVoid("openUrl", _ => true).SetVoidResult();
        module.SetupVoid("observeWeights", _ => true).SetVoidResult();
        module.SetupVoid("unobserveWeights", _ => true).SetVoidResult();

        return state;
    }

    private static string? ExtractElementRefId(JSRuntimeInvocation invocation)
    {
        if (invocation.Arguments.Count > 0 && invocation.Arguments[0] is ElementReference elementRef)
        {
            return elementRef.Id;
        }

        return null;
    }

    private static string? ExtractFirstSurfaceId(IReadOnlyList<string> payloads)
    {
        foreach (string rawJson in payloads)
        {
            if (string.IsNullOrWhiteSpace(rawJson))
            {
                continue;
            }

            try
            {
                using JsonDocument doc = JsonDocument.Parse(rawJson);
                if (doc.RootElement.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                foreach (string opKey in s_surfaceOperationKeys)
                {
                    if (
                        doc.RootElement.TryGetProperty(opKey, out JsonElement opEl)
                        && opEl.ValueKind == JsonValueKind.Object
                        && opEl.TryGetProperty("surfaceId", out JsonElement idEl)
                        && idEl.ValueKind == JsonValueKind.String
                    )
                    {
                        return idEl.GetString();
                    }
                }
            }
            catch (JsonException)
            {
                // Ignore malformed payloads here; SurfaceManager reports the structured error.
            }
        }

        return null;
    }

    private sealed class ModalJsState
    {
        private readonly ConcurrentDictionary<string, byte> _openElementRefIds = new(StringComparer.Ordinal);
        private int _unmatchedOpenCount;

        public void RecordOpen(string? elementRefId)
        {
            if (!string.IsNullOrEmpty(elementRefId))
            {
                this._openElementRefIds[elementRefId] = 0;
            }
            else
            {
                Interlocked.Increment(ref this._unmatchedOpenCount);
            }
        }

        public void RecordClose(string? elementRefId)
        {
            if (!string.IsNullOrEmpty(elementRefId))
            {
                this._openElementRefIds.TryRemove(elementRefId, out _);
            }
            else
            {
                int current;
                do
                {
                    current = Volatile.Read(ref this._unmatchedOpenCount);
                    if (current <= 0)
                    {
                        return;
                    }
                }
                while (Interlocked.CompareExchange(ref this._unmatchedOpenCount, current - 1, current) != current);
            }
        }

        public bool IsDialogOpen(IElement dialogElement)
        {
            if (dialogElement.HasAttribute("open"))
            {
                return true;
            }

            foreach (string openId in this._openElementRefIds.Keys)
            {
                if (dialogElement.HasAttribute($"_bl_{openId}"))
                {
                    return true;
                }
            }

            // Fallback when bUnit does not stamp _bl_<id> attributes onto AngleSharp elements.
            return !this._openElementRefIds.IsEmpty || Volatile.Read(ref this._unmatchedOpenCount) > 0;
        }
    }

    private sealed class BlazorBunitSurfaceHandle(
        BunitContext bunitContext,
        IRenderedComponent<A2UiSurface> rendered,
        SurfaceManager surfaceManager,
        string? targetSurfaceId,
        ModalJsState modalState,
        List<UserActionEventArgs> actions,
        List<RendererToAgentMessage> errors,
        TestLoggerProvider? loggerProvider,
        ILoggerFactory? loggerFactory,
        TestActivityListener? activityListener
    ) : IRenderedSurfaceHandle
    {
        private readonly BunitContext _bunitContext = bunitContext;
        private readonly IRenderedComponent<A2UiSurface> _rendered = rendered;
        private readonly string? _targetSurfaceId = targetSurfaceId;
        private readonly ModalJsState _modalState = modalState;
        private readonly List<UserActionEventArgs> _actions = actions;
        private readonly List<RendererToAgentMessage> _errors = errors;
        private readonly TestLoggerProvider? _loggerProvider = loggerProvider;
        private readonly ILoggerFactory? _loggerFactory = loggerFactory;
        private readonly TestActivityListener? _activityListener = activityListener;
        private bool _disposed;

        public Surface? Surface => this._targetSurfaceId is not null
            ? this.SurfaceManager.GetSurface(this._targetSurfaceId)
            : this.SurfaceManager.GetSurfaces().FirstOrDefault();

        public SurfaceManager SurfaceManager { get; } = surfaceManager;

        public IReadOnlyList<UserActionEventArgs> Actions => this._actions;

        public IReadOnlyList<RendererToAgentMessage> Errors => this._errors;

        public IReadOnlyList<TestLogEntry> Logs =>
            this._loggerProvider is not null ? [.. this._loggerProvider.Entries] : [];

        public IReadOnlyList<Activity> Activities =>
            this._activityListener is not null ? [.. this._activityListener.StoppedActivities] : [];

        public async Task ProcessMessagesAsync(
            IReadOnlyList<string> messageJsonPayloads,
            CancellationToken cancellationToken = default
        )
        {
            ArgumentNullException.ThrowIfNull(messageJsonPayloads);
            cancellationToken.ThrowIfCancellationRequested();

            await this._rendered.InvokeAsync(() =>
            {
                foreach (string json in messageJsonPayloads)
                {
                    this.SurfaceManager.Process(json);
                }
            }).ConfigureAwait(false);
        }

        public async Task RefreshAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await this._rendered.InvokeAsync(static () => { }).ConfigureAwait(false);
        }

        public Task<IReadOnlyList<RenderedNodeSnapshot>> InspectTreeAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IElement surfaceRoot = this.GetSurfaceRootElement();
            IHtmlCollection<IElement> nodes = surfaceRoot.QuerySelectorAll("[data-a2ui-id]");
            List<RenderedNodeSnapshot> snapshots = new(nodes.Length);

            foreach (IElement node in nodes)
            {
                snapshots.Add(BuildSnapshot(surfaceRoot, node));
            }

            return Task.FromResult<IReadOnlyList<RenderedNodeSnapshot>>(snapshots);
        }

        public async Task<RenderedNodeSnapshot?> FindNodeAsync(
            string componentId,
            int? templateIndex = 0,
            CancellationToken cancellationToken = default
        )
        {
            IReadOnlyList<RenderedNodeSnapshot> all = await this.InspectTreeAsync(cancellationToken).ConfigureAwait(false);

            if (templateIndex.HasValue)
            {
                RenderedNodeSnapshot? exact = all.FirstOrDefault(n =>
                    string.Equals(n.ComponentId, componentId, StringComparison.Ordinal)
                    && n.TemplateIndex == templateIndex.Value
                );
                if (exact is not null)
                {
                    return exact;
                }

                if (templateIndex.Value == 0)
                {
                    return all.FirstOrDefault(n =>
                        string.Equals(n.ComponentId, componentId, StringComparison.Ordinal)
                        && n.TemplateIndex is null
                    );
                }

                return null;
            }

            return all.FirstOrDefault(n =>
                string.Equals(n.ComponentId, componentId, StringComparison.Ordinal)
            );
        }

        public Task<IReadOnlyList<string>> GetVisibleTextsAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IElement surfaceRoot = this.GetSurfaceRootElement();
            List<string> texts = [];
            CollectVisibleText(surfaceRoot, texts);
            return Task.FromResult<IReadOnlyList<string>>(texts);
        }

        public async Task SetTextAsync(
            string componentId,
            string text,
            int? templateIndex = 0,
            CancellationToken cancellationToken = default
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            IElement node = this.RequireNodeElement(componentId, templateIndex);
            IElement input = node.QuerySelector("input:not([type='checkbox']):not([type='radio']):not([type='range']), textarea")
                ?? throw new InvalidOperationException($"No text input element found inside component '{componentId}'.");

            await input.InputAsync(new ChangeEventArgs { Value = text }).ConfigureAwait(false);
        }

        public async Task ClickAsync(
            string componentId,
            int? templateIndex = 0,
            CancellationToken cancellationToken = default
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            IElement node = this.RequireNodeElement(componentId, templateIndex);
            IElement button = node.QuerySelector("button, [role='button'], a") ?? node;

            if (button.HasAttribute("disabled"))
            {
                return;
            }

            await button.ClickAsync(new MouseEventArgs()).ConfigureAwait(false);
        }

        public async Task SetCheckedAsync(
            string componentId,
            bool isChecked,
            int? templateIndex = 0,
            CancellationToken cancellationToken = default
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            IElement node = this.RequireNodeElement(componentId, templateIndex);
            IElement checkbox = node.QuerySelector("input[type='checkbox']")
                ?? throw new InvalidOperationException($"No checkbox input element found inside component '{componentId}'.");

            await checkbox.ChangeAsync(new ChangeEventArgs { Value = isChecked }).ConfigureAwait(false);
        }

        public async Task SelectChoicesAsync(
            string componentId,
            IReadOnlyList<string> values,
            int? templateIndex = 0,
            CancellationToken cancellationToken = default
        )
        {
            ArgumentNullException.ThrowIfNull(values);
            cancellationToken.ThrowIfCancellationRequested();

            HashSet<string> desired = new(values, StringComparer.Ordinal);
            IElement node = this.RequireNodeElement(componentId, templateIndex);

            if (node.QuerySelector("button.a2ui-chip") is not null)
            {
                Dictionary<string, string> valueToLabel = this.BuildChoiceLabelMap(componentId);
                HashSet<string> desiredLabels = new(StringComparer.Ordinal);
                foreach (string val in desired)
                {
                    desiredLabels.Add(valueToLabel.TryGetValue(val, out string? label) ? label : val);
                }

                int chipCount = node.QuerySelectorAll("button.a2ui-chip").Length;
                for (int i = 0; i < chipCount; i++)
                {
                    IElement currentNode = this.RequireNodeElement(componentId, templateIndex);
                    IHtmlCollection<IElement> chips = currentNode.QuerySelectorAll("button.a2ui-chip");
                    if (i >= chips.Length)
                    {
                        break;
                    }

                    IElement chip = chips[i];
                    string chipLabel = chip.TextContent.Trim();
                    bool isSelected = string.Equals(chip.GetAttribute("aria-pressed"), "true", StringComparison.OrdinalIgnoreCase);
                    bool shouldSelect = desiredLabels.Contains(chipLabel) || desired.Contains(chipLabel);

                    if (isSelected != shouldSelect)
                    {
                        await chip.ClickAsync(new MouseEventArgs()).ConfigureAwait(false);
                    }
                }

                return;
            }

            IHtmlCollection<IElement> radios = node.QuerySelectorAll("input[type='radio']");
            if (radios.Length > 0)
            {
                string? target = values.FirstOrDefault();
                if (target is null)
                {
                    return;
                }

                foreach (IElement radio in radios)
                {
                    if (string.Equals(radio.GetAttribute("value"), target, StringComparison.Ordinal))
                    {
                        await radio.ChangeAsync(new ChangeEventArgs { Value = target }).ConfigureAwait(false);
                        return;
                    }
                }

                throw new InvalidOperationException($"Radio option '{target}' not found in ChoicePicker '{componentId}'.");
            }

            int checkboxCount = node.QuerySelectorAll("input[type='checkbox']").Length;
            for (int i = 0; i < checkboxCount; i++)
            {
                IElement currentNode = this.RequireNodeElement(componentId, templateIndex);
                IHtmlCollection<IElement> checkboxes = currentNode.QuerySelectorAll("input[type='checkbox']");
                if (i >= checkboxes.Length)
                {
                    break;
                }

                IElement cb = checkboxes[i];
                string? optionValue = cb.GetAttribute("value");
                if (optionValue is null)
                {
                    continue;
                }

                bool isSelected = cb is IHtmlInputElement htmlCb ? htmlCb.IsChecked : cb.HasAttribute("checked");
                bool shouldSelect = desired.Contains(optionValue);

                if (isSelected != shouldSelect)
                {
                    await cb.ChangeAsync(new ChangeEventArgs { Value = shouldSelect }).ConfigureAwait(false);
                }
            }
        }

        public async Task FilterChoicesAsync(
            string componentId,
            string query,
            int? templateIndex = 0,
            CancellationToken cancellationToken = default
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            IElement node = this.RequireNodeElement(componentId, templateIndex);
            IElement filterInput = node.QuerySelector("input.a2ui-choice-picker-filter")
                ?? throw new InvalidOperationException($"No filter input element found inside ChoicePicker '{componentId}'.");

            await filterInput.InputAsync(new ChangeEventArgs { Value = query }).ConfigureAwait(false);
        }

        public async Task SetSliderAsync(
            string componentId,
            double value,
            int? templateIndex = 0,
            CancellationToken cancellationToken = default
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            IElement node = this.RequireNodeElement(componentId, templateIndex);
            IElement slider = node.QuerySelector("input[type='range']")
                ?? throw new InvalidOperationException($"No range input element found inside component '{componentId}'.");

            await slider.InputAsync(
                new ChangeEventArgs { Value = value.ToString("G", CultureInfo.InvariantCulture) }
            ).ConfigureAwait(false);
        }

        public async Task SetDateTimeAsync(
            string componentId,
            string isoValue,
            int? templateIndex = 0,
            CancellationToken cancellationToken = default
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            IElement node = this.RequireNodeElement(componentId, templateIndex);
            IElement? dateInput = node.QuerySelector("input[type='date']");
            IElement? timeInput = node.QuerySelector("input[type='time']");
            if (dateInput is not null && timeInput is not null)
            {
                (string? datePart, string? timePart) = SplitIsoDateTime(isoValue);
                if (datePart is not null)
                {
                    await dateInput.ChangeAsync(new ChangeEventArgs { Value = datePart }).ConfigureAwait(false);
                }

                if (timePart is not null)
                {
                    IElement currentNode = this.RequireNodeElement(componentId, templateIndex);
                    IElement currentTime = currentNode.QuerySelector("input[type='time']") ?? timeInput;
                    await currentTime.ChangeAsync(new ChangeEventArgs { Value = timePart }).ConfigureAwait(false);
                }

                return;
            }

            IElement input = node.QuerySelector("input")
                ?? throw new InvalidOperationException($"No date/time input element found inside component '{componentId}'.");

            await input.ChangeAsync(new ChangeEventArgs { Value = isoValue }).ConfigureAwait(false);
        }

        private static (string? DatePart, string? TimePart) SplitIsoDateTime(string isoValue)
        {
            string trimmed = isoValue.Trim();
            int sepIndex = trimmed.IndexOfAny(['T', 't', ' ']);
            if (sepIndex >= 0)
            {
                string rawDate = trimmed[..sepIndex];
                string rawTime = StripOffset(trimmed[(sepIndex + 1)..]);
                return (
                    DateOnly.TryParse(rawDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly d)
                        ? d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                        : rawDate,
                    TimeOnly.TryParse(rawTime, CultureInfo.InvariantCulture, DateTimeStyles.None, out TimeOnly t)
                        ? t.ToString("HH:mm:ss", CultureInfo.InvariantCulture)
                        : rawTime
                );
            }

            if (trimmed.Contains(':'))
            {
                string rawTime = StripOffset(trimmed);
                return (null, TimeOnly.TryParse(rawTime, CultureInfo.InvariantCulture, DateTimeStyles.None, out TimeOnly t)
                    ? t.ToString("HH:mm:ss", CultureInfo.InvariantCulture)
                    : rawTime);
            }

            return (DateOnly.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly dateOnly)
                ? dateOnly.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                : trimmed, null);
        }

        private static string StripOffset(string timeSegment)
        {
            if (timeSegment.EndsWith('Z') || timeSegment.EndsWith('z'))
            {
                return timeSegment[..^1];
            }

            int plusIndex = timeSegment.LastIndexOf('+');
            if (plusIndex > 0)
            {
                return timeSegment[..plusIndex];
            }

            int minusIndex = timeSegment.LastIndexOf('-');
            return minusIndex > 0 ? timeSegment[..minusIndex] : timeSegment;
        }

        public async Task SelectTabAsync(
            string componentId,
            int tabIndex,
            int? templateIndex = 0,
            CancellationToken cancellationToken = default
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            IElement node = this.RequireNodeElement(componentId, templateIndex);
            IHtmlCollection<IElement> tabs = node.QuerySelectorAll(".a2ui-tab, [role='tab']");
            if (tabIndex < 0 || tabIndex >= tabs.Length)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(tabIndex),
                    tabIndex,
                    $"Tab index {tabIndex} is out of range for Tabs '{componentId}' ({tabs.Length} tabs)."
                );
            }

            await tabs[tabIndex].ClickAsync(new MouseEventArgs()).ConfigureAwait(false);
        }

        public Task<bool> IsModalOpenAsync(string componentId, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IElement node = this.RequireNodeElement(componentId, templateIndex: 0);
            IElement? dialog = node.QuerySelector("dialog");
            return Task.FromResult(dialog is not null && this._modalState.IsDialogOpen(dialog));
        }

        public async Task CloseModalAsync(string componentId, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IElement node = this.RequireNodeElement(componentId, templateIndex: 0);
            IElement? closeButton = node.QuerySelector(".a2ui-modal-close");
            if (closeButton is not null)
            {
                await closeButton.ClickAsync(new MouseEventArgs()).ConfigureAwait(false);
                return;
            }

            IElement? dialog = node.QuerySelector("dialog");
            if (dialog is not null)
            {
                await dialog.TriggerEventAsync("onclose", EventArgs.Empty).ConfigureAwait(false);
            }
        }

        public async ValueTask DisposeAsync()
        {
            if (this._disposed)
            {
                return;
            }

            this._disposed = true;
            await this._bunitContext.DisposeAsync().ConfigureAwait(false);
            this._activityListener?.Dispose();
            this._loggerFactory?.Dispose();
            this._loggerProvider?.Dispose();
        }

        private IElement GetSurfaceRootElement() =>
            this._rendered.Find(".a2ui-surface");

        private IElement RequireNodeElement(string componentId, int? templateIndex)
        {
            IElement surfaceRoot = this.GetSurfaceRootElement();
            IHtmlCollection<IElement> nodes = surfaceRoot.QuerySelectorAll("[data-a2ui-id]");

            IElement? fallback = null;
            foreach (IElement node in nodes)
            {
                string rawId = node.GetAttribute("data-a2ui-id") ?? string.Empty;
                string baseId = NormalizeComponentId(rawId);
                if (!string.Equals(baseId, componentId, StringComparison.Ordinal))
                {
                    continue;
                }

                int? nodeIndex = ParseTemplateIndex(node.GetAttribute("data-a2ui-index"));
                if (!templateIndex.HasValue || nodeIndex == templateIndex.Value)
                {
                    return node;
                }

                if (templateIndex.Value == 0 && nodeIndex is null && fallback is null)
                {
                    fallback = node;
                }
            }

            return fallback
                ?? throw new InvalidOperationException(
                    $"Could not locate rendered node '{componentId}' (templateIndex={templateIndex?.ToString(CultureInfo.InvariantCulture) ?? "null"})."
                );
        }

        private Dictionary<string, string> BuildChoiceLabelMap(string componentId)
        {
            Dictionary<string, string> map = new(StringComparer.Ordinal);
            if (this.Surface is not { } surface)
            {
                return map;
            }

            if (!surface.Components.TryGetValue(componentId, out A2UiComponent? comp) || comp is not ChoicePickerComponent picker || picker.Options is null)
            {
                return map;
            }

            SurfaceEvaluationSession session = new(surface, this._bunitContext.Services.GetService<IFunctionRegistry>());
            foreach (ChoiceOption option in picker.Options)
            {
                map[option.Value] = session.Resolve(option.Label) ?? option.Value;
            }

            return map;
        }

        private static RenderedNodeSnapshot BuildSnapshot(IElement surfaceRoot, IElement node)
        {
            string rawId = node.GetAttribute("data-a2ui-id") ?? string.Empty;
            string componentId = NormalizeComponentId(rawId);
            string componentType = node.GetAttribute("data-a2ui-type") ?? string.Empty;
            int? templateIndex = ParseTemplateIndex(node.GetAttribute("data-a2ui-index"));

            Dictionary<string, string?> attributes = new(StringComparer.OrdinalIgnoreCase);
            CopyAttributes(node, attributes);

            List<IElement> ownElements = [];
            CollectOwnElements(node, ownElements);

            foreach (IElement el in ownElements)
            {
                CopyInterestingAttributes(el, attributes);
            }

            if (string.Equals(componentType, "Text", StringComparison.Ordinal))
            {
                IElement? textHost = node.QuerySelector(".a2ui-text");
                if (textHost is not null)
                {
                    HashSet<string> semanticTags = new(StringComparer.OrdinalIgnoreCase);
                    CollectDescendantTagNames(textHost, semanticTags);
                    if (semanticTags.Count > 0)
                    {
                        attributes["tags"] = string.Join(",", semanticTags);
                    }
                }
            }

            IElement? primaryInput = ownElements.FirstOrDefault(e => e.TagName is "INPUT" or "TEXTAREA" or "SELECT");
            IElement? primaryButton = ownElements.FirstOrDefault(e => e.TagName is "BUTTON");
            IElement? primaryFieldset = ownElements.FirstOrDefault(e => e.TagName is "FIELDSET");
            IElement? primaryControl = primaryInput ?? primaryButton ?? primaryFieldset;
            IElement? primaryImage = ownElements.FirstOrDefault(e => e.TagName is "IMG");

            string? text = componentType switch
            {
                "Text" => node.QuerySelector(".a2ui-text")?.TextContent.Trim(),
                "Icon" => node.QuerySelector("span.a2ui-icon")?.TextContent.Trim() ?? string.Empty,
                "Button" => primaryButton?.TextContent.Trim(),
                _ => ExtractOwnText(node),
            };

            string? value = primaryInput?.GetAttribute("value");
            if (primaryInput is IHtmlTextAreaElement textArea && value is null)
            {
                value = textArea.Value;
            }

            if (string.Equals(componentType, "DateTimeInput", StringComparison.Ordinal))
            {
                IElement? dateEl = node.QuerySelector("input[type='date']");
                IElement? timeEl = node.QuerySelector("input[type='time']");
                if (dateEl is not null && timeEl is not null)
                {
                    string? dVal = dateEl.GetAttribute("value");
                    string? tVal = timeEl.GetAttribute("value");
                    value = !string.IsNullOrEmpty(dVal) && !string.IsNullOrEmpty(tVal)
                        ? $"{dVal}T{tVal}"
                        : !string.IsNullOrEmpty(dVal)
                            ? dVal
                            : tVal;
                }
            }

            bool? isChecked = null;
            if (string.Equals(componentType, "CheckBox", StringComparison.Ordinal) && primaryInput is IHtmlInputElement checkInput)
            {
                isChecked = checkInput.IsChecked;
            }

            bool isEnabled = primaryControl?.HasAttribute("disabled") != true;
            bool isHidden = string.Equals(node.GetAttribute("aria-hidden"), "true", StringComparison.OrdinalIgnoreCase);
            bool isInvalid = string.Equals(primaryControl?.GetAttribute("aria-invalid"), "true", StringComparison.OrdinalIgnoreCase)
                || string.Equals(node.GetAttribute("aria-invalid"), "true", StringComparison.OrdinalIgnoreCase);

            string? a11yLabel = node.GetAttribute("aria-label")
                ?? primaryImage?.GetAttribute("alt")
                ?? ownElements.FirstOrDefault(e => e.TagName is "LABEL" or "LEGEND")?.TextContent.Trim();
            string? a11yDescription = node.GetAttribute("aria-description");
            string? a11yRole = node.GetAttribute("role")
                ?? ownElements.Select(e => e.GetAttribute("role")).FirstOrDefault(r => !string.IsNullOrEmpty(r));
            string? a11yLive = node.GetAttribute("aria-live")
                ?? ownElements.Select(e => e.GetAttribute("aria-live")).FirstOrDefault(l => !string.IsNullOrEmpty(l));

            string? describedById = primaryControl?.GetAttribute("aria-describedby") ?? node.GetAttribute("aria-describedby");
            string? describedByText = null;
            if (!string.IsNullOrWhiteSpace(describedById))
            {
                IElement? target = FindById(surfaceRoot, describedById.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0]);
                describedByText = target?.TextContent.Trim();
            }

            AccessibilitySnapshot accessibility = new(
                Label: a11yLabel,
                Description: a11yDescription,
                Role: a11yRole,
                Live: a11yLive,
                IsHidden: isHidden,
                IsDisabled: !isEnabled,
                IsInvalid: isInvalid,
                DescribedByText: describedByText
            );

            return new RenderedNodeSnapshot(
                ComponentId: componentId,
                ComponentType: componentType,
                Text: text,
                Value: value,
                IsChecked: isChecked,
                IsVisible: true,
                IsEnabled: isEnabled,
                TemplateIndex: templateIndex,
                Accessibility: accessibility,
                Attributes: attributes
            );
        }

        private static string NormalizeComponentId(string rawId)
        {
            int bracketIndex = rawId.IndexOf('[');
            return bracketIndex >= 0 ? rawId[..bracketIndex] : rawId;
        }

        private static int? ParseTemplateIndex(string? raw) =>
            int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int index) ? index : null;

        private static void CollectOwnElements(IElement node, List<IElement> result)
        {
            foreach (IElement child in node.Children)
            {
                if (child.HasAttribute("data-a2ui-id"))
                {
                    continue;
                }

                result.Add(child);
                CollectOwnElements(child, result);
            }
        }

        private static void CollectDescendantTagNames(IElement root, HashSet<string> tags)
        {
            foreach (IElement child in root.Children)
            {
                tags.Add(child.TagName.ToLowerInvariant());
                CollectDescendantTagNames(child, tags);
            }
        }

        private static void CopyAttributes(IElement element, Dictionary<string, string?> target)
        {
            foreach (IAttr attr in element.Attributes)
            {
                target[attr.Name] = attr.Value;
            }
        }

        private static void CopyInterestingAttributes(IElement element, Dictionary<string, string?> target)
        {
            foreach (IAttr attr in element.Attributes)
            {
                if (
                    attr.Name is "src" or "poster" or "href" or "alt" or "d" or "type" or "role" or "data-variant" or "data-fit" or "data-orientation" or "data-severity" or "title" or "aria-label" or "aria-description" or "aria-live" or "aria-hidden" or "aria-invalid" or "aria-level" or "aria-orientation" or "aria-pressed" or "aria-selected"
                )
                {
                    target.TryAdd(attr.Name, attr.Value);
                }
            }
        }

        private static string? ExtractOwnText(IElement node)
        {
            List<string> parts = [];
            CollectOwnTextParts(node, parts);
            if (parts.Count == 0)
            {
                return null;
            }

            return string.Join(" ", parts);
        }

        private static void CollectOwnTextParts(INode current, List<string> parts)
        {
            foreach (INode child in current.ChildNodes)
            {
                if (child is IElement el && el.HasAttribute("data-a2ui-id"))
                {
                    continue;
                }

                if (child is IText textNode)
                {
                    string trimmed = textNode.Data.Trim();
                    if (trimmed.Length > 0)
                    {
                        parts.Add(trimmed);
                    }
                }
                else if (child is IElement childEl && childEl.TagName is not "SCRIPT" and not "STYLE")
                {
                    CollectOwnTextParts(childEl, parts);
                }
            }
        }

        private static void CollectVisibleText(INode current, List<string> texts)
        {
            foreach (INode child in current.ChildNodes)
            {
                if (child is IText textNode)
                {
                    string trimmed = textNode.Data.Trim();
                    if (trimmed.Length > 0)
                    {
                        texts.Add(trimmed);
                    }
                }
                else if (child is IElement el && el.TagName is not "SCRIPT" and not "STYLE")
                {
                    CollectVisibleText(el, texts);
                }
            }
        }

        private static IElement? FindById(IElement root, string id)
        {
            foreach (IElement el in root.QuerySelectorAll("[id]"))
            {
                if (string.Equals(el.GetAttribute("id"), id, StringComparison.Ordinal))
                {
                    return el;
                }
            }

            return null;
        }
    }
}
