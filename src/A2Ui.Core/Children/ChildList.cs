using System.Text.Json.Serialization;
using Blazejewicz.A2Ui.Core.Messages;

namespace Blazejewicz.A2Ui.Core.Children;

/// <summary>
/// A2UI v0.9 ChildList — either a static array of component IDs
/// or a template for dynamic list generation from the data model.
///
/// Wire formats:
///   ["id1", "id2", "id3"]                    → static Ids
///   {"componentId": "tmpl", "path": "/items"} → template
/// </summary>
[JsonConverter(typeof(ChildListConverter))]
public sealed record ChildList
{
    /// <summary>Static list of child component IDs.</summary>
    public string[]? Ids
    {
        get;
        init
        {
            if (value is not null && this.Template is not null)
            {
                throw new A2UiMessageValidationException(
                    "ChildList has both 'Ids' and 'Template' set — spec requires exactly one."
                );
            }

            field = value;
        }
    }

    /// <summary>Template for dynamic children from a data model array.</summary>
    public ChildTemplate? Template
    {
        get;
        init
        {
            if (value is not null && this.Ids is not null)
            {
                throw new A2UiMessageValidationException(
                    "ChildList has both 'Ids' and 'Template' set — spec requires exactly one."
                );
            }

            field = value;
        }
    }

    /// <summary>Returns <see langword="true"/> when this instance uses a template for dynamic children.</summary>
    public bool IsTemplate => this.Template is not null;

    /// <summary>Creates a <see cref="ChildList"/> from a static array of component IDs.</summary>
    /// <param name="ids">Component identifiers of the children.</param>
    /// <returns>A new <see cref="ChildList"/> with static IDs.</returns>
    public static ChildList FromIds(params string[] ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        return new() { Ids = ids };
    }

    /// <summary>Creates a <see cref="ChildList"/> from a template for data-driven children.</summary>
    /// <param name="componentId">Component ID of the template to repeat.</param>
    /// <param name="path">JSON Pointer path to the data model array.</param>
    /// <returns>A new <see cref="ChildList"/> with a template definition.</returns>
    public static ChildList FromTemplate(string componentId, string path)
    {
        ArgumentNullException.ThrowIfNull(componentId);
        ArgumentNullException.ThrowIfNull(path);
        return new()
        {
            Template = new ChildTemplate { ComponentId = componentId, Path = path },
        };
    }

    /// <summary>
    /// Assert the spec's one-of constraint: a child list MUST have either
    /// <see cref="Ids"/> or <see cref="Template"/> set, but not both.
    /// </summary>
    /// <exception cref="A2UiMessageValidationException">
    /// Thrown when both are null, or when both are non-null.
    /// </exception>
    public void Validate()
    {
        bool hasIds = this.Ids is not null;
        bool hasTemplate = this.Template is not null;

        if (hasIds == hasTemplate)
        {
            throw new A2UiMessageValidationException(
                hasIds
                    ? "ChildList has both 'Ids' and 'Template' set — spec requires exactly one."
                    : "ChildList has neither 'Ids' nor 'Template' set — spec requires exactly one."
            );
        }
    }
}
