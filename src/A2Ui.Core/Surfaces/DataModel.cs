using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Messages;

namespace Blazejewicz.A2Ui.Core.Surfaces;

/// <summary>
/// Per-surface data model store.
/// Resolves DynamicValue paths against the stored state.
/// Applies UpdateDataModel messages using JSON Pointer set/delete semantics.
/// </summary>
/// <remarks>
/// <see cref="DataModel"/> is not thread-safe. Mutations (<see cref="Apply(string?, JsonElement?, bool)"/>,
/// <see cref="SetSnapshot"/>, <see cref="Delete"/>) and reads (<see cref="Resolve(DynamicValue?)"/>,
/// <see cref="GetArrayLength"/>, <see cref="ToJson"/>, <see cref="TopLevelKeys"/>) must not race, and in UI hosts
/// must be serialized onto the owning host/UI thread (for example, Avalonia <c>Dispatcher.UIThread</c> or Blazor
/// <c>InvokeAsync</c>).
/// </remarks>
public sealed class DataModel : IDisposable
{
    private const int MaxArrayIndex = 10000;

    private static readonly string[] s_forbiddenSegments = ["__proto__", "constructor", "prototype"];
    private static readonly JsonSerializerOptions s_compactOptions = new();
    private static readonly JsonSerializerOptions s_indentedOptions = new() { WriteIndented = true };

    /// <summary>Cached <see cref="JsonElement"/> representing JSON <c>null</c>.</summary>
    public static JsonElement NullElement { get; } = CreateNullElement();

    private readonly List<Subscription> _subscriptions = [];
    private JsonNode _root = new JsonObject();

    private sealed class Subscription(string normalizedPath, Action<JsonElement?> listener, List<Subscription> owner) : IDisposable
    {
        public string NormalizedPath { get; } = normalizedPath;
        public Action<JsonElement?> Listener { get; } = listener;
        public bool IsActive { get; private set; } = true;

        public void Deactivate() => this.IsActive = false;

        public void Dispose()
        {
            if (this.IsActive)
            {
                this.IsActive = false;
                owner.Remove(this);
            }
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (Subscription sub in this._subscriptions)
        {
            sub.Deactivate();
        }

        this._subscriptions.Clear();
    }

    private static JsonElement CreateNullElement()
    {
        using var doc = JsonDocument.Parse("null");
        return doc.RootElement.Clone();
    }

    /// <summary>
    /// Snapshot of the top-level keys currently present in the data model root.
    /// Returns an empty collection when the root is not a JSON object.
    /// Not thread-safe — callers must synchronize with concurrent
    /// <see cref="Apply(UpdateDataModel, bool)"/> / <see cref="SetSnapshot"/> invocations (matches the
    /// rest of <see cref="DataModel"/>: mutation and enumeration must not race).
    /// </summary>
    public IReadOnlyCollection<string> TopLevelKeys =>
        this._root is JsonObject obj ? [.. obj.Select(kvp => kvp.Key)] : [];

    /// <summary>
    /// Split a JSON Pointer path into unescaped segments per RFC 6901,
    /// normalizing leading, trailing, and consecutive slashes.
    /// Order matters: ~1 → / before ~0 → ~.
    /// </summary>
    private static string[] SplitPath(string path) =>
        [.. path.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(UnescapeSegment)];

    private static void ValidateSegments(string[] segments)
    {
        foreach (string segment in segments)
        {
            if (Array.IndexOf(s_forbiddenSegments, segment) >= 0)
            {
                throw new JsonException($"Forbidden path segment '{segment}' in JSON Pointer path.");
            }
        }
    }

    internal static string NormalizePointer(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return "/";
        }

        string[] rawSegments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return rawSegments.Length == 0 ? "/" : "/" + string.Join('/', rawSegments);
    }

