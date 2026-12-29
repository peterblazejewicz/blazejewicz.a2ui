using System.Diagnostics;
using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Blazejewicz.A2Ui.Avalonia.Catalog;
using Blazejewicz.A2Ui.Avalonia.Catalog.Entries;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Renderer.ContractTests.Contracts;
using Blazejewicz.A2Ui.TestHelpers;
using Microsoft.Extensions.Logging;

namespace Blazejewicz.A2Ui.Avalonia.Tests.Contract;

/// <summary>
/// Headless Avalonia implementation of <see cref="IA2UiRendererTestDriver"/> used to run
/// shared cross-renderer contract, gallery, and end-to-end conformance suites.
/// </summary>
public sealed class AvaloniaHeadlessTestDriver(Action<A2UiAvaloniaOptions>? configureAvalonia = null) : IA2UiRendererTestDriver
{
    private const string DateTimeTag = DateTimeInputCatalogEntry.DateTimeTag;
    private const string DateTimeEmptyTag = DateTimeInputCatalogEntry.DateTimeEmptyTag;
    private const string SliderHeaderTag = SliderCatalogEntry.HeaderTag;
    private const string ValidationCalloutTag = CheckHelper.ValidationCalloutTag;
    private const string FieldLabelClass = CheckHelper.LabelClass;

    /// <inheritdoc />
    public string RendererName => "Avalonia";

    /// <inheritdoc />
    public string RendererActivitySourceName => A2UiAvaloniaTelemetry.RendererActivitySourceName;

    /// <inheritdoc />
    public bool SupportsNativeMediaElements => false;

    /// <inheritdoc />
    public Task<IRenderedSurfaceHandle> MountAsync(
        IReadOnlyList<string> messageJsonPayloads,
        RendererDriverOptions? options = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(messageJsonPayloads);
        cancellationToken.ThrowIfCancellationRequested();

        return RunOnUiThreadAsync(MountCore);

        IRenderedSurfaceHandle MountCore()
        {
            AvaloniaRenderedSurfaceHandle handle = new(options, configureAvalonia);
            handle.ProcessMessagesCore(messageJsonPayloads);
            handle.RenderIfDirtyCore();
            Dispatcher.UIThread.RunJobs();
            return handle;
        }
    }

