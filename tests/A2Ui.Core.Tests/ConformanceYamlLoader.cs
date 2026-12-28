using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Blazejewicz.A2Ui.Core.Tests;

/// <summary>
/// Shared YAML loader for upstream <c>conformance/core/*.yaml</c> suites.
/// Converts YAML representation nodes directly into cloned <see cref="JsonElement"/> values
/// with a 128-level nesting limit.
/// </summary>
internal static class ConformanceYamlLoader
{
    private static readonly JsonDocumentOptions s_docOptions = new() { MaxDepth = 128 };
    private static readonly JsonWriterOptions s_writerOptions = new() { MaxDepth = 128 };

    /// <summary>Locates the repository root directory containing <c>A2Ui.slnx</c>.</summary>
    public static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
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

    /// <summary>Loads all sequence entries from <c>conformance/core/{fileName}</c> as cloned <see cref="JsonElement"/> objects.</summary>
    public static IReadOnlyList<JsonElement> LoadCoreSuite(string fileName)
    {
        ArgumentException.ThrowIfNullOrEmpty(fileName);
        string path = Path.Combine(FindRepoRoot(), "conformance", "core", fileName);
        var yaml = new YamlStream();
        using var reader = new StringReader(File.ReadAllText(path));
        yaml.Load(reader);

        var rootSeq = (YamlSequenceNode)yaml.Documents[0].RootNode;
        var cases = new List<JsonElement>(rootSeq.Children.Count);
        foreach (YamlNode item in rootSeq.Children)
        {
            cases.Add(YamlNodeToJsonElement(item));
        }

        return cases;
    }

    /// <summary>Loads a <c>conformance/core/{fileName}</c> suite into xUnit <see cref="TheoryData{T1, T2}"/> pairs of (caseName, rawJson).</summary>
    public static TheoryData<string, string> LoadCoreTheoryData(string fileName, Func<JsonElement, bool>? predicate = null)
    {
        var data = new TheoryData<string, string>();
        foreach (JsonElement testCase in LoadCoreSuite(fileName))
        {
            if (predicate is null || predicate(testCase))
            {
                data.Add(testCase.GetProperty("name").GetString()!, testCase.GetRawText());
            }
        }

        return data;
    }

    /// <summary>Converts a <see cref="YamlNode"/> into a cloned <see cref="JsonElement"/>.</summary>
    public static JsonElement YamlNodeToJsonElement(YamlNode node)
    {
        using var ms = new MemoryStream();
        using (var writer = new Utf8JsonWriter(ms, s_writerOptions))
        {
            WriteYamlNode(writer, node);
        }

        using var doc = JsonDocument.Parse(ms.ToArray(), s_docOptions);
        return doc.RootElement.Clone();
    }

    private static void WriteYamlNode(Utf8JsonWriter writer, YamlNode node)
    {
        switch (node)
        {
            case YamlScalarNode scalar:
                WriteYamlScalar(writer, scalar);
                break;

            case YamlSequenceNode seq:
                writer.WriteStartArray();
                foreach (YamlNode child in seq.Children)
                {
                    WriteYamlNode(writer, child);
                }

                writer.WriteEndArray();
                break;

            case YamlMappingNode map:
                writer.WriteStartObject();
                foreach (KeyValuePair<YamlNode, YamlNode> kvp in map.Children)
                {
                    string key = ((YamlScalarNode)kvp.Key).Value ?? "";
                    writer.WritePropertyName(key);
                    WriteYamlNode(writer, kvp.Value);
                }

                writer.WriteEndObject();
                break;
        }
    }

    private static void WriteYamlScalar(Utf8JsonWriter writer, YamlScalarNode scalar)
    {
        if (
            scalar.Style
            is ScalarStyle.SingleQuoted
                or ScalarStyle.DoubleQuoted
                or ScalarStyle.Literal
                or ScalarStyle.Folded
        )
        {
            writer.WriteStringValue(scalar.Value ?? "");
            return;
        }

        string? val = scalar.Value;
        if (val is null or "" or "null" or "Null" or "NULL" or "~")
        {
            writer.WriteNullValue();
        }
        else if (val is "true" or "True" or "TRUE")
        {
            writer.WriteBooleanValue(true);
        }
        else if (val is "false" or "False" or "FALSE")
        {
            writer.WriteBooleanValue(false);
        }
        else if (long.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out long l))
        {
            writer.WriteNumberValue(l);
        }
        else if (
            double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out double d)
            && !double.IsInfinity(d)
            && !double.IsNaN(d)
        )
        {
            writer.WriteNumberValue(d);
        }
        else
        {
            writer.WriteStringValue(val);
        }
    }
}
