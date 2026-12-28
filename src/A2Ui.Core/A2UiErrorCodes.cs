namespace Blazejewicz.A2Ui.Core;

/// <summary>
/// Normative wire error codes defined by the A2UI v1.0 protocol specification.
/// </summary>
public static class A2UiErrorCodes
{
    /// <summary>Incoming message or component payload failed schema or structural validation.</summary>
    public const string ValidationFailed = "VALIDATION_FAILED";

    /// <summary>Component hierarchy violated catalog <c>allowedParents</c> constraints.</summary>
    public const string UnallowedParent = "UNALLOWED_PARENT";

    /// <summary>Component hierarchy violated catalog <c>allowedChildren</c> constraints.</summary>
    public const string UnallowedChild = "UNALLOWED_CHILD";

    /// <summary>State integrity violation (e.g., duplicate active surface ID or unknown surface).</summary>
    public const string IntegrityError = "INTEGRITY_ERROR";

    /// <summary>Message-level or surface-level catalog lookup failed.</summary>
    public const string CatalogNotFound = "CATALOG_NOT_FOUND";

    /// <summary>Runtime expression-level catalog resolution error.</summary>
    public const string CatalogError = "CATALOG_ERROR";

    /// <summary>Expression parsing, binding, or runtime evaluation error.</summary>
    public const string ExpressionError = "EXPRESSION_ERROR";

    /// <summary>Local renderer function execution failure during an action or <c>callRendererFunction</c>.</summary>
    public const string ExecutionError = "EXECUTION_ERROR";

    /// <summary>Malformed or unauthorized <c>callRendererFunction</c> request.</summary>
    public const string InvalidFunctionCall = "INVALID_FUNCTION_CALL";

    /// <summary>Agent-side error code when the agent does not recognize the requested function.</summary>
    public const string UnknownFunction = "UNKNOWN_FUNCTION";

    /// <summary>Structural traversal depth or expression nesting depth limit exceeded.</summary>
    public const string RecursionLimitExceeded = "RECURSION_LIMIT_EXCEEDED";

    /// <summary>Invalid data model path or data mutation error.</summary>
    public const string DataError = "DATA_ERROR";

    /// <summary>Malformed or unresolvable action dispatch.</summary>
    public const string InvalidAction = "INVALID_ACTION";

    /// <summary>Unrecognized or misplaced <c>@</c>-prefixed reserved key in a component or <c>DynamicValue</c> object.</summary>
    public const string InvalidReservedKey = "INVALID_RESERVED_KEY";

    /// <summary>Referenced component type is not registered in the active catalog.</summary>
    public const string UnknownComponentType = "UNKNOWN_COMPONENT_TYPE";

    /// <summary>Component graph contains a cyclic ancestor/descendant reference.</summary>
    public const string CyclicReference = "CYCLIC_REFERENCE";
}
