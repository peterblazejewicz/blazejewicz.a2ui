using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Blazejewicz.A2Ui.Core;

namespace Blazejewicz.A2Ui.Gallery.Shared.Corpus;

/// <summary>
/// Discovers and normalizes all golden A2UI gallery JSON examples under
/// <c>Specs/minimal</c>, <c>Specs/basic</c>, and <c>Specs/v1_0/basic</c>.
/// </summary>
public static class GalleryCorpusLoader
{
    private const string LegacyBasicCatalogId = "https://a2ui.org/specification/v0_9/basic_catalog.json";
    private const string LegacyMinimalCatalogId = "https://a2ui.org/specification/v0_9/catalogs/minimal/minimal_catalog.json";

    /// <summary>Loads all golden gallery examples from the output <c>Specs/</c> directory.</summary>
    public static IReadOnlyList<GalleryExampleItem> LoadAll() =>
        LoadAll(Path.Combine(AppContext.BaseDirectory, "Specs"));

    /// <summary>Loads all golden gallery examples from <paramref name="specsDirectory"/>.</summary>
    public static IReadOnlyList<GalleryExampleItem> LoadAll(string specsDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(specsDirectory);
        List<GalleryExampleItem> items = [];

        LoadFromDirectory(
            Path.Combine(specsDirectory, "minimal"),
            relativePrefix: "minimal",
            isBasic: false,
            protocolVersion: A2UiProtocol.Version091,
            items
        );
        LoadFromDirectory(
            Path.Combine(specsDirectory, "basic"),
            relativePrefix: "basic",
            isBasic: true,
            protocolVersion: A2UiProtocol.Version091,
            items
        );
        LoadFromDirectory(
            Path.Combine(specsDirectory, "v1_0", "basic"),
            relativePrefix: "v1_0/basic",
            isBasic: true,
            protocolVersion: "v1.0",
            items
        );

        return items;
    }

    private static void LoadFromDirectory(
        string directory,
        string relativePrefix,
        bool isBasic,
        string protocolVersion,
        List<GalleryExampleItem> items
    )
    {
        if (!Directory.Exists(directory))
        {
            return;
        }

        string[] files = Directory.GetFiles(directory, "*.json");
        Array.Sort(files, StringComparer.OrdinalIgnoreCase);

        foreach (string filePath in files)
        {
            GalleryExampleItem? entry = LoadFile(filePath, relativePrefix, isBasic, protocolVersion);
            if (entry is not null)
            {
                items.Add(entry);
            }
        }
    }

    private static GalleryExampleItem? LoadFile(
        string filePath,
        string relativePrefix,
        bool isBasic,
        string protocolVersion
    )
    {
        string json = File.ReadAllText(filePath);
        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;

        List<string> rawMessages = [];
        string? description = null;

        if (root.ValueKind == JsonValueKind.Array)
        {
            ExtractRawMessages(root, rawMessages);
        }
        else if (root.ValueKind == JsonValueKind.Object)
        {
            if (root.TryGetProperty("description", out JsonElement descEl) && descEl.ValueKind == JsonValueKind.String)
            {
                description = descEl.GetString();
            }

            if (root.TryGetProperty("messages", out JsonElement messagesEl) && messagesEl.ValueKind == JsonValueKind.Array)
            {
                ExtractRawMessages(messagesEl, rawMessages);
            }
            else
            {
                return null;
            }
        }
        else
        {
            return null;
        }

        if (rawMessages.Count == 0)
        {
            return null;
        }

        string filename = Path.GetFileName(filePath);
        string surfaceId = Path.GetFileNameWithoutExtension(filePath);

        bool hasCreate = false;
        foreach (string raw in rawMessages)
        {
            try
            {
                using JsonDocument messageDoc = JsonDocument.Parse(raw);
                if (
                    messageDoc.RootElement.TryGetProperty("createSurface", out JsonElement createSurface)
                    && createSurface.ValueKind == JsonValueKind.Object
                )
                {
                    hasCreate = true;
                    if (
                        createSurface.TryGetProperty("surfaceId", out JsonElement sid)
                        && sid.ValueKind == JsonValueKind.String
                    )
                    {
                        surfaceId = sid.GetString() ?? surfaceId;
                    }

                    break;
                }
            }
            catch (JsonException)
            {
                // Leave malformed message untouched so surface diagnostics capture it.
            }
        }

        if (!hasCreate && protocolVersion is not ("v1.0" or A2UiProtocol.Version10))
        {
            string catalogId = isBasic ? LegacyBasicCatalogId : LegacyMinimalCatalogId;
            rawMessages.Insert(0, BuildSynthesizedCreateSurfaceJson(surfaceId, catalogId));
        }

        return new GalleryExampleItem(
            Id: surfaceId,
            Name: $"{relativePrefix}/{filename}",
            Title: DeriveTitleFromFilename(filename),
            Filename: filename,
            Description: description ?? $"Source: {filename}",
            ProtocolVersion: protocolVersion,
            IsBasic: isBasic,
            RawJsonMessages: rawMessages
        );
    }

    private static string BuildSynthesizedCreateSurfaceJson(string surfaceId, string catalogId)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("version", A2UiProtocol.Version09);
            writer.WritePropertyName("createSurface");
            writer.WriteStartObject();
            writer.WriteString("surfaceId", surfaceId);
            writer.WriteString("catalogId", catalogId);
            writer.WriteEndObject();
            writer.WriteEndObject();
        }

        return System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void ExtractRawMessages(JsonElement arrayEl, List<string> rawMessages)
    {
        foreach (JsonElement el in arrayEl.EnumerateArray())
        {
            rawMessages.Add(el.GetRawText());
        }
    }

    private static string DeriveTitleFromFilename(string filename)
    {
        string stem = Path.GetFileNameWithoutExtension(filename);
        string[] words = stem.Split(['_', '-'], StringSplitOptions.RemoveEmptyEntries);

        if (words.Length > 1 && words[0].All(char.IsDigit))
        {
            words = words[1..];
        }

        return string.Join(
            ' ',
            words.Select(static w =>
                string.IsNullOrEmpty(w) ? w : char.ToUpper(w[0], CultureInfo.InvariantCulture) + w[1..]
            )
        );
    }
}

/// <summary>AOT-safe <see cref="JsonSerializerContext"/> for gallery corpus serialization.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(GalleryExampleItem[]))]
[JsonSerializable(typeof(IReadOnlyList<GalleryExampleItem>))]
public sealed partial class GalleryJsonContext : JsonSerializerContext;
