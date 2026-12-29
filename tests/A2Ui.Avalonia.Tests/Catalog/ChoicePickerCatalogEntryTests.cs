using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Blazejewicz.A2Ui.Avalonia.Catalog.Entries;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Surfaces;
using Xunit;

namespace Blazejewicz.A2Ui.Avalonia.Tests.Catalog;

public sealed class ChoicePickerCatalogEntryTests
{
    private static (DataModel dm, MockRenderContext ctx) Setup()
    {
        var dm = new DataModel();
        return (dm, new MockRenderContext(dm));
    }

    [AvaloniaTheory]
    [InlineData("mutuallyExclusive", "checkbox", false)]
    [InlineData("mutuallyExclusive", "checkbox", true)]
    [InlineData("multipleSelection", "checkbox", false)]
    [InlineData("multipleSelection", "checkbox", true)]
    [InlineData("mutuallyExclusive", "chips", false)]
    [InlineData("mutuallyExclusive", "chips", true)]
    [InlineData("multipleSelection", "chips", false)]
    [InlineData("multipleSelection", "chips", true)]
    public void Create_OrthogonalEightModeMatrix_RendersExpectedControlsWithoutComboAutoCompleteOrListBox(
        string variant,
        string displayStyle,
        bool filterable
    )
    {
        var (dm, ctx) = Setup();
        var entry = new ChoicePickerCatalogEntry();
        var component = new ChoicePickerComponent
        {
            Id = $"cp_{variant}_{displayStyle}_{filterable}",
            Label = DynamicValue.FromString("Color"),
            Variant = variant,
            DisplayStyle = displayStyle,
            Filterable = filterable,
            Options =
            [
                new ChoiceOption { Label = DynamicValue.FromString("Red"), Value = "red" },
                new ChoiceOption { Label = DynamicValue.FromString("Blue"), Value = "blue" },
            ],
        };

        var wrapper = Assert.IsType<StackPanel>(entry.Create(component, dm, ctx));
        var label = Assert.IsType<TextBlock>(wrapper.Children[0]);
        Assert.Equal("Color", label.Text);
        Assert.Contains("FieldLabel", label.Classes);

        Control body = wrapper.Children[1];
        Panel optionsHost;
        if (filterable)
        {
            var bodyStack = Assert.IsType<StackPanel>(body);
            Assert.Contains("ChoicePickerBody", bodyStack.Classes);
            var filterBox = Assert.IsType<TextBox>(bodyStack.Children[0]);
            Assert.Contains("choice-filter", filterBox.Classes);
            Assert.Equal("Filter options...", filterBox.PlaceholderText);
            optionsHost = Assert.IsAssignableFrom<Panel>(bodyStack.Children[1]);
        }
        else
        {
            optionsHost = Assert.IsAssignableFrom<Panel>(body);
        }

        if (displayStyle == "chips")
        {
            var wrap = Assert.IsType<WrapPanel>(optionsHost);
            Assert.Equal(Orientation.Horizontal, wrap.Orientation);
            Assert.Equal(2, wrap.Children.Count);
            Assert.All(wrap.Children, child =>
            {
                var chip = Assert.IsType<ToggleButton>(child);
                Assert.Contains("chip", chip.Classes);
            });
        }
        else if (variant == "multipleSelection")
        {
            var stack = Assert.IsType<StackPanel>(optionsHost);
            Assert.Equal(2, stack.Children.Count);
            Assert.All(stack.Children, child => Assert.IsType<CheckBox>(child));
        }
        else
        {
            var stack = Assert.IsType<StackPanel>(optionsHost);
            Assert.Equal(2, stack.Children.Count);
            RadioButton[] radios = [.. stack.Children.Cast<RadioButton>()];
            Assert.NotNull(radios[0].GroupName);
            Assert.Equal(radios[0].GroupName, radios[1].GroupName);
        }
    }

    [AvaloniaFact]
    public void Create_MutuallyExclusive_PreSelectsCurrentValueAndWritesBack()
    {
        var dm = new DataModel();
        var ctx = new DataModelCapturingRenderContext(dm);
        var entry = new ChoicePickerCatalogEntry();
        var component = new ChoicePickerComponent
        {
            Id = "cp2",
            Options =
            [
                new ChoiceOption { Label = DynamicValue.FromString("Red"), Value = "red" },
                new ChoiceOption { Label = DynamicValue.FromString("Blue"), Value = "blue" },
                new ChoiceOption { Label = DynamicValue.FromString("Green"), Value = "green" },
            ],
            Value = DynamicValue.FromPath("/color"),
        };
        dm.Apply("/color", JsonSerializer.SerializeToElement(new[] { "blue" }));

        var stack = Assert.IsType<StackPanel>(entry.Create(component, dm, ctx));
        RadioButton[] radios = [.. stack.Children.Cast<RadioButton>()];
        Assert.False(radios[0].IsChecked);
        Assert.True(radios[1].IsChecked);
        Assert.False(radios[2].IsChecked);
        Assert.Empty(ctx.FiredActions);

        radios[2].IsChecked = true;
        Assert.Equal("[\"green\"]", dm.ResolveJsonElement(DynamicValue.FromPath("/color"))!.Value.GetRawText());
    }

