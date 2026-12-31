using System.Text.Json;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Messages;

namespace Blazejewicz.A2Ui.Core.Validation;

/// <summary>
/// Parent-child composition constraints declared by a catalog component definition.
/// </summary>
public sealed record CatalogComponentConstraint
{
    /// <summary>Allowed parent component types. Virtual parent "Surface" represents the root container.</summary>
    public IReadOnlyList<string>? AllowedParents { get; init; }

    /// <summary>Allowed child component types.</summary>
    public IReadOnlyList<string>? AllowedChildren { get; init; }
}

/// <summary>
/// Schema definition for a catalog's component composition rules.
/// </summary>
public sealed class CatalogSchemaDefinition
{
    /// <summary>Catalog identifier.</summary>
    public string CatalogId { get; init; } = "";

    /// <summary>Mapping from component type name to composition constraints.</summary>
    public Dictionary<string, CatalogComponentConstraint> Components { get; init; } = new(StringComparer.Ordinal);

    /// <summary>Parses a catalog schema definition from a JSON element.</summary>
    public static CatalogSchemaDefinition FromJson(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new A2UiMessageValidationException(
                $"Catalog schema root must be a JSON object, got '{root.ValueKind}'."
            );
        }

        string catalogId = "";
        if (root.TryGetProperty("catalogId", out JsonElement cId))
        {
            if (cId.ValueKind != JsonValueKind.String)
            {
                throw new A2UiMessageValidationException(
                    $"Catalog property 'catalogId' must be a JSON string, got '{cId.ValueKind}'."
                );
            }

            catalogId = cId.GetString()
                ?? throw new A2UiMessageValidationException(
                    "Catalog property 'catalogId' must be a non-null JSON string."
                );
        }

        CatalogSchemaDefinition schema = new() { CatalogId = catalogId };

        if (root.TryGetProperty("components", out JsonElement comps))
        {
            if (comps.ValueKind != JsonValueKind.Object)
            {
                throw new A2UiMessageValidationException(
                    $"Catalog property 'components' must be a JSON object, got '{comps.ValueKind}'."
                );
            }

            foreach (JsonProperty compProp in comps.EnumerateObject())
            {
                JsonElement compDef = compProp.Value;
                if (compDef.ValueKind != JsonValueKind.Object)
                {
                    throw new A2UiMessageValidationException(
                        $"Component '{compProp.Name}' definition must be a JSON object, got '{compDef.ValueKind}'."
                    );
                }

                IReadOnlyList<string>? allowedParents = ReadConstraintList(compDef, compProp.Name, "allowedParents");
                IReadOnlyList<string>? allowedChildren = ReadConstraintList(compDef, compProp.Name, "allowedChildren");

                if (allowedParents is not null || allowedChildren is not null)
                {
                    schema.Components[compProp.Name] = new CatalogComponentConstraint
                    {
                        AllowedParents = allowedParents,
                        AllowedChildren = allowedChildren,
                    };
                }
            }
        }

        return schema;
    }

    private static List<string>? ReadConstraintList(
        JsonElement compDef,
        string componentName,
        string propertyName
    )
    {
        if (!compDef.TryGetProperty(propertyName, out JsonElement listEl))
        {
            return null;
        }

        if (listEl.ValueKind != JsonValueKind.Array)
        {
            throw new A2UiMessageValidationException(
                $"Component '{componentName}' property '{propertyName}' must be a JSON array, got '{listEl.ValueKind}'."
            );
        }

        List<string> entries = [];
        foreach (JsonElement item in listEl.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String)
            {
                throw new A2UiMessageValidationException(
                    $"Component '{componentName}' property '{propertyName}' entries must be JSON strings, got '{item.ValueKind}'."
                );
            }

            string entry = item.GetString()
                ?? throw new A2UiMessageValidationException(
                    $"Component '{componentName}' property '{propertyName}' entries must be non-null JSON strings."
                );
            entries.Add(entry);
        }

        return entries;
    }
}

