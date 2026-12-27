using System.Collections.Frozen;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Blazejewicz.A2Ui.Core.Functions;

/// <summary>
/// Immutable registry mapping function names to evaluation delegates.
/// Thread-safe for all operations after construction.
/// Use <see cref="FunctionRegistryBuilder"/> to construct instances.
/// </summary>
public sealed class FunctionRegistry : IFunctionRegistry
{
    private readonly FrozenDictionary<
        string,
        Func<IReadOnlyDictionary<string, string?>, FunctionEvaluationContext?, string?>
    > _functions;
    private readonly ILogger<FunctionRegistry> _logger;

    internal FunctionRegistry(
        Dictionary<
            string,
            Func<IReadOnlyDictionary<string, string?>, FunctionEvaluationContext?, string?>
        > functions,
        ILogger<FunctionRegistry>? logger = null
    )
    {
        this._functions = functions.ToFrozenDictionary();
        this._logger = logger ?? NullLogger<FunctionRegistry>.Instance;
    }

    /// <inheritdoc />
    public IReadOnlyCollection<string> RegisteredFunctions => this._functions.Keys;

    /// <inheritdoc />
    public bool IsRegistered(string functionName) => this._functions.ContainsKey(functionName);

    /// <inheritdoc />
    public string? Evaluate(string functionName, IReadOnlyDictionary<string, string?> resolvedArgs) =>
        this.Evaluate(functionName, resolvedArgs, null);

    /// <inheritdoc />
    public string? Evaluate(
        string functionName,
        IReadOnlyDictionary<string, string?> resolvedArgs,
        FunctionEvaluationContext? context
    )
    {
        if (!this._functions.TryGetValue(functionName, out var fn))
        {
            FunctionLog.UnknownFunction(this._logger, functionName);
            return null;
        }

        return this.InvokeCore(functionName, fn, resolvedArgs, context, out string? value) ? value : null;
    }

    /// <inheritdoc />
    public bool TryEvaluate(
        string functionName,
        IReadOnlyDictionary<string, JsonElement> resolvedArgs,
        FunctionEvaluationContext? context,
        out JsonElement? result
    )
    {
        ArgumentNullException.ThrowIfNull(functionName);
        ArgumentNullException.ThrowIfNull(resolvedArgs);

        if (!this._functions.TryGetValue(functionName, out var fn))
        {
            FunctionLog.UnknownFunction(this._logger, functionName);
            result = null;
            return false;
        }

        Dictionary<string, string?> stringArgs = ConvertJsonArgsToStrings(resolvedArgs);

        if (!this.InvokeCore(functionName, fn, stringArgs, context, out string? raw))
        {
            result = null;
            return false;
        }

        result = SerializeStringResult(raw);
        return true;
    }

    private bool InvokeCore(
        string functionName,
        Func<IReadOnlyDictionary<string, string?>, FunctionEvaluationContext?, string?> fn,
        IReadOnlyDictionary<string, string?> resolvedArgs,
        FunctionEvaluationContext? context,
        out string? value
    )
    {
        try
        {
            value = fn(resolvedArgs, context);
            return true;
        }
        catch (Exception ex)
            when (ex
                    is FormatException
                        or ArgumentException
                        or InvalidOperationException
                        or JsonException
                        or RegexMatchTimeoutException
                        or OverflowException
                        or KeyNotFoundException
            )
        {
            FunctionLog.ErrorEvaluatingFunction(this._logger, functionName, ex);
            value = null;
            return false;
        }
    }

    internal static Dictionary<string, string?> ConvertJsonArgsToStrings(
        IReadOnlyDictionary<string, JsonElement> resolvedArgs
    )
    {
        var stringArgs = new Dictionary<string, string?>(resolvedArgs.Count, StringComparer.Ordinal);
        foreach (var (key, value) in resolvedArgs)
        {
            stringArgs[key] = JsonElementToString(value);
        }

        return stringArgs;
    }

    internal static JsonElement? SerializeStringResult(string? raw) =>
        raw is null ? null : JsonSerializer.SerializeToElement(raw, A2UiJsonSerializerContext.Default.String);

    private static string? JsonElementToString(JsonElement element) =>
        element.ValueKind switch
        {
            JsonValueKind.Null or JsonValueKind.Undefined => null,
            JsonValueKind.String => element.GetString(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => element.GetRawText(),
        };

    /// <summary>
    /// Create a registry pre-loaded with the 13 A2UI Basic Catalog v1 functions
    /// (<c>formatString</c> is handled separately by the expression parser).
    /// Use <see cref="FunctionRegistryExtensions.RegisterExtendedHelpers(FunctionRegistryBuilder)"/>
    /// to opt into non-Basic helper functions.
    /// </summary>
    public static FunctionRegistry CreateDefault(ILoggerFactory? loggerFactory = null) =>
        FunctionRegistryBuilder.CreateDefault(loggerFactory).Build();
}

/// <summary>
/// Builder for constructing immutable <see cref="FunctionRegistry"/> instances.
/// </summary>
public sealed class FunctionRegistryBuilder
{
    private readonly Dictionary<
        string,
        Func<IReadOnlyDictionary<string, string?>, FunctionEvaluationContext?, string?>
    > _functions = [];
    private ILoggerFactory? _loggerFactory;