    private static bool PathsOverlapAtSegmentBoundary(string watchedNormalized, string mutatedNormalized)
    {
        if (watchedNormalized == "/" || mutatedNormalized == "/")
        {
            return true;
        }

        if (string.Equals(watchedNormalized, mutatedNormalized, StringComparison.Ordinal))
        {
            return true;
        }

        if (
            watchedNormalized.Length > mutatedNormalized.Length
            && watchedNormalized.StartsWith(mutatedNormalized, StringComparison.Ordinal)
            && watchedNormalized[mutatedNormalized.Length] == '/'
        )
        {
            return true;
        }

        return mutatedNormalized.Length > watchedNormalized.Length
            && mutatedNormalized.StartsWith(watchedNormalized, StringComparison.Ordinal)
            && mutatedNormalized[watchedNormalized.Length] == '/';
    }

    private List<(Subscription Sub, bool WasPresent, JsonNode? Before)> CaptureAffectedSubscriptions(string mutatedNormalized)
    {
        List<(Subscription, bool, JsonNode?)> captured = [];
        for (int i = 0; i < this._subscriptions.Count; i++)
        {
            Subscription sub = this._subscriptions[i];
            if (!sub.IsActive || !PathsOverlapAtSegmentBoundary(sub.NormalizedPath, mutatedNormalized))
            {
                continue;
            }

            string[] segs = sub.NormalizedPath == "/" ? [] : SplitPath(sub.NormalizedPath);
            bool wasPresent = this.TryResolveNode(segs, out JsonNode? node);
            captured.Add((sub, wasPresent, wasPresent ? node?.DeepClone() : null));
        }

        return captured;
    }

    private void NotifyAffectedSubscriptions(List<(Subscription Sub, bool WasPresent, JsonNode? Before)> captured)
    {
        foreach ((Subscription sub, bool wasPresent, JsonNode? before) in captured)
        {
            if (!sub.IsActive)
            {
                continue;
            }

            string[] segs = sub.NormalizedPath == "/" ? [] : SplitPath(sub.NormalizedPath);
            bool isPresent = this.TryResolveNode(segs, out JsonNode? after);

            bool changed = wasPresent != isPresent || (isPresent && !JsonNode.DeepEquals(before, after));
            if (!changed)
            {
                continue;
            }

            sub.Listener(isPresent ? JsonNodeToElement(after) : null);
        }
    }

    private static JsonElement JsonNodeToElement(JsonNode? node)
    {
        if (node is null)
        {
            return NullElement;
        }

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            node.WriteTo(writer);
        }

