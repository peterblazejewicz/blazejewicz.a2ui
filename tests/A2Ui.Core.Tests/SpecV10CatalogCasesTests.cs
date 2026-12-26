using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Children;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Rpc;
using Blazejewicz.A2Ui.Core.Validation;
using Blazejewicz.A2Ui.Core.Versioning;

namespace Blazejewicz.A2Ui.Core.Tests;

public sealed class SpecV10CatalogCasesTests
{
    private static readonly string[] s_basicCatalogRegisteredFunctions =
    [
        "required",
        "regex",
        "length",
        "numeric",
        "email",
        "formatNumber",
        "formatCurrency",
        "formatDate",
        "pluralize",
        "openUrl",
        "and",
        "or",
        "not",
    ];

    private static readonly string[] s_extendedNonBasicFunctions =
    [
        "add",
        "subtract",
        "multiply",
        "divide",
        "equals",
        "notEquals",
        "greaterThan",
        "lessThan",
        "contains",
        "startsWith",
        "endsWith",
        "capitalize",
    ];

    private static readonly HashSet<string> s_catalogSchemaRelaxationGapDescriptions = new(StringComparer.Ordinal)
    {
        "Invalid catalog defining a component schema inside $defs",
        "Invalid catalog defining an allOf-wrapped component schema inside $defs",
        "Invalid catalog with component using oneOf at root",
        "Invalid catalog with component using anyOf at root",
        "Invalid catalog with unknown root-level key",
    };

    private static readonly HashSet<string> s_functionCatalogValidationGapDescriptions = new(StringComparer.Ordinal)
    {
        "required: Invalid args (empty)",
        "required: Invalid returnType",
        "regex: Invalid args (missing pattern)",
        "length: Invalid value type (number)",
        "length: Invalid constraint (empty object)",
        "formatString: Invalid returnType",
        "formatNumber: Invalid args (wrong type for precision)",
        "formatCurrency: Missing currency code",
        "pluralize: Invalid (missing 'other')",
        "openUrl: Invalid returnType",
        "length: Invalid min type (string)",
        "length: Invalid max value (negative)",
        "numeric: Invalid min type (string)",
        "numeric: Invalid max type (string)",
        "regex: Invalid pattern type (number)",
        "email: Invalid args count (too many)",
        "formatString: Invalid format string type (number)",
        "formatNumber: Invalid precision type (boolean)",
        "formatCurrency: Invalid currency code type (number)",
        "formatDate: Invalid pattern type (null)",
        "openUrl: Invalid URL format (not a URI)",
        "and: Invalid (single value)",
        "or: Invalid (single value)",
        "not: Invalid argument type (string)",
        "not: Invalid returnType",
        "required: Too many arguments",
        "regex: Invalid returnType",
        "and: Invalid returnType",
        "@index: Invalid args (string offset)",
        "@index: Invalid returnType",
    };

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