    /// <summary>
    /// Creates a new builder pre-loaded with the 13 A2UI Basic Catalog v1 functions.
    /// </summary>
    /// <param name="loggerFactory">Optional logger factory passed to the built registry.</param>
    /// <returns>A builder initialized with Basic Catalog v1 functions.</returns>
    public static FunctionRegistryBuilder CreateDefault(ILoggerFactory? loggerFactory = null) =>
        new FunctionRegistryBuilder()
            .WithLoggerFactory(loggerFactory)
            .RegisterBasicCatalog();

    /// <summary>
    /// Registers the 13 A2UI Basic Catalog v1 functions (replacing any existing entries with the same names).
    /// </summary>
    /// <returns>This builder instance for chaining.</returns>
    public FunctionRegistryBuilder RegisterBasicCatalog() =>
        this
            // Formatting
            .RegisterOrReplace("formatNumber", BuiltInFunctions.FormatNumber)
            .RegisterOrReplace("formatCurrency", BuiltInFunctions.FormatCurrency)
            .RegisterOrReplace("formatDate", BuiltInFunctions.FormatDate)
            .RegisterOrReplace("pluralize", static (args, ctx) => BuiltInFunctions.Pluralize(args, ctx))
            // Logical
            .RegisterOrReplace("and", BuiltInFunctions.And)
            .RegisterOrReplace("or", BuiltInFunctions.Or)
            .RegisterOrReplace("not", BuiltInFunctions.Not)
            // Validation
            .RegisterOrReplace("required", BuiltInFunctions.Required)
            .RegisterOrReplace("email", BuiltInFunctions.Email)
            .RegisterOrReplace("regex", BuiltInFunctions.RegexMatch)
            .RegisterOrReplace("length", BuiltInFunctions.Length)
            .RegisterOrReplace("numeric", BuiltInFunctions.Numeric)
            // Void
            .RegisterOrReplace("openUrl", static (args, ctx) => BuiltInFunctions.OpenUrl(args, ctx));

    /// <summary>Register a named function. Returns this for chaining.</summary>
    public FunctionRegistryBuilder Register(string name, Func<IReadOnlyDictionary<string, string?>, string?> fn)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(fn);
        return this.Register(name, (args, _) => fn(args));
    }

    /// <summary>Register a named context-aware function. Returns this for chaining.</summary>
    public FunctionRegistryBuilder Register(
        string name,
        Func<IReadOnlyDictionary<string, string?>, FunctionEvaluationContext?, string?> fn
    )
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(fn);
        if (!this._functions.TryAdd(name, fn))
        {
            throw new ArgumentException($"Function '{name}' is already registered.", nameof(name));
        }

        return this;
    }

    /// <summary>Register or replace a named function. Returns this for chaining.</summary>
    public FunctionRegistryBuilder RegisterOrReplace(string name, Func<IReadOnlyDictionary<string, string?>, string?> fn)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(fn);
        return this.RegisterOrReplace(name, (args, _) => fn(args));
    }

    /// <summary>Register or replace a named context-aware function. Returns this for chaining.</summary>
    public FunctionRegistryBuilder RegisterOrReplace(
        string name,
        Func<IReadOnlyDictionary<string, string?>, FunctionEvaluationContext?, string?> fn
    )
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(fn);
        this._functions[name] = fn;
        return this;
    }

    /// <summary>Set the logger factory used when building the registry.</summary>
    public FunctionRegistryBuilder WithLoggerFactory(ILoggerFactory? loggerFactory)
    {
        this._loggerFactory = loggerFactory;
        return this;
    }

    /// <summary>Build the immutable <see cref="FunctionRegistry"/>.</summary>
    public FunctionRegistry Build() => new(this._functions, this._loggerFactory?.CreateLogger<FunctionRegistry>());
}

internal static partial class FunctionLog
{
    [LoggerMessage(EventId = 1, Level = LogLevel.Warning, Message = "Unknown function: {FunctionName}")]
    public static partial void UnknownFunction(ILogger logger, string functionName);

    [LoggerMessage(EventId = 2, Level = LogLevel.Warning, Message = "Error evaluating '{FunctionName}'")]
    public static partial void ErrorEvaluatingFunction(ILogger logger, string functionName, Exception exception);
}