        using var doc = JsonDocument.Parse(stream.GetBuffer().AsMemory(0, (int)stream.Length));
        return doc.RootElement.Clone();
    }

    /// <summary>
    /// Returns true if <paramref name="segment"/> matches RFC 6901 §4 array index grammar:
    /// "0" or a non-empty sequence of ASCII digits not starting with '0'.
    /// </summary>
    private static bool IsArrayIndexSyntax(string segment)
    {
        if (segment.Length == 0)
        {
            return false;
        }

        if (segment.Length == 1)
        {
            return segment[0] is >= '0' and <= '9';
        }

        if (segment[0] is < '1' or > '9')
        {
            return false;
        }

        for (int i = 1; i < segment.Length; i++)
        {
            if (segment[i] is < '0' or > '9')
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Parses a valid RFC 6901 array index within <see cref="MaxArrayIndex"/>.
    /// </summary>
    private static bool TryParseArrayIndex(string segment, out int index)
    {
        if (
            IsArrayIndexSyntax(segment)
            && int.TryParse(segment, NumberStyles.None, CultureInfo.InvariantCulture, out int parsed)
            && parsed <= MaxArrayIndex
        )
        {
            index = parsed;
            return true;
        }

        index = -1;
        return false;
    }

    private static string UnescapeSegment(string segment)
    {
        int tildeIdx = segment.IndexOf('~');
        if (tildeIdx < 0)
        {
            return segment;
        }

        var sb = new System.Text.StringBuilder(segment.Length);
        for (int i = 0; i < segment.Length; i++)
        {
            if (segment[i] != '~')
            {
                sb.Append(segment[i]);
                continue;
            }

            if (i + 1 >= segment.Length)
            {
                throw new FormatException($"Invalid JSON Pointer escape: trailing '~' in segment '{segment}'.");
            }

            char next = segment[i + 1];
            switch (next)
            {
                case '0':
                    sb.Append('~');
                    break;
                case '1':
                    sb.Append('/');
                    break;
                default:
                    throw new FormatException(
                        $"Invalid JSON Pointer escape '~{next}' in segment '{segment}'. Only ~0 and ~1 are valid (RFC 6901)."
                    );
            }

            i++; // skip the character after ~
        }

        return sb.ToString();
    }

    /// <summary>Serialize the current data model state to a JSON string.</summary>
    public string ToJson(bool indented = false) => this._root.ToJsonString(indented ? s_indentedOptions : s_compactOptions);

    /// <summary>
    /// Subscribes to changes affecting <paramref name="path"/> (exact match, ancestors, and descendants
    /// at segment boundaries). Duplicate subscriptions on the same path each fire independently.
    /// </summary>
    /// <param name="path">The RFC 6901 JSON Pointer path to watch.</param>
    /// <param name="listener">Callback invoked with the new JSON value, or <see langword="null"/> when deleted/absent.</param>
    /// <returns>An <see cref="IDisposable"/> handle that removes only this subscription.</returns>
    public IDisposable Subscribe(string path, Action<JsonElement?> listener)
    {
        ArgumentNullException.ThrowIfNull(listener);
        string[] segments = string.IsNullOrEmpty(path) ? [] : SplitPath(path);
        ValidateSegments(segments);

        string normalized = NormalizePointer(path);
        var subscription = new Subscription(normalized, listener, this._subscriptions);
        this._subscriptions.Add(subscription);
        return subscription;
    }

    /// <summary>
    /// Attempts to read the value at the specified RFC 6901 JSON Pointer path.
    /// Absent paths and JSON <c>null</c> placeholders (such as sparse-padded list slots) return <see langword="false"/>.
    /// </summary>
    /// <param name="path">The RFC 6901 JSON Pointer path to read.</param>
    /// <param name="value">When present and non-null, the cloned JSON value; otherwise, <see langword="default"/>.</param>
    /// <returns><see langword="true"/> if the path resolves to a non-null JSON value; otherwise, <see langword="false"/>.</returns>
    public bool TryGetValue(string path, out JsonElement value)
    {
        string[] segments = string.IsNullOrEmpty(path) ? [] : SplitPath(path);
        ValidateSegments(segments);

        if (this.TryResolveNode(segments, out JsonNode? node) && node is not null)
        {
            value = JsonNodeToElement(node);
            return true;
        }

        value = default;
        return false;
    }

    /// <summary>
    /// Replace the entire data model with the given JSON object.
    /// Throws <see cref="JsonException"/> if the snapshot is not a JSON object.
    /// </summary>
    public void SetSnapshot(JsonElement snapshot)
    {
        if (snapshot.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException($"Cannot set data model snapshot: expected JSON object, got {snapshot.ValueKind}.");
        }

        List<(Subscription, bool, JsonNode?)>? affected = this._subscriptions.Count > 0
            ? this.CaptureAffectedSubscriptions("/")
            : null;
        this._root = JsonObject.Create(snapshot.Clone()) ?? new JsonObject();
        if (affected is not null)
        {
            this.NotifyAffectedSubscriptions(affected);
        }
    }

    /// <summary>
    /// Deletes the property or array element at the specified JSON Pointer path.
    /// If path is null or "/", clears the entire data model.
    /// </summary>
    public void Delete(string? jsonPointer)
    {
        string[] segments = string.IsNullOrEmpty(jsonPointer) ? [] : SplitPath(jsonPointer);
        ValidateSegments(segments);

        List<(Subscription, bool, JsonNode?)>? affected = this._subscriptions.Count > 0
            ? this.CaptureAffectedSubscriptions(NormalizePointer(jsonPointer ?? "/"))
            : null;

        if (segments.Length == 0)
        {
            this._root = new JsonObject();
        }
        else
        {
            this.DeleteAtPath(segments, removeFromArray: true);
        }

        if (affected is not null)
        {
            this.NotifyAffectedSubscriptions(affected);
        }
    }

    /// <summary>
    /// Apply a single UpdateDataModel message.
    /// Null or "/" path → replace entire model.
    /// Null value → delete at path.
    /// </summary>
    public void Apply(UpdateDataModel update, bool deleteOnNull = false) =>
        this.Apply(update.Path, update.Value, deleteOnNull);

    /// <summary>
    /// Apply an update at the specified JSON pointer path.
    /// When <paramref name="deleteOnNull"/> is true, a JSON null value at a non-root path deletes the key/index.
    /// </summary>
    public void Apply(string? path, JsonElement? value, bool deleteOnNull = false)
    {
        bool isNullValue = value is null || (deleteOnNull && value.Value.ValueKind == JsonValueKind.Null);

        var segments = string.IsNullOrEmpty(path) ? [] : SplitPath(path);
        ValidateSegments(segments);

        List<(Subscription, bool, JsonNode?)>? affected = this._subscriptions.Count > 0
            ? this.CaptureAffectedSubscriptions(NormalizePointer(path ?? "/"))
            : null;

        // Null or root path → replace entire model with any JSON value, or reset to {}
        if (segments.Length == 0)
        {
            this._root = value is { } val && val.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined)
                ? JsonElementToJsonNode(val) ?? new JsonObject()
                : new JsonObject();
            if (affected is not null)
            {
                this.NotifyAffectedSubscriptions(affected);
            }
            return;
        }

        // Null value → delete at path
        if (isNullValue)
        {
            this.DeleteAtPath(segments, removeFromArray: value is null && deleteOnNull);
            if (affected is not null)
            {
                this.NotifyAffectedSubscriptions(affected);
            }
            return;
        }

        // Set value at path — supports both object keys and array indices
        JsonNode container = this._root;
        for (int i = 0; i < segments.Length - 1; i++)
        {
            string seg = segments[i];
            string nextSeg = segments[i + 1];
            bool nextIsIndex = IsArrayIndexSyntax(nextSeg);

            if (
                nextIsIndex
                && !TryParseArrayIndex(nextSeg, out _)
                && !(container is JsonObject existingObj && existingObj[seg] is JsonObject)
            )
            {
                throw new JsonException(
                    $"Cannot set path: array index '{nextSeg}' exceeds maximum allowed index ({MaxArrayIndex})."
                );
            }

            container = NavigateOrCreate(container, seg, createArray: nextIsIndex);
        }

        string lastSeg = segments[^1];
        JsonNode? newValue = JsonElementToJsonNode(value!.Value);

        if (container is JsonObject obj)
        {
            obj[lastSeg] = newValue;
        }
        else if (container is JsonArray arr)
        {
            if (!IsArrayIndexSyntax(lastSeg))
            {
                throw new JsonException(
                    $"Cannot set path: non-numeric segment '{lastSeg}' is not a valid index for a JsonArray parent."
                );
            }

            if (!TryParseArrayIndex(lastSeg, out int idx))
            {
                throw new JsonException(
                    $"Cannot set path: array index '{lastSeg}' exceeds maximum allowed index ({MaxArrayIndex})."
                );
            }

            while (arr.Count <= idx)
            {
                arr.Add(null);
            }

            arr[idx] = newValue;
        }
        else
        {
            // Reject leaf writes on a non-container node.
            throw new JsonException(
                $"Cannot set path: final segment '{lastSeg}' is not a valid index for a {container.GetType().Name} parent."
            );
        }

        if (affected is not null)
        {
            this.NotifyAffectedSubscriptions(affected);
        }
    }

    /// <summary>
    /// Get the number of elements in the array at the given JSON Pointer path,
    /// or -1 if the path does not point to an array.
    /// </summary>
    public int GetArrayLength(string path)
    {
        JsonNode? node = this.ResolvePath(path);
        return node is JsonArray arr ? arr.Count : -1;
    }

    /// <summary>
    /// Attempts to get the number of elements in the array at the given JSON Pointer path.
    /// </summary>
    /// <param name="path">The JSON Pointer path to resolve.</param>
    /// <param name="length">
    /// When this method returns <see langword="true"/>, the number of elements in the array;
    /// otherwise, <c>0</c>.
    /// </param>
    /// <returns>
    /// <see langword="true"/> if <paramref name="path"/> resolves to a JSON array;
    /// otherwise, <see langword="false"/>.
    /// </returns>
    public bool TryGetArrayLength(string path, out int length)
    {
        if (this.ResolvePath(path) is JsonArray arr)
        {
            length = arr.Count;
            return true;
        }

        length = 0;
        return false;
    }

    /// <summary>Resolve a DynamicValue. Returns null if path not found or FunctionCall.</summary>
    public string? Resolve(DynamicValue? value)
    {
        if (value is null)
        {
            return null;
        }

        return value.Match(
            onString: s => s.Value,
            onNumber: n => n.Value.ToString(CultureInfo.InvariantCulture),
            onBool: b => b.Value ? "true" : "false",
            onArray: a => this.ResolveArray(a, null),
            onPath: p => this.ResolvePathAsString(p.DataPath),
            onFunction: _ => null,
            onObject: o => this.ResolveObject(o.Value, null)
        );
    }

    /// <summary>
    /// Resolve a DynamicValue, scoping relative path references to <paramref name="basePath"/>.
    /// A <see cref="DynamicValue.PathValue"/> whose <c>DataPath</c> does not start with <c>/</c> is
    /// treated as relative and resolved against <c>basePath + "/" + path</c>. Absolute paths
    /// (leading <c>/</c>) and non-path values (strings, numbers, booleans, arrays, function
    /// calls) are unaffected by the scope. Pass <see langword="null"/> or an empty string to
    /// resolve at the root — identical to <see cref="Resolve(DynamicValue?)"/>.
    /// </summary>
    /// <remarks>
    /// Supports A2UI template Child Scope where children of a template instance resolve
    /// relative paths against the current iteration item.
    /// <paramref name="basePath"/> must be an absolute JSON Pointer (starting with <c>/</c>,
    /// e.g. <c>/items/0</c>) or null/empty; trailing slashes are tolerated.
    /// </remarks>
    /// <exception cref="ArgumentException">
    /// Thrown when <paramref name="basePath"/> is non-empty and does not start with <c>/</c>.
    /// </exception>
    public string? Resolve(DynamicValue? value, string? basePath)
    {
        if (string.IsNullOrEmpty(basePath))
        {
            return this.Resolve(value);
        }

        if (!basePath.StartsWith('/'))
        {
            throw new ArgumentException(
                $"basePath must be an absolute JSON Pointer starting with '/', got '{basePath}'.",
                nameof(basePath)
            );
        }

        if (value is null)
        {
            return null;
        }

        return value.Match(
            onString: s => s.Value,
            onNumber: n => n.Value.ToString(CultureInfo.InvariantCulture),
            onBool: b => b.Value ? "true" : "false",
            onArray: a => this.ResolveArray(a, basePath),
            onPath: p => this.ResolvePathAsString(this.ScopePath(p.DataPath, basePath)),
            onFunction: _ => null,
            onObject: o => this.ResolveObject(o.Value, basePath)
        );
    }

    /// <summary>
    /// Resolve a <see cref="DynamicValue"/> to its native <see cref="JsonElement"/> representation
    /// (preserving strings, numbers, booleans, arrays, objects, and <c>null</c> for missing paths),
    /// scoping relative path references to <paramref name="basePath"/>.
    /// Returns <see langword="null"/> when <paramref name="value"/> is <see langword="null"/> or a function call.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// Thrown when <paramref name="basePath"/> is non-empty and does not start with <c>/</c>.
    /// </exception>
    public JsonElement? ResolveJsonElement(DynamicValue? value, string? basePath = null)
    {
        if (!string.IsNullOrEmpty(basePath) && !basePath.StartsWith('/'))
        {
            throw new ArgumentException(
                $"basePath must be an absolute JSON Pointer starting with '/', got '{basePath}'.",
                nameof(basePath)
            );
        }

        if (value is null)
        {
            return null;
        }

        return value.Match<JsonElement?>(
            onString: s => JsonSerializer.SerializeToElement(s.Value, A2UiJsonSerializerContext.Default.String),
            onNumber: n => SerializeNumberToElement(n.Value),
            onBool: b => JsonSerializer.SerializeToElement(b.Value, A2UiJsonSerializerContext.Default.Boolean),
            onArray: a => this.ResolveArrayToElement(a, basePath),
            onPath: p => this.ResolvePathToElement(this.ScopePath(p.DataPath, basePath)),
            onFunction: _ => null,
            onObject: o => this.ResolveObjectToElement(o.Value, basePath)
        );
    }

    /// <summary>
    /// Serializes a <see cref="double"/> to a <see cref="JsonElement"/>, writing integral values as
    /// JSON integers (<see cref="long"/>) and fractional values as JSON floating-point numbers.
    /// </summary>
    internal static JsonElement SerializeNumberToElement(double d)
    {
        if (double.IsFinite(d) && Math.Truncate(d) == d && d is >= long.MinValue and <= long.MaxValue)
        {
            return JsonSerializer.SerializeToElement((long)d, A2UiJsonSerializerContext.Default.Int64);
        }

        return JsonSerializer.SerializeToElement(d, A2UiJsonSerializerContext.Default.Double);
    }

    private string ResolveObject(IReadOnlyDictionary<string, object?> dict, string? basePath)
    {
        var resolved = this.ResolveObjectValue(dict, basePath);
        return SerializeResolvedGraph(resolved);
    }

    private JsonElement ResolveObjectToElement(IReadOnlyDictionary<string, object?> dict, string? basePath)
    {
        var resolved = this.ResolveObjectValue(dict, basePath);
        return SerializeResolvedGraphToElement(resolved);
    }

    private object? ResolveObjectValue(object? val, string? basePath)
    {
        return val switch
        {
            null => null,
            DynamicValue.PathValue p => this.ResolvePathToElement(this.ScopePath(p.DataPath, basePath)),
            DynamicValue dv => this.ResolveJsonElement(dv, basePath),
            IReadOnlyDictionary<string, object?> d => d.ToDictionary(
                kvp => kvp.Key,
                kvp => this.ResolveObjectValue(kvp.Value, basePath)
            ),
            IEnumerable<object?> arr => arr.Select(item => this.ResolveObjectValue(item, basePath)).ToList(),
            _ => val,
        };
    }

    private string ResolveArray(DynamicValue.ArrayValue a, string? basePath)
    {
        List<object?> list = this.ResolveArrayItems(a, basePath);
        return SerializeResolvedGraph(list);
    }

    private JsonElement ResolveArrayToElement(DynamicValue.ArrayValue a, string? basePath)
    {
        List<object?> list = this.ResolveArrayItems(a, basePath);
        return SerializeResolvedGraphToElement(list);
    }

    private List<object?> ResolveArrayItems(DynamicValue.ArrayValue a, string? basePath)
    {
        var list = new List<object?>();
        foreach (var el in a.Value.EnumerateArray())
        {
            if (el.ValueKind == JsonValueKind.Object && el.TryGetProperty("@path", out var pEl) && pEl.ValueKind == JsonValueKind.String)
            {
                list.Add(this.ResolvePathToElement(this.ScopePath(pEl.GetString()!, basePath)));
            }
            else if (el.ValueKind == JsonValueKind.Object && el.TryGetProperty("path", out var v09PathEl) && v09PathEl.ValueKind == JsonValueKind.String && el.EnumerateObject().Count() == 1)
            {
                list.Add(this.ResolvePathToElement(this.ScopePath(v09PathEl.GetString()!, basePath)));
            }
            else
            {
                list.Add(ConvertJsonElement(el));
            }
        }

        return list;
    }

    private static string SerializeResolvedGraph(object? graph)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            WriteResolvedValue(writer, graph);
        }

        return System.Text.Encoding.UTF8.GetString(stream.GetBuffer(), 0, (int)stream.Length);
    }

    private static JsonElement SerializeResolvedGraphToElement(object? graph)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            WriteResolvedValue(writer, graph);
        }

        using var doc = JsonDocument.Parse(stream.GetBuffer().AsMemory(0, (int)stream.Length));
        return doc.RootElement.Clone();
    }

    internal static void WriteResolvedValue(Utf8JsonWriter writer, object? val)
    {
        switch (val)
        {
            case IReadOnlyDictionary<string, object?> dict:
                writer.WriteStartObject();
                foreach (var (k, v) in dict)
                {
                    writer.WritePropertyName(k);
                    WriteResolvedValue(writer, v);
                }

                writer.WriteEndObject();
                break;
            case System.Collections.IEnumerable seq when val is not string:
                writer.WriteStartArray();
                foreach (var item in seq)
                {
                    WriteResolvedValue(writer, item);
                }

                writer.WriteEndArray();
                break;
            default:
                WritePrimitiveOrElementValue(writer, val);
                break;
        }
    }

    internal static void WritePrimitiveOrElementValue(Utf8JsonWriter writer, object? val)
    {
        switch (val)
        {
            case null:
                writer.WriteNullValue();
                break;
            case string s:
                writer.WriteStringValue(s);
                break;
            case bool b:
                writer.WriteBooleanValue(b);
                break;
            case int i:
                writer.WriteNumberValue(i);
                break;
            case long l:
                writer.WriteNumberValue(l);
                break;
            case double d:
                writer.WriteNumberValue(d);
                break;
            case float f:
                writer.WriteNumberValue(f);
                break;
            case decimal dec:
                writer.WriteNumberValue(dec);
                break;
            case JsonElement je:
                je.WriteTo(writer);
                break;
            default:
                writer.WriteStringValue(val.ToString());
                break;
        }
    }

    private string ScopePath(string path, string? basePath)
    {
        if (string.IsNullOrEmpty(basePath) || path.StartsWith('/'))
        {
            return path;
        }

        string trimmedBase = basePath.TrimEnd('/');
        if (path.Length == 0 || path == ".")
        {
            return trimmedBase.Length == 0 ? "/" : trimmedBase;
        }

        return trimmedBase + "/" + path;
    }

    private static object? ConvertJsonElement(JsonElement el)
    {
        return el.ValueKind switch
        {
            JsonValueKind.Null => null,
            JsonValueKind.String => el.GetString(),
            JsonValueKind.Number => el.TryGetInt64(out var l) ? l : el.GetDouble(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => el.GetRawText(),
        };
    }

    private string? ResolvePathAsString(string path)
    {
        JsonNode? node = this.ResolvePath(path);
        return NodeToString(node);
    }

    private JsonElement ResolvePathToElement(string path) => JsonNodeToElement(this.ResolvePath(path));

    private bool TryResolveNode(string[] segments, out JsonNode? node)
    {
        node = this._root;

        foreach (string seg in segments)
        {
            if (node is JsonObject obj && obj.ContainsKey(seg))
            {
                node = obj[seg];
            }
            else if (node is JsonArray arr && TryParseArrayIndex(seg, out int idx) && idx < arr.Count)
            {
                node = arr[idx];
            }
            else
            {
                node = null;
                return false;
            }
        }

        return true;
    }

    private JsonNode? ResolvePath(string path)
    {
        var segments = SplitPath(path);
        ValidateSegments(segments);
        return this.TryResolveNode(segments, out JsonNode? node) ? node : null;
    }

    private static JsonNode NavigateOrCreate(JsonNode parent, string segment, bool createArray)
    {
        if (parent is JsonObject obj)
        {
            // Preserve existing container regardless of createArray hint
            if (obj[segment] is JsonObject or JsonArray)
            {
                return obj[segment]!;
            }

            // Reject traversing through a primitive value.
            if (obj[segment] is JsonValue)
            {
                throw new JsonException(
                    $"Cannot set path: cannot traverse path segment '{segment}' because value at this key is a primitive, not an object or array."
                );
            }

            // No container at this key — create based on hint
            JsonNode child = createArray ? new JsonArray() : new JsonObject();
            obj[segment] = child;
            return child;
        }

        if (parent is JsonArray arr)
        {
            if (!IsArrayIndexSyntax(segment))
            {
                throw new JsonException(
                    $"Cannot set path: non-numeric segment '{segment}' is not a valid index for a JsonArray parent."
                );
            }

            if (!TryParseArrayIndex(segment, out int idx))
            {
                throw new JsonException(
                    $"Cannot set path: array index '{segment}' exceeds maximum allowed index ({MaxArrayIndex})."
                );
            }

            while (arr.Count <= idx)
            {
                arr.Add(null);
            }

            if (arr[idx] is JsonObject or JsonArray)
            {
                return arr[idx]!;
            }

            // Reject traversing through a primitive value.
            if (arr[idx] is JsonValue)
            {
                throw new JsonException(
                    $"Cannot set path: cannot traverse array index '{segment}' because value at this index is a primitive, not an object or array."
                );
            }

            JsonNode child = createArray ? new JsonArray() : new JsonObject();
            arr[idx] = child;
            return child;
        }

        throw new JsonException(
            $"Cannot set path: cannot navigate segment '{segment}' on a {parent.GetType().Name} node. "
                + "Expected JsonObject or JsonArray as parent."
        );
    }

    private void DeleteAtPath(string[] segments, bool removeFromArray = false)
    {
        // Navigate to parent of the target — supports both object and array nodes
        JsonNode? current = this._root;
        for (int i = 0; i < segments.Length - 1; i++)
        {
            string seg = segments[i];
            if (current is JsonObject obj && obj.ContainsKey(seg))
            {
                current = obj[seg]!;
            }
            else if (
                current is JsonArray arr
                && TryParseArrayIndex(seg, out int idx)
                && idx < arr.Count
                && arr[idx] is not null
            )
            {
                current = arr[idx]!;
            }
            else
            {
                return; // path doesn't exist, nothing to delete
            }
        }

        // Remove the final segment from its parent
        string lastSeg = segments[^1];
        if (current is JsonObject parentObj)
        {
            parentObj.Remove(lastSeg);
        }
        else if (
            current is JsonArray parentArr
            && TryParseArrayIndex(lastSeg, out int lastIdx)
            && lastIdx < parentArr.Count
        )
        {
            if (removeFromArray)
            {
                parentArr.RemoveAt(lastIdx);
            }
            else
            {
                parentArr[lastIdx] = null;
            }
        }
    }

    private static JsonNode? JsonElementToJsonNode(JsonElement element)
    {
        JsonElement cloned = element.Clone();
        return cloned.ValueKind switch
        {
            JsonValueKind.Null or JsonValueKind.Undefined => null,
            JsonValueKind.Object => JsonObject.Create(cloned),
            JsonValueKind.Array => JsonArray.Create(cloned),
            _ => JsonValue.Create(cloned),
        };
    }

    private static string? NodeToString(JsonNode? node)
    {
        if (node is null)
        {
            return null;
        }

        if (node is JsonValue val)
        {
            if (val.TryGetValue<string>(out var s))
            {
                return s;
            }

            if (val.TryGetValue<double>(out var d))
            {
                return d.ToString(CultureInfo.InvariantCulture);
            }

            if (val.TryGetValue<bool>(out var b))
            {
                return b ? "true" : "false";
            }

            if (val.TryGetValue<int>(out var i))
            {
                return i.ToString(CultureInfo.InvariantCulture);
            }

            if (val.TryGetValue<long>(out var l))
            {
                return l.ToString(CultureInfo.InvariantCulture);
            }
        }

        // Objects and arrays: JSON stringify
        return node.ToJsonString();
    }
}