    private static Task<T> RunOnUiThreadAsync<T>(Func<T> action)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            return Task.FromResult(action());
        }

        TaskCompletionSource<T> tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Dispatcher.UIThread.Post(() =>
        {
            try
            {
                tcs.SetResult(action());
            }
            catch (Exception ex)
            {
                tcs.SetException(ex);
            }
        });
        return tcs.Task;
    }

    private static Task<bool> RunOnUiThreadAsync(Action action) =>
        RunOnUiThreadAsync(() =>
        {
            action();
            return true;
        });

    private sealed class AvaloniaRenderedSurfaceHandle : IRenderedSurfaceHandle
    {
        private readonly TestLoggerProvider? _loggerProvider;
        private readonly ILoggerFactory? _loggerFactory;
        private readonly TestActivityListener? _activityListener;
        private readonly A2UiRenderer _renderer;
        private readonly Window _window;
        private readonly List<UserActionEventArgs> _actions = [];
        private readonly List<RendererToAgentMessage> _errors = [];
        private readonly string? _pinnedSurfaceId;
        private Control? _rootControl;
        private bool _renderDirty;
        private bool _disposed;

        public AvaloniaRenderedSurfaceHandle(RendererDriverOptions? options, Action<A2UiAvaloniaOptions>? configureAvalonia)
        {
            this._pinnedSurfaceId = options?.SurfaceId;

            if (options?.CaptureLogs ?? true)
            {
                this._loggerProvider = new TestLoggerProvider();
                this._loggerFactory = this._loggerProvider.CreateFactory();
            }

            if (options?.CaptureActivities ?? true)
            {
                this._activityListener = new TestActivityListener(A2UiAvaloniaTelemetry.RendererActivitySourceName);
            }

            A2UiAvaloniaOptions? avaloniaOptions = null;
            if (options?.MediaUrlPolicy is { } mediaPolicy)
            {
                avaloniaOptions = new A2UiAvaloniaOptions();
                avaloniaOptions.AllowedMediaSchemes.Clear();
                foreach (string scheme in mediaPolicy.AllowedSchemes)
                {
                    avaloniaOptions.AllowedMediaSchemes.Add(scheme);
                }
            }

            if (configureAvalonia is not null)
            {
                avaloniaOptions ??= new A2UiAvaloniaOptions();
                configureAvalonia(avaloniaOptions);
            }

            CatalogRegistry catalog = CatalogRegistry.CreateDefault(this._loggerFactory, avaloniaOptions);
            IFunctionRegistry functionRegistry = options?.FunctionRegistry ?? FunctionRegistry.CreateDefault(this._loggerFactory);

            this.SurfaceManager = new SurfaceManager(this._loggerFactory, options?.SurfaceManagerOptions);
            this.SurfaceManager.SurfaceCreated += this.OnSurfaceCreated;
            this.SurfaceManager.SurfaceDeleted += this.OnSurfaceDeleted;
            this.SurfaceManager.ComponentsUpdated += this.OnSurfaceMutated;
            this.SurfaceManager.DataModelUpdated += this.OnSurfaceMutated;
            this.SurfaceManager.ErrorReported += this.OnErrorReported;

            this._renderer = new A2UiRenderer(
                catalog,
                functionRegistry,
                this._loggerFactory,
                options?.RpcHandler,
                options?.UrlLauncher
            );
            this._renderer.UserAction += this.OnUserAction;
            this._renderer.ErrorReported += this.OnErrorReported;

            this._window = new Window
            {
                Width = 1024,
                Height = 768,
            };
            this._window.Show();
        }

        public Surface? Surface { get; private set; }

        public SurfaceManager SurfaceManager { get; }

        public IReadOnlyList<UserActionEventArgs> Actions => this._actions;

        public IReadOnlyList<RendererToAgentMessage> Errors => this._errors;

        public IReadOnlyList<TestLogEntry> Logs =>
            this._loggerProvider is null ? [] : [.. this._loggerProvider.Entries];

        public IReadOnlyList<Activity> Activities =>
            this._activityListener is null ? [] : [.. this._activityListener.StoppedActivities];

        public Task ProcessMessagesAsync(IReadOnlyList<string> messageJsonPayloads, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(messageJsonPayloads);
            cancellationToken.ThrowIfCancellationRequested();

            return RunOnUiThreadAsync(() =>
            {
                this.ProcessMessagesCore(messageJsonPayloads);
                this.RenderIfDirtyCore();
                Dispatcher.UIThread.RunJobs();
            });
        }

        public Task RefreshAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return RunOnUiThreadAsync(() =>
            {
                Dispatcher.UIThread.RunJobs();
                this.RenderIfDirtyCore();
                Dispatcher.UIThread.RunJobs();
            });
        }

        public Task<IReadOnlyList<RenderedNodeSnapshot>> InspectTreeAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return RunOnUiThreadAsync<IReadOnlyList<RenderedNodeSnapshot>>(() =>
            {
                if (this._rootControl is null)
                {
                    return [];
                }

                List<RenderedNodeSnapshot> snapshots = [];
                HashSet<Control> visited = new(ReferenceEqualityComparer.Instance);
                CollectSnapshots(this._rootControl, this.Surface, snapshots, visited);
                return snapshots;
            });
        }

        public Task<RenderedNodeSnapshot?> FindNodeAsync(
            string componentId,
            int? templateIndex = 0,
            CancellationToken cancellationToken = default
        )
        {
            ArgumentNullException.ThrowIfNull(componentId);
            cancellationToken.ThrowIfCancellationRequested();

            return RunOnUiThreadAsync(() =>
            {
                if (this._rootControl is null)
                {
                    return null;
                }

                List<RenderedNodeSnapshot> snapshots = [];
                HashSet<Control> visited = new(ReferenceEqualityComparer.Instance);
                CollectSnapshots(this._rootControl, this.Surface, snapshots, visited);
                return SelectMatchingSnapshot(snapshots, componentId, templateIndex);
            });
        }

        public Task<IReadOnlyList<string>> GetVisibleTextsAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return RunOnUiThreadAsync<IReadOnlyList<string>>(() =>
            {
                if (this._rootControl is null)
                {
                    return [];
                }

                List<string> texts = [];
                HashSet<Control> visited = new(ReferenceEqualityComparer.Instance);
                CollectVisibleTexts(this._rootControl, texts, visited);
                return texts;
            });
        }

        public Task SetTextAsync(string componentId, string text, int? templateIndex = 0, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return RunOnUiThreadAsync(() =>
            {
                Control control = this.RequireControl(componentId, templateIndex);
                TextBox textBox = UnwrapRequired<TextBox>(control, componentId);
                textBox.Text = text;
                this._renderDirty = true;
                Dispatcher.UIThread.RunJobs();
            });
        }

        public Task ClickAsync(string componentId, int? templateIndex = 0, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return RunOnUiThreadAsync(() =>
            {
                Control control = this.RequireControl(componentId, templateIndex);
                Button? button = control as Button ?? FindFirstDescendant<Button>(control);
                if (button is null)
                {
                    throw new InvalidOperationException($"Component '{componentId}' does not contain a clickable Avalonia Button.");
                }

                if (!button.IsEnabled || !button.IsEffectivelyEnabled)
                {
                    return;
                }

                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, button));
                Dispatcher.UIThread.RunJobs();
            });
        }

        public Task SetCheckedAsync(string componentId, bool isChecked, int? templateIndex = 0, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return RunOnUiThreadAsync(() =>
            {
                Control control = this.RequireControl(componentId, templateIndex);
                CheckBox checkBox = UnwrapRequired<CheckBox>(control, componentId);
                checkBox.IsChecked = isChecked;
                this._renderDirty = true;
                Dispatcher.UIThread.RunJobs();
            });
        }

        public Task FilterChoicesAsync(
            string componentId,
            string query,
            int? templateIndex = 0,
            CancellationToken cancellationToken = default
        )
        {
            cancellationToken.ThrowIfCancellationRequested();

            return RunOnUiThreadAsync(() =>
            {
                Control control = this.RequireControl(componentId, templateIndex);
                TextBox? filterBox = FindFirstDescendant<TextBox>(control, static tb => tb.Classes.Contains("choice-filter"));
                if (filterBox is not null)
                {
                    filterBox.Text = query;
                    Dispatcher.UIThread.RunJobs();
                    return;
                }

                if (control is AutoCompleteBox autoComplete)
                {
                    autoComplete.Text = query;
                    Dispatcher.UIThread.RunJobs();
                    return;
                }

                AutoCompleteBox? nestedAutoComplete = FindFirstDescendant<AutoCompleteBox>(control);
                if (nestedAutoComplete is not null)
                {
                    nestedAutoComplete.Text = query;
                    Dispatcher.UIThread.RunJobs();
                    return;
                }

                throw new InvalidOperationException($"No filter input found inside ChoicePicker '{componentId}'.");
            });
        }

        public Task SelectChoicesAsync(
            string componentId,
            IReadOnlyList<string> values,
            int? templateIndex = 0,
            CancellationToken cancellationToken = default
        )
        {
            ArgumentNullException.ThrowIfNull(values);
            cancellationToken.ThrowIfCancellationRequested();

            return RunOnUiThreadAsync(() =>
            {
                Control control = this.RequireControl(componentId, templateIndex);
                Control inner = UnwrapInputContainer(control);
                HashSet<string> targetSet = new(values, StringComparer.Ordinal);

                if (inner is StackPanel bodyPanel && bodyPanel.Classes.Contains("ChoicePickerBody"))
                {
                    inner = bodyPanel.Children.OfType<Panel>().FirstOrDefault(
                        static p => p is WrapPanel || p.Classes.Contains("ChoiceOptions")
                    ) ?? inner;
                }

                switch (inner)
                {
                    case WrapPanel chipsPanel:
                    {
                        foreach (ToggleButton toggle in chipsPanel.Children.OfType<ToggleButton>())
                        {
                            toggle.IsChecked = toggle.Tag is string tag && targetSet.Contains(tag);
                        }

                        break;
                    }
                    case StackPanel optionsStack when optionsStack.Classes.Contains("ChoiceOptions"):
                    {
                        bool hasRadios = optionsStack.Children.OfType<RadioButton>().Any();
                        if (hasRadios)
                        {
                            string? target = values.Count > 0 ? values[0] : null;
                            foreach (RadioButton rb in optionsStack.Children.OfType<RadioButton>())
                            {
                                bool shouldCheck = target is not null && string.Equals(rb.Tag as string, target, StringComparison.Ordinal);
                                if (shouldCheck)
                                {
                                    rb.IsChecked = true;
                                }
                                else if (rb.IsChecked == true)
                                {
                                    rb.IsChecked = false;
                                }
                            }
                        }
                        else
                        {
                            foreach (CheckBox cb in optionsStack.Children.OfType<CheckBox>())
                            {
                                cb.IsChecked = cb.Tag is string tag && targetSet.Contains(tag);
                            }
                        }

                        break;
                    }
                    default:
                        throw new InvalidOperationException(
                            $"Component '{componentId}' rendered as unsupported ChoicePicker control '{inner.GetType().Name}'."
                        );
                }

                this._renderDirty = true;
                Dispatcher.UIThread.RunJobs();
            });
        }

        public Task SetSliderAsync(string componentId, double value, int? templateIndex = 0, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return RunOnUiThreadAsync(() =>
            {
                Control control = this.RequireControl(componentId, templateIndex);
                Slider slider = UnwrapRequired<Slider>(control, componentId);
                slider.Value = value;
                slider.RaiseEvent(new VectorEventArgs
                {
                    RoutedEvent = Thumb.DragCompletedEvent,
                    Source = slider,
                });
                this._renderDirty = true;
                Dispatcher.UIThread.RunJobs();
            });
        }

        public Task SetDateTimeAsync(string componentId, string isoValue, int? templateIndex = 0, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(isoValue);
            cancellationToken.ThrowIfCancellationRequested();

            return RunOnUiThreadAsync(() =>
            {
                Control control = this.RequireControl(componentId, templateIndex);
                Control inner = UnwrapInputContainer(control);

                if (inner is Grid composite && Equals(composite.Tag, DateTimeTag))
                {
                    if (!DateTime.TryParse(isoValue, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime parsedDt))
                    {
                        throw new FormatException($"Could not parse date-time value '{isoValue}' for component '{componentId}'.");
                    }

                    CalendarDatePicker? datePicker = composite.Children.OfType<CalendarDatePicker>().FirstOrDefault();
                    TimePicker? timePicker = composite.Children.OfType<TimePicker>().FirstOrDefault();
                    if (datePicker is not null)
                    {
                        datePicker.SelectedDate = parsedDt.Date;
                    }

                    if (timePicker is not null)
                    {
                        timePicker.SelectedTime = parsedDt.TimeOfDay;
                    }
                }
                else if (inner is TimePicker timeOnly)
                {
                    if (!TimeSpan.TryParse(isoValue, CultureInfo.InvariantCulture, out TimeSpan parsedTime))
                    {
                        throw new FormatException($"Could not parse time value '{isoValue}' for component '{componentId}'.");
                    }

                    timeOnly.SelectedTime = parsedTime;
                }
                else if (inner is CalendarDatePicker dateOnly)
                {
                    dateOnly.SelectedDate = DateOnly.TryParse(isoValue, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly parsedDate)
                        ? parsedDate.ToDateTime(TimeOnly.MinValue)
                        : DateTime.TryParse(isoValue, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime parsedDateTime)
                            ? (DateTime?)parsedDateTime.Date
                            : throw new FormatException($"Could not parse date value '{isoValue}' for component '{componentId}'.");
                }
                else
                {
                    throw new InvalidOperationException(
                        $"Component '{componentId}' rendered as unsupported DateTimeInput control '{inner.GetType().Name}'."
                    );
                }

                this._renderDirty = true;
                Dispatcher.UIThread.RunJobs();
            });
        }

        public Task SelectTabAsync(string componentId, int tabIndex, int? templateIndex = 0, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return RunOnUiThreadAsync(() =>
            {
                Control control = this.RequireControl(componentId, templateIndex);
                TabControl tabControl = UnwrapRequired<TabControl>(control, componentId);
                tabControl.SelectedIndex = tabIndex;
                Dispatcher.UIThread.RunJobs();
            });
        }

        public Task<bool> IsModalOpenAsync(string componentId, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return RunOnUiThreadAsync(() =>
            {
                Control control = this.RequireControl(componentId, templateIndex: null);
                Popup? popup = FindFirstDescendant<Popup>(control);
                return popup?.IsOpen == true;
            });
        }

        public Task CloseModalAsync(string componentId, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return RunOnUiThreadAsync(() =>
            {
                Control control = this.RequireControl(componentId, templateIndex: null);
                Popup? popup = FindFirstDescendant<Popup>(control);
                if (popup is null)
                {
                    return;
                }

                Button? closeBtn = popup.Child is Control child
                    ? FindFirstDescendant<Button>(child, static b => b.Classes.Contains("ModalClose"))
                    : null;
                if (closeBtn is not null)
                {
                    closeBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, closeBtn));
                }
                else
                {
                    popup.IsOpen = false;
                }

                Dispatcher.UIThread.RunJobs();
            });
        }

        public ValueTask DisposeAsync()
        {
            if (this._disposed)
            {
                return ValueTask.CompletedTask;
            }

            this._disposed = true;
            Task cleanup = RunOnUiThreadAsync(() =>
            {
                this.SurfaceManager.SurfaceCreated -= this.OnSurfaceCreated;
                this.SurfaceManager.SurfaceDeleted -= this.OnSurfaceDeleted;
                this.SurfaceManager.ComponentsUpdated -= this.OnSurfaceMutated;
                this.SurfaceManager.DataModelUpdated -= this.OnSurfaceMutated;
                this.SurfaceManager.ErrorReported -= this.OnErrorReported;

                this._renderer.UserAction -= this.OnUserAction;
                this._renderer.ErrorReported -= this.OnErrorReported;

                this._window.Content = null;
                this._window.Close();

                this._rootControl = null;
                this.Surface = null;

                this._renderer.Dispose();
                this._loggerFactory?.Dispose();
                this._loggerProvider?.Dispose();
                this._activityListener?.Dispose();

                Dispatcher.UIThread.RunJobs();
            });

            return new ValueTask(cleanup);
        }

        internal void ProcessMessagesCore(IReadOnlyList<string> messageJsonPayloads)
        {
            foreach (string rawJson in messageJsonPayloads)
            {
                this.SurfaceManager.Process(rawJson);
            }
        }

        internal void RenderIfDirtyCore()
        {
            if (!this._renderDirty && this._rootControl is not null)
            {
                return;
            }

            this._renderDirty = false;
            if (this.Surface is null)
            {
                this._rootControl = null;
                this._window.Content = null;
                return;
            }

            Control rendered = this._renderer.Render(this.Surface);
            if (!ReferenceEquals(this._window.Content, rendered))
            {
                if (rendered.Parent is not null)
                {
                    RenderContext.DetachFromParent(rendered);
                }

                this._window.Content = rendered;
            }

            this._rootControl = rendered;
        }

        private void OnSurfaceCreated(object? sender, SurfaceCreatedEventArgs e)
        {
            if (
                this._pinnedSurfaceId is null
                || string.Equals(e.Surface.SurfaceId, this._pinnedSurfaceId, StringComparison.Ordinal)
            )
            {
                this.Surface = e.Surface;
                this._renderDirty = true;
            }
        }

        private void OnSurfaceDeleted(object? sender, SurfaceDeletedEventArgs e)
        {
            this._renderer.ClearSurface(e.Surface.SurfaceId);
            if (
                this.Surface is not null
                && string.Equals(this.Surface.SurfaceId, e.Surface.SurfaceId, StringComparison.Ordinal)
            )
            {
                this.Surface = null;
                this._rootControl = null;
                this._window.Content = null;
                this._renderDirty = false;
            }
        }

        private void OnSurfaceMutated(object? sender, EventArgs e)
        {
            if (this.Surface is not null)
            {
                this._renderDirty = true;
            }
        }

        private void OnUserAction(object? sender, UserActionEventArgs e) =>
            this._actions.Add(e);

        private void OnErrorReported(object? sender, RendererToAgentMessage e) => this._errors.Add(e);

        private Control RequireControl(string componentId, int? templateIndex)
        {
            if (this._rootControl is null)
            {
                throw new InvalidOperationException($"No rendered surface root exists while locating '{componentId}'.");
            }

            List<(Control Control, string ComponentId, int? TemplateIndex)> matches = [];
            HashSet<Control> visited = new(ReferenceEqualityComparer.Instance);
            CollectControls(this._rootControl, matches, visited);

            if (templateIndex is { } idx)
            {
                foreach ((Control ctrl, string id, int? tplIdx) in matches)
                {
                    if (string.Equals(id, componentId, StringComparison.Ordinal) && tplIdx == idx)
                    {
                        return ctrl;
                    }
                }

                if (idx == 0)
                {
                    foreach ((Control ctrl, string id, int? tplIdx) in matches)
                    {
                        if (string.Equals(id, componentId, StringComparison.Ordinal) && tplIdx is null)
                        {
                            return ctrl;
                        }
                    }
                }
            }
            else
            {
                foreach ((Control ctrl, string id, int? tplIdx) in matches)
                {
                    if (string.Equals(id, componentId, StringComparison.Ordinal) && tplIdx is null)
                    {
                        return ctrl;
                    }
                }

                foreach ((Control ctrl, string id, _) in matches)
                {
                    if (string.Equals(id, componentId, StringComparison.Ordinal))
                    {
                        return ctrl;
                    }
                }
            }

            throw new InvalidOperationException(
                $"Could not find rendered Avalonia control for component '{componentId}' (templateIndex={templateIndex?.ToString(CultureInfo.InvariantCulture) ?? "null"})."
            );
        }

        private static (string ComponentId, int? TemplateIndex) ParseAutomationId(string automationId)
        {
            int bracketOpen = automationId.IndexOf('[');
            if (bracketOpen < 0 || !automationId.EndsWith(']'))
            {
                return (automationId, null);
            }

            string componentId = automationId[..bracketOpen];
            string scope = automationId[(bracketOpen + 1)..^1];
            if (int.TryParse(scope, NumberStyles.Integer, CultureInfo.InvariantCulture, out int directIndex))
            {
                return (componentId, directIndex);
            }

            int lastDot = scope.LastIndexOf('.');
            if (
                lastDot >= 0
                && int.TryParse(scope[(lastDot + 1)..], NumberStyles.Integer, CultureInfo.InvariantCulture, out int nestedIndex)
            )
            {
                return (componentId, nestedIndex);
            }

            return (componentId, null);
        }

        private static void CollectControls(
            Control current,
            List<(Control Control, string ComponentId, int? TemplateIndex)> matches,
            HashSet<Control> visited
        )
        {
            if (!visited.Add(current))
            {
                return;
            }

            string? automationId = AutomationProperties.GetAutomationId(current);
            if (!string.IsNullOrEmpty(automationId))
            {
                (string componentId, int? templateIndex) = ParseAutomationId(automationId);
                matches.Add((current, componentId, templateIndex));
            }

            foreach (Control child in EnumerateChildControls(current, includeInactiveTabsAndClosedPopups: true))
            {
                CollectControls(child, matches, visited);
            }
        }

        private static void CollectSnapshots(
            Control current,
            Surface? surface,
            List<RenderedNodeSnapshot> snapshots,
            HashSet<Control> visited
        )
        {
            if (!visited.Add(current))
            {
                return;
            }

            string? automationId = AutomationProperties.GetAutomationId(current);
            if (!string.IsNullOrEmpty(automationId))
            {
                (string componentId, int? templateIndex) = ParseAutomationId(automationId);
                snapshots.Add(BuildSnapshot(current, surface, componentId, templateIndex));
            }

            foreach (Control child in EnumerateChildControls(current, includeInactiveTabsAndClosedPopups: true))
            {
                CollectSnapshots(child, surface, snapshots, visited);
            }
        }

        private static void CollectVisibleTexts(Control current, List<string> texts, HashSet<Control> visited)
        {
            if (!current.IsVisible || !visited.Add(current))
            {
                return;
            }

            switch (current)
            {
                case TextBlock tb when tb.Classes.Contains("MarkdownBullet"):
                    break;
                case TextBlock tb when ExtractTextBlockContent(tb) is { Length: > 0 } tbText:
                    texts.Add(tbText);
                    break;
                case Button btn when btn.Content is string btnText && !string.IsNullOrEmpty(btnText):
                    texts.Add(btnText);
                    break;
                case CheckBox cb when cb.Content is string cbText && !string.IsNullOrEmpty(cbText):
                    texts.Add(cbText);
                    break;
                case ToggleButton toggle when toggle.Content is string toggleText && !string.IsNullOrEmpty(toggleText):
                    texts.Add(toggleText);
                    break;
            }

            foreach (Control child in EnumerateChildControls(current, includeInactiveTabsAndClosedPopups: false))
            {
                CollectVisibleTexts(child, texts, visited);
            }
        }

        private static IEnumerable<Control> EnumerateChildControls(Control parent, bool includeInactiveTabsAndClosedPopups)
        {
            switch (parent)
            {
                case Panel panel:
                    foreach (Control child in panel.Children)
                    {
                        yield return child;
                    }

                    break;
                case ScrollViewer scrollViewer:
                    if (scrollViewer.Content is Control scrollContent)
                    {
                        yield return scrollContent;
                    }

                    break;
                case TabControl tabControl:
                    if (includeInactiveTabsAndClosedPopups)
                    {
                        foreach (object? item in tabControl.Items)
                        {
                            if (item is TabItem tabItem && tabItem.Content is Control tabContent)
                            {
                                yield return tabContent;
                            }
                        }
                    }
                    else
                    {
                        int selectedIndex = tabControl.SelectedIndex;
                        if (selectedIndex < 0 && tabControl.Items.Count > 0)
                        {
                            selectedIndex = 0;
                        }

                        if (
                            selectedIndex >= 0
                            && selectedIndex < tabControl.Items.Count
                            && tabControl.Items[selectedIndex] is TabItem selectedTab
                            && selectedTab.Content is Control selectedContent
                        )
                        {
                            yield return selectedContent;
                        }
                    }

                    break;
                case TabItem tabItem:
                    if (tabItem.Content is Control itemContent)
                    {
                        yield return itemContent;
                    }

                    break;
                case ContentControl contentControl:
                    if (contentControl.Content is Control content)
                    {
                        yield return content;
                    }

                    break;
                case Decorator decorator:
                    if (decorator.Child is Control decoratorChild)
                    {
                        yield return decoratorChild;
                    }

                    break;
                case Popup popup:
                    if ((includeInactiveTabsAndClosedPopups || popup.IsOpen) && popup.Child is Control popupChild)
                    {
                        yield return popupChild;
                    }

                    break;
            }
        }

        private static RenderedNodeSnapshot BuildSnapshot(
            Control control,
            Surface? surface,
            string componentId,
            int? templateIndex
        )
        {
            A2UiComponent? component = surface?.Components.GetValueOrDefault(componentId);
            Control inner = UnwrapInputContainer(control);
            string componentType = component?.Component ?? InferComponentType(inner);

            (string? text, string? value, bool? isChecked) = ExtractState(inner);
            (bool isInvalid, string? describedByText) = ExtractValidationState(control);

            string? label = AutomationProperties.GetName(control) ?? ExtractFieldLabelText(control);
            string? description = AutomationProperties.GetHelpText(control);
            string? live = AutomationProperties.GetLiveSetting(control) switch
            {
                AutomationLiveSetting.Polite => "polite",
                AutomationLiveSetting.Assertive => "assertive",
                _ => null,
            };
            bool isHidden = AutomationProperties.GetAccessibilityView(control) == AccessibilityView.Raw;
            bool isEnabled = inner.IsEnabled;

            Dictionary<string, string?> attributes = BuildAttributes(inner, componentType);

            return new RenderedNodeSnapshot(
                ComponentId: componentId,
                ComponentType: componentType,
                Text: text,
                Value: value,
                IsChecked: isChecked,
                IsVisible: control.IsVisible,
                IsEnabled: isEnabled,
                TemplateIndex: templateIndex,
                Accessibility: new AccessibilitySnapshot(
                    Label: label,
                    Description: description,
                    Role: InferRole(inner, componentType),
                    Live: live,
                    IsHidden: isHidden,
                    IsDisabled: !isEnabled,
                    IsInvalid: isInvalid,
                    DescribedByText: describedByText
                ),
                Attributes: attributes
            );
        }

        private static string? ExtractTextBlockContent(TextBlock tb)
        {
            if (tb.Text is { Length: > 0 } plain)
            {
                return plain;
            }

            if (tb.Inlines is { Count: > 0 } inlines)
            {
                var sb = new System.Text.StringBuilder();
                foreach (global::Avalonia.Controls.Documents.Inline inline in inlines)
                {
                    if (inline is global::Avalonia.Controls.Documents.Run run && run.Text is not null)
                    {
                        sb.Append(run.Text);
                    }
                    else if (
                        inline is global::Avalonia.Controls.Documents.InlineUIContainer { Child: Border { Child: TextBlock badgeTb } }
                        && badgeTb.Text is not null
                    )
                    {
                        sb.Append(badgeTb.Text);
                    }
                }

                return sb.Length > 0 ? sb.ToString() : null;
            }

            return tb.Text;
        }

        private static (string? Text, string? Value, bool? IsChecked) ExtractState(Control inner) =>
            inner switch
            {
                TextBlock tb => (ExtractTextBlockContent(tb), null, null),
                TextBox box => (null, box.Text, null),
                CheckBox cb => (cb.Content as string, null, cb.IsChecked),
                Slider slider => (null, slider.Value.ToString("G", CultureInfo.InvariantCulture), null),
                Button btn => (
                    btn.Content switch
                    {
                        string s => s,
                        TextBlock tb => tb.Text,
                        _ => null,
                    },
                    null,
                    null
                ),
                CalendarDatePicker dp => (
                    null,
                    dp.SelectedDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    null
                ),
                TimePicker tp => (
                    null,
                    tp.SelectedTime?.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture),
                    null
                ),
                Grid grid when Equals(grid.Tag, DateTimeTag) => (
                    null,
                    ExtractCompositeDateTimeValue(grid),
                    null
                ),
                StackPanel sp when Equals(sp.Tag, DateTimeTag) => (
                    null,
                    ExtractCompositeDateTimeValue(sp),
                    null
                ),
                ComboBox combo => (
                    (combo.SelectedItem as ComboBoxItem)?.Content as string,
                    (combo.SelectedItem as ComboBoxItem)?.Tag as string,
                    null
                ),
                _ => (null, null, null),
            };

        private static string? ExtractCompositeDateTimeValue(Panel panel)
        {
            CalendarDatePicker? dp = panel.Children.OfType<CalendarDatePicker>().FirstOrDefault();
            TimePicker? tp = panel.Children.OfType<TimePicker>().FirstOrDefault();
            if (dp?.SelectedDate is null && tp?.SelectedTime is null)
            {
                return null;
            }

            DateTime date = dp?.SelectedDate?.Date ?? DateTime.Today;
            TimeSpan time = tp?.SelectedTime ?? TimeSpan.Zero;
            return new DateTime(date.Ticks + time.Ticks).ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
        }

        private static string? ExtractFieldLabelText(Control control)
        {
            if (control is not StackPanel panel)
            {
                return null;
            }

            foreach (Control child in panel.Children)
            {
                if (child is TextBlock tb && tb.Classes.Contains(FieldLabelClass))
                {
                    return tb.Text;
                }

                if (child is Grid header && Equals(header.Tag, SliderHeaderTag))
                {
                    return header.Children.OfType<TextBlock>()
                        .FirstOrDefault(static t => t.Classes.Contains(FieldLabelClass))?.Text;
                }
            }

            return null;
        }

        private static (bool IsInvalid, string? DescribedByText) ExtractValidationState(Control control)
        {
            if (control is not StackPanel panel || panel.Children.Count == 0)
            {
                return (false, null);
            }

            bool isInvalid = false;
            string? message = null;

            foreach (Control child in panel.Children)
            {
                if (child is not Border { Child: TextBlock tb } border || !Equals(border.Tag, ValidationCalloutTag))
                {
                    continue;
                }

                bool isError = tb.Classes.Contains("ValidationError");
                bool isWarning = tb.Classes.Contains("ValidationWarning");
                bool isInfo = tb.Classes.Contains("ValidationInfo");
                if (isError || isWarning || isInfo)
                {
                    message ??= tb.Text;
                    if (isError)
                    {
                        isInvalid = true;
                    }
                }
            }

            return (isInvalid, message);
        }

        private static Dictionary<string, string?> BuildAttributes(Control inner, string componentType)
        {
            Dictionary<string, string?> attrs = new(StringComparer.Ordinal);

            if (inner.Classes.Count > 0)
            {
                attrs["classes"] = string.Join(" ", inner.Classes);
            }

            switch (inner)
            {
                case TextBlock tb when tb.Tag is string mdTags && mdTags.Length > 0:
                    attrs["tags"] = mdTags;
                    break;
                case StackPanel sp when sp.Classes.Contains(AvaloniaMarkdownHelper.DocumentClass) && sp.Tag is string mdBlockTags && mdBlockTags.Length > 0:
                    attrs["tags"] = mdBlockTags;
                    break;
                case Image img when img.Tag is string srcUrl:
                    attrs["src"] = srcUrl;
                    break;
                case PathIcon when string.Equals(componentType, "Icon", StringComparison.Ordinal):
                    attrs["iconKind"] = "svgPath";
                    break;
            }

            return attrs;
        }

        private static string InferComponentType(Control control) =>
            control switch
            {
                TextBlock => "Text",
                TextBox => "TextField",
                CheckBox => "CheckBox",
                Slider => "Slider",
                Button => "Button",
                Image => "Image",
                PathIcon => "Icon",
                Separator => "Divider",
                Border => "Card",
                ScrollViewer => "List",
                TabControl => "Tabs",
                CalendarDatePicker or TimePicker => "DateTimeInput",
                Grid g when Equals(g.Tag, DateTimeTag) => "DateTimeInput",
                StackPanel sp when Equals(sp.Tag, DateTimeEmptyTag) => "DateTimeInput",
                StackPanel sp when sp.Classes.Contains(AvaloniaMarkdownHelper.DocumentClass) => "Text",
                StackPanel sp when sp.Classes.Contains("ChoicePickerBody") || sp.Classes.Contains("ChoiceOptions") => "ChoicePicker",
                WrapPanel => "ChoicePicker",
                ComboBox or AutoCompleteBox or ListBox => "ChoicePicker",
                _ => control.GetType().Name,
            };

        private static string? InferRole(Control control, string componentType) =>
            control switch
            {
                TextBlock tb when IsHeadingClass(tb) => "heading",
                CheckBox => "checkbox",
                Button => "button",
                TextBox => "textbox",
                Slider => "slider",
                Image => "img",
                TabControl => "tablist",
                Separator => "separator",
                _ => string.Equals(componentType, "Icon", StringComparison.Ordinal) ? "img" : null,
            };

        private static bool IsHeadingClass(TextBlock tb) =>
            tb.Classes.Contains("Heading1")
            || tb.Classes.Contains("Heading2")
            || tb.Classes.Contains("Heading3")
            || tb.Classes.Contains("Heading4")
            || tb.Classes.Contains("Heading5");

        private static Control UnwrapInputContainer(Control control)
        {
            if (
                control is StackPanel panel
                && panel.Children.Count > 0
                && !Equals(panel.Tag, DateTimeTag)
                && !Equals(panel.Tag, DateTimeEmptyTag)
                && !panel.Classes.Contains("ChoicePickerBody")
                && !panel.Classes.Contains("ChoiceOptions")
            )
            {
                foreach (Control child in panel.Children)
                {
                    if (child is Border { Tag: ValidationCalloutTag })
                    {
                        continue;
                    }

                    if (child is TextBlock tb && tb.Classes.Contains(FieldLabelClass))
                    {
                        continue;
                    }

                    if (child is Grid header && Equals(header.Tag, SliderHeaderTag))
                    {
                        continue;
                    }

                    if (
                        child is TextBox or CheckBox or Slider or Button or WrapPanel
                            or CalendarDatePicker or TimePicker
                            or ComboBox or AutoCompleteBox or ListBox
                        || (child is Grid g && Equals(g.Tag, DateTimeTag))
                        || (child is StackPanel innerPanel && (
                            Equals(innerPanel.Tag, DateTimeTag)
                            || Equals(innerPanel.Tag, DateTimeEmptyTag)
                            || innerPanel.Classes.Contains("ChoicePickerBody")
                            || innerPanel.Classes.Contains("ChoiceOptions")
                        ))
                    )
                    {
                        return child;
                    }
                }
            }

            return control;
        }

        private static T UnwrapRequired<T>(Control control, string componentId)
            where T : Control
        {
            Control inner = UnwrapInputContainer(control);
            if (inner is T typed)
            {
                return typed;
            }

            throw new InvalidOperationException(
                $"Component '{componentId}' rendered as '{inner.GetType().Name}', expected '{typeof(T).Name}'."
            );
        }

        private static T? FindFirstDescendant<T>(Control root, Func<T, bool>? predicate = null)
            where T : Control
        {
            HashSet<Control> visited = new(ReferenceEqualityComparer.Instance);
            return Search(root);

            T? Search(Control current)
            {
                if (!visited.Add(current))
                {
                    return null;
                }

                if (current is T match && (predicate is null || predicate(match)))
                {
                    return match;
                }

                foreach (Control child in EnumerateChildControls(current, includeInactiveTabsAndClosedPopups: true))
                {
                    T? found = Search(child);
                    if (found is not null)
                    {
                        return found;
                    }
                }

                return null;
            }
        }

        private static RenderedNodeSnapshot? SelectMatchingSnapshot(
            IReadOnlyList<RenderedNodeSnapshot> snapshots,
            string componentId,
            int? templateIndex
        )
        {
            if (templateIndex is { } idx)
            {
                foreach (RenderedNodeSnapshot snapshot in snapshots)
                {
                    if (string.Equals(snapshot.ComponentId, componentId, StringComparison.Ordinal) && snapshot.TemplateIndex == idx)
                    {
                        return snapshot;
                    }
                }

                if (idx == 0)
                {
                    foreach (RenderedNodeSnapshot snapshot in snapshots)
                    {
                        if (string.Equals(snapshot.ComponentId, componentId, StringComparison.Ordinal) && snapshot.TemplateIndex is null)
                        {
                            return snapshot;
                        }
                    }
                }

                return null;
            }

            RenderedNodeSnapshot? firstMatch = null;
            foreach (RenderedNodeSnapshot snapshot in snapshots)
            {
                if (!string.Equals(snapshot.ComponentId, componentId, StringComparison.Ordinal))
                {
                    continue;
                }

                if (snapshot.TemplateIndex is null)
                {
                    return snapshot;
                }

                firstMatch ??= snapshot;
            }

            return firstMatch;
        }
    }
}
