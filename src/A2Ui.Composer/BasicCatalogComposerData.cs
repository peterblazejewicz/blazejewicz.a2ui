using System.Text.Json;
using Blazejewicz.A2Ui.Core;

namespace Blazejewicz.A2Ui.Composer;

/// <summary>
/// Provides Basic Catalog <c>v1</c> preview payloads (18 component usage snippets and 5 curated demos)
/// and additive merge helpers for custom <c>@catalogId</c> schemas, demos, and usages.
/// </summary>
public static class BasicCatalogComposerData
{
    private const string InlinePngDataUrl =
        "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=";

    private const string InlineWavDataUrl =
        "data:audio/wav;base64,UklGRiQAAABXQVZFZm10IBAAAAABAAEAQB8AAEAfAAABAAgAZGF0YQAAAAA=";

    private const string SampleVideoUrl = "https://example.com/sample-video.mp4";

    /// <summary>
    /// Creates a fresh list of the 5 curated Basic Catalog <c>v1</c> demo definitions with cloned JSON payloads.
    /// </summary>
    /// <returns>Freshly cloned <see cref="ComposerDemo"/> instances.</returns>
    public static IReadOnlyList<ComposerDemo> CreateDefaultDemos() =>
    [
        BuildInteractiveButtonDemo(),
        BuildProfileFormDemo(),
        BuildValidatedSignupDemo(),
        BuildWorkspaceTabsAndModalDemo(),
        BuildMediaShowcaseDemo(),
    ];

