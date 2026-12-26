using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Children;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Core.Versioning;

namespace Blazejewicz.A2Ui.Core.Tests;

public sealed class SurfaceManagerTests
{
    [Fact]
    public void Process_CreateSurface_RaisesEvent()
    {
        var sm = new SurfaceManager();
        Surface? created = null;
        sm.SurfaceCreated += (_, e) => created = e.Surface;

        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                CreateSurface = new CreateSurface
                {
                    SurfaceId = "main",
                    CatalogId = "https://a2ui.org/specification/v0_9/basic_catalog.json",
                },
            }
        );

        Assert.NotNull(created);
        Assert.Equal("main", created!.SurfaceId);
        Assert.Equal("https://a2ui.org/specification/v0_9/basic_catalog.json", created.CatalogId);
    }

    [Fact]
    public void Process_CreateSurface_StoresThemeAndSendDataModel()
    {
        var sm = new SurfaceManager();
        Surface? created = null;
        sm.SurfaceCreated += (_, e) => created = e.Surface;

        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                CreateSurface = new CreateSurface
                {
                    SurfaceId = "themed",
                    CatalogId = "test",
                    Theme = JsonSerializer.SerializeToElement(new { primaryColor = "#FF0000" }),
                    SendDataModel = true,
                },
            }
        );

        Assert.NotNull(created!.Theme);
        Assert.True(created.SendDataModel);
    }

    [Fact]
    public void Process_DuplicateCreate_IgnoresSecond()
    {
        var sm = new SurfaceManager(options: new SurfaceManagerOptions { ErrorHandlingMode = A2UiErrorHandlingMode.Lenient });
        int createCount = 0;
        sm.SurfaceCreated += (_, _) => createCount++;

        var msg = new A2UiMessage
        {
            Version = "v0.9",
            CreateSurface = new CreateSurface { SurfaceId = "s1", CatalogId = "c" },
        };

        sm.Process(msg);
        sm.Process(msg);

        Assert.Equal(1, createCount);
    }

    [Fact]
    public void Process_DeleteSurface_RemovesSurface()
    {
        var sm = new SurfaceManager();
        Surface? deleted = null;
        sm.SurfaceDeleted += (_, e) => deleted = e.Surface;

        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                CreateSurface = new CreateSurface { SurfaceId = "s1", CatalogId = "c" },
            }
        );
        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                DeleteSurface = new DeleteSurface { SurfaceId = "s1" },
            }
        );

        Assert.NotNull(deleted);
        Assert.Equal("s1", deleted!.SurfaceId);
        Assert.Null(sm.GetSurface("s1"));
    }

    [Fact]
    public void Process_DeleteNonexistent_NoOp()
    {
        var sm = new SurfaceManager(options: new SurfaceManagerOptions { ErrorHandlingMode = A2UiErrorHandlingMode.Lenient });
        bool deleteFired = false;
        sm.SurfaceDeleted += (_, _) => deleteFired = true;

        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                DeleteSurface = new DeleteSurface { SurfaceId = "ghost" },
            }
        );

        Assert.False(deleteFired);
    }

    [Fact]
    public void Process_UpdateComponents_StoresComponents()
    {
        var sm = new SurfaceManager();
        ComponentsUpdatedEventArgs? updatedArgs = null;
        sm.ComponentsUpdated += (_, e) => updatedArgs = e;

        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                CreateSurface = new CreateSurface { SurfaceId = "s1", CatalogId = "c" },
            }
        );
        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                UpdateComponents = new UpdateComponents
                {
                    SurfaceId = "s1",
                    Components =
                    [
                        new ColumnComponent { Id = "root" },
                        new TextComponent { Id = "t1", Parent = "root" },
                    ],
                },
            }
        );

        Assert.NotNull(updatedArgs);
        var surface = sm.GetSurface("s1");
        Assert.Equal(2, surface!.Components.Count);
        Assert.Equal("Text", surface.Components["t1"].Component);
    }

    [Fact]
    public void Process_UpdateComponents_MissingSurface_NoOp()
    {
        var sm = new SurfaceManager(options: new SurfaceManagerOptions { ErrorHandlingMode = A2UiErrorHandlingMode.Lenient });
        bool fired = false;
        sm.ComponentsUpdated += (_, _) => fired = true;

        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                UpdateComponents = new UpdateComponents
                {
                    SurfaceId = "ghost",
                    Components = [new TextComponent { Id = "t1" }],
                },
            }
        );

        Assert.False(fired);
    }

    [Fact]
    public void Process_UpdateDataModel_AppliesUpdate()
    {
        var sm = new SurfaceManager();
        bool fired = false;
        sm.DataModelUpdated += (_, _) => fired = true;

        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                CreateSurface = new CreateSurface { SurfaceId = "s1", CatalogId = "c" },
            }
        );
        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                UpdateDataModel = new UpdateDataModel
                {
                    SurfaceId = "s1",
                    Path = "/user/name",
                    Value = JsonSerializer.SerializeToElement("Alice"),
                },
            }
        );

        Assert.True(fired);
        var surface = sm.GetSurface("s1")!;
        Assert.Equal("Alice", surface.DataModel.Resolve(DynamicValue.FromPath("/user/name")));
    }

    [Fact]
    public void Process_UpdateDataModel_MissingSurface_NoOp()
    {
        var sm = new SurfaceManager(options: new SurfaceManagerOptions { ErrorHandlingMode = A2UiErrorHandlingMode.Lenient });
        bool fired = false;
        sm.DataModelUpdated += (_, _) => fired = true;

        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                UpdateDataModel = new UpdateDataModel
                {
                    SurfaceId = "ghost",
                    Path = "/x",
                    Value = JsonSerializer.SerializeToElement(1),
                },
            }
        );

        Assert.False(fired);
    }

    [Fact]
    public void Process_EmptyMessage_ThrowsValidation()
    {
        var sm = new SurfaceManager();

        var act = () => sm.Process(new A2UiMessage());

        Assert.Throws<A2UiMessageValidationException>(act);
    }

    [Fact]
    public void GetSurface_ExistingSurface_ReturnsSurface()
    {
        var sm = new SurfaceManager();
        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                CreateSurface = new CreateSurface { SurfaceId = "s1", CatalogId = "c" },
            }
        );

        Assert.NotNull(sm.GetSurface("s1"));
        Assert.Null(sm.GetSurface("nope"));
    }

    [Fact]
    public void Surface_GetRootComponents_ReturnsNullParentComponents()
    {
        var sm = new SurfaceManager();
        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                CreateSurface = new CreateSurface { SurfaceId = "s1", CatalogId = "c" },
            }
        );
        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                UpdateComponents = new UpdateComponents
                {
                    SurfaceId = "s1",
                    Components =
                    [
                        new ColumnComponent { Id = "root" },
                        new TextComponent { Id = "child1", Parent = "root" },
                        new TextComponent { Id = "child2", Parent = "root" },
                    ],
                },
            }
        );

        var surface = sm.GetSurface("s1")!;
        var roots = surface.GetRootComponents().ToList();
        var single = Assert.Single(roots);
        Assert.Equal("root", single.Id);
    }

    [Fact]
    public void Surface_GetRootComponents_V09ForwardRef_FindsRootById()
    {
        var sm = new SurfaceManager();
        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                CreateSurface = new CreateSurface { SurfaceId = "s1", CatalogId = "c" },
            }
        );
        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                UpdateComponents = new UpdateComponents
                {
                    SurfaceId = "s1",
                    Components =
                    [
                        new ColumnComponent { Id = "root", Children = ChildList.FromIds("t1", "t2") },
                        new TextComponent { Id = "t1" },
                        new TextComponent { Id = "t2" },
                    ],
                },
            }
        );

        var roots = sm.GetSurface("s1")!.GetRootComponents().ToList();
        var single = Assert.Single(roots);
        Assert.Equal("root", single.Id);
    }

    [Fact]
    public void Clear_RemovesAllSurfaces_FiresDeletedForEach()
    {
        var sm = new SurfaceManager();
        var deletedIds = new List<string>();
        sm.SurfaceDeleted += (_, e) => deletedIds.Add(e.Surface.SurfaceId);

        foreach (var id in new[] { "s1", "s2", "s3" })
        {
            sm.Process(
                new A2UiMessage
                {
                    Version = "v0.9",
                    CreateSurface = new CreateSurface { SurfaceId = id, CatalogId = "c" },
                }
            );
        }

        sm.Clear();

        Assert.Equal(3, deletedIds.Count);
        Assert.Contains("s1", deletedIds);
        Assert.Contains("s2", deletedIds);
        Assert.Contains("s3", deletedIds);
        Assert.Null(sm.GetSurface("s1"));
        Assert.Null(sm.GetSurface("s2"));
        Assert.Null(sm.GetSurface("s3"));
    }

    [Fact]
    public void Clear_EmptyManager_NoEventsRaised()
    {
        var sm = new SurfaceManager();
        bool fired = false;
        sm.SurfaceDeleted += (_, _) => fired = true;

        sm.Clear();

        Assert.False(fired);
    }

    [Fact]
    public void Clear_AllowsRecreateAfterClear()
    {
        var sm = new SurfaceManager();
        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                CreateSurface = new CreateSurface { SurfaceId = "s1", CatalogId = "c" },
            }
        );

        sm.Clear();

        Surface? recreated = null;
        sm.SurfaceCreated += (_, e) => recreated = e.Surface;
        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                CreateSurface = new CreateSurface { SurfaceId = "s1", CatalogId = "c" },
            }
        );

        Assert.NotNull(recreated);
        Assert.Equal("s1", recreated!.SurfaceId);
    }

    [Fact]
    public void Surface_GetRootComponents_NoExplicitRoot_ExcludesReferencedChildren()
    {
        var sm = new SurfaceManager(options: new SurfaceManagerOptions { ErrorHandlingMode = A2UiErrorHandlingMode.Lenient });
        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                CreateSurface = new CreateSurface { SurfaceId = "s1", CatalogId = "c" },
            }
        );
        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                UpdateComponents = new UpdateComponents
                {
                    SurfaceId = "s1",
                    Components =
                    [
                        new ColumnComponent { Id = "col1", Children = ChildList.FromIds("t1", "t2") },
                        new TextComponent { Id = "t1" },
                        new TextComponent { Id = "t2" },
                    ],
                },
            }
        );

        var roots = sm.GetSurface("s1")!.GetRootComponents().ToList();
        var single = Assert.Single(roots);
        Assert.Equal("col1", single.Id);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Process_ReusesSurfaceIdAfterDelete_Succeeds(bool strictMode)
    {
        var sm = new SurfaceManager(
            options: new SurfaceManagerOptions
            {
                ErrorHandlingMode = strictMode
                    ? A2UiErrorHandlingMode.ThrowOnError
                    : A2UiErrorHandlingMode.Lenient,
            }
        );

        // 1. createSurface("s1")
        sm.Process(
            new A2UiMessage
            {
                Version = A2UiProtocol.Version091,
                CreateSurface = new CreateSurface { SurfaceId = "s1", CatalogId = A2UiProtocol.BasicCatalogIdV091 },
            }
        );
        Assert.NotNull(sm.GetSurface("s1"));

        // 2. deleteSurface("s1")
        sm.Process(
            new A2UiMessage
            {
                Version = A2UiProtocol.Version091,
                DeleteSurface = new DeleteSurface { SurfaceId = "s1" },
            }
        );
        Assert.Null(sm.GetSurface("s1"));

        // 3. createSurface("s1") again (reuse surfaceId per v0.9.1 rule)
        sm.Process(
            new A2UiMessage
            {
                Version = A2UiProtocol.Version091,
                CreateSurface = new CreateSurface { SurfaceId = "s1", CatalogId = A2UiProtocol.BasicCatalogIdV091 },
            }
        );
        Assert.NotNull(sm.GetSurface("s1"));

        // 4. updateComponents("s1")
        sm.Process(
            new A2UiMessage
            {
                Version = A2UiProtocol.Version091,
                UpdateComponents = new UpdateComponents
                {
                    SurfaceId = "s1",
                    Components = [new TextComponent { Id = "root", Text = DynamicValue.FromString("Hello") }],
                },
            }
        );
        Assert.Contains("root", sm.GetSurface("s1")!.Components.Keys);
    }

    [Fact]
    public void SurfaceManager_Process_V10AllowsRecreateAfterDeleteSurface()
    {
        var sm = new SurfaceManager(options: new SurfaceManagerOptions { ErrorHandlingMode = A2UiErrorHandlingMode.Lenient });
        var reported = new List<RendererToAgentMessage>();
        sm.ErrorReported += (_, err) => reported.Add(err);

        sm.Process(
            """{"version":"1.0","createSurface":{"surfaceId":"gallery-invitation-builder","catalogId":"catalog_a"}}"""
        );
        Assert.Equal("catalog_a", sm.GetSurface("gallery-invitation-builder")!.CatalogId);

        // Duplicate createSurface while still active MUST fail with INTEGRITY_ERROR even when ErrorHandlingMode = Lenient
        var dupEx = Assert.Throws<A2UiMessageValidationException>(() =>
            sm.Process(
                """{"version":"1.0","createSurface":{"surfaceId":"gallery-invitation-builder","catalogId":"catalog_b"}}"""
            )
        );
        Assert.Contains("surface already exists", dupEx.Message);
        Assert.DoesNotContain("retired", dupEx.Message);
        Assert.Single(reported);
        Assert.Equal("INTEGRITY_ERROR", reported[0].Error!.Code);

        // Deleting and recreating with a new catalogId MUST succeed cleanly per v1.0 spec
        reported.Clear();
        sm.Process("""{"version":"1.0","deleteSurface":{"surfaceId":"gallery-invitation-builder"}}""");
        Assert.Null(sm.GetSurface("gallery-invitation-builder"));

        sm.Process(
            $$"""{"version":"1.0","createSurface":{"surfaceId":"gallery-invitation-builder","catalogId":"{{A2UiProtocol.BasicCatalogIdV10}}" } }"""
        );
        sm.Process(
            """
            {
                "version": "1.0",
                "updateComponents": {
                    "surfaceId": "gallery-invitation-builder",
                    "components": [
                        { "id": "root", "component": "Text", "text": { "@path": "/event/name" } }
                    ]
                }
            }
            """
        );
        sm.Process(
            """
            {
                "version": "1.0",
                "updateDataModel": {
                    "surfaceId": "gallery-invitation-builder",
                    "value": { "event": { "name": "Summer Gala" } }
                }
            }
            """
        );

        Assert.Empty(reported);
        Surface? recreated = sm.GetSurface("gallery-invitation-builder");
        Assert.NotNull(recreated);
        Assert.Equal(A2UiProtocol.BasicCatalogIdV10, recreated.CatalogId);
        Assert.Equal("Summer Gala", recreated.DataModel.Resolve(DynamicValue.FromPath("/event/name")));
    }

    [Fact]
    public void Process_V09VersionAdapter_PreservesWireProtocolVersionRegardlessOfTheme()
    {
        var sm = new SurfaceManager();
        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9.1",
                CreateSurface = new CreateSurface
                {
                    SurfaceId = "s091_themed",
                    CatalogId = "basic",
                    Theme = JsonSerializer.SerializeToElement(new { primaryColor = "#123456" }),
                },
            }
        );
        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                CreateSurface = new CreateSurface
                {
                    SurfaceId = "s09_unthemed",
                    CatalogId = "basic",
                },
            }
        );

        Assert.Equal(A2UiProtocolVersion.V091, sm.GetSurface("s091_themed")!.Version);
        Assert.Equal(A2UiProtocolVersion.V09, sm.GetSurface("s09_unthemed")!.Version);
    }

    [Fact]
    public void Process_AgentToRendererMessage_UpdateDataModelNullValue_DeletesAtPath()
    {
        var sm = new SurfaceManager();
        sm.Process(
            new AgentToRendererMessage
            {
                Version = A2UiProtocol.Version10,
                CreateSurface = new CreateSurface
                {
                    SurfaceId = "s_null_del",
                    CatalogId = "basic",
                    DataModel = JsonDocument.Parse("""{"user":{"name":"Alice","bio":"Dev"}}""").RootElement.Clone(),
                },
            }
        );

        sm.Process(
            new AgentToRendererMessage
            {
                Version = A2UiProtocol.Version10,
                UpdateDataModel = new UpdateDataModel
                {
                    SurfaceId = "s_null_del",
                    Path = "/user/bio",
                    Value = null,
                },
            }
        );

        var surface = sm.GetSurface("s_null_del")!;
        Assert.Equal("Alice", surface.DataModel.Resolve(DynamicValue.FromPath("/user/name")));
        Assert.Null(surface.DataModel.Resolve(DynamicValue.FromPath("/user/bio")));
    }

    [Fact]
    public void Process_RegisteredCatalogIds_UnknownCatalog_EmitsCatalogNotFoundAndThrows()
    {
        var sm = new SurfaceManager(
            options: new SurfaceManagerOptions
            {
                RegisteredCatalogIds = new HashSet<string> { A2UiProtocol.BasicCatalogIdV10 },
            }
        );
        var reported = new List<RendererToAgentMessage>();
        sm.ErrorReported += (_, err) => reported.Add(err);

        Assert.Throws<A2UiMessageValidationException>(() =>
            sm.Process("""{"version":"1.0","createSurface":{"surfaceId":"s_cat","catalogId":"unknown_cat"}}""")
        );
        Assert.Single(reported);
        Assert.Equal("CATALOG_NOT_FOUND", reported[0].Error!.Code);
    }

    [Fact]
    public void Process_ReportErrorsOnly_EmitsErrorWithoutThrowing()
    {
        var sm = new SurfaceManager(options: new SurfaceManagerOptions { ErrorHandlingMode = A2UiErrorHandlingMode.ReportOnly });
        var reported = new List<RendererToAgentMessage>();
        sm.ErrorReported += (_, err) => reported.Add(err);

        sm.Process("""{"version":"1.0","updateDataModel":{"surfaceId":"missing","path":"/a","value":1}}""");

        Assert.Single(reported);
        Assert.Equal("INTEGRITY_ERROR", reported[0].Error!.Code);
    }

    [Fact]
    public async Task Parse_StringAndUtf8Span_WorksConcurrentlyOffThreadAndAppliesCleanlyAsync()
    {
        var utf8Payloads = new byte[16][];
        var stringPayloads = new string[16];
        for (int i = 0; i < 16; i++)
        {
            if (i % 2 == 0)
            {
                string json = $$"""
                    {
                        "version": "1.0",
                        "createSurface": {
                            "surfaceId": "s_{{i}}",
                            "catalogId": "{{A2UiProtocol.BasicCatalogIdV10}}",
                            "dataModel": { "title": "Title {{i}}" },
                            "components": [
                                { "id": "root", "component": "Text", "text": { "@path": "/title" } }
                            ]
                        }
                    }
                    """;
                stringPayloads[i] = json;
                utf8Payloads[i] = Encoding.UTF8.GetBytes(json);
            }
            else
            {
                string json = $$"""
                    {
                        "version": "v0.9.1",
                        "createSurface": {
                            "surfaceId": "s_{{i}}",
                            "catalogId": "{{A2UiProtocol.BasicCatalogIdV091}}",
                            "dataModel": { "title": "Legacy {{i}}" },
                            "components": [
                                { "id": "root", "component": "Text", "text": { "path": "/title" } }
                            ]
                        }
                    }
                    """;
                stringPayloads[i] = json;
                utf8Payloads[i] = Encoding.UTF8.GetBytes(json);
            }
        }

        A2UiOperation[] operations = await Task.WhenAll(
                Enumerable
                    .Range(0, 16)
                    .Select(idx =>
                        Task.Run(
                            () =>
                                idx < 8
                                    ? SurfaceManager.Parse(stringPayloads[idx])
                                    : SurfaceManager.Parse(utf8Payloads[idx].AsSpan()),
                            TestContext.Current.CancellationToken
                        )
                    )
            )
            .ConfigureAwait(true);

        var sm = new SurfaceManager();
        foreach (var op in operations)
        {
            sm.Process(op);
        }

        for (int i = 0; i < 16; i++)
        {
            Surface? surface = sm.GetSurface($"s_{i}");
            Assert.NotNull(surface);
            string expected = i % 2 == 0 ? $"Title {i}" : $"Legacy {i}";
            var rootText = Assert.IsType<TextComponent>(surface.Components["root"]);
            Assert.Equal(expected, surface.DataModel.Resolve(rootText.Text));
        }

        Assert.ThrowsAny<JsonException>(() =>
            SurfaceManager.Parse("""{"version":"1.0","deleteSurface":{"surfaceId":"x"}} {"extra":1}"""u8)
        );
    }

    [Theory]
    [InlineData(A2UiProtocol.Version09)]
    [InlineData(A2UiProtocol.Version091)]
    public void Process_DuplicateCreate_PreservesV09ProtocolVersionOnErrorReported(string version)
    {
        var sm = new SurfaceManager();
        var reported = new List<RendererToAgentMessage>();
        sm.ErrorReported += (_, err) => reported.Add(err);

        string json = $$"""
            {
                "version": "{{version}}",
                "createSurface": {
                    "surfaceId": "s1",
                    "catalogId": "{{A2UiProtocol.BasicCatalogIdV091}}"
                }
            }
            """;

        sm.Process(json);
        Assert.Throws<A2UiMessageValidationException>(() => sm.Process(json));

        RendererToAgentMessage errorMsg = Assert.Single(reported);
        Assert.Equal(version, errorMsg.Version);
        Assert.NotNull(errorMsg.Error);
        Assert.Equal("INTEGRITY_ERROR", errorMsg.Error.Code);
        Assert.Equal("s1", errorMsg.Error.SurfaceId);
    }

    [Theory]
    [InlineData(A2UiProtocol.Version09)]
    [InlineData(A2UiProtocol.Version091)]
    public void Process_UpdateDataModelUnknownSurface_PreservesV09ProtocolVersionOnErrorReported(string version)
    {
        string json = $$"""
            {
                "version": "{{version}}",
                "updateDataModel": {
                    "surfaceId": "unknown-s",
                    "path": "/foo",
                    "value": "bar"
                }
            }
            """;

        var adapter = new V09VersionAdapter();
        A2UiOperation adaptedOp = adapter.Adapt(json);
        var udOp = Assert.IsType<A2UiOperation.UpdateDataModel>(adaptedOp);
        Assert.Equal(version, udOp.Version.ToWireString());

        var strictSm = new SurfaceManager();
        var strictReported = new List<RendererToAgentMessage>();
        strictSm.ErrorReported += (_, err) => strictReported.Add(err);

        Assert.Throws<A2UiMessageValidationException>(() => strictSm.Process(json));

        RendererToAgentMessage strictError = Assert.Single(strictReported);
        Assert.Equal(version, strictError.Version);
        Assert.Equal("INTEGRITY_ERROR", strictError.Error!.Code);
        Assert.Equal("unknown-s", strictError.Error.SurfaceId);

        var reportOnlySm = new SurfaceManager(options: new SurfaceManagerOptions { ErrorHandlingMode = A2UiErrorHandlingMode.ReportOnly });
        var messageReported = new List<RendererToAgentMessage>();
        reportOnlySm.ErrorReported += (_, err) => messageReported.Add(err);

        reportOnlySm.Process(
            new A2UiMessage
            {
                Version = version,
                UpdateDataModel = new UpdateDataModel
                {
                    SurfaceId = "unknown-s",
                    Path = "/foo",
                    Value = JsonSerializer.SerializeToElement("bar"),
                },
            }
        );

        RendererToAgentMessage msgError = Assert.Single(messageReported);
        Assert.Equal(version, msgError.Version);
        Assert.Equal("INTEGRITY_ERROR", msgError.Error!.Code);
        Assert.Equal("unknown-s", msgError.Error.SurfaceId);
    }

    [Theory]
    [InlineData(A2UiProtocol.Version09)]
    [InlineData(A2UiProtocol.Version091)]
    public void Process_UpdateComponentsMissingRoot_PreservesV09ProtocolVersionOnErrorReported(string version)
    {
        var sm = new SurfaceManager();
        var reported = new List<RendererToAgentMessage>();
        sm.ErrorReported += (_, err) => reported.Add(err);

        sm.Process(
            new A2UiMessage
            {
                Version = version,
                CreateSurface = new CreateSurface { SurfaceId = "s1", CatalogId = "basic" },
            }
        );

        string updateJson = $$"""
            {
                "version": "{{version}}",
                "updateComponents": {
                    "surfaceId": "s1",
                    "components": [
                        { "id": "c1", "component": "Text", "text": "No root" }
                    ]
                }
            }
            """;

        var adapter = new V09VersionAdapter();
        var ucOp = Assert.IsType<A2UiOperation.UpdateComponents>(adapter.Adapt(updateJson));
        Assert.Equal(version, ucOp.Version.ToWireString());

        Assert.Throws<A2UiMessageValidationException>(() => sm.Process(updateJson));

        RendererToAgentMessage errorMsg = Assert.Single(reported);
        Assert.Equal(version, errorMsg.Version);
        Assert.NotNull(errorMsg.Error);
        Assert.Equal("INTEGRITY_ERROR", errorMsg.Error.Code);
        Assert.Equal("s1", errorMsg.Error.SurfaceId);
    }

    [Theory]
    [InlineData(A2UiProtocol.Version10)]
    [InlineData(A2UiProtocol.Version09)]
    [InlineData(A2UiProtocol.Version091)]
    public void Process_DeleteUnknownSurface_ReportErrorsOnly_IsNoOpWithoutErrorReported(string version)
    {
        var sm = new SurfaceManager(
            options: new SurfaceManagerOptions { ErrorHandlingMode = A2UiErrorHandlingMode.ReportOnly }
        );
        var reported = new List<RendererToAgentMessage>();
        bool deletedFired = false;
        sm.ErrorReported += (_, err) => reported.Add(err);
        sm.SurfaceDeleted += (_, _) => deletedFired = true;

        sm.Process(
            $$"""{"version":"{{version}}","deleteSurface":{"surfaceId":"unknown-surface"} }"""
        );

        Assert.Empty(reported);
        Assert.False(deletedFired);
    }

    [Theory]
    [InlineData(A2UiProtocol.Version10)]
    [InlineData(A2UiProtocol.Version09)]
    [InlineData(A2UiProtocol.Version091)]
    public void Process_DeleteUnknownSurface_StrictMode_IsSilentNoOp(string version)
    {
        var sm = new SurfaceManager(
            options: new SurfaceManagerOptions { ErrorHandlingMode = A2UiErrorHandlingMode.ThrowOnError }
        );
        var reported = new List<RendererToAgentMessage>();
        bool deletedFired = false;
        sm.ErrorReported += (_, err) => reported.Add(err);
        sm.SurfaceDeleted += (_, _) => deletedFired = true;

        sm.Process(
            $$"""{"version":"{{version}}","deleteSurface":{"surfaceId":"unknown-surface"} }"""
        );

        Assert.Empty(reported);
        Assert.False(deletedFired);
    }

    [Fact]
    public void Process_MalformedJsonString_ReportErrorsOnly_EmitsValidationFailedWithoutThrowing()
    {
        var sm = new SurfaceManager(
            options: new SurfaceManagerOptions { ErrorHandlingMode = A2UiErrorHandlingMode.ReportOnly }
        );
        var reported = new List<RendererToAgentMessage>();
        sm.ErrorReported += (_, err) => reported.Add(err);

        sm.Process("{bad");

        Assert.Single(reported);
        Assert.NotNull(reported[0].Error);
        Assert.Equal(A2UiErrorCodes.ValidationFailed, reported[0].Error!.Code);
        Assert.Equal("", reported[0].Error!.SurfaceId);
    }

    [Fact]
    public void Process_MalformedJsonString_StrictThrowingMode_EmitsValidationFailedAndRethrows()
    {
        var sm = new SurfaceManager(
            options: new SurfaceManagerOptions { ErrorHandlingMode = A2UiErrorHandlingMode.ThrowOnError }
        );
        var reported = new List<RendererToAgentMessage>();
        sm.ErrorReported += (_, err) => reported.Add(err);

        Assert.ThrowsAny<JsonException>(() => sm.Process("{bad"));

        Assert.Single(reported);
        Assert.NotNull(reported[0].Error);
        Assert.Equal(A2UiErrorCodes.ValidationFailed, reported[0].Error!.Code);
        Assert.Equal("", reported[0].Error!.SurfaceId);
    }

    [Fact]
    public void TryParse_ValidV10_ReturnsTrueWithOperation()
    {
        bool parsed = SurfaceManager.TryParse(
            """{"version":"1.0","deleteSurface":{"surfaceId":"s1"}}""",
            out A2UiOperation? op,
            out A2UiDiagnostic? error
        );

        Assert.True(parsed);
        Assert.Null(error);
        var deleteOp = Assert.IsType<A2UiOperation.DeleteSurface>(op);
        Assert.Equal("s1", deleteOp.SurfaceId);
        Assert.Equal(A2UiProtocolVersion.V10, deleteOp.Version);
    }

    [Fact]
    public void TryParse_MalformedJson_ReturnsFalseWithValidationFailedDiagnostic()
    {
        bool parsed = SurfaceManager.TryParse("{bad", out A2UiOperation? op, out A2UiDiagnostic? error);

        Assert.False(parsed);
        Assert.Null(op);
        Assert.NotNull(error);
        Assert.Equal(A2UiErrorCodes.ValidationFailed, error.Code);
        Assert.Equal("", error.SurfaceId);
        Assert.Equal(A2UiProtocolVersion.V10, error.Version);
        Assert.IsAssignableFrom<JsonException>(error.Cause);
    }

    [Fact]
    public void TryParse_MissingVersion_ReturnsFalseWithValidationFailedDiagnostic()
    {
        bool parsed = SurfaceManager.TryParse(
            """{"deleteSurface":{"surfaceId":"s1"}}""",
            out A2UiOperation? op,
            out A2UiDiagnostic? error
        );

        Assert.False(parsed);
        Assert.Null(op);
        Assert.NotNull(error);
        Assert.Equal(A2UiErrorCodes.ValidationFailed, error.Code);
        Assert.Equal("s1", error.SurfaceId);
        Assert.Equal(A2UiProtocolVersion.V10, error.Version);
        Assert.IsType<A2UiMessageValidationException>(error.Cause);
        Assert.Contains("version", error.Message);
    }

    [Fact]
    public void TryProcess_ValidMessage_ReturnsSucceededAndUpdatesSurface()
    {
        var sm = new SurfaceManager(
            options: new SurfaceManagerOptions { ErrorHandlingMode = A2UiErrorHandlingMode.ThrowOnError }
        );
        var diagnostics = new List<A2UiDiagnostic>();
        var reported = new List<RendererToAgentMessage>();
        sm.DiagnosticReported += (_, d) => diagnostics.Add(d);
        sm.ErrorReported += (_, err) => reported.Add(err);

        A2UiProcessResult result = sm.TryProcess(
            """{"version":"1.0","createSurface":{"surfaceId":"s_try_ok","catalogId":"basic"}}"""
        );

        Assert.True(result.Succeeded);
        Assert.Empty(result.Diagnostics);
        Assert.Null(result.ToWireError());
        Assert.Empty(diagnostics);
        Assert.Empty(reported);
        Assert.NotNull(sm.GetSurface("s_try_ok"));
    }

    [Fact]
    public void TryProcess_ValidationErrorInThrowOnErrorMode_ReturnsFailureWithoutThrowingAndEmitsBothEvents()
    {
        var sm = new SurfaceManager(
            options: new SurfaceManagerOptions { ErrorHandlingMode = A2UiErrorHandlingMode.ThrowOnError }
        );
        var diagnostics = new List<A2UiDiagnostic>();
        var reported = new List<RendererToAgentMessage>();
        sm.DiagnosticReported += (_, d) => diagnostics.Add(d);
        sm.ErrorReported += (_, err) => reported.Add(err);

        A2UiProcessResult result = sm.TryProcess(
            """
            {
                "version": "1.0",
                "createSurface": {
                    "surfaceId": "s_try_invalid",
                    "components": [
                        { "id": "root", "component": "Text", "text": "Heading", "variant": "h1" }
                    ]
                }
            }
            """
        );

        Assert.False(result.Succeeded);
        A2UiDiagnostic resultDiag = Assert.Single(result.Diagnostics);
        A2UiDiagnostic eventDiag = Assert.Single(diagnostics);
        RendererToAgentMessage wireError = Assert.Single(reported);
        Assert.Equal(A2UiErrorCodes.ValidationFailed, resultDiag.Code);
        Assert.Equal("s_try_invalid", resultDiag.SurfaceId);
        Assert.Equal(resultDiag, eventDiag);
        Assert.Equal(A2UiProtocol.Version10, wireError.Version);
        Assert.NotNull(wireError.Error);
        Assert.Equal(A2UiErrorCodes.ValidationFailed, wireError.Error.Code);
        Assert.Equal("s_try_invalid", wireError.Error.SurfaceId);
        Assert.Null(sm.GetSurface("s_try_invalid"));
    }

    [Fact]
    public void TryProcess_IntegrityErrorInThrowOnErrorMode_ReturnsFailureWithoutThrowingAndEmitsBothEvents()
    {
        var sm = new SurfaceManager(
            options: new SurfaceManagerOptions { ErrorHandlingMode = A2UiErrorHandlingMode.ThrowOnError }
        );
        var diagnostics = new List<A2UiDiagnostic>();
        var reported = new List<RendererToAgentMessage>();
        sm.DiagnosticReported += (_, d) => diagnostics.Add(d);
        sm.ErrorReported += (_, err) => reported.Add(err);

        A2UiProcessResult result = sm.TryProcess(
            """{"version":"1.0","updateDataModel":{"surfaceId":"missing_surface","path":"/a","value":1}}"""
        );

        Assert.False(result.Succeeded);
        A2UiDiagnostic resultDiag = Assert.Single(result.Diagnostics);
        A2UiDiagnostic eventDiag = Assert.Single(diagnostics);
        RendererToAgentMessage wireError = Assert.Single(reported);
        Assert.Equal(A2UiErrorCodes.IntegrityError, resultDiag.Code);
        Assert.Equal("missing_surface", resultDiag.SurfaceId);
        Assert.Equal(resultDiag, eventDiag);
        Assert.Equal(A2UiProtocol.Version10, wireError.Version);
        Assert.NotNull(wireError.Error);
        Assert.Equal(A2UiErrorCodes.IntegrityError, wireError.Error.Code);
        Assert.Equal("missing_surface", wireError.Error.SurfaceId);
    }

    [Fact]
    public void Process_UpdateComponentsMissingRoot_ThrowOnError_ThrowsAndDoesNotMutateSurface()
    {
        var sm = new SurfaceManager(
            options: new SurfaceManagerOptions { ErrorHandlingMode = A2UiErrorHandlingMode.ThrowOnError }
        );
        sm.Process("""{"version":"1.0","createSurface":{"surfaceId":"s_missing_root","catalogId":"basic"}}""");
        Surface? surface = sm.GetSurface("s_missing_root");
        Assert.NotNull(surface);
        Assert.Empty(surface.Components);

        bool componentsUpdatedFired = false;
        var diagnostics = new List<A2UiDiagnostic>();
        var reported = new List<RendererToAgentMessage>();
        sm.ComponentsUpdated += (_, _) => componentsUpdatedFired = true;
        sm.DiagnosticReported += (_, d) => diagnostics.Add(d);
        sm.ErrorReported += (_, err) => reported.Add(err);

        var ex = Assert.Throws<A2UiMessageValidationException>(() =>
            sm.Process(
                """
                {
                    "version": "1.0",
                    "updateComponents": {
                        "surfaceId": "s_missing_root",
                        "components": [
                            { "id": "c1", "component": "Text", "text": "No root" }
                        ]
                    }
                }
                """
            )
        );

        Assert.Contains("root", ex.Message);
        Assert.False(componentsUpdatedFired);
        Assert.Empty(surface.Components);
        A2UiDiagnostic diag = Assert.Single(diagnostics);
        Assert.Equal(A2UiErrorCodes.IntegrityError, diag.Code);
        Assert.Equal("s_missing_root", diag.SurfaceId);
        RendererToAgentMessage wireError = Assert.Single(reported);
        Assert.NotNull(wireError.Error);
        Assert.Equal(A2UiErrorCodes.IntegrityError, wireError.Error.Code);
        Assert.Equal("s_missing_root", wireError.Error.SurfaceId);
    }

    [Fact]
    public void Process_UpdateDataModel_RootWithOmittedPath_SetsEventArgsPathToNull()
    {
        var sm = new SurfaceManager();
        DataModelUpdatedEventArgs? receivedArgs = null;
        sm.DataModelUpdated += (_, e) => receivedArgs = e;

        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                CreateSurface = new CreateSurface { SurfaceId = "s1", CatalogId = "c" },
            }
        );
        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                UpdateDataModel = new UpdateDataModel
                {
                    SurfaceId = "s1",
                    Value = JsonSerializer.SerializeToElement(new { name = "Alice" }),
                },
            }
        );

        Assert.NotNull(receivedArgs);
        Assert.Null(receivedArgs!.Path);
    }

    [Fact]
    public void Process_UpdateDataModel_RootWithSlashPath_SetsEventArgsPathToNull()
    {
        var sm = new SurfaceManager();
        DataModelUpdatedEventArgs? receivedArgs = null;
        sm.DataModelUpdated += (_, e) => receivedArgs = e;

        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                CreateSurface = new CreateSurface { SurfaceId = "s1", CatalogId = "c" },
            }
        );
        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                UpdateDataModel = new UpdateDataModel
                {
                    SurfaceId = "s1",
                    Path = "/",
                    Value = JsonSerializer.SerializeToElement(new { name = "Alice" }),
                },
            }
        );

        Assert.NotNull(receivedArgs);
        Assert.Null(receivedArgs!.Path);
    }

    [Fact]
    public void Process_UpdateDataModel_NestedPointerPath_SetsEventArgsPath()
    {
        var sm = new SurfaceManager();
        DataModelUpdatedEventArgs? receivedArgs = null;
        sm.DataModelUpdated += (_, e) => receivedArgs = e;

        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                CreateSurface = new CreateSurface { SurfaceId = "s1", CatalogId = "c" },
            }
        );
        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                UpdateDataModel = new UpdateDataModel
                {
                    SurfaceId = "s1",
                    Path = "/user/name",
                    Value = JsonSerializer.SerializeToElement("Alice"),
                },
            }
        );

        Assert.NotNull(receivedArgs);
        Assert.Equal("/user/name", receivedArgs!.Path);
    }
}
