using System.Globalization;
using System.Text.Json;
using Blazejewicz.A2Ui.Blazor.Gallery.Client.Services;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Messages;

namespace Blazejewicz.A2Ui.Blazor.Gallery.Services;

/// <summary>
/// Loads normalized A2UI golden specification examples from the linked <c>Specs/</c> directory on disk.
/// Mirrors <c>A2Ui.Avalonia.Gallery.Services.GalleryDataLoader</c> normalization across v0.9, v0.9.1, and v1.0.
/// </summary>
public sealed class FileGalleryExampleSource(ILogger<FileGalleryExampleSource> logger) : IGalleryExampleSource
{
    private static readonly JsonSerializerOptions s_jsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        AllowOutOfOrderMetadataProperties = true,
    };

    private readonly ILogger<FileGalleryExampleSource> _logger = logger;

    /// <inheritdoc />
    public async Task<IReadOnlyList<GalleryExampleItem>> LoadAsync(CancellationToken ct = default)
    {
        List<GalleryExampleItem> items = [];
        string specsDir = Path.Combine(AppContext.BaseDirectory, "Specs");

        await this.LoadFromDirectoryAsync(Path.Combine(specsDir, "minimal"), isBasic: false, "v0.9.1", items, ct)
            .ConfigureAwait(false);
        await this.LoadFromDirectoryAsync(Path.Combine(specsDir, "basic"), isBasic: true, "v0.9.1", items, ct)
            .ConfigureAwait(false);
        await this.LoadFromDirectoryAsync(Path.Combine(specsDir, "v1_0", "basic"), isBasic: true, "v1.0", items, ct)
            .ConfigureAwait(false);

        return items;
    }

    private async Task LoadFromDirectoryAsync(
        string directory,
        bool isBasic,
        string protocolVersion,
        List<GalleryExampleItem> items,
        CancellationToken ct
    )
    {
        if (!Directory.Exists(directory))
        {
            FileGalleryLog.SpecsDirectoryNotFound(this._logger, directory);
            return;
        }

        string[] files = Directory.GetFiles(directory, "*.json");
        Array.Sort(files, StringComparer.OrdinalIgnoreCase);

        foreach (string filePath in files)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                GalleryExampleItem? item = await LoadFileAsync(filePath, isBasic, protocolVersion, ct)
                    .ConfigureAwait(false);
                if (item is not null)
                {
                    items.Add(item);
                }
            }
            catch (JsonException ex)
            {
                FileGalleryLog.MalformedJsonSkipped(this._logger, ex, filePath);
            }
            catch (IOException ex)
            {
                FileGalleryLog.FileReadFailed(this._logger, ex, filePath);
            }
        }
    }

    private static async Task<GalleryExampleItem?> LoadFileAsync(
        string filePath,
        bool isBasic,
        string protocolVersion,
        CancellationToken ct
    )
    {
        string json = await File.ReadAllTextAsync(filePath, ct).ConfigureAwait(false);
        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;

        List<string> rawMessages = [];
        string? description = null;

        if (root.ValueKind == JsonValueKind.Array)
        {
            ExtractRawMessages(root, rawMessages);
        }
        else
        {
            if (root.TryGetProperty("description", out JsonElement descEl))
            {
                description = descEl.GetString();
            }

            if (
                root.TryGetProperty("messages", out JsonElement messagesEl)
                && messagesEl.ValueKind == JsonValueKind.Array
            )
            {
                ExtractRawMessages(messagesEl, rawMessages);
            }
            else
            {
                return null;
            }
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
                using JsonDocument mDoc = JsonDocument.Parse(raw);
                if (
                    mDoc.RootElement.TryGetProperty("createSurface", out JsonElement cs)
                    && cs.ValueKind == JsonValueKind.Object
                )
                {
                    hasCreate = true;
                    if (cs.TryGetProperty("surfaceId", out JsonElement sid) && sid.ValueKind == JsonValueKind.String)
                    {
                        surfaceId = sid.GetString() ?? surfaceId;
                    }

                    break;
                }
            }
            catch (JsonException)
            {
                // Leave malformed message untouched so the surface diagnostics capture it.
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

        return new GalleryExampleItem(
            Id: surfaceId,
            Title: DeriveTitleFromFilename(filename),
            Filename: filename,
            Description: description ?? $"Source: {filename}",
            ProtocolVersion: protocolVersion,
            IsBasic: isBasic,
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
            words.Select(w =>
                string.IsNullOrEmpty(w) ? w : char.ToUpper(w[0], CultureInfo.InvariantCulture) + w[1..]
            )
        );
    }
}

internal static partial class FileGalleryLog
{
    [LoggerMessage(EventId = 1, Level = LogLevel.Warning, Message = "Specs directory not found: {Directory}")]
    public static partial void SpecsDirectoryNotFound(ILogger logger, string directory);

    [LoggerMessage(EventId = 2, Level = LogLevel.Warning, Message = "Skipping malformed JSON: {FilePath}")]
    public static partial void MalformedJsonSkipped(ILogger logger, Exception ex, string filePath);

    [LoggerMessage(EventId = 3, Level = LogLevel.Warning, Message = "Cannot read file: {FilePath}")]
    public static partial void FileReadFailed(ILogger logger, Exception ex, string filePath);
}