    /// <summary>
    /// Creates a fresh dictionary containing usage examples for all 18 Basic Catalog <c>v1</c> components.
    /// </summary>
    /// <returns>A dictionary keyed by component type name using ordinal comparison.</returns>
    public static IReadOnlyDictionary<string, ComposerComponentUsage> CreateDefaultComponentUsages() =>
        new Dictionary<string, ComposerComponentUsage>(StringComparer.Ordinal)
        {
            ["AudioPlayer"] = new(
                [
                    ParseElement(
                        $$"""{"id":"ap1","component":"AudioPlayer","url":"{{InlineWavDataUrl}}","description":"Silent sample audio clip"}"""
                    ),
                ]
            ),
            ["Button"] = new(
                [
                    ParseElement(
                        """{"id":"b1","component":"Button","child":"bl1","variant":"primary","action":{"event":{"name":"demo_click"}}}"""
                    ),
                    ParseElement("""{"id":"bl1","component":"Text","text":"Click me"}"""),
                ]
            ),
            ["Card"] = new(
                [
                    ParseElement("""{"id":"card1","component":"Card","child":"cardText1"}"""),
                    ParseElement("""{"id":"cardText1","component":"Text","text":"Card content"}"""),
                ]
            ),
            ["CheckBox"] = new(
                [
                    ParseElement(
                        """{"id":"cb1","component":"CheckBox","label":"Enable notifications","value":{"@path":"/enabled"}}"""
                    ),
                ],
                ParseElement("""{"enabled":true}""")
            ),
            ["ChoicePicker"] = new(
                [
                    ParseElement(
                        """{"id":"cp1","component":"ChoicePicker","label":"Select plan","options":[{"label":"Starter","value":"starter"},{"label":"Pro","value":"pro"}],"value":{"@path":"/plan"}}"""
                    ),
                ],
                ParseElement("""{"plan":["starter"]}""")
            ),
            ["Column"] = new(
                [
                    ParseElement("""{"id":"col1","component":"Column","children":["colItem1","colItem2"]}"""),
                    ParseElement("""{"id":"colItem1","component":"Text","text":"First row"}"""),
                    ParseElement("""{"id":"colItem2","component":"Text","text":"Second row"}"""),
                ]
            ),
            ["DateTimeInput"] = new(
                [
                    ParseElement(
                        """{"id":"dt1","component":"DateTimeInput","label":"Target date","enableDate":true,"value":{"@path":"/date"}}"""
                    ),
                ],
                ParseElement("""{"date":"2026-12-27"}""")
            ),
            ["Divider"] = new(
                [
                    ParseElement("""{"id":"div1","component":"Divider","axis":"horizontal"}"""),
                ]
            ),
            ["Icon"] = new(
                [
                    ParseElement("""{"id":"ic1","component":"Icon","name":"star"}"""),
                ]
            ),
            ["Image"] = new(
                [
                    ParseElement(
                        $$"""{"id":"img1","component":"Image","url":"{{InlinePngDataUrl}}","description":"Sample 1x1 PNG preview"}"""
                    ),
                ]
            ),
            ["List"] = new(
                [
                    ParseElement("""{"id":"list1","component":"List","children":["li1","li2"]}"""),
                    ParseElement("""{"id":"li1","component":"Text","text":"Alpha"}"""),
                    ParseElement("""{"id":"li2","component":"Text","text":"Beta"}"""),
                ]
            ),
            ["Modal"] = new(
                [
                    ParseElement("""{"id":"m1","component":"Modal","trigger":"mTrig","content":"mBody"}"""),
                    ParseElement("""{"id":"mTrig","component":"Button","child":"mTrigText","action":{"event":{"name":"open_modal"}}}"""),
                    ParseElement("""{"id":"mTrigText","component":"Text","text":"Open modal"}"""),
                    ParseElement("""{"id":"mBody","component":"Text","text":"Modal dialog content"}"""),
                ]
            ),
            ["Row"] = new(
                [
                    ParseElement("""{"id":"row1","component":"Row","children":["rowItem1","rowItem2"]}"""),
                    ParseElement("""{"id":"rowItem1","component":"Text","text":"Left"}"""),
                    ParseElement("""{"id":"rowItem2","component":"Text","text":"Right"}"""),
                ]
            ),
            ["Slider"] = new(
                [
                    ParseElement(
                        """{"id":"sl1","component":"Slider","label":"Volume","min":0,"max":100,"value":{"@path":"/volume"}}"""
                    ),
                ],
                ParseElement("""{"volume":60}""")
            ),
            ["Tabs"] = new(
                [
                    ParseElement(
                        """{"id":"tabs1","component":"Tabs","tabs":[{"title":"Overview","child":"tab1Body"},{"title":"Details","child":"tab2Body"}]}"""
                    ),
                    ParseElement("""{"id":"tab1Body","component":"Text","text":"Overview content"}"""),
                    ParseElement("""{"id":"tab2Body","component":"Text","text":"Detailed content"}"""),
                ]
            ),
            ["Text"] = new(
                [
                    ParseElement("""{"id":"t1","component":"Text","text":"Hello from A2UI!"}"""),
                ]
            ),
            ["TextField"] = new(
                [
                    ParseElement(
                        """{"id":"tf1","component":"TextField","label":"Full name","placeholder":"Enter your name","value":{"@path":"/name"}}"""
                    ),
                ],
                ParseElement("""{"name":"Ada Lovelace"}""")
            ),
            ["Video"] = new(
                [
                    ParseElement(
                        $$"""{"id":"vid1","component":"Video","url":"{{SampleVideoUrl}}","posterUrl":"{{InlinePngDataUrl}}"}"""
                    ),
                ]
            ),
        };

    /// <summary>
    /// Populates <paramref name="options"/> with the optional cloned Basic Catalog schema,
    /// the 5 curated default demos, and all 18 Basic Catalog <c>v1</c> component usages.
    /// </summary>
    /// <param name="options">Target Composer options instance to populate.</param>
    /// <param name="basicCatalogSchema">Optional Basic Catalog JSON schema to append (cloned).</param>
    /// <returns>The same <paramref name="options"/> instance for chaining.</returns>
    public static A2UiComposerOptions PopulateBasicCatalogDefaults(
        this A2UiComposerOptions options,
        JsonElement? basicCatalogSchema = null
    )
    {
        ArgumentNullException.ThrowIfNull(options);

        if (basicCatalogSchema is { } schema)
        {
            AppendSchemaIfAbsent(options.Catalogs, schema);
        }

        foreach (ComposerDemo demo in CreateDefaultDemos())
        {
            options.Demos.Add(demo);
        }

        foreach ((string key, ComposerComponentUsage usage) in CreateDefaultComponentUsages())
        {
            options.ComponentUsages[key] = usage;
        }

        return options;
    }

