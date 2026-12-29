using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Blazejewicz.A2Ui.Avalonia.Catalog;
using Blazejewicz.A2Ui.Avalonia.Catalog.Entries;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Surfaces;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Blazejewicz.A2Ui.Avalonia.Tests.Catalog;

public sealed class TextFieldCatalogEntryTests
{
    [AvaloniaFact]
    public void TextFieldCatalogEntry_Create_WithPathBinding_WritesBackToDataModel()
    {
        var entry = new TextFieldCatalogEntry();
        var dm = new DataModel();
        var ctx = new DataModelCapturingRenderContext(dm);

        var component = new TextFieldComponent
        {
            Id = "tf1",
            Label = DynamicValue.FromString("Username"),
            Value = DynamicValue.FromPath("/username"),
        };

        var control = entry.Create(component, dm, ctx);
        var wrapper = Assert.IsType<StackPanel>(control);
        var label = Assert.IsType<TextBlock>(wrapper.Children[0]);
        Assert.Equal("Username", label.Text);
        Assert.Contains("FieldLabel", label.Classes);
        var tb = Assert.IsType<TextBox>(wrapper.Children[1]);

        // Simulate typing -- TextChanged fires automatically
        tb.Text = "peter";

        // Data model should now have the value at /username
        Assert.Equal("peter", dm.Resolve(DynamicValue.FromPath("/username")));
        Assert.Equal("Username", label.Text);
    }

    [AvaloniaFact]
    public void TextFieldCatalogEntry_Create_WithoutPath_DoesNotWriteToDataModel()
    {
        var entry = new TextFieldCatalogEntry();
        var dm = new DataModel();
        var ctx = new DataModelCapturingRenderContext(dm);

        var component = new TextFieldComponent
        {
            Id = "tf2",
            Label = DynamicValue.FromString("Name"),
            Value = DynamicValue.FromString("initial"),
        };

        var control = entry.Create(component, dm, ctx);
        var wrapper = Assert.IsType<StackPanel>(control);
        var tb = Assert.IsType<TextBox>(wrapper.Children[1]);
        tb.Text = "changed";

        // No path binding -> data model should be empty
        Assert.Equal("{}", dm.ToJson());
    }

    [AvaloniaFact]
    public void TextFieldCatalogEntry_Create_ObscuredVariant_SetsPasswordChar()
    {
        var entry = new TextFieldCatalogEntry();
        var dm = new DataModel();
        var ctx = new DataModelCapturingRenderContext(dm);

        var component = new TextFieldComponent
        {
            Id = "pw1",
            Label = DynamicValue.FromString("Password"),
            Variant = "obscured",
        };

        var control = entry.Create(component, dm, ctx);
        var wrapper = Assert.IsType<StackPanel>(control);
        var tb = Assert.IsType<TextBox>(wrapper.Children[1]);
        Assert.NotEqual('\0', tb.PasswordChar);
    }

    [AvaloniaFact]
    public void TextFieldCatalogEntry_Create_UpdatesDataModelWithoutFiringUserAction()
    {
        var entry = new TextFieldCatalogEntry();
        var dm = new DataModel();
        var ctx = new DataModelCapturingRenderContext(dm);

        var component = new TextFieldComponent
        {
            Id = "tf3",
            Label = DynamicValue.FromString("Email"),
            Value = DynamicValue.FromPath("/email"),
        };

        var control = entry.Create(component, dm, ctx);
        var wrapper = Assert.IsType<StackPanel>(control);
        var tb = Assert.IsType<TextBox>(wrapper.Children[1]);
        tb.Text = "test@example.com";

        Assert.Equal("test@example.com", dm.Resolve(DynamicValue.FromPath("/email")));
        Assert.Empty(ctx.FiredActions);
    }

    [AvaloniaFact]
    public void TextFieldCatalogEntry_Update_WhenNotFocused_UpdatesText()
    {
        var entry = new TextFieldCatalogEntry();
        var dm = new DataModel();
        var ctx = new DataModelCapturingRenderContext(dm);

        var comp1 = new TextFieldComponent { Id = "tf4", Value = DynamicValue.FromString("before") };
        var comp2 = new TextFieldComponent { Id = "tf4", Value = DynamicValue.FromString("after") };

        var control = entry.Create(comp1, dm, ctx);
        var tb = (TextBox)control;

        bool updated = entry.Update(control, comp2, dm, ctx);

        Assert.True(updated);
        Assert.Equal("after", tb.Text);
    }

    [AvaloniaFact]
    public void TextFieldCatalogEntry_Update_DoesNotFireValueChanged()
    {
        var entry = new TextFieldCatalogEntry();
        var dm = new DataModel();
        var ctx = new DataModelCapturingRenderContext(dm);

        var comp = new TextFieldComponent { Id = "tf5", Value = DynamicValue.FromPath("/name") };

        var control = entry.Create(comp, dm, ctx);
        ctx.FiredActions.Clear(); // clear any events from Create

        // Programmatic update via Update() should NOT fire valueChanged
        var comp2 = new TextFieldComponent { Id = "tf5", Value = DynamicValue.FromString("server-value") };
        entry.Update(control, comp2, dm, ctx);

        Assert.Empty(ctx.FiredActions);
    }