    private static TheoryData<string, bool, string> LoadCases(
        string fileName,
        HashSet<string>? gapDescriptions = null,
        bool includeGaps = false
    )
    {
        TheoryData<string, bool, string> data = new();
        string path = Path.Combine(FindRepoRoot(), "specification", "v1_0", "test", "cases", fileName);
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));

        foreach (JsonElement test in doc.RootElement.GetProperty("tests").EnumerateArray())
        {
            string description = test.GetProperty("description").GetString()!;
            if (gapDescriptions is not null && gapDescriptions.Contains(description) != includeGaps)
            {
                continue;
            }

            bool valid = test.GetProperty("valid").GetBoolean();
            string rawData = test.GetProperty("data").GetRawText();
            data.Add(description, valid, rawData);
        }

        return data;
    }

    private static CatalogSchemaDefinition ParseAndValidateCatalog(string payloadJson)
    {
        using JsonDocument doc = JsonDocument.Parse(payloadJson);
        JsonElement root = doc.RootElement;

        CatalogSchemaDefinition schema = CatalogSchemaDefinition.FromJson(root);
        if (string.IsNullOrWhiteSpace(schema.CatalogId))
        {
            throw new A2UiMessageValidationException("Catalog requires a non-empty 'catalogId'.");
        }

        if (root.TryGetProperty("metadata", out JsonElement metadataEl))
        {
            ExtensionMetadata? metadata = metadataEl.Deserialize<ExtensionMetadata>(A2UiJsonUtilities.DefaultOptions);
            metadata?.Validate();
        }

        if (root.TryGetProperty("components", out JsonElement componentsEl) && componentsEl.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty compProp in componentsEl.EnumerateObject())
            {
                Uax31Validator.ValidateComponentName(compProp.Name);
            }
        }

        return schema;
    }

    private static void ValidateFunctionDefinitions(string payloadJson)
    {
        using JsonDocument doc = JsonDocument.Parse(payloadJson);
        JsonElement root = doc.RootElement;
        JsonElement functionsEl = root.GetProperty("functions");
        using RpcHandler rpc = new();

        foreach (JsonProperty fnProp in functionsEl.EnumerateObject())
        {
            Uax31Validator.ValidateIdentifier(fnProp.Name, "Function name");
            JsonElement fnBody = fnProp.Value;

            AllowedCallers allowedCallers = AllowedCallers.RendererOnly;
            if (fnBody.TryGetProperty("allowedCallers", out JsonElement callersEl))
            {
                string? rawCallers = callersEl.GetString();
                allowedCallers = rawCallers switch
                {
                    "rendererOnly" => AllowedCallers.RendererOnly,
                    "agentOnly" => AllowedCallers.AgentOnly,
                    "rendererOrAgent" => AllowedCallers.RendererOrAgent,
                    _ => throw new A2UiMessageValidationException(
                        $"Function '{fnProp.Name}': Invalid allowedCallers value '{rawCallers}'."
                    ),
                };
            }

            bool requiresUserActivation =
                fnBody.TryGetProperty("requiresUserActivation", out JsonElement ruaEl)
                && ruaEl.ValueKind == JsonValueKind.True;

            string? returnType = fnBody.TryGetProperty("returnType", out JsonElement rtEl)
                ? rtEl.GetString()
                : null;

            FunctionDefinition definition = new()
            {
                Name = fnProp.Name,
                CatalogId = root.GetProperty("catalogId").GetString(),
                ReturnType = returnType,
                AllowedCallers = allowedCallers,
                RequiresUserActivation = requiresUserActivation,
            };

            definition.Validate();
            rpc.RegisterFunction(definition);
        }
    }

    private static void VerifyBasicCatalogFunctions(IReadOnlyList<A2UiComponent> components, FunctionRegistry registry)
    {
        ExpressionParser expressionParser = new();
        List<FunctionCallValue> calls = [];

        foreach (A2UiComponent component in components)
        {
            CollectFromDynamicValue(component.Text, calls);
            CollectFromDynamicValue(component.Label, calls);

            if (component.Checks is not null)
            {
                foreach (CheckRule check in component.Checks)
                {
                    CollectFromDynamicValue(check.Condition, calls);
                }
            }

            switch (component)
            {
                case ButtonComponent button when button.Action?.FunctionCall is { } actionCall:
                    CollectFromFunctionCall(actionCall, calls);
                    break;
                case TextFieldComponent textField:
                    CollectFromDynamicValue(textField.Value, calls);
                    break;
                case SliderComponent slider:
                    CollectFromDynamicValue(slider.Value, calls);
                    break;
            }
        }

        foreach (FunctionCallValue call in calls)
        {
            if (call.Call == "formatString")
            {
                if (
                    call.Args is not null
                    && call.Args.TryGetValue("value", out JsonElement fmtEl)
                    && fmtEl.ValueKind == JsonValueKind.String
                )
                {
                    _ = expressionParser.Parse(fmtEl.GetString()!);
                }

                continue;
            }

            if (call.Call == "@index")
            {
                continue;
            }

            if (!registry.IsRegistered(call.Call))
            {
                throw new A2UiMessageValidationException(
                    $"Function '{call.Call}' is not registered in the strict Basic Catalog v1 default registry."
                );
            }
        }
    }

    private static void CollectFromDynamicValue(DynamicValue? value, List<FunctionCallValue> calls)
    {
        if (value is DynamicValue.FunctionValue fv)
        {
            CollectFromFunctionCall(fv.Call, calls);
        }
    }

    private static void CollectFromFunctionCall(FunctionCallValue call, List<FunctionCallValue> calls)
    {
        calls.Add(call);

        if (call.Args is null)
        {
            return;
        }

        foreach (JsonElement argValue in call.Args.Values)
        {
            CollectFromJsonElement(argValue, calls);
        }
    }

    private static void CollectFromJsonElement(JsonElement element, List<FunctionCallValue> calls)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            if (element.TryGetProperty("@call", out JsonElement callEl) && callEl.ValueKind == JsonValueKind.String)
            {
                Dictionary<string, JsonElement>? nestedArgs = null;
                if (element.TryGetProperty("args", out JsonElement argsEl) && argsEl.ValueKind == JsonValueKind.Object)
                {
                    nestedArgs = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
                    foreach (JsonProperty prop in argsEl.EnumerateObject())
                    {
                        nestedArgs[prop.Name] = prop.Value;
                    }
                }

                calls.Add(
                    new FunctionCallValue
                    {
                        Call = callEl.GetString()!,
                        CatalogId = element.TryGetProperty("catalogId", out JsonElement catEl)
                            ? catEl.GetString()
                            : null,
                        ReturnType = element.TryGetProperty("returnType", out JsonElement rtEl)
                            ? rtEl.GetString()
                            : null,
                        Args = nestedArgs,
                    }
                );
            }

            foreach (JsonProperty prop in element.EnumerateObject())
            {
                CollectFromJsonElement(prop.Value, calls);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in element.EnumerateArray())
            {
                CollectFromJsonElement(item, calls);
            }
        }
    }

    private static void AssertCatalogSchemaRelaxationOutcome(bool expectedValid, string payloadJson)
    {
        if (expectedValid)
        {
            CatalogSchemaDefinition schema = ParseAndValidateCatalog(payloadJson);
            Assert.False(string.IsNullOrWhiteSpace(schema.CatalogId));
            return;
        }

        Exception ex = Assert.ThrowsAny<Exception>(() => ParseAndValidateCatalog(payloadJson));
        Assert.True(
            ex is JsonException or A2UiMessageValidationException or InvalidOperationException,
            $"Expected JsonException, A2UiMessageValidationException, or InvalidOperationException, got {ex.GetType().FullName}: {ex.Message}"
        );
    }

    private static void AssertFunctionCatalogValidationOutcome(bool expectedValid, string payloadJson)
    {
        V10VersionAdapter adapter = new();
        FunctionRegistry registry = FunctionRegistry.CreateDefault();

        if (expectedValid)
        {
            A2UiOperation op = adapter.Adapt(payloadJson);
            A2UiOperation.UpdateComponents update = Assert.IsType<A2UiOperation.UpdateComponents>(op);
            VerifyBasicCatalogFunctions(update.Components, registry);
            return;
        }

        Assert.Throws<A2UiMessageValidationException>(() =>
        {
            A2UiOperation op = adapter.Adapt(payloadJson);
            if (op is A2UiOperation.UpdateComponents update)
            {
                VerifyBasicCatalogFunctions(update.Components, registry);
            }
        });
    }

    public static TheoryData<string, bool, string> CatalogSchemaRelaxationCases() =>
        LoadCases("catalog_schema_relaxation.json", s_catalogSchemaRelaxationGapDescriptions, includeGaps: false);

    public static TheoryData<string, bool, string> CatalogSchemaRelaxationGapCases() =>
        LoadCases("catalog_schema_relaxation.json", s_catalogSchemaRelaxationGapDescriptions, includeGaps: true);

    public static TheoryData<string, bool, string> CompositionConstraintsCases() =>
        LoadCases("composition_constraints.json");

    public static TheoryData<string, bool, string> FunctionCatalogValidationCases() =>
        LoadCases("function_catalog_validation.json", s_functionCatalogValidationGapDescriptions, includeGaps: false);

    public static TheoryData<string, bool, string> FunctionCatalogValidationGapCases() =>
        LoadCases("function_catalog_validation.json", s_functionCatalogValidationGapDescriptions, includeGaps: true);

    public static TheoryData<string, bool, string> FunctionDefinitionsCases() =>
        LoadCases("function_definitions.json");

    [Fact]
    [Trait("Category", "Conformance")]
    public void DefaultFunctionRegistry_MatchesStrictBasicCatalogV1()
    {
        FunctionRegistry registry = FunctionRegistry.CreateDefault();

        Assert.Equal(13, s_basicCatalogRegisteredFunctions.Length);
        foreach (string name in s_basicCatalogRegisteredFunctions)
        {
            Assert.True(registry.IsRegistered(name), $"Expected Basic Catalog v1 function '{name}' to be registered.");
        }

        Assert.False(registry.IsRegistered("formatString"));
        Assert.False(registry.IsRegistered("@index"));

        foreach (string name in s_extendedNonBasicFunctions)
        {
            Assert.False(
                registry.IsRegistered(name),
                $"Expected non-Basic helper '{name}' to be excluded from default registry."
            );
        }

        ExpressionParser parser = new();
        IReadOnlyList<ExpressionToken> tokens = parser.Parse("Hello ${/name}");
        Assert.Equal(2, tokens.Count);
        LiteralToken literal = Assert.IsType<LiteralToken>(tokens[0]);
        PathToken path = Assert.IsType<PathToken>(tokens[1]);
        Assert.Equal("Hello ", literal.Value);
        Assert.Equal("/name", path.Path);
    }

    [Theory]
    [Trait("Category", "Conformance")]
    [MemberData(nameof(CatalogSchemaRelaxationCases))]
    public void SpecCases_CatalogSchemaRelaxation_MatchesExpectedOutcome(
        string description,
        bool expectedValid,
        string payloadJson
    )
    {
        _ = description;
        AssertCatalogSchemaRelaxationOutcome(expectedValid, payloadJson);
    }

    // Gap: Catalog JSON-Schema meta-validation — catalog_definition.json structural constraints ($defs component bans,
    // component root oneOf/anyOf bans, unknown root keys) are not yet enforced by CatalogSchemaDefinition (target: Phase 2 catalog schema validator).
    [Theory(Explicit = true)]
    [Trait("Category", "ComplianceGap")]
    [MemberData(nameof(CatalogSchemaRelaxationGapCases))]
    public void SpecCases_CatalogSchemaRelaxation_ComplianceGaps(
        string description,
        bool expectedValid,
        string payloadJson
    )
    {
        _ = description;
        AssertCatalogSchemaRelaxationOutcome(expectedValid, payloadJson);
    }

    [Theory]
    [Trait("Category", "Conformance")]
    [MemberData(nameof(CompositionConstraintsCases))]
    public void SpecCases_CompositionConstraints_MatchesExpectedOutcome(
        string description,
        bool expectedValid,
        string payloadJson
    )
    {
        _ = description;

        if (expectedValid)
        {
            CatalogSchemaDefinition schema = ParseAndValidateCatalog(payloadJson);
            Assert.NotEmpty(schema.Components);

            foreach ((string compName, CatalogComponentConstraint constraint) in schema.Components)
            {
                if (constraint.AllowedParents is not { } allowedParents)
                {
                    continue;
                }

                bool allowsSurface = false;
                foreach (string parentName in allowedParents)
                {
                    if (parentName == "Surface")
                    {
                        allowsSurface = true;
                        IReadOnlyList<RendererError> rootErrors = CompositionValidator.Validate(
                            "s1",
                            [new GenericComponent { Id = "root", ComponentType = compName }],
                            schema.Components
                        );
                        Assert.Empty(rootErrors);
                    }
                    else
                    {
                        IReadOnlyList<RendererError> allowedErrors = CompositionValidator.Validate(
                            "s1",
                            [
                                new GenericComponent
                                {
                                    Id = "root",
                                    ComponentType = parentName,
                                    Children = ChildList.FromIds("child"),
                                },
                                new GenericComponent { Id = "child", ComponentType = compName },
                            ],
                            schema.Components
                        );
                        Assert.Empty(allowedErrors);
                    }
                }

                if (allowsSurface)
                {
                    IReadOnlyList<RendererError> disallowedErrors = CompositionValidator.Validate(
                        "s1",
                        [
                            new ColumnComponent { Id = "root", Children = ChildList.FromIds("child") },
                            new GenericComponent { Id = "child", ComponentType = compName },
                        ],
                        schema.Components
                    );
                    RendererError err = Assert.Single(disallowedErrors);
                    Assert.Equal(A2UiErrorCodes.UnallowedParent, err.Code);
                }
            }

            return;
        }

        Exception ex = Assert.ThrowsAny<Exception>(() => ParseAndValidateCatalog(payloadJson));
        Assert.True(
            ex is JsonException or A2UiMessageValidationException or InvalidOperationException,
            $"Expected JsonException, A2UiMessageValidationException, or InvalidOperationException, got {ex.GetType().FullName}: {ex.Message}"
        );
    }

    [Theory]
    [Trait("Category", "Conformance")]
    [MemberData(nameof(FunctionCatalogValidationCases))]
    public void SpecCases_FunctionCatalogValidation_MatchesExpectedOutcome(
        string description,
        bool expectedValid,
        string payloadJson
    )
    {
        _ = description;
        AssertFunctionCatalogValidationOutcome(expectedValid, payloadJson);
    }

    // Gap: Catalog JSON-Schema validation — per-function Basic Catalog v1 argument schemas, value ranges/formats,
    // and returnType restrictions are not yet enforced by A2Ui.Core DTOs/converters (target: Phase 2 catalog schema validator).
    [Theory(Explicit = true)]
    [Trait("Category", "ComplianceGap")]
    [MemberData(nameof(FunctionCatalogValidationGapCases))]
    public void SpecCases_FunctionCatalogValidation_ComplianceGaps(
        string description,
        bool expectedValid,
        string payloadJson
    )
    {
        _ = description;
        AssertFunctionCatalogValidationOutcome(expectedValid, payloadJson);
    }

    [Theory]
    [Trait("Category", "Conformance")]
    [MemberData(nameof(FunctionDefinitionsCases))]
    public void SpecCases_FunctionDefinitions_MatchesExpectedOutcome(
        string description,
        bool expectedValid,
        string payloadJson
    )
    {
        _ = description;

        if (expectedValid)
        {
            ValidateFunctionDefinitions(payloadJson);
            return;
        }

        Assert.Throws<A2UiMessageValidationException>(() => ValidateFunctionDefinitions(payloadJson));
    }
}
