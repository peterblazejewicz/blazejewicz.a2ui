using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Blazejewicz.A2Ui.Blazor.Gallery.Services;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Renderer.ContractTests.Contracts;
using Blazejewicz.A2Ui.TestHelpers;
using Microsoft.Extensions.Logging;
using Microsoft.Playwright;

namespace Blazejewicz.A2Ui.Blazor.E2E.Tests.Drivers;

/// <summary>
/// Real-browser Playwright implementation of <see cref="IA2UiRendererTestDriver"/> driving
/// <c>A2UiSurface</c> inside the live Kestrel InteractiveServer <c>/test-harness/{{sessionId}}</c> route.
/// </summary>
public sealed class PlaywrightRendererTestDriver(
    Fixtures.BlazorGalleryWebFactory factory,
    Fixtures.PlaywrightHostFixture browserFixture,
    string scenarioName = "contract"
) : IA2UiRendererTestDriver
{
    private readonly Fixtures.BlazorGalleryWebFactory _factory = factory;
    private readonly Fixtures.PlaywrightHostFixture _browserFixture = browserFixture;
    private readonly string _scenarioName = scenarioName;

    /// <inheritdoc />
    public string RendererName => "Blazor (Playwright)";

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
        string sessionId = Guid.NewGuid().ToString("N");

        TestLoggerProvider? loggerProvider = options.CaptureLogs ? new TestLoggerProvider() : null;
        ILoggerFactory? loggerFactory = loggerProvider?.CreateFactory();
        TestActivityListener? activityListener = options.CaptureActivities
            ? new TestActivityListener(this.RendererActivitySourceName, A2UiTelemetry.ActivitySourceName)
            : null;

        SurfaceManager surfaceManager = new(loggerFactory, options.SurfaceManagerOptions);
        string? initialSurfaceId = options.SurfaceId ?? E2eHarnessSession.ExtractFirstSurfaceId(messageJsonPayloads);
        E2eHarnessSession session = new(sessionId, surfaceManager, initialSurfaceId);
        session.ProcessPayloads(messageJsonPayloads);

        this._factory.HarnessStore.Register(session);
        Fixtures.PlaywrightPageScope pageScope = await this._browserFixture
            .OpenPageAsync(this._scenarioName)
            .ConfigureAwait(false);

        try
        {
            string url = new Uri(this._factory.ServerAddress, $"test-harness/{sessionId}").ToString();
            await pageScope.Page.GotoAsync(url, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded })
                .ConfigureAwait(false);

            // Wait deterministically for Blazor InteractiveServer circuit activation.
            await pageScope.Page.Locator(".a2ui-surface[data-a2ui-interactive='true']")
                .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached, Timeout = 15_000 })
                .ConfigureAwait(false);

            await WaitForRenderSettleAsync(pageScope.Page).ConfigureAwait(false);

            return new PlaywrightSurfaceHandle(
                this._factory.HarnessStore,
                session,
                pageScope,
                loggerProvider,
                loggerFactory,
                activityListener
            );
        }
        catch
        {
            this._factory.HarnessStore.Remove(sessionId);
            await pageScope.DisposeAsync().ConfigureAwait(false);
            activityListener?.Dispose();
            loggerFactory?.Dispose();
            loggerProvider?.Dispose();
            throw;
        }
    }

    internal const string ComposerCssHref = "/_content/Blazejewicz.A2Ui.Blazor/css/a2ui-composer.css";

    internal static async Task WaitForRenderSettleAsync(IPage page) =>
        await page.EvaluateAsync(
            "() => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)))"
        ).ConfigureAwait(false);

    internal static async Task<bool> LoadStylesheetAsync(IPage page, string href)
    {
        bool loaded = await page.EvaluateAsync<bool>(
            """
            url => new Promise((resolve, reject) => {
                const link = document.createElement('link');
                link.rel = 'stylesheet';
                link.href = url;
                link.onload = () => resolve(Boolean(link.sheet));
                link.onerror = () => reject(new Error(`Failed to load stylesheet: ${url}`));
                document.head.appendChild(link);
            })
            """,
            href
        ).ConfigureAwait(false);

        await WaitForRenderSettleAsync(page).ConfigureAwait(false);
        return loaded;
    }

    private sealed class PlaywrightSurfaceHandle(
        InMemoryE2eHarnessStore store,
        E2eHarnessSession session,
        Fixtures.PlaywrightPageScope pageScope,
        TestLoggerProvider? loggerProvider,
        ILoggerFactory? loggerFactory,
        TestActivityListener? activityListener
    ) : IRenderedSurfaceHandle
    {
        private readonly InMemoryE2eHarnessStore _store = store;
        private readonly E2eHarnessSession _session = session;
        private readonly Fixtures.PlaywrightPageScope _pageScope = pageScope;
        private readonly TestLoggerProvider? _loggerProvider = loggerProvider;
        private readonly ILoggerFactory? _loggerFactory = loggerFactory;
        private readonly TestActivityListener? _activityListener = activityListener;
        private bool _disposed;

        /// <summary>Gets the underlying Playwright <see cref="IPage"/>.</summary>
        public IPage Page => this._pageScope.Page;

        public Surface? Surface => this._session.CurrentSurface;

        public SurfaceManager SurfaceManager => this._session.SurfaceManager;

        public IReadOnlyList<UserActionEventArgs> Actions => this._session.Actions;

        public IReadOnlyList<RendererToAgentMessage> Errors => this._session.Errors;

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

            await this._session.ProcessPayloadsOnCircuitAsync(messageJsonPayloads).ConfigureAwait(false);
            await WaitForRenderSettleAsync(this._pageScope.Page).ConfigureAwait(false);
        }

        public async Task RefreshAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await this._session.RefreshOnCircuitAsync().ConfigureAwait(false);
            await WaitForRenderSettleAsync(this._pageScope.Page).ConfigureAwait(false);
        }

        public async Task<IReadOnlyList<RenderedNodeSnapshot>> InspectTreeAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            JsonElement rawNodes = await this._pageScope.Page.EvaluateAsync<JsonElement>(
                """
                () => {
                    const surface = document.querySelector('.a2ui-surface');
                    if (!surface) return [];

                    const normalizeId = (raw) => {
                        if (!raw) return '';
                        const bracket = raw.indexOf('[');
                        const hash = raw.indexOf('#');
                        let cut = raw.length;
                        if (bracket > 0 && bracket < cut) cut = bracket;
                        if (hash > 0 && hash < cut) cut = hash;
                        return raw.slice(0, cut);
                    };

                    const collectOwn = (node) => {
                        const out = [];
                        const walk = (el) => {
                            for (const child of el.children) {
                                if (child.hasAttribute('data-a2ui-id')) continue;
                                out.push(child);
                                walk(child);
                            }
                        };
                        walk(node);
                        return out;
                    };

                    const extractOwnText = (node) => {
                        const parts = [];
                        const walk = (el) => {
                            for (const child of el.childNodes) {
                                if (child.nodeType === Node.TEXT_NODE) {
                                    const t = (child.textContent || '').trim();
                                    if (t) parts.push(t);
                                } else if (child.nodeType === Node.ELEMENT_NODE && !child.hasAttribute('data-a2ui-id')) {
                                    walk(child);
                                }
                            }
                        };
                        walk(node);
                        return parts.length > 0 ? parts.join(' ') : null;
                    };

                    const results = [];
                    for (const node of surface.querySelectorAll('[data-a2ui-id]')) {
                        const rawId = node.getAttribute('data-a2ui-id') || '';
                        const componentId = normalizeId(rawId);
                        const componentType = node.getAttribute('data-a2ui-type') || '';
                        const rawIdx = node.getAttribute('data-a2ui-index');
                        const templateIndex = rawIdx !== null && rawIdx !== '' ? Number.parseInt(rawIdx, 10) : null;

                        const attrs = {};
                        for (const attr of node.attributes) {
                            attrs[attr.name] = attr.value;
                        }

                        const own = collectOwn(node);
                        for (const el of own) {
                            for (const name of ['href', 'src', 'alt', 'type', 'role', 'aria-label', 'aria-live', 'aria-invalid', 'aria-selected', 'aria-pressed', 'data-severity', 'data-variant', 'data-align', 'data-a2ui-weight', 'min', 'max', 'step', 'open']) {
                                if (el.hasAttribute(name) && !(name in attrs)) {
                                    attrs[name] = el.getAttribute(name);
                                }
                            }
                        }

                        if (componentType === 'Text') {
                            const textHost = node.querySelector('.a2ui-text');
                            if (textHost) {
                                const tags = new Set();
                                for (const desc of textHost.querySelectorAll('*')) {
                                    tags.add(desc.tagName.toLowerCase());
                                }
                                if (tags.size > 0) {
                                    attrs.tags = Array.from(tags).join(',');
                                }
                            }
                        }

                        const primaryInput = own.find(e => e.tagName === 'INPUT' || e.tagName === 'TEXTAREA' || e.tagName === 'SELECT') || null;
                        const primaryButton = own.find(e => e.tagName === 'BUTTON') || null;
                        const primaryFieldset = own.find(e => e.tagName === 'FIELDSET') || null;
                        const primaryControl = primaryInput || primaryButton || primaryFieldset;
                        const primaryImage = own.find(e => e.tagName === 'IMG') || null;

                        let text = null;
                        if (componentType === 'Text') {
                            const host = node.querySelector('.a2ui-text');
                            text = host ? (host.textContent || '').trim() : null;
                        } else if (componentType === 'Icon') {
                            const icon = node.querySelector('span.a2ui-icon');
                            text = icon ? (icon.textContent || '').trim() : '';
                        } else if (componentType === 'Button') {
                            text = primaryButton ? (primaryButton.textContent || '').trim() : null;
                        } else {
                            text = extractOwnText(node);
                        }

                        let value = null;
                        if (componentType === 'DateTimeInput') {
                            const dateEl = node.querySelector("input[type='date']");
                            const timeEl = node.querySelector("input[type='time']");
                            if (dateEl && timeEl) {
                                const dVal = dateEl.value || dateEl.getAttribute('value') || '';
                                const tVal = timeEl.value || timeEl.getAttribute('value') || '';
                                value = dVal && tVal ? `${dVal}T${tVal}` : (dVal || tVal || null);
                            } else if (primaryInput) {
                                value = primaryInput.value !== undefined && primaryInput.value !== null
                                    ? String(primaryInput.value)
                                    : primaryInput.getAttribute('value');
                            }
                        } else if (primaryInput) {
                            value = primaryInput.value !== undefined && primaryInput.value !== null
                                ? String(primaryInput.value)
                                : primaryInput.getAttribute('value');
                        }

                        const isChecked = componentType === 'CheckBox' && primaryInput ? Boolean(primaryInput.checked) : null;
                        const isEnabled = primaryControl ? !primaryControl.hasAttribute('disabled') : true;
                        const isHidden = (node.getAttribute('aria-hidden') || '').toLowerCase() === 'true';
                        const isInvalid =
                            ((primaryControl && primaryControl.getAttribute('aria-invalid')) || '').toLowerCase() === 'true'
                            || (node.getAttribute('aria-invalid') || '').toLowerCase() === 'true';

                        const labelEl = own.find(e => e.tagName === 'LABEL' || e.tagName === 'LEGEND') || null;
                        const a11yLabel = node.getAttribute('aria-label')
                            || (primaryImage ? primaryImage.getAttribute('alt') : null)
                            || (labelEl ? (labelEl.textContent || '').trim() : null);
                        const a11yDescription = node.getAttribute('aria-description');
                        const a11yRole = node.getAttribute('role')
                            || (own.map(e => e.getAttribute('role')).find(r => r && r.length > 0) || null);
                        const a11yLive = node.getAttribute('aria-live')
                            || (own.map(e => e.getAttribute('aria-live')).find(l => l && l.length > 0) || null);

                        const describedBy = (primaryControl && primaryControl.getAttribute('aria-describedby'))
                            || node.getAttribute('aria-describedby');
                        let describedByText = null;
                        if (describedBy) {
                            const targetId = describedBy.split(/\s+/)[0];
                            const target = targetId ? document.getElementById(targetId) : null;
                            describedByText = target ? (target.textContent || '').trim() : null;
                        }

                        results.push({
                            componentId,
                            componentType,
                            text,
                            value,
                            isChecked,
                            isVisible: !isHidden,
                            isEnabled,
                            templateIndex: Number.isNaN(templateIndex) ? null : templateIndex,
                            accessibility: {
                                label: a11yLabel,
                                description: a11yDescription,
                                role: a11yRole,
                                live: a11yLive,
                                isHidden,
                                isDisabled: !isEnabled,
                                isInvalid,
                                describedByText,
                            },
                            attributes: attrs,
                        });
                    }
                    return results;
                }
                """
            ).ConfigureAwait(false);

            List<RenderedNodeSnapshot> snapshots = [];
            foreach (JsonElement el in rawNodes.EnumerateArray())
            {
                Dictionary<string, string?> attributes = new(StringComparer.OrdinalIgnoreCase);
                foreach (JsonProperty prop in el.GetProperty("attributes").EnumerateObject())
                {
                    attributes[prop.Name] = prop.Value.ValueKind == JsonValueKind.Null ? null : prop.Value.GetString();
                }

                JsonElement a11y = el.GetProperty("accessibility");
                AccessibilitySnapshot accessibility = new(
                    Label: GetOptionalString(a11y, "label"),
                    Description: GetOptionalString(a11y, "description"),
                    Role: GetOptionalString(a11y, "role"),
                    Live: GetOptionalString(a11y, "live"),
                    IsHidden: a11y.GetProperty("isHidden").GetBoolean(),
                    IsDisabled: a11y.GetProperty("isDisabled").GetBoolean(),
                    IsInvalid: a11y.GetProperty("isInvalid").GetBoolean(),
                    DescribedByText: GetOptionalString(a11y, "describedByText")
                );

                JsonElement idxEl = el.GetProperty("templateIndex");
                JsonElement checkedEl = el.GetProperty("isChecked");

                snapshots.Add(new RenderedNodeSnapshot(
                    ComponentId: el.GetProperty("componentId").GetString() ?? string.Empty,
                    ComponentType: el.GetProperty("componentType").GetString() ?? string.Empty,
                    Text: GetOptionalString(el, "text"),
                    Value: GetOptionalString(el, "value"),
                    IsChecked: checkedEl.ValueKind == JsonValueKind.Null ? null : checkedEl.GetBoolean(),
                    IsVisible: el.GetProperty("isVisible").GetBoolean(),
                    IsEnabled: el.GetProperty("isEnabled").GetBoolean(),
                    TemplateIndex: idxEl.ValueKind == JsonValueKind.Null ? null : idxEl.GetInt32(),
                    Accessibility: accessibility,
                    Attributes: attributes
                ));
            }

            return snapshots;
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

            return all.FirstOrDefault(n => string.Equals(n.ComponentId, componentId, StringComparison.Ordinal));
        }

        public async Task<IReadOnlyList<string>> GetVisibleTextsAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return await this._pageScope.Page.EvaluateAsync<string[]>(
                """
                () => {
                    const surface = document.querySelector('.a2ui-surface');
                    if (!surface) return [];
                    const out = [];
                    const walk = (el) => {
                        if (el.getAttribute && el.getAttribute('aria-hidden') === 'true') return;
                        for (const child of el.childNodes) {
                            if (child.nodeType === Node.TEXT_NODE) {
                                const t = (child.textContent || '').trim();
                                if (t) out.push(t);
                            } else if (child.nodeType === Node.ELEMENT_NODE) {
                                walk(child);
                            }
                        }
                    };
                    walk(surface);
                    return out;
                }
                """
            ).ConfigureAwait(false);
        }

        public async Task SetTextAsync(
            string componentId,
            string text,
            int? templateIndex = 0,
            CancellationToken cancellationToken = default
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            ILocator node = await this.LocateNodeAsync(componentId, templateIndex).ConfigureAwait(false);
            ILocator input = node.Locator("input:not([type='checkbox']):not([type='radio']):not([type='range']), textarea").First;
            await input.FillAsync(text).ConfigureAwait(false);
            await input.DispatchEventAsync("change").ConfigureAwait(false);
            await this.SettleCircuitAsync().ConfigureAwait(false);
        }

        public async Task ClickAsync(
            string componentId,
            int? templateIndex = 0,
            CancellationToken cancellationToken = default
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            ILocator node = await this.LocateNodeAsync(componentId, templateIndex).ConfigureAwait(false);
            ILocator target = node.Locator("button, [role='button'], a").First;
            int count = await target.CountAsync().ConfigureAwait(false);
            ILocator clickable = count > 0 ? target : node;
            if (await clickable.IsDisabledAsync().ConfigureAwait(false))
            {
                return;
            }

            await clickable.ClickAsync().ConfigureAwait(false);
            await this.SettleCircuitAsync().ConfigureAwait(false);
        }

        public async Task SetCheckedAsync(
            string componentId,
            bool isChecked,
            int? templateIndex = 0,
            CancellationToken cancellationToken = default
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            ILocator node = await this.LocateNodeAsync(componentId, templateIndex).ConfigureAwait(false);
            ILocator checkbox = node.Locator("input[type='checkbox']").First;
            await checkbox.SetCheckedAsync(isChecked).ConfigureAwait(false);
            await this.SettleCircuitAsync().ConfigureAwait(false);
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

            ILocator node = await this.LocateNodeAsync(componentId, templateIndex).ConfigureAwait(false);
            HashSet<string> desired = new(values, StringComparer.Ordinal);

            ILocator radios = node.Locator("input[type='radio']");
            if (await radios.CountAsync().ConfigureAwait(false) > 0)
            {
                string? target = values.FirstOrDefault();
                if (target is not null)
                {
                    await node.Locator($"input[type='radio'][value='{EscapeCssAttr(target)}']").First.CheckAsync().ConfigureAwait(false);
                    await this.SettleCircuitAsync().ConfigureAwait(false);
                }

                return;
            }

            ILocator checkboxes = node.Locator("input[type='checkbox']");
            int cbCount = await checkboxes.CountAsync().ConfigureAwait(false);
            if (cbCount > 0)
            {
                for (int i = 0; i < cbCount; i++)
                {
                    ILocator cb = checkboxes.Nth(i);
                    string? val = await cb.GetAttributeAsync("value").ConfigureAwait(false);
                    if (val is not null)
                    {
                        await cb.SetCheckedAsync(desired.Contains(val)).ConfigureAwait(false);
                    }
                }

                await this.SettleCircuitAsync().ConfigureAwait(false);
                return;
            }

            ILocator chips = node.Locator("button.a2ui-chip");
            int chipCount = await chips.CountAsync().ConfigureAwait(false);
            for (int i = 0; i < chipCount; i++)
            {
                ILocator chip = chips.Nth(i);
                string label = (await chip.InnerTextAsync().ConfigureAwait(false)).Trim();
                bool isSelected = string.Equals(await chip.GetAttributeAsync("aria-pressed").ConfigureAwait(false), "true", StringComparison.OrdinalIgnoreCase);
                bool shouldSelect = desired.Contains(label);
                if (isSelected != shouldSelect)
                {
                    await chip.ClickAsync().ConfigureAwait(false);
                }
            }

            await this.SettleCircuitAsync().ConfigureAwait(false);
        }

        public async Task FilterChoicesAsync(
            string componentId,
            string query,
            int? templateIndex = 0,
            CancellationToken cancellationToken = default
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            ILocator node = await this.LocateNodeAsync(componentId, templateIndex).ConfigureAwait(false);
            ILocator filterInput = node.Locator("input.a2ui-choice-picker-filter").First;
            await filterInput.FillAsync(query).ConfigureAwait(false);
            await this.SettleCircuitAsync().ConfigureAwait(false);
        }

        public async Task SetSliderAsync(
            string componentId,
            double value,
            int? templateIndex = 0,
            CancellationToken cancellationToken = default
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            ILocator node = await this.LocateNodeAsync(componentId, templateIndex).ConfigureAwait(false);
            ILocator slider = node.Locator("input[type='range']").First;
            await slider.FillAsync(value.ToString("G", CultureInfo.InvariantCulture)).ConfigureAwait(false);
            await slider.DispatchEventAsync("change").ConfigureAwait(false);
            await this.SettleCircuitAsync().ConfigureAwait(false);
        }

        public async Task SetDateTimeAsync(
            string componentId,
            string isoValue,
            int? templateIndex = 0,
            CancellationToken cancellationToken = default
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            ILocator node = await this.LocateNodeAsync(componentId, templateIndex).ConfigureAwait(false);
            ILocator dateInput = node.Locator("input[type='date']");
            ILocator timeInput = node.Locator("input[type='time']");
            if (await dateInput.CountAsync().ConfigureAwait(false) > 0 && await timeInput.CountAsync().ConfigureAwait(false) > 0)
            {
                string? datePart = null;
                string? timePart = null;
                string trimmed = isoValue.Trim();
                int sepIndex = trimmed.IndexOfAny(['T', 't', ' ']);
                if (sepIndex >= 0)
                {
                    datePart = trimmed[..sepIndex];
                    string rawTime = trimmed[(sepIndex + 1)..];
                    if (rawTime.EndsWith('Z') || rawTime.EndsWith('z'))
                    {
                        rawTime = rawTime[..^1];
                    }
                    else
                    {
                        int plusIndex = rawTime.LastIndexOf('+');
                        int minusIndex = rawTime.LastIndexOf('-');
                        int offsetIdx = plusIndex > 0 ? plusIndex : minusIndex > 0 ? minusIndex : -1;
                        if (offsetIdx > 0)
                        {
                            rawTime = rawTime[..offsetIdx];
                        }
                    }

                    timePart = rawTime;
                }
                else if (trimmed.Contains(':'))
                {
                    timePart = trimmed;
                }
                else
                {
                    datePart = trimmed;
                }

                if (datePart is not null)
                {
                    await dateInput.First.FillAsync(datePart).ConfigureAwait(false);
                    await dateInput.First.DispatchEventAsync("change").ConfigureAwait(false);
                }

                if (timePart is not null)
                {
                    await timeInput.First.FillAsync(timePart).ConfigureAwait(false);
                    await timeInput.First.DispatchEventAsync("change").ConfigureAwait(false);
                }

                await this.SettleCircuitAsync().ConfigureAwait(false);
                return;
            }

            ILocator input = node.Locator("input").First;
            await input.FillAsync(isoValue).ConfigureAwait(false);
            await input.DispatchEventAsync("change").ConfigureAwait(false);
            await this.SettleCircuitAsync().ConfigureAwait(false);
        }

        public async Task SelectTabAsync(
            string componentId,
            int tabIndex,
            int? templateIndex = 0,
            CancellationToken cancellationToken = default
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            ILocator node = await this.LocateNodeAsync(componentId, templateIndex).ConfigureAwait(false);
            await node.Locator("[role='tab']").Nth(tabIndex).ClickAsync().ConfigureAwait(false);
            await this.SettleCircuitAsync().ConfigureAwait(false);
        }

        public async Task<bool> IsModalOpenAsync(string componentId, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ILocator node = await this.LocateNodeAsync(componentId, templateIndex: 0).ConfigureAwait(false);
            ILocator dialog = node.Locator("dialog").First;
            return await dialog.EvaluateAsync<bool>("el => Boolean(el.open)").ConfigureAwait(false);
        }

        public async Task CloseModalAsync(string componentId, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ILocator node = await this.LocateNodeAsync(componentId, templateIndex: 0).ConfigureAwait(false);
            await node.Locator(".a2ui-modal-close").First.ClickAsync().ConfigureAwait(false);
            await this.SettleCircuitAsync().ConfigureAwait(false);
        }

        public async ValueTask DisposeAsync()
        {
            if (this._disposed)
            {
                return;
            }

            this._disposed = true;
            this._store.Remove(this._session.SessionId);
            this._pageScope.MarkPassed();
            await this._pageScope.DisposeAsync().ConfigureAwait(false);
            this._activityListener?.Dispose();
            this._loggerFactory?.Dispose();
            this._loggerProvider?.Dispose();
        }

        private async Task SettleCircuitAsync()
        {
            await this._session.RefreshOnCircuitAsync().ConfigureAwait(false);
            await WaitForRenderSettleAsync(this._pageScope.Page).ConfigureAwait(false);
        }

        private async Task<ILocator> LocateNodeAsync(string componentId, int? templateIndex)
        {
            string? matchingRawId = await this._pageScope.Page.EvaluateAsync<string?>(
                """
                ([targetId, targetIndex]) => {
                    const surface = document.querySelector('.a2ui-surface');
                    if (!surface) return null;
                    const normalizeId = (raw) => {
                        if (!raw) return '';
                        const bracket = raw.indexOf('[');
                        const hash = raw.indexOf('#');
                        let cut = raw.length;
                        if (bracket > 0 && bracket < cut) cut = bracket;
                        if (hash > 0 && hash < cut) cut = hash;
                        return raw.slice(0, cut);
                    };
                    let fallback = null;
                    for (const el of surface.querySelectorAll('[data-a2ui-id]')) {
                        const rawId = el.getAttribute('data-a2ui-id') || '';
                        if (normalizeId(rawId) !== targetId) continue;
                        const rawIdx = el.getAttribute('data-a2ui-index');
                        const idx = rawIdx !== null && rawIdx !== '' ? Number.parseInt(rawIdx, 10) : null;
                        if (targetIndex === null || idx === targetIndex) {
                            return rawId;
                        }
                        if (targetIndex === 0 && idx === null && fallback === null) {
                            fallback = rawId;
                        }
                    }
                    return fallback;
                }
                """,
                new object?[] { componentId, templateIndex }
            ).ConfigureAwait(false);

            if (string.IsNullOrEmpty(matchingRawId))
            {
                throw new InvalidOperationException(
                    $"Could not locate Playwright node '{componentId}' (templateIndex={templateIndex?.ToString(CultureInfo.InvariantCulture) ?? "null"})."
                );
            }

            return this._pageScope.Page.Locator($"[data-a2ui-id='{EscapeCssAttr(matchingRawId)}']").First;
        }

        private static string? GetOptionalString(JsonElement obj, string propertyName)
        {
            if (!obj.TryGetProperty(propertyName, out JsonElement prop) || prop.ValueKind == JsonValueKind.Null)
            {
                return null;
            }

            return prop.GetString();
        }

        private static string EscapeCssAttr(string value) =>
            value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("'", "\\'", StringComparison.Ordinal);
    }
}
