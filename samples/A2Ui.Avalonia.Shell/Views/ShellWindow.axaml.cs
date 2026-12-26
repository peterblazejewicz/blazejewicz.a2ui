using Avalonia.Controls;
using Avalonia.Input;
using Blazejewicz.A2Ui.Avalonia.Controls;
using Blazejewicz.A2Ui.Avalonia.Shell.ViewModels;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Blazejewicz.A2Ui.Avalonia.Shell.Views;

public partial class ShellWindow : Window
{
    private readonly ILogger<ShellWindow> _logger;
    private ShellViewModel? _vm;

    // Parameterless constructor required by Avalonia XAML loader (AVLN3001).
    public ShellWindow()
        : this(NullLogger<ShellWindow>.Instance) { }

    public ShellWindow(ILogger<ShellWindow> logger)
    {
        this._logger = logger;
        this.InitializeComponent();
        this.AddHandler(A2UiSurface.UserActionEvent, this.OnUserActionRoutedAsync);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        this._vm = this.DataContext as ShellViewModel;
    }

    protected override async void OnOpened(EventArgs e)
    {
        base.OnOpened(e);

        if (this.DataContext is ShellViewModel vm)
        {
            try
            {
                await vm.InitializeAsync().ConfigureAwait(true);
            }
            catch (OperationCanceledException)
            {
                // Window closed during initialization
            }
            catch (Exception ex)
            {
                ShellWindowLog.ShellInitializationFailed(this._logger, ex);
            }
        }

        // Wire Enter key on prompt input
        var promptInput = this.FindControl<TextBox>("PromptInput");
        promptInput?.KeyDown += this.OnPromptKeyDown;
    }

    protected override void OnClosed(EventArgs e)
    {
        this.RemoveHandler(A2UiSurface.UserActionEvent, this.OnUserActionRoutedAsync);
        (this._vm as IDisposable)?.Dispose();
        this._vm = null;
        base.OnClosed(e);
    }

    private void OnPromptKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && this._vm?.SendCommand.CanExecute(null) == true)
        {
            this._vm.SendCommand.Execute(null);
            e.Handled = true;
        }
    }

    private async void OnUserActionRoutedAsync(object? sender, UserActionRoutedEventArgs e)
    {
        if (this._vm is null)
        {
            return;
        }

        e.Handled = true;

        try
        {
            await this._vm.HandleUserActionAsync(e.Action).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            ShellWindowLog.UserActionHandlingFailed(this._logger, ex, e.Action.ActionName);
        }
    }
}

internal static partial class ShellWindowLog
{
    [LoggerMessage(EventId = 1, Level = LogLevel.Error, Message = "Failed to initialize shell")]
    public static partial void ShellInitializationFailed(ILogger logger, Exception ex);

    [LoggerMessage(EventId = 2, Level = LogLevel.Error, Message = "Error handling user action {Action}")]
    public static partial void UserActionHandlingFailed(ILogger logger, Exception ex, string action);
}
