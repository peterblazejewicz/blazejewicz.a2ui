using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Rpc;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Core.Validation;
using Blazejewicz.A2Ui.Core.Versioning;

namespace Blazejewicz.A2Ui.Core.Tests;

public sealed class SpecV10ContactFormCaseTests
{
    private static string FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "A2Ui.slnx")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Could not locate repository root containing A2Ui.slnx.");
    }

    private static string EvaluateCondition(CheckRule check, DataModel dataModel, FunctionRegistry registry)
    {
        DynamicValue.FunctionValue fv = Assert.IsType<DynamicValue.FunctionValue>(check.Condition);
        Dictionary<string, string?> args = ResolveArgs(fv.Call, dataModel);
        return registry.Evaluate(fv.Call.Call, args) ?? "";
    }

    private static Dictionary<string, string?> ResolveArgs(FunctionCallValue call, DataModel dataModel)
    {
        Dictionary<string, string?> resolved = new(StringComparer.Ordinal);
        if (call.Args is null)
        {
            return resolved;
        }

        foreach ((string key, JsonElement val) in call.Args)
        {
            resolved[key] = val.ValueKind == JsonValueKind.Object
                && val.TryGetProperty("@path", out JsonElement pathEl)
                && pathEl.ValueKind == JsonValueKind.String
                ? dataModel.Resolve(DynamicValue.FromPath(pathEl.GetString()!))
                : val.ValueKind == JsonValueKind.String
                    ? val.GetString()
                    : val.GetRawText();
        }

        return resolved;
    }

    public static TheoryData<string, bool, string> ContactFormTestJsonCases()
    {
        TheoryData<string, bool, string> data = new();
        string path = Path.Combine(
            FindRepoRoot(),
            "specification",
            "v1_0",
            "test",
            "cases",
            "contact_form_example_test.json"
        );
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));

        foreach (JsonElement test in doc.RootElement.GetProperty("tests").EnumerateArray())
        {
            string description = test.GetProperty("description").GetString()!;
            bool valid = test.GetProperty("valid").GetBoolean();
            string rawData = test.GetProperty("data").GetRawText();
            data.Add(description, valid, rawData);
        }

        return data;
    }

    [Fact]
    public void ContactFormJsonl_SequentialReplay_MatchesLifecycleComponentsAndDataModel()
    {
        string path = Path.Combine(
            FindRepoRoot(),
            "specification",
            "v1_0",
            "test",
            "cases",
            "contact_form_example.jsonl"
        );
        string[] lines = [.. File.ReadAllLines(path).Where(static line => !string.IsNullOrWhiteSpace(line))];
        Assert.Equal(4, lines.Length);

        SurfaceManager manager = new(options: new SurfaceManagerOptions { ErrorHandlingMode = A2UiErrorHandlingMode.ThrowOnError });
        int createdCount = 0;
        int componentsUpdatedCount = 0;
        int dataModelUpdatedCount = 0;
        int deletedCount = 0;
        List<RendererToAgentMessage> errors = [];

        manager.SurfaceCreated += (_, _) => createdCount++;
        manager.ComponentsUpdated += (_, _) => componentsUpdatedCount++;
        manager.DataModelUpdated += (_, _) => dataModelUpdatedCount++;
        manager.SurfaceDeleted += (_, _) => deletedCount++;
        manager.ErrorReported += (_, msg) => errors.Add(msg);

        // Line 1: createSurface
        manager.Process(lines[0]);
        Assert.Equal(1, createdCount);
        Surface? surface = manager.GetSurface("contact_form_1");
        Assert.NotNull(surface);
        Assert.Equal(A2UiProtocol.BasicCatalogIdV10, surface.CatalogId);
        Assert.Equal(A2UiProtocol.Version10, surface.ProtocolVersion);

        // Line 2: updateComponents
        manager.Process(lines[1]);
        Assert.Equal(1, componentsUpdatedCount);
        Assert.Equal(25, surface.Components.Count);

        CardComponent root = Assert.IsType<CardComponent>(surface.Components["root"]);
        Assert.Equal("form_container", root.Child);

        ColumnComponent formContainer = Assert.IsType<ColumnComponent>(surface.Components["form_container"]);
        Assert.NotNull(formContainer.Children);
        Assert.NotNull(formContainer.Children.Ids);
        Assert.Equal(8, formContainer.Children.Ids.Length);
        Assert.Equal("start", formContainer.Justify);
        Assert.Equal("stretch", formContainer.Align);

        IconComponent headerIcon = Assert.IsType<IconComponent>(surface.Components["header_icon"]);
        Assert.Equal("mail", headerIcon.Name?.AsString?.Value);

        TextComponent headerText = Assert.IsType<TextComponent>(surface.Components["header_text"]);
        Assert.Equal("# Contact Us", headerText.Text?.AsString?.Value);

        TextFieldComponent emailField = Assert.IsType<TextFieldComponent>(surface.Components["email_field"]);
        Assert.Equal("/contact/email", emailField.Value?.AsPath?.DataPath);
        Assert.Equal("shortText", emailField.Variant);
        Assert.NotNull(emailField.Checks);
        Assert.Equal(2, emailField.Checks.Length);

        TextFieldComponent phoneField = Assert.IsType<TextFieldComponent>(surface.Components["phone_field"]);
        Assert.Equal("/contact/phone", phoneField.Value?.AsPath?.DataPath);
        Assert.NotNull(phoneField.Checks);
        Assert.Single(phoneField.Checks);

        ChoicePickerComponent prefPicker = Assert.IsType<ChoicePickerComponent>(surface.Components["pref_picker"]);
        Assert.Equal("mutuallyExclusive", prefPicker.Variant);
        Assert.NotNull(prefPicker.Options);
        Assert.Equal(3, prefPicker.Options.Length);
        Assert.Equal("/contact/preference", prefPicker.Value?.AsPath?.DataPath);

        DividerComponent divider = Assert.IsType<DividerComponent>(surface.Components["divider_1"]);
        Assert.Equal("horizontal", divider.Axis);

        CheckBoxComponent newsletter = Assert.IsType<CheckBoxComponent>(surface.Components["newsletter_checkbox"]);
        Assert.Equal("/contact/subscribe", newsletter.Value?.AsPath?.DataPath);

        TextComponent submitLabel = Assert.IsType<TextComponent>(surface.Components["submit_button_label"]);
        Assert.Equal("Send Message", submitLabel.Text?.AsString?.Value);

        ButtonComponent submitButton = Assert.IsType<ButtonComponent>(surface.Components["submit_button"]);
        Assert.Equal("submit_button_label", submitButton.Child);
        Assert.Equal("primary", submitButton.Variant);
        Assert.NotNull(submitButton.Action);
        Assert.NotNull(submitButton.Action.Event);
        Assert.Equal("submitContactForm", submitButton.Action.Event.Name);
        Assert.NotNull(submitButton.Action.Event.Context);

        using RpcHandler rpc = new();
        rpc.RegisterBuiltInFunctions(A2UiProtocol.BasicCatalogIdV10);
        rpc.ValidateComponentBindings(surface.Components.Values);

        // Line 3: updateDataModel
        manager.Process(lines[2]);
        Assert.Equal(1, dataModelUpdatedCount);
        Assert.Equal("John", surface.DataModel.Resolve(DynamicValue.FromPath("/contact/firstName")));
        Assert.Equal("Doe", surface.DataModel.Resolve(DynamicValue.FromPath("/contact/lastName")));
        Assert.Equal("john.doe@example.com", surface.DataModel.Resolve(DynamicValue.FromPath("/contact/email")));
        Assert.Equal("1234567890", surface.DataModel.Resolve(DynamicValue.FromPath("/contact/phone")));
        Assert.Equal(1, surface.DataModel.GetArrayLength("/contact/preference"));
        Assert.Equal("email", surface.DataModel.Resolve(DynamicValue.FromPath("/contact/preference/0")));
        Assert.Equal("true", surface.DataModel.Resolve(DynamicValue.FromPath("/contact/subscribe")));

        FunctionRegistry registry = FunctionRegistry.CreateDefault();
        Assert.Equal("true", EvaluateCondition(emailField.Checks[0], surface.DataModel, registry));
        Assert.Equal("true", EvaluateCondition(emailField.Checks[1], surface.DataModel, registry));
        Assert.Equal("true", EvaluateCondition(phoneField.Checks[0], surface.DataModel, registry));

        Dictionary<string, DynamicValue> context = submitButton.Action.Event.Context;
        Assert.Equal("contact_form_1", surface.DataModel.Resolve(context["formId"]));
        Assert.Equal("true", surface.DataModel.Resolve(context["isNewsletterSubscribed"]));

        DynamicValue.FunctionValue clientTimeCall = Assert.IsType<DynamicValue.FunctionValue>(context["clientTime"]);
        Assert.Equal("formatDate", clientTimeCall.Call.Call);
        string? formattedTime = registry.Evaluate(
            clientTimeCall.Call.Call,
            ResolveArgs(clientTimeCall.Call, surface.DataModel)
        );
        Assert.Equal("Mon Feb 2, 2026 3:17 PM", formattedTime);

        // Line 4: deleteSurface
        manager.Process(lines[3]);
        Assert.Equal(1, deletedCount);
        Assert.Null(manager.GetSurface("contact_form_1"));
        Assert.Empty(manager.GetSurfaces());
        Assert.Empty(errors);
    }

    [Theory]
    [MemberData(nameof(ContactFormTestJsonCases))]
    public void ContactFormTestJson_EachEntry_AdaptsValidly(
        string description,
        bool expectedValid,
        string payloadJson
    )
    {
        _ = description;
        V10VersionAdapter adapter = new();

        if (expectedValid)
        {
            InternalOperation op = adapter.AdaptAgentToRenderer(payloadJson);
            Assert.NotNull(op);
            return;
        }

        Assert.Throws<A2UiMessageValidationException>(() => adapter.AdaptAgentToRenderer(payloadJson));
    }

    [Fact]
    public void ContactFormTestJson_SequentialReplay_MatchesExpectedSurfaceState()
    {
        string path = Path.Combine(
            FindRepoRoot(),
            "specification",
            "v1_0",
            "test",
            "cases",
            "contact_form_example_test.json"
        );
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));

        SurfaceManager manager = new(options: new SurfaceManagerOptions { ErrorHandlingMode = A2UiErrorHandlingMode.ThrowOnError });
        List<RendererToAgentMessage> errors = [];
        manager.ErrorReported += (_, msg) => errors.Add(msg);

        foreach (JsonElement test in doc.RootElement.GetProperty("tests").EnumerateArray())
        {
            Assert.True(test.GetProperty("valid").GetBoolean());
            manager.Process(test.GetProperty("data").GetRawText());
        }

        Assert.Empty(errors);
        Surface? surface = manager.GetSurface("contact_form_1");
        Assert.NotNull(surface);
        Assert.Equal(A2UiProtocol.BasicCatalogIdV10, surface.CatalogId);
        Assert.Equal(13, surface.Components.Count);

        ColumnComponent root = Assert.IsType<ColumnComponent>(surface.Components["root"]);
        Assert.NotNull(root.Children);
        Assert.NotNull(root.Children.Ids);
        Assert.Equal(11, root.Children.Ids.Length);

        TextFieldComponent notesField = Assert.IsType<TextFieldComponent>(surface.Components["notes_field"]);
        Assert.Equal("/contact/notes", notesField.Value?.AsPath?.DataPath);
        Assert.Equal("longText", notesField.Variant);

        TextFieldComponent emailField = Assert.IsType<TextFieldComponent>(surface.Components["email_field"]);
        Assert.NotNull(emailField.Checks);
        Assert.Single(emailField.Checks);

        ButtonComponent submitButton = Assert.IsType<ButtonComponent>(surface.Components["submit_button"]);
        Assert.Equal("submit_button_label", submitButton.Child);
        Assert.Equal("primary", submitButton.Variant);
        Assert.Equal("submitContactForm", submitButton.Action?.Event?.Name);

        Assert.Equal("John", surface.DataModel.Resolve(DynamicValue.FromPath("/contact/firstName")));
        Assert.Equal("Doe", surface.DataModel.Resolve(DynamicValue.FromPath("/contact/lastName")));
        Assert.Equal("john.doe@example.com", surface.DataModel.Resolve(DynamicValue.FromPath("/contact/email")));

        FunctionRegistry registry = FunctionRegistry.CreateDefault();
        Assert.Equal("true", EvaluateCondition(emailField.Checks[0], surface.DataModel, registry));
    }
}