    [AvaloniaFact]
    public void Create_Filterable_FiltersByLabelOrValueCaseInsensitivelyAndPreservesHiddenSelection()
    {
        var dm = new DataModel();
        dm.Apply("/selected", JsonSerializer.SerializeToElement(new[] { "red" }));
        var ctx = new DataModelCapturingRenderContext(dm);
        var entry = new ChoicePickerCatalogEntry();
        var component = new ChoicePickerComponent
        {
            Id = "cp_filter",
            Variant = "multipleSelection",
            Filterable = true,
            Value = DynamicValue.FromPath("/selected"),
            Options =
            [
                new ChoiceOption { Label = DynamicValue.FromString("Crimson"), Value = "red" },
                new ChoiceOption { Label = DynamicValue.FromString("Azure"), Value = "blue" },
                new ChoiceOption { Label = DynamicValue.FromString("Emerald"), Value = "green" },
            ],
        };

        var body = Assert.IsType<StackPanel>(entry.Create(component, dm, ctx));
        var filterBox = Assert.IsType<TextBox>(body.Children[0]);
        var optionsHost = Assert.IsType<StackPanel>(body.Children[1]);

        filterBox.Text = "AZU";
        Assert.Single(optionsHost.Children);
        var azure = Assert.IsType<CheckBox>(optionsHost.Children[0]);
        Assert.Equal("Azure", azure.Content);

        // Selecting Azure while Crimson is filtered out preserves both in the data model.
        azure.IsChecked = true;
        Assert.Equal("[\"red\",\"blue\"]", dm.ResolveJsonElement(DynamicValue.FromPath("/selected"))!.Value.GetRawText());

        // Filtering also matches raw option values.
        filterBox.Text = "green";
        Assert.Single(optionsHost.Children);
        Assert.Equal("Emerald", Assert.IsType<CheckBox>(optionsHost.Children[0]).Content);
    }

    [AvaloniaFact]
    public void Create_MutuallyExclusive_Chips_EnforcesSingleSelection()
    {
        var dm = new DataModel();
        var ctx = new DataModelCapturingRenderContext(dm);
        var entry = new ChoicePickerCatalogEntry();
        var component = new ChoicePickerComponent
        {
            Id = "cp_single_chip",
            Variant = "mutuallyExclusive",
            DisplayStyle = "chips",
            Value = DynamicValue.FromPath("/chip"),
            Options =
            [
                new ChoiceOption { Label = DynamicValue.FromString("One"), Value = "one" },
                new ChoiceOption { Label = DynamicValue.FromString("Two"), Value = "two" },
            ],
        };

        var panel = Assert.IsType<WrapPanel>(entry.Create(component, dm, ctx));
        var one = Assert.IsType<ToggleButton>(panel.Children[0]);
        var two = Assert.IsType<ToggleButton>(panel.Children[1]);

        one.IsChecked = true;
        Assert.Equal("[\"one\"]", dm.ResolveJsonElement(DynamicValue.FromPath("/chip"))!.Value.GetRawText());

        two.IsChecked = true;
        Assert.False(one.IsChecked);
        Assert.True(two.IsChecked);
        Assert.Equal("[\"two\"]", dm.ResolveJsonElement(DynamicValue.FromPath("/chip"))!.Value.GetRawText());

        two.IsChecked = false;
        Assert.Equal("[]", dm.ResolveJsonElement(DynamicValue.FromPath("/chip"))!.Value.GetRawText());
    }

    [AvaloniaFact]
    public void Create_MultipleSelection_PreSelected_DoesNotFirePhantomValueChanged()
    {
        var dm = new DataModel();
        dm.Apply(
            new UpdateDataModel
            {
                SurfaceId = "test",
                Path = "/selected",
                Value = JsonSerializer.SerializeToElement(new[] { "red", "blue" }),
            }
        );
        var ctx = new MockRenderContext(dm);
        var entry = new ChoicePickerCatalogEntry();
        var component = new ChoicePickerComponent
        {
            Id = "cp_phantom",
            Variant = "multipleSelection",
            Value = DynamicValue.FromPath("/selected"),
            Options =
            [
                new ChoiceOption { Label = DynamicValue.FromString("Red"), Value = "red" },
                new ChoiceOption { Label = DynamicValue.FromString("Blue"), Value = "blue" },
                new ChoiceOption { Label = DynamicValue.FromString("Green"), Value = "green" },
            ],
        };

        var stack = Assert.IsType<StackPanel>(entry.Create(component, dm, ctx));
        Assert.Equal(2, stack.Children.OfType<CheckBox>().Count(cb => cb.IsChecked == true));
        Assert.Empty(ctx.FiredActions);
    }

