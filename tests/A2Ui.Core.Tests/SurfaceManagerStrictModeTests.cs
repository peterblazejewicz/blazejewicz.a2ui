using System.Collections.Generic;
using System.Text.Json;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Surfaces;

namespace Blazejewicz.A2Ui.Core.Tests;

public sealed class SurfaceManagerStrictModeTests
{
    private static readonly SurfaceManagerOptions s_strict = new() { StrictMode = true };
    private static readonly SurfaceManagerOptions s_lenient = new() { StrictMode = false };

    private static A2UiMessage CreateMsg(string surfaceId) =>
        new()
        {
            Version = "v0.9",
            CreateSurface = new CreateSurface { SurfaceId = surfaceId, CatalogId = "basic" },
        };

    [Fact]
    public void Process_DuplicateCreate_StrictMode_Throws()
    {
        var sm = new SurfaceManager(options: s_strict);
        sm.Process(CreateMsg("main"));

        var ex = Assert.Throws<A2UiMessageValidationException>(() => sm.Process(CreateMsg("main")));

        Assert.Contains("Duplicate createSurface", ex.Message);
        Assert.Contains("main", ex.Message);
    }

    [Fact]
    public void Process_DuplicateCreate_LenientMode_NoThrow()
    {
        var sm = new SurfaceManager(options: s_lenient);
        sm.Process(CreateMsg("main"));

        // No throw — lenient path is preserved when StrictMode is false
        sm.Process(CreateMsg("main"));

        Assert.NotNull(sm.GetSurface("main"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Process_DeleteUnknownSurface_IsSilentNoOp(bool strictMode)
    {
        var sm = new SurfaceManager(options: new SurfaceManagerOptions { StrictMode = strictMode });
        var reported = new List<RendererToAgentMessage>();
        bool deletedFired = false;
        sm.ErrorReported += (_, err) => reported.Add(err);
        sm.SurfaceDeleted += (_, _) => deletedFired = true;

        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                DeleteSurface = new DeleteSurface { SurfaceId = "ghost" },
            }
        );

        Assert.Empty(reported);
        Assert.False(deletedFired);
    }

    [Fact]
    public void Process_DeleteActiveSurface_RaisesDeletedAndAllowsRecreation()
    {
        var sm = new SurfaceManager(options: s_strict);
        var deletedIds = new List<string>();
        sm.SurfaceDeleted += (_, args) => deletedIds.Add(args.Surface.SurfaceId);

        sm.Process(CreateMsg("main"));
        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                DeleteSurface = new DeleteSurface { SurfaceId = "main" },
            }
        );

        Assert.Equal(["main"], deletedIds);
        Assert.Null(sm.GetSurface("main"));

        sm.Process(CreateMsg("main"));
        Assert.NotNull(sm.GetSurface("main"));
    }

    [Fact]
    public void Process_UpdateComponentsUnknownSurface_StrictMode_Throws()
    {
        var sm = new SurfaceManager(options: s_strict);

        var ex = Assert.Throws<A2UiMessageValidationException>(() =>
            sm.Process(
                new A2UiMessage
                {
                    Version = "v0.9",
                    UpdateComponents = new UpdateComponents
                    {
                        SurfaceId = "ghost",
                        Components = [new TextComponent { Id = "root", Text = DynamicValue.FromString("hi") }],
                    },
                }
            )
        );

        Assert.Contains("updateComponents", ex.Message);
        Assert.Contains("ghost", ex.Message);
    }

    [Fact]
    public void Process_UpdateComponentsMissingRoot_StrictMode_Throws()
    {
        var sm = new SurfaceManager(options: s_strict);
        sm.Process(CreateMsg("main"));

        var ex = Assert.Throws<A2UiMessageValidationException>(() =>
            sm.Process(
                new A2UiMessage
                {
                    Version = "v0.9",
                    UpdateComponents = new UpdateComponents
                    {
                        SurfaceId = "main",
                        // Intentionally no component with id "root" — spec violation.
                        Components = [new TextComponent { Id = "only", Text = DynamicValue.FromString("hi") }],
                    },
                }
            )
        );

        Assert.Contains("no 'root' component", ex.Message);
    }

    [Fact]
    public void Process_UpdateDataModelUnknownSurface_StrictMode_Throws()
    {
        var sm = new SurfaceManager(options: s_strict);

        var ex = Assert.Throws<A2UiMessageValidationException>(() =>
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
            )
        );

        Assert.Contains("updateDataModel", ex.Message);
        Assert.Contains("ghost", ex.Message);
    }

    [Fact]
    public void Process_UpdateDataModelMalformedPath_StrictMode_ThrowsWithInner()
    {
        var sm = new SurfaceManager(options: s_strict);
        sm.Process(CreateMsg("main"));
        // Seed a scalar that can't be traversed through.
        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                UpdateDataModel = new UpdateDataModel
                {
                    SurfaceId = "main",
                    Path = "/user",
                    Value = JsonSerializer.SerializeToElement("Alice"),
                },
            }
        );

        var ex = Assert.Throws<A2UiMessageValidationException>(() =>
            sm.Process(
                new A2UiMessage
                {
                    Version = "v0.9",
                    UpdateDataModel = new UpdateDataModel
                    {
                        SurfaceId = "main",
                        Path = "/user/name",
                        Value = JsonSerializer.SerializeToElement("Bob"),
                    },
                }
            )
        );

        Assert.Contains("updateDataModel", ex.Message);
        Assert.IsType<JsonException>(ex.InnerException);
    }

    [Fact]
    public void Process_UpdateDataModelMalformedPath_LenientMode_LogsAndContinues()
    {
        var sm = new SurfaceManager(options: s_lenient);
        sm.Process(CreateMsg("main"));
        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                UpdateDataModel = new UpdateDataModel
                {
                    SurfaceId = "main",
                    Path = "/user",
                    Value = JsonSerializer.SerializeToElement("Alice"),
                },
            }
        );

        // Lenient: malformed update is swallowed, previous scalar survives.
        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                UpdateDataModel = new UpdateDataModel
                {
                    SurfaceId = "main",
                    Path = "/user/name",
                    Value = JsonSerializer.SerializeToElement("Bob"),
                },
            }
        );

        Assert.Equal("Alice", sm.GetSurface("main")!.DataModel.Resolve(DynamicValue.FromPath("/user")));
    }
}
