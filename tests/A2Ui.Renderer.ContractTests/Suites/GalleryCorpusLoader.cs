using System.Text.Json;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Messages;

namespace Blazejewicz.A2Ui.Renderer.ContractTests.Suites;

/// <summary>
/// Normalized golden gallery specification example loaded from <c>Specs/</c>.
/// </summary>
/// <param name="Id">Surface identifier extracted from <c>createSurface</c>, or the filename stem.</param>
/// <param name="Name">Unique display name for contract test discovery (e.g., <c>v1_0/basic/flight-status.json</c>).</param>
/// <param name="ProtocolVersion">Protocol version label (<c>v0.9.1</c> or <c>v1.0</c>).</param>
/// <param name="IsBasic"><see langword="true"/> for Basic Catalog examples; <see langword="false"/> for legacy minimal examples.</param>
/// <param name="Filename">Example JSON filename.</param>
/// <param name="RawJsonMessages">Ordered A2UI wire JSON envelopes ready for replay.</param>
public sealed record GalleryCorpusEntry(
    string Id,
    string Name,
    string ProtocolVersion,
    bool IsBasic,
    string Filename,
    IReadOnlyList<string> RawJsonMessages
);

/// <summary>
/// Discovers and normalizes all golden A2UI gallery JSON examples under
/// <c>Specs/minimal</c>, <c>Specs/basic</c>, and <c>Specs/v1_0/basic</c>.
/// Mirrors <c>FileGalleryExampleSource</c> normalization across v0.9, v0.9.1, and v1.0.
/// </summary>
public static class GalleryCorpusLoader
{
    private static readonly JsonSerializerOptions s_jsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        AllowOutOfOrderMetadataProperties = true,
    };

    /// <summary>
    /// Loads all golden gallery examples from the output <c>Specs/</c> directory.
    /// </summary>
    public static IReadOnlyList<GalleryCorpusEntry> LoadAll() =>
        LoadAll(Path.Combine(AppContext.BaseDirectory, "Specs"));

    /// <summary>
    /// Loads all golden gallery examples from the specified <paramref name="specsDirectory"/>.
    /// </summary>
    public static IReadOnlyList<GalleryCorpusEntry> LoadAll(string specsDirectory)
    {
        List<GalleryCorpusEntry> items = [];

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
        List<GalleryCorpusEntry> items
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
            GalleryCorpusEntry? entry = LoadFile(filePath, relativePrefix, isBasic, protocolVersion);
            if (entry is not null)
            {
                items.Add(entry);
            }
        }
    }

    private static GalleryCorpusEntry? LoadFile(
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
        if (root.ValueKind == JsonValueKind.Array)
        {
            ExtractRawMessages(root, rawMessages);
        }
        else if (
            root.ValueKind == JsonValueKind.Object
            && root.TryGetProperty("messages", out JsonElement messagesEl)
            && messagesEl.ValueKind == JsonValueKind.Array
        )
        {
            ExtractRawMessages(messagesEl, rawMessages);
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
            string catalogId = isBasic
                ? "https://a2ui.org/specification/v0_9/basic_catalog.json"
                : "https://a2ui.org/specification/v0_9/catalogs/minimal/minimal_catalog.json";

            A2UiMessage createMsg = new()
            {
                Version = A2UiProtocol.Version09,
                CreateSurface = new CreateSurface { SurfaceId = surfaceId, CatalogId = catalogId },
            };
            rawMessages.Insert(0, JsonSerializer.Serialize(createMsg, s_jsonOptions));
        }

        return new GalleryCorpusEntry(
            Id: surfaceId,
            Name: $"{relativePrefix}/{filename}",
            ProtocolVersion: protocolVersion,
            IsBasic: isBasic,
            Filename: filename,
            RawJsonMessages: rawMessages
        );
    }

    private static void ExtractRawMessages(JsonElement arrayEl, List<string> rawMessages)
    {
        foreach (JsonElement el in arrayEl.EnumerateArray())
        {
            rawMessages.Add(el.GetRawText());
        }
    }
}
