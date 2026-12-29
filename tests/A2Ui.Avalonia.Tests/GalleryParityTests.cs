using System.Text.Json;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Blazejewicz.A2Ui.Avalonia.Catalog;
using Blazejewicz.A2Ui.Avalonia.Controls;
using Blazejewicz.A2Ui.Avalonia.Gallery.Models;
using Blazejewicz.A2Ui.Avalonia.Gallery.Services;
using Blazejewicz.A2Ui.Avalonia.Gallery.Themes;
using Blazejewicz.A2Ui.Avalonia.Gallery.ViewModels;
using Blazejewicz.A2Ui.Avalonia.Gallery.Views;
using Blazejewicz.A2Ui.Avalonia.Tests.Integration;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Children;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Core.Validation;
using Blazejewicz.A2Ui.Core.Versioning;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Blazejewicz.A2Ui.Avalonia.Tests;

public sealed class GalleryParityTests
{
    [AvaloniaFact]
    public async Task GalleryViewModel_ResetThenStepOneSequentially_ReloadsInvitationBuilderWithoutErrorsAsync()
    {
        var manager = new SurfaceManager();
        var loader = new GalleryDataLoader(NullLogger<GalleryDataLoader>.Instance);
        using var vm = new GalleryViewModel(manager, loader, NullLogger<GalleryViewModel>.Instance);

        var surfaceHost = new A2UiSurface();
        vm.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(GalleryViewModel.ActiveSurface))
            {
                surfaceHost.Surface = vm.ActiveSurface;
            }
        };

        var window = new Window { Content = surfaceHost };
        window.Show();
        try
        {
            await vm.InitializeAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

            vm.SelectedItem = Assert.Single(
                vm.DemoItems,
                item => item.Filename == "live-invitation-builder.json"
            );

            Assert.Empty(vm.ActionLogs);
            Assert.Equal(3, vm.ProcessedMessageCount);
            Assert.True(vm.HasComponents);
            Assert.False(vm.ShowPlaceholder);

            // Reset session and verify clean slate
            vm.ResetCommand.Execute(null);
            Assert.Equal(0, vm.ProcessedMessageCount);
            Assert.Null(vm.ActiveSurface);
            Assert.False(vm.HasComponents);
            Assert.True(vm.ShowPlaceholder);
            Assert.Empty(manager.GetSurfaces());
            Assert.Empty(vm.ActionLogs);

            // Step 1: createSurface (no inline components yet)
            vm.StepOneCommand.Execute(null);
            Assert.Empty(vm.ActionLogs);
            Assert.Equal(1, vm.ProcessedMessageCount);
            Assert.NotNull(vm.ActiveSurface);
            Assert.Equal("gallery-invitation-builder", vm.ActiveSurface.SurfaceId);
            Assert.False(vm.HasComponents);
            Assert.True(vm.ShowPlaceholder);

            // Step 2: updateComponents -> renders Invitation Builder UI
            vm.StepOneCommand.Execute(null);
            Assert.Empty(vm.ActionLogs);
            Assert.Equal(2, vm.ProcessedMessageCount);
            Assert.True(vm.HasComponents);
            Assert.False(vm.ShowPlaceholder);
            Assert.NotNull(surfaceHost.Content);
            List<TextBlock> step2Texts = GalleryTestHelper.FindAll<TextBlock>((Control)surfaceHost.Content);
            Assert.Contains(step2Texts, tb => GalleryTestHelper.GetText(tb).Contains("Invitation Builder", StringComparison.Ordinal));

            // Step 3: updateDataModel -> populates Summer Gala & Alex Johnson
            vm.StepOneCommand.Execute(null);
            Assert.Empty(vm.ActionLogs);
            Assert.Equal(3, vm.ProcessedMessageCount);
            Assert.True(vm.HasComponents);
            Assert.False(vm.ShowPlaceholder);
            Assert.Contains("Summer Gala", vm.CurrentDataModelJson);
            Assert.Contains("Alex Johnson", vm.CurrentDataModelJson);

            List<TextBlock> step3Texts = GalleryTestHelper.FindAll<TextBlock>((Control)surfaceHost.Content);
            Assert.Contains(step3Texts, tb => tb.Text == "Summer Gala");
            Assert.Contains(step3Texts, tb => tb.Text == "Alex Johnson");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task GalleryViewModel_SwitchingBetweenCardsAndRevisiting_DoesNotLeakSurfacesOrLogErrorsAsync()
    {
        var manager = new SurfaceManager();
        var loader = new GalleryDataLoader(NullLogger<GalleryDataLoader>.Instance);
        using var vm = new GalleryViewModel(manager, loader, NullLogger<GalleryViewModel>.Instance);

        await vm.InitializeAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

        Assert.True(vm.DemoItems.Count >= 2);
        DemoItem card0 = vm.DemoItems[0];
        DemoItem card1 = vm.DemoItems[1];

        Assert.Single(manager.GetSurfaces());
        Assert.Equal(card0.Id, manager.GetSurfaces()[0].SurfaceId);
        Assert.Empty(vm.ActionLogs);

        // Switch Card 0 -> Card 1 -> revisit Card 0
        vm.SelectedItem = card1;
        Assert.Single(manager.GetSurfaces());
        Assert.Equal(card1.Id, manager.GetSurfaces()[0].SurfaceId);
        Assert.Empty(vm.ActionLogs);

        vm.SelectedItem = card0;
        Assert.Single(manager.GetSurfaces());
        Assert.Equal(card0.Id, manager.GetSurfaces()[0].SurfaceId);
        Assert.Empty(vm.ActionLogs);

        // Switch protocol version v1.0 -> v0.9.1 -> v1.0
        vm.SelectedProtocolVersion = "v0.9.1";
        Assert.Single(manager.GetSurfaces());
        Assert.Empty(vm.ActionLogs);

        vm.SelectedProtocolVersion = "v1.0";
        Assert.Single(manager.GetSurfaces());
        Assert.Empty(vm.ActionLogs);

        // Also verify inline components on createSurface immediately clear ShowPlaceholder
        vm.ResetCommand.Execute(null);
        Assert.True(vm.ShowPlaceholder);
        manager.Process(
            $$"""
            {
              "version": "1.0",
              "createSurface": {
                "surfaceId": "inline-components-surface",
                "catalogId": "{{A2UiProtocol.BasicCatalogIdV10}}",
                "components": [
                  { "id": "root", "component": "Text", "text": "Inline Ready" }
                ]
              }
            }
            """
        );
        Assert.True(vm.HasComponents);
        Assert.False(vm.ShowPlaceholder);
    }

    [AvaloniaFact]
    public void A2UiRenderer_RenderRecreatedSurfaceWithSameId_EvictsStaleControlCache()
    {
        using var renderer = new A2UiRenderer(CatalogRegistry.CreateDefault());

        (SurfaceManager manager1, Surface surface1) = CreateSurface("s1");
        surface1.DataModel.SetSnapshot(JsonDocument.Parse("""{"name":"First"}""").RootElement);
        UpdateComponents(manager1, surface1, [
            new TextFieldComponent
            {
                Id = "root",
                Value = DynamicValue.FromPath("/name"),
            },
        ]);

        var firstBox = Assert.IsType<TextBox>(renderer.Render(surface1));
        Assert.Equal("First", firstBox.Text);

        // Recreate a brand-new Surface instance with the same SurfaceId without calling ClearSurface
        (SurfaceManager manager2, Surface surface2) = CreateSurface("s1");
        surface2.DataModel.SetSnapshot(JsonDocument.Parse("""{"name":"Second"}""").RootElement);
        UpdateComponents(manager2, surface2, [
            new TextFieldComponent
            {
                Id = "root",
                Value = DynamicValue.FromPath("/name"),
            },
        ]);

        var secondBox = Assert.IsType<TextBox>(renderer.Render(surface2));
        Assert.NotSame(firstBox, secondBox);
        Assert.Equal("Second", secondBox.Text);

        // Mutating secondBox writes to surface2.DataModel, never surface1.DataModel
        secondBox.Text = "Updated";
        Assert.Equal("Updated", surface2.DataModel.Resolve(DynamicValue.FromPath("/name")));
        Assert.Equal("First", surface1.DataModel.Resolve(DynamicValue.FromPath("/name")));
    }

    [AvaloniaFact]
    public async Task GalleryWindow_SelectingDropdownOnInvitationBuilder_UpdatesLivePreviewWithoutCrashAsync()
    {
        var manager = new SurfaceManager();
        var loader = new GalleryDataLoader(NullLogger<GalleryDataLoader>.Instance);
        using var vm = new GalleryViewModel(manager, loader, NullLogger<GalleryViewModel>.Instance);

        var surfaceHost = new A2UiSurface();
        vm.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(GalleryViewModel.ActiveSurface))
            {
                surfaceHost.Surface = vm.ActiveSurface;
            }
        };
        surfaceHost.DataModelChanged += (_, _) => vm.RefreshDataModelJson();

        var window = new Window { Content = surfaceHost };
        window.Show();
        try
        {
            await vm.InitializeAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

            vm.SelectedItem = Assert.Single(
                vm.DemoItems,
                item => item.Filename == "live-invitation-builder.json"
            );

            Assert.NotNull(surfaceHost.Content);
            WrapPanel chipsPanel = Assert.Single(
                GalleryTestHelper.FindAll<WrapPanel>((Control)surfaceHost.Content)
            );
            ToggleButton[] initialChips = [.. chipsPanel.Children.Cast<ToggleButton>()];
            Assert.Equal(3, initialChips.Length);
            Assert.True(initialChips[1].IsChecked);

            // Select "Grand Ballroom" (index 0) — triggers IsCheckedChanged -> DataModelChanged -> synchronous Refresh()
            initialChips[0].IsChecked = true;

            Assert.Same(
                chipsPanel,
                Assert.Single(GalleryTestHelper.FindAll<WrapPanel>((Control)surfaceHost.Content))
            );
            Assert.Equal(initialChips.Length, chipsPanel.Children.Count);
            for (int i = 0; i < initialChips.Length; i++)
            {
                Assert.Same(initialChips[i], chipsPanel.Children[i]);
            }

            using (JsonDocument doc = JsonDocument.Parse(vm.ActiveSurface!.DataModel.ToJson()))
            {
                JsonElement locationElement = doc.RootElement.GetProperty("event").GetProperty("location");
                Assert.Equal(JsonValueKind.Array, locationElement.ValueKind);
                Assert.Equal("ballroom", locationElement[0].GetString());
            }

            List<TextBlock> textsAfterFirstSelect = GalleryTestHelper.FindAll<TextBlock>((Control)surfaceHost.Content);
            Assert.Contains(textsAfterFirstSelect, tb => tb.Text == "Location: ballroom");

            // Select "Garden Pavillion" (index 2) to verify repeated option changes also preserve controls & update live preview
            initialChips[2].IsChecked = true;
            for (int i = 0; i < initialChips.Length; i++)
            {
                Assert.Same(initialChips[i], chipsPanel.Children[i]);
            }

            List<TextBlock> textsAfterSecondSelect = GalleryTestHelper.FindAll<TextBlock>((Control)surfaceHost.Content);
            Assert.Contains(textsAfterSecondSelect, tb => tb.Text == "Location: garden");

            // Composite DateTimeInput (enableDate + enableTime) must preserve both CalendarDatePicker and TimePicker across refreshes
            Assert.Single(GalleryTestHelper.FindAll<CalendarDatePicker>((Control)surfaceHost.Content));
            Assert.Single(GalleryTestHelper.FindAll<TimePicker>((Control)surfaceHost.Content));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void GalleryWindow_AllChoicePickerVariantsAndTypedInputs_RefreshOnDataModelChangedPreservesControls()
    {
        (SurfaceManager manager, Surface surface) = CreateSurface("typed-inputs");
        UpdateComponents(manager, surface, [
            new ColumnComponent
            {
                Id = "root",
                Children = ChildList.FromIds(["cp_combo", "cp_auto", "cp_list", "cp_chips", "cb_flag", "sl_num"]),
            },
            new ChoicePickerComponent
            {
                Id = "cp_combo",
                Value = DynamicValue.FromPath("/combo"),
                Options =
                [
                    new ChoiceOption { Label = DynamicValue.FromString("Option A"), Value = "a" },
                    new ChoiceOption { Label = DynamicValue.FromString("Option B"), Value = "b" },
                ],
            },
            new ChoicePickerComponent
            {
                Id = "cp_auto",
                Filterable = true,
                Value = DynamicValue.FromPath("/auto"),
                Options =
                [
                    new ChoiceOption { Label = DynamicValue.FromString("Alpha"), Value = "alpha" },
                    new ChoiceOption { Label = DynamicValue.FromString("Beta"), Value = "beta" },
                ],
            },
            new ChoicePickerComponent
            {
                Id = "cp_list",
                Variant = "multipleSelection",
                Value = DynamicValue.FromPath("/list"),
                Options =
                [
                    new ChoiceOption { Label = DynamicValue.FromString("First"), Value = "x" },
                    new ChoiceOption { Label = DynamicValue.FromString("Second"), Value = "y" },
                ],
            },
            new ChoicePickerComponent
            {
                Id = "cp_chips",
                Variant = "multipleSelection",
                DisplayStyle = "chips",
                Value = DynamicValue.FromPath("/chips"),
                Options =
                [
                    new ChoiceOption { Label = DynamicValue.FromString("Tag 1"), Value = "t1" },
                    new ChoiceOption { Label = DynamicValue.FromString("Tag 2"), Value = "t2" },
                ],
            },
            new CheckBoxComponent
            {
                Id = "cb_flag",
                Label = DynamicValue.FromString("Enabled"),
                Value = DynamicValue.FromPath("/enabled"),
            },
            new SliderComponent
            {
                Id = "sl_num",
                Min = DynamicValue.FromNumber(0),
                Max = DynamicValue.FromNumber(100),
                Value = DynamicValue.FromPath("/score"),
            },
        ]);

        var surfaceHost = new A2UiSurface { Surface = surface };

        var window = new Window { Content = surfaceHost };
        window.Show();
        try
        {
            var rootControl = (Control)surfaceHost.Content!;
            StackPanel[] optionStacks = [.. GalleryTestHelper.FindAll<StackPanel>(rootControl).Where(sp => sp.Classes.Contains("ChoiceOptions"))];
            Assert.Equal(3, optionStacks.Length);
            StackPanel radioStack = optionStacks[0];
            StackPanel filterRadioStack = optionStacks[1];
            StackPanel checkStack = optionStacks[2];
            TextBox filterBox = Assert.Single(GalleryTestHelper.FindAll<TextBox>(rootControl), tb => tb.Classes.Contains("choice-filter"));
            WrapPanel chipsPanel = Assert.Single(GalleryTestHelper.FindAll<WrapPanel>(rootControl));
            CheckBox standaloneCheckBox = Assert.Single(
                GalleryTestHelper.FindAll<CheckBox>(rootControl),
                cb => cb.Content as string == "Enabled"
            );
            Slider slider = Assert.Single(GalleryTestHelper.FindAll<Slider>(rootControl));

            var initialRadio = (RadioButton)radioStack.Children[1];
            var initialFilterRadio = (RadioButton)filterRadioStack.Children[0];
            var initialListCheck = (CheckBox)checkStack.Children[0];
            var initialChipButton = (ToggleButton)chipsPanel.Children[1];

            initialRadio.IsChecked = true;
            initialFilterRadio.IsChecked = true;
            initialListCheck.IsChecked = true;
            initialChipButton.IsChecked = true;
            standaloneCheckBox.IsChecked = true;
            slider.Value = 42.5;
            slider.RaiseEvent(new VectorEventArgs { RoutedEvent = Thumb.DragCompletedEvent });

            // All controls and inner items are preserved across synchronous Refresh() calls
            var refreshedRoot = (Control)surfaceHost.Content!;
            StackPanel[] refreshedStacks = [.. GalleryTestHelper.FindAll<StackPanel>(refreshedRoot).Where(sp => sp.Classes.Contains("ChoiceOptions"))];
            Assert.Same(radioStack, refreshedStacks[0]);
            Assert.Same(initialRadio, radioStack.Children[1]);
            Assert.Same(filterRadioStack, refreshedStacks[1]);
            Assert.Same(initialFilterRadio, filterRadioStack.Children[0]);
            Assert.Same(filterBox, Assert.Single(GalleryTestHelper.FindAll<TextBox>(refreshedRoot), tb => tb.Classes.Contains("choice-filter")));
            Assert.Same(checkStack, refreshedStacks[2]);
            Assert.Same(initialListCheck, checkStack.Children[0]);
            Assert.Same(chipsPanel, Assert.Single(GalleryTestHelper.FindAll<WrapPanel>(refreshedRoot)));
            Assert.Same(initialChipButton, chipsPanel.Children[1]);

            using JsonDocument doc = JsonDocument.Parse(surface.DataModel.ToJson());
            JsonElement root = doc.RootElement;
            Assert.Equal("b", root.GetProperty("combo")[0].GetString());
            Assert.Equal("alpha", root.GetProperty("auto")[0].GetString());
            Assert.Equal("x", root.GetProperty("list")[0].GetString());
            Assert.Equal("t2", root.GetProperty("chips")[0].GetString());
            Assert.True(root.GetProperty("enabled").GetBoolean());
            Assert.Equal(42.5, root.GetProperty("score").GetDouble());
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void InputEntries_AddingChecksDynamicallyViaUpdateComponents_WrapsAndDisplaysErrorsAndPreservesCompositeTimePicker()
    {
        (SurfaceManager manager, Surface surface) = CreateSurface("dynamic-checks");
        UpdateComponents(manager, surface, [
            new ColumnComponent
            {
                Id = "root",
                Children = ChildList.FromIds(["tf1", "dt_comp", "dt_date", "cb1", "sl1"]),
            },
            new TextFieldComponent { Id = "tf1", Value = DynamicValue.FromPath("/tf") },
            new DateTimeInputComponent
            {
                Id = "dt_comp",
                EnableDate = true,
                EnableTime = true,
                Value = DynamicValue.FromPath("/dtComp"),
            },
            new DateTimeInputComponent
            {
                Id = "dt_date",
                EnableDate = true,
                EnableTime = false,
                Value = DynamicValue.FromPath("/dtDate"),
            },
            new CheckBoxComponent { Id = "cb1", Label = DynamicValue.FromString("Accept"), Value = DynamicValue.FromPath("/cb") },
            new SliderComponent { Id = "sl1", Min = DynamicValue.FromNumber(0), Max = DynamicValue.FromNumber(10), Value = DynamicValue.FromPath("/sl") },
        ]);

        var surfaceHost = new A2UiSurface { Surface = surface };
        var window = new Window { Content = surfaceHost };
        window.Show();
        try
        {
            static CheckRule[] FailingRule(string msg) =>
                [new CheckRule { Condition = DynamicValue.FromBool(false), Message = msg }];

            UpdateComponents(manager, surface, [
                new TextFieldComponent { Id = "tf1", Value = DynamicValue.FromPath("/tf"), Checks = FailingRule("ERR_TF") },
                new DateTimeInputComponent
                {
                    Id = "dt_comp",
                    EnableDate = true,
                    EnableTime = true,
                    Value = DynamicValue.FromPath("/dtComp"),
                    Checks = FailingRule("ERR_DT_COMP"),
                },
                new DateTimeInputComponent
                {
                    Id = "dt_date",
                    EnableDate = true,
                    EnableTime = false,
                    Value = DynamicValue.FromPath("/dtDate"),
                    Checks = FailingRule("ERR_DT_DATE"),
                },
                new CheckBoxComponent
                {
                    Id = "cb1",
                    Label = DynamicValue.FromString("Accept"),
                    Value = DynamicValue.FromPath("/cb"),
                    Checks = FailingRule("ERR_CB"),
                },
                new SliderComponent
                {
                    Id = "sl1",
                    Min = DynamicValue.FromNumber(0),
                    Max = DynamicValue.FromNumber(10),
                    Value = DynamicValue.FromPath("/sl"),
                    Checks = FailingRule("ERR_SL"),
                },
            ]);

            surfaceHost.Refresh();

            var rootControl = (Control)surfaceHost.Content!;
            List<TextBlock> texts = GalleryTestHelper.FindAll<TextBlock>(rootControl);
            Assert.Contains(texts, tb => tb.Text == "ERR_TF");
            Assert.Contains(texts, tb => tb.Text == "ERR_DT_COMP");
            Assert.Contains(texts, tb => tb.Text == "ERR_DT_DATE");
            Assert.Contains(texts, tb => tb.Text == "ERR_CB");
            Assert.Contains(texts, tb => tb.Text == "ERR_SL");
            Assert.Equal(2, GalleryTestHelper.FindAll<CalendarDatePicker>(rootControl).Count);
            Assert.Single(GalleryTestHelper.FindAll<TimePicker>(rootControl));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task GalleryWindow_SwitchingProtocolVersionDropdownWhileItemSelected_DoesNotThrowAsync()
    {
        var manager = new SurfaceManager();
        var loader = new GalleryDataLoader(NullLogger<GalleryDataLoader>.Instance);
        using var vm = new GalleryViewModel(manager, loader, NullLogger<GalleryViewModel>.Instance);

        var versionCombo = new ComboBox
        {
            [!ItemsControl.ItemsSourceProperty] = new Binding(nameof(GalleryViewModel.AvailableProtocolVersions)),
            [!SelectingItemsControl.SelectedItemProperty] = new Binding(
                nameof(GalleryViewModel.SelectedProtocolVersion)
            )
            {
                Mode = BindingMode.TwoWay,
            },
        };
        var demoListBox = new ListBox
        {
            [!ItemsControl.ItemsSourceProperty] = new Binding(nameof(GalleryViewModel.DemoItems)),
            [!SelectingItemsControl.SelectedItemProperty] = new Binding(nameof(GalleryViewModel.SelectedItem))
            {
                Mode = BindingMode.TwoWay,
            },
        };

        var panel = new StackPanel { DataContext = vm, Children = { versionCombo, demoListBox } };
        var window = new Window { Content = panel };
        window.Show();
        try
        {
            await vm.InitializeAsync().ConfigureAwait(true);
            Assert.NotEmpty(vm.DemoItems);
            Assert.NotNull(demoListBox.SelectedItem);

            // Switch protocol version via ComboBox selection while ListBox has an active selection
            versionCombo.SelectedIndex = 1; // "v0.9.1"
            Assert.Equal("v0.9.1", vm.SelectedProtocolVersion);
            Assert.NotEmpty(vm.DemoItems);
            Assert.NotNull(vm.SelectedItem);
            Assert.Empty(vm.ActionLogs);

            versionCombo.SelectedIndex = 0; // "v1.0"
            Assert.Equal("v1.0", vm.SelectedProtocolVersion);
            Assert.NotEmpty(vm.DemoItems);
            Assert.NotNull(vm.SelectedItem);
            Assert.Empty(vm.ActionLogs);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task GalleryWindow_ProductCardAddToCart_LogsEmptyObjectContextAndSendDataModelAsync()
    {
        var manager = new SurfaceManager();
        var loader = new GalleryDataLoader(NullLogger<GalleryDataLoader>.Instance);
        using var vm = new GalleryViewModel(manager, loader, NullLogger<GalleryViewModel>.Instance);

        var surfaceHost = new A2UiSurface();
        vm.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(GalleryViewModel.ActiveSurface))
            {
                surfaceHost.Surface = vm.ActiveSurface;
            }
        };
        surfaceHost.UserAction += (_, e) => vm.LogAction(e);

        var window = new Window { Content = surfaceHost };
        window.Show();
        try
        {
            await vm.InitializeAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

            vm.SelectedItem = Assert.Single(
                vm.DemoItems,
                item => item.Filename == "product-card.json"
            );

            Assert.NotNull(vm.ActiveSurface);
            Assert.True(vm.ActiveSurface.SendDataModel);
            Assert.NotNull(surfaceHost.Content);

            Button addToCartButton = Assert.Single(GalleryTestHelper.FindAll<Button>((Control)surfaceHost.Content));
            GalleryTestHelper.ClickButton(addToCartButton);

            string logEntry = Assert.Single(vm.ActionLogs);
            int newlineIndex = logEntry.IndexOf('\n', StringComparison.Ordinal);
            Assert.True(newlineIndex > 0);
            string jsonPart = logEntry[(newlineIndex + 1)..];

            using JsonDocument doc = JsonDocument.Parse(jsonPart);
            JsonElement root = doc.RootElement;
            Assert.Equal("1.0", root.GetProperty("version").GetString());
            JsonElement actionEl = root.GetProperty("action");
            Assert.Equal("addToCart", actionEl.GetProperty("name").GetString());
            Assert.Equal("gallery-product-card", actionEl.GetProperty("surfaceId").GetString());
            Assert.Equal("add_cart_btn", actionEl.GetProperty("sourceComponentId").GetString());

            JsonElement contextEl = actionEl.GetProperty("context");
            Assert.Equal(JsonValueKind.Object, contextEl.ValueKind);
            Assert.Empty(contextEl.EnumerateObject());

            JsonElement dmEl = root.GetProperty("a2uiRendererDataModel");
            Assert.Equal(JsonValueKind.Object, dmEl.ValueKind);
            Assert.Equal("1.0", dmEl.GetProperty("version").GetString());
            JsonElement surfaceDm = dmEl.GetProperty("surfaces").GetProperty("gallery-product-card");
            Assert.Equal("Wireless Headphones Pro", surfaceDm.GetProperty("name").GetString());
            Assert.Equal(199.99, surfaceDm.GetProperty("price").GetDouble());
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task GalleryViewModel_LightDarkToggle_StartsLightAndSwitchesShellAndSurfaceBrushesAsync()
    {
        var manager = new SurfaceManager();
        var loader = new GalleryDataLoader(NullLogger<GalleryDataLoader>.Instance);
        using var vm = new GalleryViewModel(manager, loader, NullLogger<GalleryViewModel>.Instance);

        Assert.False(vm.IsDarkTheme);
        Assert.Equal("Dark mode", vm.ThemeToggleLabel);
        Assert.Equal(ThemeVariant.Light, vm.ActiveThemeVariant);

        List<string> changedProperties = [];
        vm.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is not null)
            {
                changedProperties.Add(args.PropertyName);
            }
        };

        var shellPanel = new Border();
        var shellText = new TextBlock { Text = "Header" };
        var shellSurface = new Border();
        var selectedItem = new Border();
        using var surfaceHost = new A2UiSurface();
        vm.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(GalleryViewModel.ActiveSurface))
            {
                surfaceHost.Surface = vm.ActiveSurface;
            }
        };

        var window = new Window
        {
            RequestedThemeVariant = vm.ActiveThemeVariant,
            Content = new StackPanel { Children = { shellPanel, shellText, shellSurface, selectedItem, surfaceHost } },
        };
        window.Resources.MergedDictionaries.Add(new GalleryThemeResources());
        shellPanel.Bind(Border.BackgroundProperty, window.GetResourceObservable("GalleryBackground"));
        shellText.Bind(TextBlock.ForegroundProperty, window.GetResourceObservable("GalleryText"));
        shellSurface.Bind(Border.BackgroundProperty, window.GetResourceObservable("GallerySurface"));
        selectedItem.Bind(Border.BackgroundProperty, window.GetResourceObservable("GallerySelectedItemBackground"));

        window.Show();
        try
        {
            await vm.InitializeAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
            (SurfaceManager cardManager, Surface cardSurface) = CreateSurface("theme-toggle-card");
            UpdateComponents(
                cardManager,
                cardSurface,
                [
                    new CardComponent { Id = "root", Child = "lbl" },
                    new TextComponent { Id = "lbl", Text = DynamicValue.FromString("Theme probe") },
                ]
            );
            surfaceHost.Surface = cardSurface;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Border surfaceCard = Assert.Single(GalleryTestHelper.FindAll<Border>((Control)surfaceHost.Content!), b => b.Classes.Contains("Card"));
            Color lightSurfaceCardBg = Assert.IsType<SolidColorBrush>(surfaceCard.Background).Color;
            Color lightSurfaceCardBorder = Assert.IsType<SolidColorBrush>(surfaceCard.BorderBrush).Color;
            Assert.Equal(Color.Parse("#FFFFFF"), lightSurfaceCardBg);
            Assert.Equal(Color.Parse("#E0E0E0"), lightSurfaceCardBorder);

            Color lightBg = Assert.IsType<SolidColorBrush>(shellPanel.Background).Color;
            Color lightText = Assert.IsType<SolidColorBrush>(shellText.Foreground).Color;
            Color lightSurface = Assert.IsType<SolidColorBrush>(shellSurface.Background).Color;
            Color lightSelected = Assert.IsType<SolidColorBrush>(selectedItem.Background).Color;

            // Toggle Light -> Dark.
            changedProperties.Clear();
            vm.ToggleThemeCommand.Execute(null);
            Assert.True(vm.IsDarkTheme);
            Assert.Equal("Light mode", vm.ThemeToggleLabel);
            Assert.Equal(ThemeVariant.Dark, vm.ActiveThemeVariant);
            Assert.Contains(nameof(GalleryViewModel.ThemeToggleLabel), changedProperties);
            Assert.Contains(nameof(GalleryViewModel.ActiveThemeVariant), changedProperties);

            window.RequestedThemeVariant = vm.ActiveThemeVariant;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.Equal(Color.Parse("#292929"), Assert.IsType<SolidColorBrush>(surfaceCard.Background).Color);
            Assert.Equal(Color.Parse("#474747"), Assert.IsType<SolidColorBrush>(surfaceCard.BorderBrush).Color);

            Color darkBg = Assert.IsType<SolidColorBrush>(shellPanel.Background).Color;
            Color darkText = Assert.IsType<SolidColorBrush>(shellText.Foreground).Color;
            Color darkSurface = Assert.IsType<SolidColorBrush>(shellSurface.Background).Color;
            Color darkSelected = Assert.IsType<SolidColorBrush>(selectedItem.Background).Color;

            Assert.NotEqual(lightBg, darkBg);
            Assert.NotEqual(lightText, darkText);
            Assert.NotEqual(lightSurface, darkSurface);
            Assert.NotEqual(lightSelected, darkSelected);

            // Toggle Dark -> Light restores initial shell and A2UiSurface palettes.
            vm.ToggleThemeCommand.Execute(null);
            Assert.False(vm.IsDarkTheme);
            Assert.Equal("Dark mode", vm.ThemeToggleLabel);
            window.RequestedThemeVariant = vm.ActiveThemeVariant;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.Equal(lightSurfaceCardBg, Assert.IsType<SolidColorBrush>(surfaceCard.Background).Color);
            Assert.Equal(lightSurfaceCardBorder, Assert.IsType<SolidColorBrush>(surfaceCard.BorderBrush).Color);
            Assert.Equal(lightBg, Assert.IsType<SolidColorBrush>(shellPanel.Background).Color);
            Assert.Equal(lightText, Assert.IsType<SolidColorBrush>(shellText.Foreground).Color);
            Assert.Equal(lightSurface, Assert.IsType<SolidColorBrush>(shellSurface.Background).Color);
            Assert.Equal(lightSelected, Assert.IsType<SolidColorBrush>(selectedItem.Background).Color);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task GalleryViewModel_All79GoldenExamples_RenderWithoutErrorsInLightAndDarkModesAsync()
    {
        var manager = new SurfaceManager();
        var loader = new GalleryDataLoader(NullLogger<GalleryDataLoader>.Instance);
        using var vm = new GalleryViewModel(manager, loader, NullLogger<GalleryViewModel>.Instance);

        using var surfaceHost = new A2UiSurface();
        vm.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(GalleryViewModel.ActiveSurface))
            {
                surfaceHost.Surface = vm.ActiveSurface;
            }
        };

        var window = new Window
        {
            Width = 1024,
            Height = 800,
            RequestedThemeVariant = vm.ActiveThemeVariant,
            Content = surfaceHost,
        };
        window.Resources.MergedDictionaries.Add(new GalleryThemeResources());

        window.Show();
        try
        {
            await vm.InitializeAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

            int goldenCount = 0;
            int renderedLightSurfaces = 0;
            int renderedDarkSurfaces = 0;
            foreach (string version in vm.AvailableProtocolVersions)
            {
                vm.SelectedProtocolVersion = version;
                List<DemoItem> goldenItems =
                [
                    .. vm.DemoItems.Where(item =>
                        !item.Filename.StartsWith("00_", StringComparison.OrdinalIgnoreCase)
                        && !item.Filename.StartsWith("scaffold-", StringComparison.OrdinalIgnoreCase)
                    ),
                ];

                foreach (DemoItem item in goldenItems)
                {
                    vm.SelectedItem = item;
                    if (vm.IsDarkTheme)
                    {
                        vm.ToggleThemeCommand.Execute(null);
                    }

                    window.RequestedThemeVariant = vm.ActiveThemeVariant;
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();

                    Assert.Equal(ThemeVariant.Light, window.RequestedThemeVariant);
                    Assert.True(
                        vm.ActionLogs.Count == 0,
                        $"Unexpected ActionLogs in Light mode for {version}/{item.Filename}: {string.Join(" | ", vm.ActionLogs)}"
                    );
                    if (vm.ActiveSurface is not null && vm.HasComponents)
                    {
                        Assert.NotNull(surfaceHost.Content);
                        renderedLightSurfaces++;
                    }

                    vm.ToggleThemeCommand.Execute(null);
                    window.RequestedThemeVariant = vm.ActiveThemeVariant;
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();

                    Assert.Equal(ThemeVariant.Dark, window.RequestedThemeVariant);
                    Assert.True(
                        vm.ActionLogs.Count == 0,
                        $"Unexpected ActionLogs in Dark mode for {version}/{item.Filename}: {string.Join(" | ", vm.ActionLogs)}"
                    );
                    if (vm.ActiveSurface is not null && vm.HasComponents)
                    {
                        Assert.NotNull(surfaceHost.Content);
                        renderedDarkSurfaces++;
                    }

                    vm.ToggleThemeCommand.Execute(null);
                    goldenCount++;
                }
            }

            Assert.Equal(79, goldenCount);
            Assert.True(renderedLightSurfaces > 0);
            Assert.Equal(renderedLightSurfaces, renderedDarkSurfaces);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void GalleryWindow_LightDarkToggle_SyncsRequestedThemeVariantAndUnwiresOnDataContextChange()
    {
        var manager = new SurfaceManager();
        var loader = new GalleryDataLoader(NullLogger<GalleryDataLoader>.Instance);
        using var vm = new GalleryViewModel(manager, loader, NullLogger<GalleryViewModel>.Instance);

        var window = new GalleryWindow();
        window.Resources.MergedDictionaries.Add(new GalleryThemeResources());

        // Show before assigning DataContext so OnOpened does not start async file loading concurrently.
        window.Show();
        try
        {
            window.DataContext = vm;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Button toggleButton = Assert.Single(
                GalleryTestHelper.FindAll<Button>(window),
                b => string.Equals(
                    AutomationProperties.GetName(b),
                    "Toggle light or dark theme",
                    StringComparison.Ordinal
                )
            );
            Assert.Equal(ThemeVariant.Light, window.RequestedThemeVariant);
            Assert.Equal("Dark mode", toggleButton.Content);
            Assert.Equal(Color.Parse("#F5F5F5"), Assert.IsType<SolidColorBrush>(window.Background).Color);

            vm.ToggleThemeCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.Equal(ThemeVariant.Dark, window.RequestedThemeVariant);
            Assert.Equal("Light mode", toggleButton.Content);
            Assert.Equal(Color.Parse("#0F172A"), Assert.IsType<SolidColorBrush>(window.Background).Color);

            Assert.Same(vm.ToggleThemeCommand, toggleButton.Command);
            Assert.True(toggleButton.Focus());
            window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.False(vm.IsDarkTheme);
            Assert.Equal("Dark mode", toggleButton.Content);
            Assert.Equal(ThemeVariant.Light, window.RequestedThemeVariant);
            Assert.Equal(Color.Parse("#F5F5F5"), Assert.IsType<SolidColorBrush>(window.Background).Color);

            window.DataContext = null;
            vm.ToggleThemeCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();

            Assert.True(vm.IsDarkTheme);
            Assert.Equal(ThemeVariant.Light, window.RequestedThemeVariant);
        }
        finally
        {
            window.DataContext = null;
            window.Close();
        }
    }

    private static (SurfaceManager Manager, Surface Surface) CreateSurface(string surfaceId)
    {
        var manager = new SurfaceManager(options: new SurfaceManagerOptions { ErrorHandlingMode = A2UiErrorHandlingMode.Lenient });
        manager.Process(new A2UiOperation.CreateSurface
        {
            SurfaceId = surfaceId,
            CatalogId = A2UiProtocol.BasicCatalogIdV10,
            Version = A2UiProtocolVersion.V10,
        });
        return (manager, manager.GetSurface(surfaceId)!);
    }

    private static void UpdateComponents(SurfaceManager manager, Surface surface, A2UiComponent[] components)
    {
        manager.Process(new A2UiOperation.UpdateComponents
        {
            SurfaceId = surface.SurfaceId,
            Components = components,
            Version = surface.Version,
        });
    }
}