    /// <summary>
    /// Additively merges a custom catalog schema, demos, and component usages into <paramref name="options"/>.
    /// Exact duplicate schemas are skipped, matching demo IDs are replaced, and matching component usage keys are overridden.
    /// </summary>
    /// <param name="options">Target Composer options instance to update.</param>
    /// <param name="catalogSchema">Optional custom catalog schema JSON object to append if not already present.</param>
    /// <param name="demos">Optional custom demos to upsert by <see cref="ComposerDemo.Id"/>.</param>
    /// <param name="componentUsages">Optional custom component usages to upsert by component type key.</param>
    /// <returns>The same <paramref name="options"/> instance for chaining.</returns>
    public static A2UiComposerOptions MergeCustomCatalog(
        this A2UiComposerOptions options,
        JsonElement? catalogSchema = null,
        IEnumerable<ComposerDemo>? demos = null,
        IReadOnlyDictionary<string, ComposerComponentUsage>? componentUsages = null
    )
    {
        ArgumentNullException.ThrowIfNull(options);

        if (catalogSchema is { } schema)
        {
            AppendSchemaIfAbsent(options.Catalogs, schema);
        }

        if (demos is not null)
        {
            foreach (ComposerDemo demo in demos)
            {
                ComposerDemo cloned = CloneDemo(demo);
                int existingIndex = FindDemoIndex(options.Demos, cloned.Id);
                if (existingIndex >= 0)
                {
                    options.Demos[existingIndex] = cloned;
                }
                else
                {
                    options.Demos.Add(cloned);
                }
            }
        }

        if (componentUsages is not null)
        {
            foreach ((string key, ComposerComponentUsage usage) in componentUsages)
            {
                options.ComponentUsages[key] = CloneUsage(usage);
            }
        }

        return options;
    }

    private static void AppendSchemaIfAbsent(IList<JsonElement> catalogs, JsonElement candidate)
    {
        string raw = candidate.GetRawText();
        foreach (JsonElement existing in catalogs)
        {
            if (string.Equals(existing.GetRawText(), raw, StringComparison.Ordinal))
            {
                return;
            }
        }

        catalogs.Add(candidate.Clone());
    }

