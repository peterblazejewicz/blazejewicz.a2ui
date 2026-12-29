using System.Text.Json;
using System.Windows.Input;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Blazejewicz.A2Ui.Avalonia.Catalog;
using Blazejewicz.A2Ui.Avalonia.Catalog.Entries;
using Blazejewicz.A2Ui.Avalonia.Controls;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Children;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Core.Rpc;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Core.Versioning;
using Blazejewicz.A2Ui.TestHelpers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;
using IUrlLauncher = Blazejewicz.A2Ui.Core.Rendering.IUrlLauncher;

namespace Blazejewicz.A2Ui.Avalonia.Tests.Controls;

public sealed class A2UiSurfaceTests
{
    private static (SurfaceManager Manager, Surface Surface) CreateV10Surface(string surfaceId)
    {
        var manager = new SurfaceManager(
            options: new SurfaceManagerOptions { ErrorHandlingMode = A2UiErrorHandlingMode.Lenient }
        );
        manager.Process(
            new A2UiOperation.CreateSurface
            {
                SurfaceId = surfaceId,
                CatalogId = A2UiProtocol.BasicCatalogIdV10,
                Version = A2UiProtocolVersion.V10,
            }
        );
        return (manager, manager.GetSurface(surfaceId)!);
    }

    [AvaloniaFact]
    public void HostServices_InheritedFromParentBorder_ResolvesCatalogFunctionsLoggerAndUrlLauncher()
    {
        using var loggerProvider = new TestLoggerProvider();
        using ILoggerFactory loggerFactory = loggerProvider.CreateFactory();
        var urlLauncher = new RecordingUrlLauncher();
        CatalogRegistry customCatalog = new CatalogRegistryBuilder(loggerFactory.CreateLogger<CatalogRegistry>())
            .Register(new ColumnCatalogEntry())
            .Register(new ButtonCatalogEntry())
            .Register("Text", (component, _, context) => new TextBlock { Text = $"[DI] {context.Resolve(component.Text)}" })
            .Build();
        IFunctionRegistry customFunctions = new StubFunctionRegistry(
            FunctionRegistry.CreateDefault(loggerFactory),
            "diValue",
            "resolved-via-di"
        );

        var services = new ServiceCollection();
        services.AddSingleton(customCatalog);
        services.AddSingleton(customFunctions);
        services.AddSingleton(loggerFactory);
        services.AddSingleton<IUrlLauncher>(urlLauncher);
        using ServiceProvider serviceProvider = services.BuildServiceProvider();

        var manager = new SurfaceManager(
            options: new SurfaceManagerOptions { ErrorHandlingMode = A2UiErrorHandlingMode.Lenient }
        );
        manager.Process(
            new A2UiOperation.CreateSurface
            {
                SurfaceId = "di_surface",
                CatalogId = A2UiProtocol.BasicCatalogIdV091,
                Version = A2UiProtocolVersion.V091,
            }
        );
        Surface surface = manager.GetSurface("di_surface")!;
        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = surface.SurfaceId,
                Components =
                [
                    new ColumnComponent
                    {
                        Id = "root",
                        Children = ChildList.FromIds(["txt", "btn"]),
                    },
                    new TextComponent
                    {
                        Id = "txt",
                        Text = DynamicValue.FromFunctionCall(new FunctionCallValue { Call = "diValue" }),
                    },
                    new ButtonComponent
                    {
                        Id = "btn",
                        Text = DynamicValue.FromString("Open"),
                        Action = new ComponentAction
                        {
                            FunctionCall = new FunctionCallValue
                            {
                                Call = "openUrl",
                                Args = new Dictionary<string, JsonElement>
                                {
                                    ["url"] = JsonSerializer.SerializeToElement("https://example.com"),
                                },
                            },
                        },
                    },
                ],
            }
        );

        using var rpcHandler = new RpcHandler();
        using var host = new A2UiSurface
        {
            RpcHandler = rpcHandler,
            Surface = surface,
        };
        var border = new Border { Child = host };
        A2UiSurface.SetHostServices(border, serviceProvider);
        var window = new Window { Content = border };
        window.Show();
        try
        {
            Assert.Same(rpcHandler, host.RpcHandler);

            StackPanel column = Assert.IsType<StackPanel>(host.Content);
            TextBlock textBlock = Assert.IsType<TextBlock>(column.Children[0]);
            Assert.Equal("[DI] resolved-via-di", textBlock.Text);
            Assert.Contains(
                loggerProvider.Entries,
                entry => entry.CategoryName == typeof(A2UiRenderer).FullName && entry.EventId.Id == 11
            );

            Button button = Assert.IsType<Button>(column.Children[1]);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(["https://example.com/"], urlLauncher.LaunchedUrls);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void HostServices_InheritedFromWindow_ResolvesOptionsAndSkipsRebuildForSameProvider()
    {
        var services = new ServiceCollection();
        services.Configure<A2UiAvaloniaOptions>(options =>
        {
            options.AllowedMediaSchemes.Clear();
            options.AllowedMediaSchemes.Add("https");
        });
        using ServiceProvider serviceProvider = services.BuildServiceProvider();

        (SurfaceManager manager, Surface surface) = CreateV10Surface("options_surface");
        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = surface.SurfaceId,
                Components =
                [
                    new VideoComponent
                    {
                        Id = "root",
                        Url = DynamicValue.FromString("http://example.com/movie.mp4"),
                    },
                ],
            }
        );

        using var host = new A2UiSurface { Surface = surface };
        var window = new Window { Content = host };
        A2UiSurface.SetHostServices(window, serviceProvider);
        window.Show();
        try
        {
            Border initialCard = Assert.IsType<Border>(host.Content);
            StackPanel content = Assert.IsType<StackPanel>(initialCard.Child);
            TextBlock initialBlock = content.Children.OfType<TextBlock>().Single();
            Assert.Equal("[Video: blocked unsafe url]", initialBlock.Text);

            // Re-attaching under the same provider must not rebuild the renderer or replace content.
            window.Content = null;
            window.Content = host;
            Assert.Same(initialCard, host.Content);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Surface_Changed_AutomaticallyRerendersWithoutCallingRefresh()
    {
        (SurfaceManager manager, Surface surface) = CreateV10Surface("auto_refresh");
        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = surface.SurfaceId,
                Components =
                [
                    new TextComponent
                    {
                        Id = "root",
                        Text = DynamicValue.FromString("Initial"),
                    },
                ],
            }
        );

        using var host = new A2UiSurface { Surface = surface };
        Assert.Equal("Initial", Assert.IsType<TextBlock>(host.Content).Text);

        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = surface.SurfaceId,
                Components =
                [
                    new TextComponent
                    {
                        Id = "root",
                        Text = DynamicValue.FromString("Updated"),
                    },
                ],
            }
        );

        Assert.Equal("Updated", Assert.IsType<TextBlock>(host.Content).Text);
    }

    [AvaloniaFact]
    public void DetachAndReattach_UnsubscribesAndResubscribesSurfaceChanged()
    {
        (SurfaceManager manager, Surface surface) = CreateV10Surface("detach_surface");
        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = surface.SurfaceId,
                Components =
                [
                    new TextComponent
                    {
                        Id = "root",
                        Text = DynamicValue.FromString("Initial"),
                    },
                ],
            }
        );

        using var host = new A2UiSurface { Surface = surface };
        var window = new Window { Content = host };
        window.Show();
        try
        {
            window.Content = null;
            manager.Process(
                new A2UiOperation.UpdateComponents
                {
                    SurfaceId = surface.SurfaceId,
                    Components =
                    [
                        new TextComponent
                        {
                            Id = "root",
                            Text = DynamicValue.FromString("WhileDetached"),
                        },
                    ],
                }
            );
            Assert.Equal("Initial", Assert.IsType<TextBlock>(host.Content).Text);

            window.Content = host;
            manager.Process(
                new A2UiOperation.UpdateComponents
                {
                    SurfaceId = surface.SurfaceId,
                    Components =
                    [
                        new TextComponent
                        {
                            Id = "root",
                            Text = DynamicValue.FromString("AfterReattach"),
                        },
                    ],
                }
            );
            Assert.Equal("AfterReattach", Assert.IsType<TextBlock>(host.Content).Text);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void UserActionCommand_ExecutesWhenCanExecuteTrue_AndSkipsWhenFalse()
    {
        (SurfaceManager manager, Surface surface) = CreateV10Surface("cmd_surface");
        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = surface.SurfaceId,
                Components =
                [
                    new ButtonComponent
                    {
                        Id = "submit_btn",
                        Text = DynamicValue.FromString("Submit"),
                        Action = new ComponentAction
                        {
                            Event = new ActionEvent { Name = "submit" },
                        },
                    },
                ],
            }
        );

        var allowingCommand = new RecordingCommand(canExecute: true);
        var blockingCommand = new RecordingCommand(canExecute: false);
        var sequence = new List<string>();

        using var host = new A2UiSurface
        {
            Surface = surface,
            UserActionCommand = allowingCommand,
        };
        host.UserAction += (_, e) => sequence.Add($"event:{e.ActionName}");
        allowingCommand.OnExecuted = e => sequence.Add($"command:{e.ActionName}");
        host.AddHandler(A2UiSurface.UserActionEvent, OnSurfaceUserAction);

        void OnSurfaceUserAction(object? sender, UserActionRoutedEventArgs e)
        {
            sequence.Add($"routed:{e.Action.ActionName}");
        }

        Button button = Assert.IsType<Button>(host.Content);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        UserActionEventArgs executed = Assert.Single(allowingCommand.ExecutedActions);
        Assert.Equal("cmd_surface", executed.SurfaceId);
        Assert.Equal("submit_btn", executed.ComponentId);
        Assert.Equal("submit", executed.ActionName);
        Assert.Equal(["event:submit", "command:submit", "routed:submit"], sequence);

        host.UserActionCommand = blockingCommand;
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        Assert.Equal(1, blockingCommand.CanExecuteCallCount);
        Assert.Empty(blockingCommand.ExecutedActions);
    }

    [AvaloniaFact]
    public void UserActionEvent_BubblesToAncestorBorder()
    {
        (SurfaceManager manager, Surface surface) = CreateV10Surface("bubble_surface");
        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = surface.SurfaceId,
                Components =
                [
                    new ButtonComponent
                    {
                        Id = "action_btn",
                        Text = DynamicValue.FromString("Click"),
                        Action = new ComponentAction
                        {
                            Event = new ActionEvent { Name = "bubble_test" },
                        },
                    },
                ],
            }
        );

        var received = new List<UserActionRoutedEventArgs>();
        using var host = new A2UiSurface { Surface = surface };
        var border = new Border { Child = host };
        border.AddHandler(A2UiSurface.UserActionEvent, OnBorderUserAction);

        void OnBorderUserAction(object? sender, UserActionRoutedEventArgs e)
        {
            received.Add(e);
        }

        var window = new Window { Content = border };
        window.Show();
        try
        {
            Button button = Assert.IsType<Button>(host.Content);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            UserActionRoutedEventArgs args = Assert.Single(received);
            Assert.Same(host, args.Source);
            Assert.Equal("bubble_surface", args.Action.SurfaceId);
            Assert.Equal("action_btn", args.Action.ComponentId);
            Assert.Equal("bubble_test", args.Action.ActionName);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Dispose_UnsubscribesSurfaceChanged_AndIsIdempotent()
    {
        (SurfaceManager manager, Surface surface) = CreateV10Surface("dispose_surface");
        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = surface.SurfaceId,
                Components =
                [
                    new TextComponent
                    {
                        Id = "root",
                        Text = DynamicValue.FromString("Before"),
                    },
                ],
            }
        );

        var host = new A2UiSurface { Surface = surface };
        Assert.Equal("Before", Assert.IsType<TextBlock>(host.Content).Text);

        host.Dispose();
        host.Dispose();

        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = surface.SurfaceId,
                Components =
                [
                    new TextComponent
                    {
                        Id = "root",
                        Text = DynamicValue.FromString("After"),
                    },
                ],
            }
        );

        Assert.Equal("Before", Assert.IsType<TextBlock>(host.Content).Text);
    }

    [AvaloniaFact]
    public void TwoWayBinding_AutoRefreshesDerivedTextWithoutManualRefresh()
    {
        (SurfaceManager manager, Surface surface) = CreateV10Surface("two_way_auto_refresh");
        surface.DataModel.SetSnapshot(JsonDocument.Parse("""{"name":"Alice"}""").RootElement);
        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = surface.SurfaceId,
                Components =
                [
                    new ColumnComponent
                    {
                        Id = "root",
                        Children = ChildList.FromIds(["tf", "txt"]),
                    },
                    new TextFieldComponent
                    {
                        Id = "tf",
                        Value = DynamicValue.FromPath("/name"),
                    },
                    new TextComponent
                    {
                        Id = "txt",
                        Text = DynamicValue.FromPath("/name"),
                    },
                ],
            }
        );

        using var host = new A2UiSurface { Surface = surface };
        var window = new Window { Content = host };
        window.Show();
        try
        {
            StackPanel column = Assert.IsType<StackPanel>(host.Content);
            TextBox textBox = Assert.IsType<TextBox>(column.Children[0]);
            TextBlock textBlock = Assert.IsType<TextBlock>(column.Children[1]);

            Assert.Equal("Alice", textBox.Text);
            Assert.Equal("Alice", textBlock.Text);

            textBox.Text = "Bob";

            Assert.Equal("Bob", textBlock.Text);
            Assert.Equal("Bob", surface.DataModel.Resolve(DynamicValue.FromPath("/name")));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void NonMutatingUiInteractions_FocusAndKeyPresses_DoNotTriggerSpuriousRefreshes()
    {
        var countingTextField = new CountingCatalogEntry(new TextFieldCatalogEntry());
        var countingText = new CountingCatalogEntry(new TextCatalogEntry());
        CatalogRegistry customCatalog = new CatalogRegistryBuilder()
            .Register(new ColumnCatalogEntry())
            .Register(new ButtonCatalogEntry())
            .Register(countingTextField)
            .Register(countingText)
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton(customCatalog);
        using ServiceProvider serviceProvider = services.BuildServiceProvider();

        (SurfaceManager manager, Surface surface) = CreateV10Surface("non_mutating_ui");
        surface.DataModel.SetSnapshot(JsonDocument.Parse("""{"name":"Alice"}""").RootElement);
        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = surface.SurfaceId,
                Components =
                [
                    new ColumnComponent
                    {
                        Id = "root",
                        Children = ChildList.FromIds(["tf", "txt", "btn"]),
                    },
                    new TextFieldComponent
                    {
                        Id = "tf",
                        Value = DynamicValue.FromPath("/name"),
                    },
                    new TextComponent
                    {
                        Id = "txt",
                        Text = DynamicValue.FromPath("/name"),
                    },
                    new ButtonComponent
                    {
                        Id = "btn",
                        Text = DynamicValue.FromString("Other"),
                    },
                ],
            }
        );

        using var host = new A2UiSurface { Surface = surface };
        var window = new Window();
        A2UiSurface.SetHostServices(window, serviceProvider);
        window.Content = host;
        window.Show();
        try
        {
            StackPanel column = Assert.IsType<StackPanel>(host.Content);
            TextBox textBox = Assert.IsType<TextBox>(column.Children[0]);
            Button button = Assert.IsType<Button>(column.Children[2]);

            int initialTextFieldRenders = countingTextField.RenderCount;
            int initialTextRenders = countingText.RenderCount;
            Assert.True(initialTextFieldRenders > 0);
            Assert.True(initialTextRenders > 0);

            textBox.Focus();
            Assert.Same(textBox, window.FocusManager?.GetFocusedElement());

            button.Focus();
            Assert.Same(button, window.FocusManager?.GetFocusedElement());

            textBox.Focus();
            Assert.Same(textBox, window.FocusManager?.GetFocusedElement());

            textBox.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Left });
            textBox.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.Left });
            textBox.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.LeftShift });
            textBox.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.LeftShift });

            Assert.Equal(initialTextFieldRenders, countingTextField.RenderCount);
            Assert.Equal(initialTextRenders, countingText.RenderCount);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ReentrantRefresh_DuringRenderAndDataModelChanged_CoalescesWithoutInfiniteCycle()
    {
        A2UiSurface? host = null;
        bool triggerRefreshDuringRender = true;
        var countingText = new CountingCatalogEntry(
            new TextCatalogEntry(),
            () =>
            {
                if (triggerRefreshDuringRender)
                {
                    triggerRefreshDuringRender = false;
                    host?.Refresh();
                }
            }
        );
        CatalogRegistry customCatalog = new CatalogRegistryBuilder()
            .Register(new ColumnCatalogEntry())
            .Register(new TextFieldCatalogEntry())
            .Register(countingText)
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton(customCatalog);
        using ServiceProvider serviceProvider = services.BuildServiceProvider();

        (SurfaceManager manager, Surface surface) = CreateV10Surface("reentrant_refresh");
        surface.DataModel.SetSnapshot(JsonDocument.Parse("""{"name":"Initial"}""").RootElement);
        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = surface.SurfaceId,
                Components =
                [
                    new ColumnComponent
                    {
                        Id = "root",
                        Children = ChildList.FromIds(["tf", "txt"]),
                    },
                    new TextFieldComponent
                    {
                        Id = "tf",
                        Value = DynamicValue.FromPath("/name"),
                    },
                    new TextComponent
                    {
                        Id = "txt",
                        Text = DynamicValue.FromPath("/name"),
                    },
                ],
            }
        );

        using var surfaceHost = new A2UiSurface { Surface = surface };
        host = surfaceHost;
        var window = new Window();
        A2UiSurface.SetHostServices(window, serviceProvider);
        window.Content = surfaceHost;
        window.Show();
        try
        {
            // Initial render triggered one re-entrant Refresh() inside RenderAndRestoreFocus, coalesced to 2 passes.
            Assert.Equal(2, countingText.RenderCount);

            StackPanel column = Assert.IsType<StackPanel>(surfaceHost.Content);
            TextBox textBox = Assert.IsType<TextBox>(column.Children[0]);
            TextBlock textBlock = Assert.IsType<TextBlock>(column.Children[1]);

            textBox.Focus();
            Assert.Same(textBox, window.FocusManager?.GetFocusedElement());

            triggerRefreshDuringRender = true;
            surfaceHost.DataModelChanged += (_, _) => surfaceHost.Refresh();

            textBox.Text = "Updated";

            Assert.Equal("Updated", textBlock.Text);
            Assert.Equal("Updated", surface.DataModel.Resolve(DynamicValue.FromPath("/name")));
            Assert.Equal(5, countingText.RenderCount);
            Assert.Same(textBox, window.FocusManager?.GetFocusedElement());
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void HostServices_ResolvesOptionalRpcHandler_AndPreservesExplicitRpcHandler()
    {
        using var diRpcHandler = new RpcHandler();
        using var explicitRpcHandler = new RpcHandler();

        var services = new ServiceCollection();
        services.AddSingleton(diRpcHandler);
        using ServiceProvider serviceProvider = services.BuildServiceProvider();

        (_, Surface surface) = CreateV10Surface("rpc_di_surface");

        using var hostFromDi = new A2UiSurface { Surface = surface };
        Assert.Null(hostFromDi.RpcHandler);
        var window1 = new Window();
        A2UiSurface.SetHostServices(window1, serviceProvider);
        window1.Content = hostFromDi;
        window1.Show();
        try
        {
            Assert.Same(diRpcHandler, hostFromDi.RpcHandler);
        }
        finally
        {
            window1.Close();
        }

        using var hostExplicit = new A2UiSurface
        {
            RpcHandler = explicitRpcHandler,
            Surface = surface,
        };
        var window2 = new Window();
        A2UiSurface.SetHostServices(window2, serviceProvider);
        window2.Content = hostExplicit;
        window2.Show();
        try
        {
            Assert.Same(explicitRpcHandler, hostExplicit.RpcHandler);
            Assert.NotSame(diRpcHandler, hostExplicit.RpcHandler);
        }
        finally
        {
            window2.Close();
        }
    }

    private sealed class CountingCatalogEntry(ICatalogEntry inner, Action? onRender = null) : ICatalogEntry
    {
        public int RenderCount { get; private set; }

        public string ComponentType => inner.ComponentType;

        public Control Create(A2UiComponent component, DataModel dataModel, IRenderContext context)
        {
            this.RenderCount++;
            onRender?.Invoke();
            return inner.Create(component, dataModel, context);
        }

        public bool Update(Control existing, A2UiComponent component, DataModel dataModel, IRenderContext context)
        {
            this.RenderCount++;
            onRender?.Invoke();
            return inner.Update(existing, component, dataModel, context);
        }
    }

    private sealed class RecordingUrlLauncher : IUrlLauncher
    {
        public List<string> LaunchedUrls { get; } = [];

        public ValueTask OpenAsync(Uri url, bool hasUserActivation, CancellationToken cancellationToken = default)
        {
            this.LaunchedUrls.Add(url.AbsoluteUri);
            return ValueTask.CompletedTask;
        }
    }

    private sealed class StubFunctionRegistry(
        IFunctionRegistry inner,
        string customFunctionName,
        string customResult
    ) : IFunctionRegistry
    {
        public bool IsRegistered(string functionName) =>
            functionName == customFunctionName || inner.IsRegistered(functionName);

        public string? Evaluate(string functionName, IReadOnlyDictionary<string, string?> resolvedArgs) =>
            this.Evaluate(functionName, resolvedArgs, context: null);

        public string? Evaluate(
            string functionName,
            IReadOnlyDictionary<string, string?> resolvedArgs,
            FunctionEvaluationContext? context
        ) =>
            functionName == customFunctionName
                ? customResult
                : inner.Evaluate(functionName, resolvedArgs, context);
    }

    private sealed class RecordingCommand(bool canExecute) : ICommand
    {
        public int CanExecuteCallCount { get; private set; }

        public List<UserActionEventArgs> ExecutedActions { get; } = [];

        public Action<UserActionEventArgs>? OnExecuted { get; set; }

        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        public bool CanExecute(object? parameter)
        {
            this.CanExecuteCallCount++;
            return canExecute;
        }

        public void Execute(object? parameter)
        {
            if (parameter is UserActionEventArgs action)
            {
                this.ExecutedActions.Add(action);
                this.OnExecuted?.Invoke(action);
            }
        }
    }
}