    [AvaloniaFact]
    public void Update_OptionsUnchanged_PreservesItemsAndUpdatesSelectionSilently()
    {
        var (dm, ctx) = Setup();
        var entry = new ChoicePickerCatalogEntry();
        ChoiceOption[] options =
        [
            new ChoiceOption { Label = DynamicValue.FromString("Red"), Value = "red" },
            new ChoiceOption { Label = DynamicValue.FromString("Blue"), Value = "blue" },
        ];

        // Radio stack
        var radioComp = new ChoicePickerComponent
        {
            Id = "cp_radio",
            Value = DynamicValue.FromPath("/color"),
            Options = options,
        };
        var radioStack = Assert.IsType<StackPanel>(entry.Create(radioComp, dm, ctx));
        Control firstRadio = radioStack.Children[0];
        dm.Apply("/color", JsonSerializer.SerializeToElement(new[] { "blue" }));
        Assert.True(entry.Update(radioStack, radioComp, dm, ctx));
        Assert.Same(firstRadio, radioStack.Children[0]);
        Assert.True(((RadioButton)radioStack.Children[1]).IsChecked);
        Assert.Empty(ctx.FiredActions);

        // Checkbox stack
        var checkComp = new ChoicePickerComponent
        {
            Id = "cp_check",
            Variant = "multipleSelection",
            Value = DynamicValue.FromPath("/multi"),
            Options = options,
        };
        var checkStack = Assert.IsType<StackPanel>(entry.Create(checkComp, dm, ctx));
        Control firstCheck = checkStack.Children[0];
        dm.Apply("/multi", JsonSerializer.SerializeToElement(new[] { "red", "blue" }));
        Assert.True(entry.Update(checkStack, checkComp, dm, ctx));
        Assert.Same(firstCheck, checkStack.Children[0]);
        Assert.All(checkStack.Children.OfType<CheckBox>(), cb => Assert.True(cb.IsChecked));
        Assert.Empty(ctx.FiredActions);

        // Chips panel
        var chipsComp = new ChoicePickerComponent
        {
            Id = "cp_chips",
            Variant = "multipleSelection",
            DisplayStyle = "chips",
            Value = DynamicValue.FromPath("/multi"),
            Options = options,
        };
        var chipsPanel = Assert.IsType<WrapPanel>(entry.Create(chipsComp, dm, ctx));
        Control firstChip = chipsPanel.Children[0];
        dm.Apply("/multi", JsonSerializer.SerializeToElement(new[] { "blue" }));
        Assert.True(entry.Update(chipsPanel, chipsComp, dm, ctx));
        Assert.Same(firstChip, chipsPanel.Children[0]);
        Assert.False(((ToggleButton)chipsPanel.Children[0]).IsChecked);
        Assert.True(((ToggleButton)chipsPanel.Children[1]).IsChecked);
        Assert.Empty(ctx.FiredActions);
    }

    [AvaloniaFact]
    public void Update_WhenOptionsChangeOrVariantChanges_RebuildsItemsOrReturnsFalse()
    {
        var (dm, ctx) = Setup();
        var entry = new ChoicePickerCatalogEntry();
        var initialComp = new ChoicePickerComponent
        {
            Id = "cp_mut",
            Options =
            [
                new ChoiceOption { Label = DynamicValue.FromString("Red"), Value = "red" },
            ],
        };

        var stack = Assert.IsType<StackPanel>(entry.Create(initialComp, dm, ctx));
        Assert.Single(stack.Children);

        var updatedComp = new ChoicePickerComponent
        {
            Id = "cp_mut",
            Options =
            [
                new ChoiceOption { Label = DynamicValue.FromString("Red"), Value = "red" },
                new ChoiceOption { Label = DynamicValue.FromString("Green"), Value = "green" },
            ],
        };
        Assert.True(entry.Update(stack, updatedComp, dm, ctx));
        Assert.Equal(2, stack.Children.Count);

        var multiComp = new ChoicePickerComponent
        {
            Id = "cp_mut",
            Variant = "multipleSelection",
            Options = updatedComp.Options,
        };
        Assert.False(entry.Update(stack, multiComp, dm, ctx));
    }
}