    [AvaloniaFact]
    public void TextFieldCatalogEntry_Placeholder_NeverFallsBackToLabel()
    {
        var entry = new TextFieldCatalogEntry();
        var dm = new DataModel();
        var ctx = new DataModelCapturingRenderContext(dm);

        var comp1 = new TextFieldComponent
        {
            Id = "tf_label_only",
            Label = DynamicValue.FromString("Username Label"),
            Placeholder = null,
        };

        var wrapper1 = Assert.IsType<StackPanel>(entry.Create(comp1, dm, ctx));
        Assert.Equal("Username Label", Assert.IsType<TextBlock>(wrapper1.Children[0]).Text);
        var tb1 = Assert.IsType<TextBox>(wrapper1.Children[1]);
        Assert.Null(tb1.PlaceholderText);

        var comp2 = new TextFieldComponent
        {
            Id = "tf_both",
            Label = DynamicValue.FromString("Username Label"),
            Placeholder = DynamicValue.FromString("Enter your username"),
        };

        var wrapper2 = Assert.IsType<StackPanel>(entry.Create(comp2, dm, ctx));
        Assert.Equal("Username Label", Assert.IsType<TextBlock>(wrapper2.Children[0]).Text);
        var tb2 = Assert.IsType<TextBox>(wrapper2.Children[1]);
        Assert.Equal("Enter your username", tb2.PlaceholderText);

        // Update removes placeholder without reusing label text
        Assert.True(entry.Update(wrapper2, comp1, dm, ctx));
        Assert.Equal("Username Label", Assert.IsType<TextBlock>(wrapper2.Children[0]).Text);
        Assert.Null(tb2.PlaceholderText);
    }

    [AvaloniaFact]
    public void TextFieldCatalogEntry_ErrorCheck_TogglesInvalidClassAndPreservesLabel()
    {
        var entry = new TextFieldCatalogEntry();
        var dm = new DataModel();
        var ctx = new DataModelCapturingRenderContext(dm);
        var failing = new TextFieldComponent
        {
            Id = "tf_err",
            Label = DynamicValue.FromString("Code"),
            Checks =
            [
                new Core.Validation.CheckRule
                {
                    Condition = DynamicValue.FromBool(false),
                    Message = "Code is required",
                },
            ],
        };

        var wrapper = Assert.IsType<StackPanel>(entry.Create(failing, dm, ctx));
        var label = Assert.IsType<TextBlock>(wrapper.Children[0]);
        var tb = Assert.IsType<TextBox>(wrapper.Children[1]);
        var callout = Assert.IsType<Border>(wrapper.Children[2]);
        Assert.Equal("Code", label.Text);
        Assert.Contains("invalid", tb.Classes);
        Assert.Equal("Code is required", Assert.IsType<TextBlock>(callout.Child).Text);

        var passing = new TextFieldComponent
        {
            Id = "tf_err",
            Label = DynamicValue.FromString("Code"),
            Checks =
            [
                new Core.Validation.CheckRule
                {
                    Condition = DynamicValue.FromBool(true),
                    Message = "Code is required",
                },
            ],
        };

        Assert.True(entry.Update(wrapper, passing, dm, ctx));
        Assert.DoesNotContain("invalid", tb.Classes);
        Assert.Equal("Code", label.Text);
        Assert.Equal(2, wrapper.Children.Count);
    }

    [AvaloniaTheory]
    [InlineData("warning", "ValidationWarning")]
    [InlineData("info", "ValidationInfo")]
    public void TextFieldCatalogEntry_NonErrorCheckSeverity_ShowsCalloutWithoutInvalidClass(
        string severity,
        string expectedClass
    )
    {
        var entry = new TextFieldCatalogEntry();
        var dm = new DataModel();
        var ctx = new DataModelCapturingRenderContext(dm);
        var comp = new TextFieldComponent
        {
            Id = $"tf_{severity}",
            Label = DynamicValue.FromString("Note"),
            Checks =
            [
                new Core.Validation.CheckRule
                {
                    Condition = DynamicValue.FromString(
                        "{\"valid\": false, \"message\": \"Heads up (" + severity + ")\", \"severity\": \"" + severity + "\"}"
                    ),
                },
            ],
        };

        var wrapper = Assert.IsType<StackPanel>(entry.Create(comp, dm, ctx));
        var tb = Assert.IsType<TextBox>(wrapper.Children[1]);
        var callout = Assert.IsType<Border>(wrapper.Children[2]);
        Assert.DoesNotContain("invalid", tb.Classes);
        Assert.Contains(expectedClass, callout.Classes);
        Assert.Equal($"Heads up ({severity})", Assert.IsType<TextBlock>(callout.Child).Text);
    }
}

/// <summary>
/// Render context that captures both data model writes and fired actions.
/// </summary>
internal sealed class DataModelCapturingRenderContext(DataModel dm) : IRenderContext
{
    public List<(string EventName, object? Payload, string? ComponentId)> FiredActions { get; } = [];

    public Control? RenderChild(string? childId) => null;

    public IEnumerable<Control> RenderChildren(string parentId) => [];

    public void FireUserAction(string eventName, object? payload = null, string? componentId = null) =>
        this.FiredActions.Add((eventName, payload, componentId));

    public string? Resolve(DynamicValue? value) => dm.Resolve(value);

    public System.Text.Json.JsonElement? ResolveJsonElement(DynamicValue? value) => dm.ResolveJsonElement(value);

    public void UpdateDataModel(string path, string? value)
    {
        var update = new UpdateDataModel
        {
            SurfaceId = "test",
            Path = path,
            Value = value is not null ? System.Text.Json.JsonSerializer.SerializeToElement(value) : null,
        };
        dm.Apply(update);
    }

    public void UpdateDataModel(string path, System.Text.Json.JsonElement? value)
    {
        var update = new UpdateDataModel
        {
            SurfaceId = "test",
            Path = path,
            Value = value,
        };
        dm.Apply(update);
    }

    public double? GetComponentWeight(string componentId) => null;

    public ILogger? Logger => null;

    public CancellationToken SurfaceCancellation => CancellationToken.None;
}
