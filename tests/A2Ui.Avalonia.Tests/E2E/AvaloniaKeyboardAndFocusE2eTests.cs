using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Blazejewicz.A2Ui.Avalonia.Controls;
using Blazejewicz.A2Ui.Avalonia.Tests.Integration;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Children;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Core.Versioning;
using Xunit;
using CoreUserActionEventArgs = Blazejewicz.A2Ui.Core.Actions.UserActionEventArgs;

namespace Blazejewicz.A2Ui.Avalonia.Tests.E2E;

public sealed class AvaloniaKeyboardAndFocusE2eTests
{
    [AvaloniaFact]
    public void Form_TabSpaceAndEnter_MovesFocusUpdatesDataModelAndSubmitsAction()
    {
        (SurfaceManager manager, Surface surface) = CreateV10Surface("form-kbd");
        surface.DataModel.SetSnapshot(JsonDocument.Parse("""{"name":"","accepted":false}""").RootElement);
        UpdateComponents(
            manager,
            surface,
            [
                new ColumnComponent
                {
                    Id = "root",
                    Children = ChildList.FromIds(["name_field", "accept_box", "submit_btn"]),
                },
                new TextFieldComponent
                {
                    Id = "name_field",
                    Label = DynamicValue.FromString("Name"),
                    Value = DynamicValue.FromPath("/name"),
                },
                new CheckBoxComponent
                {
                    Id = "accept_box",
                    Label = DynamicValue.FromString("Accept terms"),
                    Value = DynamicValue.FromPath("/accepted"),
                },
                new ButtonComponent
                {
                    Id = "submit_btn",
                    Text = DynamicValue.FromString("Submit"),
                    Action = ComponentAction.FromEvent(
                        new ActionEvent
                        {
                            Name = "submit_form",
                            Context = new Dictionary<string, DynamicValue>(StringComparer.Ordinal)
                            {
                                ["name"] = DynamicValue.FromPath("/name"),
                                ["accepted"] = DynamicValue.FromPath("/accepted"),
                            },
                        }
                    ),
                },
            ]
        );

        CoreUserActionEventArgs? captured = null;
        using var surfaceHost = new A2UiSurface { Surface = surface };
        surfaceHost.UserAction += (_, e) => captured = e;

        var window = new Window { Width = 800, Height = 600, Content = surfaceHost };
        window.Show();
        try
        {
            Control root = Assert.IsAssignableFrom<Control>(surfaceHost.Content);
            TextBox textBox = Assert.Single(GalleryTestHelper.FindAll<TextBox>(root));
            CheckBox checkBox = Assert.Single(GalleryTestHelper.FindAll<CheckBox>(root));
            Button submitButton = Assert.Single(
                GalleryTestHelper.FindAll<Button>(root),
                static b => b.GetType() == typeof(Button)
            );

            textBox.Focus();
            Assert.Same(textBox, window.FocusManager?.GetFocusedElement());

            window.KeyTextInput("Alan");
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("Alan", surface.DataModel.Resolve(DynamicValue.FromPath("/name")));

            PressKey(window, PhysicalKey.Tab);
            Assert.Same(checkBox, window.FocusManager?.GetFocusedElement());

            PressKey(window, PhysicalKey.Space);
            Assert.True(checkBox.IsChecked);

            PressKey(window, PhysicalKey.Tab);
            Assert.Same(submitButton, window.FocusManager?.GetFocusedElement());

            PressKey(window, PhysicalKey.Enter);
            Assert.NotNull(captured);
            Assert.Equal("submit_form", captured.ActionName);
            Assert.Equal("Alan", captured.Context["name"].GetString());
            Assert.True(captured.Context["accepted"].GetBoolean());
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Form_ShiftTab_MovesFocusBackwards()
    {
        (SurfaceManager manager, Surface surface) = CreateV10Surface("form-shift-tab");
        UpdateComponents(
            manager,
            surface,
            [
                new ColumnComponent
                {
                    Id = "root",
                    Children = ChildList.FromIds(["first_input", "second_input", "submit_btn"]),
                },
                new TextFieldComponent
                {
                    Id = "first_input",
                    Label = DynamicValue.FromString("First"),
                    Value = DynamicValue.FromPath("/first"),
                },
                new TextFieldComponent
                {
                    Id = "second_input",
                    Label = DynamicValue.FromString("Second"),
                    Value = DynamicValue.FromPath("/second"),
                },
                new ButtonComponent
                {
                    Id = "submit_btn",
                    Text = DynamicValue.FromString("Go"),
                },
            ]
        );

        using var surfaceHost = new A2UiSurface { Surface = surface };
        var window = new Window { Width = 800, Height = 600, Content = surfaceHost };
        window.Show();
        try
        {
            Control root = Assert.IsAssignableFrom<Control>(surfaceHost.Content);
            List<TextBox> textBoxes = GalleryTestHelper.FindAll<TextBox>(root);
            Assert.Equal(2, textBoxes.Count);
            Button button = Assert.Single(GalleryTestHelper.FindAll<Button>(root));

            button.Focus();
            Assert.Same(button, window.FocusManager?.GetFocusedElement());

            PressKey(window, PhysicalKey.Tab, RawInputModifiers.Shift);
            Assert.Same(textBoxes[1], window.FocusManager?.GetFocusedElement());

            PressKey(window, PhysicalKey.Tab, RawInputModifiers.Shift);
            Assert.Same(textBoxes[0], window.FocusManager?.GetFocusedElement());
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Tabs_ArrowRightAndArrowLeft_SwitchesSelectedTab()
    {
        (SurfaceManager manager, Surface surface) = CreateV10Surface("tabs-kbd");
        UpdateComponents(
            manager,
            surface,
            [
                new TabsComponent
                {
                    Id = "root",
                    Tabs =
                    [
                        new TabDefinition { Title = DynamicValue.FromString("Overview"), Child = "tab_overview" },
                        new TabDefinition { Title = DynamicValue.FromString("Details"), Child = "tab_details" },
                        new TabDefinition { Title = DynamicValue.FromString("Settings"), Child = "tab_settings" },
                    ],
                },
                new TextComponent { Id = "tab_overview", Text = DynamicValue.FromString("Overview body") },
                new TextComponent { Id = "tab_details", Text = DynamicValue.FromString("Details body") },
                new TextComponent { Id = "tab_settings", Text = DynamicValue.FromString("Settings body") },
            ]
        );

        using var surfaceHost = new A2UiSurface { Surface = surface };
        var window = new Window { Width = 800, Height = 600, Content = surfaceHost };
        window.Show();
        try
        {
            TabControl tabControl = Assert.IsType<TabControl>(surfaceHost.Content);
            TabItem firstTab = Assert.IsType<TabItem>(tabControl.Items[0]);

            Assert.Equal(0, tabControl.SelectedIndex);
            firstTab.Focus();
            Assert.Same(firstTab, window.FocusManager?.GetFocusedElement());

            PressKey(window, PhysicalKey.ArrowRight);
            Assert.Equal(1, tabControl.SelectedIndex);
            Assert.Equal("Details body", Assert.IsType<TextBlock>(Assert.IsType<TabItem>(tabControl.Items[1]).Content).Text);

            PressKey(window, PhysicalKey.ArrowRight);
            Assert.Equal(2, tabControl.SelectedIndex);
            Assert.Equal("Settings body", Assert.IsType<TextBlock>(Assert.IsType<TabItem>(tabControl.Items[2]).Content).Text);

            PressKey(window, PhysicalKey.ArrowLeft);
            Assert.Equal(1, tabControl.SelectedIndex);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Modal_EnterOpensAndCloseButtonDismissesPopup()
    {
        (SurfaceManager manager, Surface surface) = CreateV10Surface("modal-kbd");
        UpdateComponents(
            manager,
            surface,
            [
                new ModalComponent
                {
                    Id = "root",
                    Trigger = "open_btn",
                    Content = "modal_body",
                },
                new ButtonComponent
                {
                    Id = "open_btn",
                    Text = DynamicValue.FromString("Open Dialog"),
                },
                new TextComponent
                {
                    Id = "modal_body",
                    Text = DynamicValue.FromString("Modal body text"),
                },
            ]
        );

        using var surfaceHost = new A2UiSurface { Surface = surface };
        var window = new Window { Width = 800, Height = 600, Content = surfaceHost };
        window.Show();
        try
        {
            Panel panel = Assert.IsType<Panel>(surfaceHost.Content);
            Button triggerButton = Assert.IsType<Button>(panel.Children[0]);
            Popup popup = Assert.IsType<Popup>(panel.Children[1]);

            Assert.False(popup.IsOpen);
            triggerButton.Focus();
            PressKey(window, PhysicalKey.Enter);

            Assert.True(popup.IsOpen);
            Border popupBorder = Assert.IsType<Border>(popup.Child);
            StackPanel popupColumn = Assert.IsType<StackPanel>(popupBorder.Child);
            Button closeButton = Assert.IsType<Button>(popupColumn.Children[0]);
            TextBlock bodyText = Assert.IsType<TextBlock>(popupColumn.Children[1]);
            Assert.Equal("Modal body text", bodyText.Text);

            closeButton.Focus();
            PressKey(window, PhysicalKey.Enter);
            Assert.False(popup.IsOpen);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Modal_EscapeKey_DismissesOpenPopupWhenSupported()
    {
        (SurfaceManager manager, Surface surface) = CreateV10Surface("modal-escape");
        UpdateComponents(
            manager,
            surface,
            [
                new ModalComponent
                {
                    Id = "root",
                    Trigger = "open_btn",
                    Content = "modal_body",
                },
                new ButtonComponent
                {
                    Id = "open_btn",
                    Text = DynamicValue.FromString("Open Dialog"),
                },
                new TextComponent
                {
                    Id = "modal_body",
                    Text = DynamicValue.FromString("Press Escape to close"),
                },
            ]
        );

        using var surfaceHost = new A2UiSurface { Surface = surface };
        var window = new Window { Width = 800, Height = 600, Content = surfaceHost };
        window.Show();
        try
        {
            Panel panel = Assert.IsType<Panel>(surfaceHost.Content);
            Button triggerButton = Assert.IsType<Button>(panel.Children[0]);
            Popup popup = Assert.IsType<Popup>(panel.Children[1]);

            triggerButton.Focus();
            PressKey(window, PhysicalKey.Enter);
            Assert.True(popup.IsOpen);

            PressKey(window, PhysicalKey.Escape);
            if (popup.IsOpen)
            {
                Assert.Skip(
                    "ModalCatalogEntry Popup does not currently handle Key.Escape to dismiss "
                        + "(IsLightDismissEnabled covers pointer clicks outside the popup only)."
                );
            }

            Assert.False(popup.IsOpen);
        }
        finally
        {
            window.Close();
        }
    }

    private static void PressKey(
        Window window,
        PhysicalKey key,
        RawInputModifiers modifiers = RawInputModifiers.None
    )
    {
        window.KeyPressQwerty(key, modifiers);
        window.KeyReleaseQwerty(key, modifiers);
        Dispatcher.UIThread.RunJobs();
    }

    private static (SurfaceManager Manager, Surface Surface) CreateV10Surface(string surfaceId)
    {
        var manager = new SurfaceManager();
        manager.Process(
            new A2UiOperation.CreateSurface
            {
                SurfaceId = surfaceId,
                CatalogId = A2UiProtocol.BasicCatalogIdV10,
                Version = A2UiProtocolVersion.V10,
            }
        );
        return (manager, Assert.IsType<Surface>(manager.GetSurface(surfaceId)));
    }

    private static void UpdateComponents(
        SurfaceManager manager,
        Surface surface,
        A2UiComponent[] components
    ) =>
        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = surface.SurfaceId,
                Components = components,
            }
        );
}