    private static int FindDemoIndex(IList<ComposerDemo> demos, string id)
    {
        for (int i = 0; i < demos.Count; i++)
        {
            if (string.Equals(demos[i].Id, id, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    private static ComposerDemo CloneDemo(ComposerDemo demo)
    {
        var clonedEnvelopes = new JsonElement[demo.A2Ui.Count];
        for (int i = 0; i < demo.A2Ui.Count; i++)
        {
            clonedEnvelopes[i] = demo.A2Ui[i].Clone();
        }

        return new ComposerDemo(demo.Id, demo.Name, demo.Description, clonedEnvelopes);
    }

    private static ComposerComponentUsage CloneUsage(ComposerComponentUsage usage)
    {
        var clonedItems = new JsonElement[usage.Usage.Count];
        for (int i = 0; i < usage.Usage.Count; i++)
        {
            clonedItems[i] = usage.Usage[i].Clone();
        }

        return new ComposerComponentUsage(clonedItems, usage.Data?.Clone());
    }

    private static ComposerDemo BuildInteractiveButtonDemo()
    {
        string createJson = $$$"""{"version":"1.0","createSurface":{"surfaceId":"interactive-btn","catalogId":"{{{A2UiProtocol.BasicCatalogIdV10}}}"}}""";
        const string ComponentsJson = """
            {
              "version": "1.0",
              "updateComponents": {
                "surfaceId": "interactive-btn",
                "components": [
                  {"id":"root","component":"Card","child":"col"},
                  {"id":"col","component":"Column","children":["title","actionBtn"]},
                  {"id":"title","component":"Text","text":"Interactive Button Demo"},
                  {"id":"actionBtn","component":"Button","child":"btnLabel","action":{"event":{"name":"button_clicked"}}},
                  {"id":"btnLabel","component":"Text","text":"Click Me"}
                ]
              }
            }
            """;
        return new ComposerDemo(
            "interactive-button",
            "Interactive Button",
            "Simple card with a clickable action button.",
            [ParseElement(createJson), ParseElement(ComponentsJson)]
        );
    }

    private static ComposerDemo BuildProfileFormDemo()
    {
        string createJson = $$$"""{"version":"1.0","createSurface":{"surfaceId":"profile-form","catalogId":"{{{A2UiProtocol.BasicCatalogIdV10}}}"}}""";
        const string DataJson = """{"version":"1.0","updateDataModel":{"surfaceId":"profile-form","path":"/","value":{"name":"Ada Lovelace","newsletter":true}}}""";
        const string ComponentsJson = """
            {
              "version": "1.0",
              "updateComponents": {
                "surfaceId": "profile-form",
                "components": [
                  {"id":"root","component":"Column","children":["nameField","newsCheck","saveBtn"]},
                  {"id":"nameField","component":"TextField","label":"Full Name","value":{"@path":"/name"}},
                  {"id":"newsCheck","component":"CheckBox","label":"Subscribe","value":{"@path":"/newsletter"}},
                  {"id":"saveBtn","component":"Button","child":"saveLabel","action":{"event":{"name":"save_profile","context":{"name":{"@path":"/name"},"newsletter":{"@path":"/newsletter"}}}}},
                  {"id":"saveLabel","component":"Text","text":"Save"}
                ]
              }
            }
            """;
        return new ComposerDemo(
            "profile-form",
            "Profile Form",
            "Two-way bound form with action context.",
            [ParseElement(createJson), ParseElement(DataJson), ParseElement(ComponentsJson)]
        );
    }

    private static ComposerDemo BuildValidatedSignupDemo()
    {
        string createJson = $$$"""{"version":"1.0","createSurface":{"surfaceId":"validated-signup","catalogId":"{{{A2UiProtocol.BasicCatalogIdV10}}}"}}""";
        const string DataJson = """{"version":"1.0","updateDataModel":{"surfaceId":"validated-signup","path":"/","value":{"email":"ada@example.com","role":["developer"],"startDate":"2026-12-27","seats":5}}}""";
        const string ComponentsJson = """
            {
              "version": "1.0",
              "updateComponents": {
                "surfaceId": "validated-signup",
                "components": [
                  {"id":"root","component":"Card","child":"formCol"},
                  {"id":"formCol","component":"Column","children":["heading","emailField","rolePicker","dateField","seatsSlider","submitBtn"]},
                  {"id":"heading","component":"Text","text":"Validated Signup"},
                  {"id":"emailField","component":"TextField","label":"Work Email","placeholder":"name@example.com","value":{"@path":"/email"},"@checks":[{"condition":{"@call":"required","args":{"value":{"@path":"/email"}}},"message":"Email is required."},{"condition":{"@call":"email","args":{"value":{"@path":"/email"}}},"message":"Enter a valid email address."}]},
                  {"id":"rolePicker","component":"ChoicePicker","label":"Role","options":[{"label":"Developer","value":"developer"},{"label":"Designer","value":"designer"},{"label":"Architect","value":"architect"}],"value":{"@path":"/role"}},
                  {"id":"dateField","component":"DateTimeInput","label":"Start Date","enableDate":true,"value":{"@path":"/startDate"}},
                  {"id":"seatsSlider","component":"Slider","label":"Team Seats","min":1,"max":20,"value":{"@path":"/seats"}},
                  {"id":"submitBtn","component":"Button","variant":"primary","child":"submitLabel","action":{"event":{"name":"signup_submit","context":{"email":{"@path":"/email"},"role":{"@path":"/role"},"startDate":{"@path":"/startDate"},"seats":{"@path":"/seats"}}}}},
                  {"id":"submitLabel","component":"Text","text":"Create Account"}
                ]
              }
            }
            """;
        return new ComposerDemo(
            "validated-signup",
            "Validated Signup Form",
            "Validation checks with ChoicePicker, DateTimeInput, and Slider bindings.",
            [ParseElement(createJson), ParseElement(DataJson), ParseElement(ComponentsJson)]
        );
    }

    private static ComposerDemo BuildWorkspaceTabsAndModalDemo()
    {
        string createJson = $$$"""{"version":"1.0","createSurface":{"surfaceId":"workspace-tabs-and-modal","catalogId":"{{{A2UiProtocol.BasicCatalogIdV10}}}"}}""";
        const string ComponentsJson = """
            {
              "version": "1.0",
              "updateComponents": {
                "surfaceId": "workspace-tabs-and-modal",
                "components": [
                  {"id":"root","component":"Card","child":"outerCol"},
                  {"id":"outerCol","component":"Column","children":["headerRow","sep","tabs","actionModal"]},
                  {"id":"headerRow","component":"Row","justify":"spaceBetween","align":"center","children":["headerTitle","headerIcon"]},
                  {"id":"headerTitle","component":"Text","text":"Workspace Overview"},
                  {"id":"headerIcon","component":"Icon","name":"settings"},
                  {"id":"sep","component":"Divider","axis":"horizontal"},
                  {"id":"tabs","component":"Tabs","tabs":[{"title":"Tasks","child":"taskList"},{"title":"Summary","child":"nestedCard"}]},
                  {"id":"taskList","component":"List","children":["task1","task2","task3"]},
                  {"id":"task1","component":"Text","text":"Review catalog schemas"},
                  {"id":"task2","component":"Text","text":"Verify component highlights"},
                  {"id":"task3","component":"Text","text":"Test light and dark presets"},
                  {"id":"nestedCard","component":"Card","child":"summaryText"},
                  {"id":"summaryText","component":"Text","text":"Nested card inside a tabbed layout."},
                  {"id":"actionModal","component":"Modal","trigger":"openModalBtn","content":"modalContentCol"},
                  {"id":"openModalBtn","component":"Button","child":"openModalLabel","action":{"event":{"name":"open_details"}}},
                  {"id":"openModalLabel","component":"Text","text":"Open Details Modal"},
                  {"id":"modalContentCol","component":"Column","children":["modalTitle","modalBody"]},
                  {"id":"modalTitle","component":"Text","text":"Workspace Details"},
                  {"id":"modalBody","component":"Text","text":"This dialog uses the Basic Catalog Modal component."}
                ]
              }
            }
            """;
        return new ComposerDemo(
            "workspace-tabs-and-modal",
            "Tabs, List & Modal",
            "Nested card layout combining Tabs, List, Modal, Divider, and Row.",
            [ParseElement(createJson), ParseElement(ComponentsJson)]
        );
    }

    private static ComposerDemo BuildMediaShowcaseDemo()
    {
        string createJson = $$$"""{"version":"1.0","createSurface":{"surfaceId":"media-showcase","catalogId":"{{{A2UiProtocol.BasicCatalogIdV10}}}"}}""";
        string componentsJson = $$"""
            {
              "version": "1.0",
              "updateComponents": {
                "surfaceId": "media-showcase",
                "components": [
                  {"id":"root","component":"Card","child":"mediaCol"},
                  {"id":"mediaCol","component":"Column","children":["iconRow","sampleImage","sampleAudio","sampleVideo"]},
                  {"id":"iconRow","component":"Row","align":"center","children":["starIcon","mediaTitle"]},
                  {"id":"starIcon","component":"Icon","name":"star"},
                  {"id":"mediaTitle","component":"Text","text":"Media & Icons Showcase"},
                  {"id":"sampleImage","component":"Image","url":"{{InlinePngDataUrl}}","description":"Inline PNG preview image"},
                  {"id":"sampleAudio","component":"AudioPlayer","url":"{{InlineWavDataUrl}}","description":"Inline silent WAV sample"},
                  {"id":"sampleVideo","component":"Video","url":"{{SampleVideoUrl}}","posterUrl":"{{InlinePngDataUrl}}"}
                ]
              }
            }
            """;
        return new ComposerDemo(
            "media-showcase",
            "Media & Icons Showcase",
            "CSP-safe Icon, Image, AudioPlayer, and Video components.",
            [ParseElement(createJson), ParseElement(componentsJson)]
        );
    }

    private static JsonElement ParseElement(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }
}