/// <summary>
/// Validates component composition hierarchies against catalog allowedParents and allowedChildren constraints.
/// </summary>
public static class CompositionValidator
{
    /// <summary>
    /// Validates a list of components against the given component composition constraints.
    /// Returns a list of <see cref="RendererError"/> violations (UNALLOWED_PARENT or UNALLOWED_CHILD).
    /// </summary>
    public static IReadOnlyList<RendererError> Validate(
        string surfaceId,
        IReadOnlyList<A2UiComponent> components,
        IReadOnlyDictionary<string, CatalogComponentConstraint> constraints
    )
    {
        var errors = new List<RendererError>();
        var compMap = new Dictionary<string, (A2UiComponent Component, int Index)>(StringComparer.Ordinal);

        for (int i = 0; i < components.Count; i++)
        {
            compMap[components[i].Id] = (components[i], i);
        }

        // 1. Validate root component against implicit parent "Surface"
        if (compMap.TryGetValue("root", out var rootEntry))
        {
            var rootComp = rootEntry.Component;
            int rootIdx = rootEntry.Index;

            if (
                constraints.TryGetValue(rootComp.Component, out var rootConstraint)
                && rootConstraint.AllowedParents?.Contains("Surface") == false
            )
            {
                errors.Add(
                    new RendererError
                    {
                        Code = A2UiErrorCodes.UnallowedParent,
                        SurfaceId = surfaceId,
                        Path = $"/components/{rootIdx}",
                        Message =
                            $"Root component '{rootComp.Id}' ({rootComp.Component}) cannot be placed under parent 'Surface'. Allowed parents: [{string.Join(", ", rootConstraint.AllowedParents.Select(p => $"'{p}'"))}].",
                    }
                );
            }
        }

        // 2. Validate parent-child edges
        for (int pIdx = 0; pIdx < components.Count; pIdx++)
        {
            var parent = components[pIdx];
            constraints.TryGetValue(parent.Component, out var parentConstraint);

            foreach (var edge in ExtractChildEdges(parent))
            {
                if (!compMap.TryGetValue(edge.ChildId, out var childEntry))
                {
                    continue; // missing child referenced; handled by tree integrity checks
                }

                var child = childEntry.Component;
                int cIdx = childEntry.Index;

                constraints.TryGetValue(child.Component, out var childConstraint);

                // Check child's AllowedParents
                if (
                    childConstraint?.AllowedParents is not null
                    && !childConstraint.AllowedParents.Contains(parent.Component)
                )
                {
                    errors.Add(
                        new RendererError
                        {
                            Code = A2UiErrorCodes.UnallowedParent,
                            SurfaceId = surfaceId,
                            Path = $"/components/{cIdx}",
                            Message =
                                $"Component '{child.Id}' ({child.Component}) cannot be placed under parent '{parent.Id}' ({parent.Component}). Allowed parents: [{string.Join(", ", childConstraint.AllowedParents.Select(p => $"'{p}'"))}].",
                        }
                    );
                }

                // Check parent's AllowedChildren
                if (
                    parentConstraint?.AllowedChildren is not null
                    && !parentConstraint.AllowedChildren.Contains(child.Component)
                )
                {
                    errors.Add(
                        new RendererError
                        {
                            Code = A2UiErrorCodes.UnallowedChild,
                            SurfaceId = surfaceId,
                            Path = $"/components/{pIdx}/{edge.RelativePath}",
                            Message = $"Component '{child.Component}' is not allowed inside '{parent.Component}'.",
                        }
                    );
                }
            }
        }

        return errors;
    }

    /// <summary>
    /// Whether the constraints allow a component of type <paramref name="childType"/> directly under a parent of type
    /// <paramref name="parentType"/>.
    /// </summary>
    internal static bool IsAllowed(
        string parentType,
        string childType,
        IReadOnlyDictionary<string, CatalogComponentConstraint> constraints
    ) =>
        constraints.GetValueOrDefault(childType)?.AllowedParents?.Contains(parentType) != false
        && constraints.GetValueOrDefault(parentType)?.AllowedChildren?.Contains(childType) != false;

    /// <summary>A reference from a component to a child, with its JSON Pointer relative to the component.</summary>
    internal sealed record ChildEdge(string ChildId, string RelativePath);

    /// <summary>Lists every child that <paramref name="parent"/> references.</summary>
    internal static List<ChildEdge> ExtractChildEdges(A2UiComponent parent)
    {
        var edges = new List<ChildEdge>();

        if (!string.IsNullOrEmpty(parent.Child))
        {
            edges.Add(new ChildEdge(parent.Child, "child"));
        }

        if (parent.Children is { } children)
        {
            if (children.Ids is { } ids)
            {
                for (int i = 0; i < ids.Length; i++)
                {
                    edges.Add(new ChildEdge(ids[i], $"children/{i}"));
                }
            }
            else if (children.Template is { } tmpl)
            {
                edges.Add(new ChildEdge(tmpl.ComponentId, "children/template"));
            }
        }

        foreach (AdditionalChildReference additional in parent.EnumerateAdditionalChildIds())
        {
            edges.Add(new ChildEdge(additional.ChildId, additional.RelativePointerSegment));
        }

        return edges;
    }
}
